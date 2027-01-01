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

internal static partial class Updates {
    const string FileName = "AMWin-MusicPresence.exe";
    static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false }) {
        Timeout = TimeSpan.FromMinutes(4), MaxResponseContentBufferSize = 160 * 1024 * 1024
    };
    internal static string UserAgent => "AMWin-MusicPresence/" + Version.Parse(Constants.ProgramVersionBase[1..]).ToString(3);
    static Updates() => Http.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);

    internal static Version? Parse(string tag) =>
        Regex.IsMatch(tag, @"\Av[0-9]+\.[0-9]+\.[0-9]+\z") &&
        Version.TryParse(tag[1..] + ".0", out var v) ? v : null;

    internal static bool IsUpgrade(string tag, Version local) =>
        Parse(tag) is Version next && next >= new Version(1, 12, 0, 0) && next > local;

    static async Task<byte[]> Download(string url, int limit) {
        using var timeout = new System.Threading.CancellationTokenSource(TimeSpan.FromMinutes(4));
        for (int n = 0; n < 4; n++) {
            using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if ((int)response.StatusCode is 301 or 302 or 303 or 307 or 308) {
                var target = response.Headers.Location;
                if (target == null || !target.IsAbsoluteUri || target.Scheme != "https" ||
                    !target.IsDefaultPort || target.UserInfo.Length != 0 ||
                    target.IdnHost is not ("release-assets.githubusercontent.com" or "objects.githubusercontent.com"))
                    throw new HttpRequestException("Unexpected asset redirect");
                url = target.AbsoluteUri;
                continue;
            }
            if (response.StatusCode != System.Net.HttpStatusCode.OK || response.Content.Headers.ContentLength > limit)
                throw new HttpRequestException("Invalid release response");
            await response.Content.LoadIntoBufferAsync(limit, timeout.Token);
            return await response.Content.ReadAsByteArrayAsync(timeout.Token);
        }
        throw new HttpRequestException("Too many redirects");
    }

    internal static async Task<string?> Next() {
        var local = Version.Parse(Constants.ProgramVersionBase[1..]);
        using var doc = JsonDocument.Parse(await Http.GetStringAsync(Constants.GithubReleasesApiUrl));
        return doc.RootElement.EnumerateArray()
            .Where(r => !r.GetProperty("draft").GetBoolean())
            .Select(r => r.GetProperty("tag_name").GetString() ?? "")
            .Where(t => IsUpgrade(t, local)).OrderByDescending(Parse).FirstOrDefault();
    }

    #if OTA_BRIDGE
    const string SelfKey = "ReleaseKey";
#else
    const string SelfKey = "UpdateKey";
#endif
    internal static bool Verify(string tag, Stream file, byte[] signature) =>
        VerifyWith(SelfKey, tag, file, signature);

    internal static bool VerifyUpgrade(string tag, Stream file, byte[] signature) =>
        IsUpgrade(tag, Version.Parse(Constants.ProgramVersionBase[1..])) &&
        VerifyWith("UpdateKey", tag, file, signature);

    static bool VerifyWith(string resource, string tag, Stream file, byte[] signature) {
        if (signature.Length != 384 || Parse(tag) == null) return false;
        return VerifyDigest(resource, tag, Convert.ToHexString(SHA256.HashData(file)), signature);
    }

    private static bool VerifyDigest(string resource, string tag, string digest, byte[] signature) {
        using var reader = new StreamReader(typeof(Updates).Assembly.GetManifestResourceStream(resource)!);
        using var key = RSA.Create();
        key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(reader.ReadToEnd()), out _);
        var payload = tag + "\n" + digest;
        return key.VerifyData(Encoding.UTF8.GetBytes(payload), signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
    }

    // Older updaters verified the EXE but did not retain its detached signature.
    internal static async Task<byte[]> VerifyRunning() {
        var tag = "v" + Version.Parse(Constants.ProgramVersionBase[1..]).ToString(3);
        var exe = Environment.ProcessPath!;
        using var input = File.OpenRead(exe);
        var sig = exe + ".sig";
        if (File.Exists(sig) && new FileInfo(sig).Length == 384) {
            var local = File.ReadAllBytes(sig);
            if (Verify(tag, input, local)) return local;
        }
        input.Position = 0;
        var data = await Download($"{Constants.SelfReleasesUrl}/download/{tag}/{FileName}.sig", 384);
        if (!Verify(tag, input, data)) throw new CryptographicException();
        try { SaveSidecar(sig, data); } catch (IOException) {} catch (UnauthorizedAccessException) {}
        return data;
    }

    // The previous updater may have left its checksum behind. Only refresh an
    // existing release-format checksum once the new process has launched.
    // This leaves the old checksum intact if replacement or launch fails.
    internal static void RefreshChecksum(string exe) {
        string path = exe + ".sha256", side = exe + ".sig";
        if (Path.GetFileName(exe) != FileName || !File.Exists(path) || !File.Exists(side) ||
            new FileInfo(path).Length > 128 || new FileInfo(side).Length != 384) return;
        string original = File.ReadAllText(path);
        var match = Regex.Match(original, @"\A([0-9a-fA-F]{64})  AMWin-MusicPresence\.exe\r?\n?\z");
        if (!match.Success) return;
        using var binary = File.OpenRead(exe);
        var tag = "v" + Version.Parse(FileVersionInfo.GetVersionInfo(exe).FileVersion!).ToString(3);
        var sig = File.ReadAllBytes(side);
        // A matching signed sidecar needs no rewrite or full EXE read.
        if (VerifyDigest(SelfKey, tag, match.Groups[1].Value.ToUpperInvariant(), sig)) return;
        var hash = Convert.ToHexString(SHA256.HashData(binary));
        if (!VerifyDigest(SelfKey, tag, hash, sig) || File.ReadAllText(path) != original) return;
        SaveSidecar(path, Encoding.ASCII.GetBytes(hash + "  " + FileName + "\r\n"));
    }

    static void SaveSidecar(string path, byte[] data) {
        var temp = path + "." + Guid.NewGuid().ToString("N");
        try {
            File.WriteAllBytes(temp, data);
            File.Move(temp, path, true);
        } finally { File.Delete(temp); }
    }

    internal static async Task Install(string tag, Func<bool> active) {
        string exe = Environment.ProcessPath!;
        if (Path.GetFileName(exe) != FileName || !IsUpgrade(tag, Version.Parse(Constants.ProgramVersionBase[1..])))
            throw new InvalidOperationException();
        var url = $"{Constants.GithubReleasesUrl}/download/{tag}/{FileName}";
        var signature = await Download(url + ".sig", 384);
        var data = await Download(url, 160 * 1024 * 1024);
        string stage = exe + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try {
            using (var output = new FileStream(stage, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                await output.WriteAsync(data);
            using (var input = File.OpenRead(stage)) {
                if (!VerifyUpgrade(tag, input, signature) ||
                    !Equals(Version.Parse(FileVersionInfo.GetVersionInfo(stage).FileVersion!), Parse(tag)))
                    throw new CryptographicException();
            }
            if (!active()) throw new OperationCanceledException();
            var previousTag = "v" + Version.Parse(Constants.ProgramVersionBase[1..]).ToString(3);
            var previousSignature = await VerifyRunning();
            if (!active()) throw new OperationCanceledException();
            InstallAndWatch(exe, stage, tag, signature, previousTag, previousSignature);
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
            SaveSidecar(side, signature);
            changed = true;
            launch();
        } catch {
            File.Move(backup, exe, true);
            if (changed) {
                if (previous == null) File.Delete(side);
                else SaveSidecar(side, previous);
            }
            throw;
        }
    }
}
