using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace AMWin_RichPresence;

internal static class Updates {
    const string FileName = "AMWin-MusicPresence.exe";
    static readonly HttpClient Http = new() {
        Timeout = TimeSpan.FromMinutes(4), MaxResponseContentBufferSize = 160 * 1024 * 1024
    };
    static Updates() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("AMWin-MusicPresence/1.11");

    internal static Version? Parse(string tag) =>
        Regex.IsMatch(tag, @"\Av[0-9]+\.[0-9]+\.[0-9]+\z") &&
        Version.TryParse(tag[1..] + ".0", out var v) ? v : null;

    internal static async Task<string?> Next() {
        var local = Version.Parse(Constants.ProgramVersionBase[1..]);
        using var doc = JsonDocument.Parse(await Http.GetStringAsync(Constants.GithubReleasesApiUrl));
        return doc.RootElement.EnumerateArray()
            .Where(r => !r.GetProperty("draft").GetBoolean())
            .Select(r => r.GetProperty("tag_name").GetString() ?? "")
            .Where(t => Parse(t) > local).OrderByDescending(Parse).FirstOrDefault();
    }

    internal static bool Verify(string tag, Stream file, byte[] signature) {
        using var reader = new StreamReader(typeof(Updates).Assembly.GetManifestResourceStream("ReleaseKey")!);
        using var key = RSA.Create();
        key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(reader.ReadToEnd()), out _);
        var payload = tag + "\n" + Convert.ToHexString(SHA256.HashData(file));
        return key.VerifyData(Encoding.UTF8.GetBytes(payload), signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
    }

    // Older updaters verified the EXE but did not retain its detached signature.
    internal static async Task VerifyRunning() {
        var tag = "v" + Version.Parse(Constants.ProgramVersionBase[1..]).ToString(3);
        var exe = Environment.ProcessPath!;
        using var input = File.OpenRead(exe);
        var sig = exe + ".sig";
        if (File.Exists(sig) && new FileInfo(sig).Length == 384 &&
            Verify(tag, input, File.ReadAllBytes(sig))) return;
        input.Position = 0;
        var data = await Http.GetByteArrayAsync($"{Constants.GithubReleasesUrl}/download/{tag}/{FileName}.sig");
        if (!Verify(tag, input, data)) throw new CryptographicException();
        try { SaveSignature(sig, data); } catch (IOException) {} catch (UnauthorizedAccessException) {}
    }

    static void SaveSignature(string path, byte[] data) {
        var temp = path + "." + Guid.NewGuid().ToString("N");
        try {
            File.WriteAllBytes(temp, data);
            File.Move(temp, path, true);
        } finally { File.Delete(temp); }
    }

    internal static async Task Install(string tag, Func<bool> active) {
        string exe = Environment.ProcessPath!;
        if (Path.GetFileName(exe) != FileName || !(Parse(tag) > Version.Parse(Constants.ProgramVersionBase[1..])))
            throw new InvalidOperationException();
        var url = $"{Constants.GithubReleasesUrl}/download/{tag}/{FileName}";
        var signature = await Http.GetByteArrayAsync(url + ".sig");
        var data = await Http.GetByteArrayAsync(url);
        string stage = exe + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try {
            using (var output = new FileStream(stage, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                await output.WriteAsync(data);
            using (var input = File.OpenRead(stage)) {
                if (!Verify(tag, input, signature) ||
                    !Equals(Version.Parse(FileVersionInfo.GetVersionInfo(stage).FileVersion!), Parse(tag)))
                    throw new CryptographicException();
            }
            if (!active()) throw new OperationCanceledException();
            ReplaceVerified(exe, stage, signature, () => {
                if (Process.Start(new ProcessStartInfo(exe, Entry.RestartArg) { UseShellExecute = false }) == null)
                    throw new InvalidOperationException();
            });
        } finally { File.Delete(stage); }
    }

    internal static void ReplaceVerified(string exe, string stage, byte[] signature, Action launch) {
        string backup = exe + ".previous";
        string side = exe + ".sig";
        byte[]? previous = File.Exists(side) ? File.ReadAllBytes(side) : null;
        File.Move(exe, backup, true);
        bool changed = false;
        try {
            File.Move(stage, exe);
            SaveSignature(side, signature);
            changed = true;
            launch();
        } catch {
            File.Move(backup, exe, true);
            if (changed) {
                if (previous == null) File.Delete(side);
                else SaveSignature(side, previous);
            }
            throw;
        }
    }
}
