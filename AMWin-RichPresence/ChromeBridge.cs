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

internal static class ChromeBridge {
    const string Host = "com.kkbox2a.musicpresence";
    internal const string Origin = "chrome-extension://fjeflhdjdhmknjicppmjmgangidfioag/";
    const string Key = @"Software\Google\Chrome\NativeMessagingHosts\" + Host;
    static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AMWin-MusicPresence", "ChromeBridge");
    internal static readonly string Folder = Path.Combine(Root, "Extension");
    static readonly string Manifest = Path.Combine(Root, "host.json");
    static readonly string Pipe = Host + "." + System.Diagnostics.Process.GetCurrentProcess().SessionId;
    static readonly object gate = new();
    static readonly Dictionary<Guid, (string Title, string Id, long Seen)> tracks = new();
    static int started;
    internal static bool Enabled { get; private set; }

    internal static bool Registered() {
        using var k = Registry.CurrentUser.OpenSubKey(Key);
        return k?.GetValue(null) as string == Manifest;
    }
    internal static void Install() {
        using (var old = Registry.CurrentUser.OpenSubKey(Key))
            if (old != null && old.GetValue(null) as string != Manifest) throw new IOException("Host name already in use.");
        Directory.CreateDirectory(Folder);
        foreach (var name in new[]{"manifest.json","player.js","worker.js"}) {
            using var input = typeof(ChromeBridge).Assembly.GetManifestResourceStream("Chrome." + name)!;
            using var output = File.Create(Path.Combine(Folder, name));
            input.CopyTo(output);
        }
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
        lock (gate) tracks.Clear();
    }
    internal static void Start() {
        if (!Registered()) return;
        Enabled = true;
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
        await Write(Console.OpenStandardOutput(), JsonSerializer.SerializeToUtf8Bytes(ack[0] == 1), ct);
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
                bool ok = Enabled && Accept(bytes);
                await server.WriteAsync(new byte[]{ok ? (byte)1 : (byte)0}, timeout.Token);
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
            if (id == "" && title == "") { tracks.Remove(source); return true; }
            if (!Regex.IsMatch(id, @"\A[A-Za-z0-9_-]{11}\z") || string.IsNullOrWhiteSpace(title)) return false;
            if (tracks.Count >= 32 && !tracks.ContainsKey(source)) tracks.Remove(tracks.MinBy(x => x.Value.Seen).Key);
            tracks[source] = (Clean(title), id, Environment.TickCount64);
            return true;
        }
    }
    internal static string? Match(string title) {
        var normalized = Clean(title);
        lock (gate) {
            var ids = tracks.Values.Where(v => Environment.TickCount64 - v.Seen < 150000 && v.Title == normalized)
                .Select(v => v.Id).Distinct().ToArray();
            return ids.Length == 1 ? ids[0] : null;
        }
    }
    internal static bool Test() {
        var source = Guid.NewGuid();
        byte[] Packet(string title, string id) => JsonSerializer.SerializeToUtf8Bytes(new {source,title,id});
        return !Accept(Packet("Song","https://example.org/")) && Accept(Packet("Song","1234567890A")) &&
            Match("Song") == "1234567890A" && Match("Other") == null && Accept(Packet("","")) && Match("Song") == null;
    }
}
