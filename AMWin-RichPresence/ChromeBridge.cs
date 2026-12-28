using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace AMWin_RichPresence;

internal static partial class ChromeBridge {
    const string Host = "com.kkbox2a.musicpresence";
    internal const string Origin = "chrome-extension://fjeflhdjdhmknjicppmjmgangidfioag/";
    const string Key = @"Software\Google\Chrome\NativeMessagingHosts\" + Host;
    static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AMWin-MusicPresence", "ChromeBridge");
    internal static readonly string Folder = Path.Combine(Root, "Extension");
    static readonly string Manifest = Path.Combine(Root, "host.json");
    static readonly string Pipe = Host + "." + System.Diagnostics.Process.GetCurrentProcess().SessionId;
    static readonly object gate = new();
    const int Capacity = 32;
    const int LifetimeMs = 75000;
    static readonly Dictionary<Guid, (string Title, string Id, long Seen)> tracks = new();
    // An evicted document can still make another report ambiguous. Keep
    // only its title and expiry, never its ID, until it clears or expires.
    static readonly Dictionary<Guid, (string Title, long Until)> displaced = new();
    static long uncertainUntil;
    static int started;
    internal static bool Enabled { get; private set; }

    internal static bool Registered() {
        using var k = Registry.CurrentUser.OpenSubKey(Key);
        return k?.GetValue(null) as string == Manifest;
    }
    internal static void Install() {
        using (var old = Registry.CurrentUser.OpenSubKey(Key))
            if (old != null && old.GetValue(null) as string != Manifest) throw new IOException("Host name already in use.");
        Deploy(Root, true);
        ready = true;
        File.WriteAllText(Manifest, JsonSerializer.Serialize(new {
            name = Host, description = "AMWin YouTube Music", path = Environment.ProcessPath!,
            type = "stdio", allowed_origins = new[] { Origin }
        }));
        using var key = Registry.CurrentUser.CreateSubKey(Key);
        key.SetValue("", Manifest);
    }
    internal static void Unregister() {
        if (Registered()) Registry.CurrentUser.DeleteSubKey(Key, false);
        Enabled = false;
        lock (gate) { tracks.Clear(); displaced.Clear(); uncertainUntil = 0; }
    }
    internal static void Start() {
        if (!Registered()) return;
        Enabled = true;
        if (Properties.Settings.Default.SyncChrome) Sync();
        if (Interlocked.Exchange(ref started, 1) == 0) _ = Task.Run(Listen);
    }
    private static async Task<byte[]> Read(Stream input, CancellationToken ct) {
        var header = new byte[4];
        await input.ReadExactlyAsync(header, ct);
        int size = BitConverter.ToInt32(header);
        if (size is < 2 or > 8192) throw new InvalidDataException();
        var data = new byte[size];
        await input.ReadExactlyAsync(data, ct);
        return data;
    }
    private static async Task Write(Stream output, byte[] data, CancellationToken ct) {
        await output.WriteAsync(BitConverter.GetBytes(data.Length), ct);
        await output.WriteAsync(data, ct);
        await output.FlushAsync(ct);
    }
    // Chrome launches this same EXE once per native message, without starting WPF or Discord.
    internal static async Task<int> Forward() {
        using var timeout = new CancellationTokenSource(3500);
        var ct = timeout.Token;
        var data = await Read(Console.OpenStandardInput(), ct);
        using var pipe = new NamedPipeClientStream(".", Pipe, PipeDirection.InOut,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await pipe.ConnectAsync(1200, ct);
        await Write(pipe, data, ct);
        var ack = new byte[1];
        await pipe.ReadExactlyAsync(ack, ct);
        await Write(Console.OpenStandardOutput(), ack[0] == 2 ? "\"reload\""u8.ToArray() : JsonSerializer.SerializeToUtf8Bytes(ack[0] == 1), ct);
        return 0;
    }
    static async Task Listen() {
        while (true) {
            try {
                using var server = new NamedPipeServerStream(Pipe, PipeDirection.InOut, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await server.WaitForConnectionAsync();
                using var timeout = new CancellationTokenSource(2000);
                var bytes = await Read(server, timeout.Token);
                byte result = Enabled ? Respond(bytes) : (byte)0;
                await server.WriteAsync(new byte[]{result}, timeout.Token);
            } catch (Exception ex) when (ex is not OutOfMemoryException) { await Task.Delay(150); }
        }
    }
    private static string Clean(string value) => Regex.Replace(value, @"\s+", " ").Trim();
    internal static bool Accept(byte[] bytes) {
        using var doc = JsonDocument.Parse(bytes);
        var e = doc.RootElement;
        if (!Guid.TryParse(e.GetProperty("source").GetString(), out var source)) return false;
        string? title = e.GetProperty("title").GetString(), id = e.GetProperty("id").GetString();
        if (title == null || id == null || title.Length > 512) return false;
        lock (gate) {
            if (id == "" && title == "") { tracks.Remove(source); displaced.Remove(source); return true; }
            if (id.Length != 0 && !Regex.IsMatch(id, @"\A[A-Za-z0-9_-]{11}\z") || string.IsNullOrWhiteSpace(title)) return false;
            var now = Environment.TickCount64;
            displaced.Remove(source);
            if (tracks.Count >= Capacity && !tracks.ContainsKey(source)) {
                var oldest = tracks.MinBy(x => x.Value.Seen);
                tracks.Remove(oldest.Key);
                var until = oldest.Value.Seen + LifetimeMs;
                if (until > now) {
                    if (displaced.Count >= Capacity) {
                        var first = displaced.MinBy(x => x.Value.Until);
                        displaced.Remove(first.Key);
                        uncertainUntil = Math.Max(uncertainUntil, first.Value.Until);
                    }
                    displaced[oldest.Key] = (oldest.Value.Title, until);
                }
            }
            tracks[source] = (Clean(title), id, now);
            return true;
        }
    }
    // One verified document and one Windows player must agree. A missing ID
    // allows text presence only, never a guessed watch URL.
    private static string WithoutCredit(string s) => Regex.Replace(s,
        @"\s+[(（](?:合作演出[：:]|feat\.?\s|ft\.?\s|featuring\s)[^()（）]+[)）]\z", "", RegexOptions.IgnoreCase);
    internal static bool TryPlayback(string title, int players, out string? video) {
        video = null;
        if (players != 1) return false;
        var normalized = Clean(title);
        lock (gate) {
            var now = Environment.TickCount64;
            var plain = WithoutCredit(normalized);
            bool MatchesTitle(string s) => s == normalized || s == plain || WithoutCredit(s) == normalized;
            if (now < uncertainUntil || displaced.Values.Any(v => v.Until > now && MatchesTitle(v.Title))) return false;
            var matches = tracks.Values.Where(v => now - v.Seen < LifetimeMs && MatchesTitle(v.Title)).Take(2).ToArray();
            if (matches.Length != 1) return false;
            video = matches[0].Id.Length == 0 ? null : matches[0].Id;
            return true;
        }
    }
    internal static bool Test() {
        var second = Guid.NewGuid();
        byte[] Other(string title) => JsonSerializer.SerializeToUtf8Bytes(new {source=second,title,id=""});
        var source = Guid.NewGuid();
        byte[] Packet(string title, string id) => JsonSerializer.SerializeToUtf8Bytes(new {source,title,id});
        return DeploymentTest() && !Accept(Packet("Song","https://example.org/")) && Accept(Packet("Song","1234567890A")) &&
            TryPlayback("Song", 1, out var id) && id == "1234567890A" &&
            TryPlayback("Song (合作演出：Artist)", 1, out _) && !TryPlayback("Song (Live)", 1, out _) &&
            !TryPlayback("Other", 1, out _) && !TryPlayback("Song", 2, out _) &&
            Accept(Packet("Song","")) && TryPlayback("Song", 1, out id) && id == null &&
            Accept(Packet("Song","1234567890A")) &&
            Accept(Other("Song")) && !TryPlayback("Song", 1, out _) && Accept(Other("")) &&
            TryPlayback("Song", 1, out id) && id == "1234567890A" &&
            Accept(Packet("","")) && !TryPlayback("Song", 1, out _) && OverflowTest();
    }

    static bool OverflowTest() {
        var sources = Enumerable.Range(0, Capacity + 1).Select(_ => Guid.NewGuid()).ToArray();
        bool Send(int i, string title) => Accept(JsonSerializer.SerializeToUtf8Bytes(new {
            source = sources[i], title, id = title == "" ? "" : i == 0 ? "1234567890A" : "1234567890B"
        }));
        try {
            for (int i = 0; i < sources.Length; i++)
                if (!Send(i, i < 2 ? "Same" : "Other" + i)) return false;
            return !TryPlayback("Same", 1, out _) && TryPlayback("Other2", 1, out _) &&
                Send(0, "") && TryPlayback("Same", 1, out var id) && id == "1234567890B";
        } finally {
            foreach (var source in sources) tracks.Remove(source);
            foreach (var source in sources) displaced.Remove(source);
        }
    }
}
