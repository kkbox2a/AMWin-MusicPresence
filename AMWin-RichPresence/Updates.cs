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
    static Updates() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("AMWin-MusicPresence/1.10");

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

    internal static async Task Install(string tag, Func<bool> active) {
        string exe = Environment.ProcessPath!;
        if (Path.GetFileName(exe) != FileName || !(Parse(tag) > Version.Parse(Constants.ProgramVersionBase[1..])))
            throw new InvalidOperationException();
        var url = $"{Constants.GithubReleasesUrl}/download/{tag}/{FileName}";
        var signature = await Http.GetByteArrayAsync(url + ".sig");
        var data = await Http.GetByteArrayAsync(url);
        string stage = exe + "." + Guid.NewGuid().ToString("N") + ".tmp";
        string backup = exe + ".previous";
        try {
            using (var output = new FileStream(stage, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                await output.WriteAsync(data);
            using (var input = File.OpenRead(stage)) {
                if (!Verify(tag, input, signature) ||
                    !Equals(Version.Parse(FileVersionInfo.GetVersionInfo(stage).FileVersion!), Parse(tag)))
                    throw new CryptographicException();
            }
            if (!active()) throw new OperationCanceledException();
            File.Move(exe, backup, true);
            try {
                File.Move(stage, exe);
                if (Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false }) == null)
                    throw new InvalidOperationException();
            } catch {
                File.Move(backup, exe, true);
                throw;
            }
        } finally { File.Delete(stage); }
    }
}
