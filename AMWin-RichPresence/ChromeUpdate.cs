using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AMWin_RichPresence;

internal static partial class ChromeBridge {
    static readonly string[] Files = ["manifest.json", "worker.js", "player.js"];
    static readonly object installLock = new();
    static volatile bool ready;
    static volatile string report = "尚未收到版本", state = "未檢查";
    static long nextReload, connections;
    const int ReloadCooldownMs = 300000, ReportWaitMs = 30000;
    internal static long Connections => Interlocked.Read(ref connections);
    internal static bool ConnectedSince(long baseline) => Enabled && Connections > baseline;
    static int syncing;
    static byte[] Resource(string name) {
        using var input = typeof(ChromeBridge).Assembly.GetManifestResourceStream("Chrome." + name)!;
        using var ms = new MemoryStream();
        input.CopyTo(ms);
        return ms.ToArray();
    }
    static Version ReadVersion(byte[] data) {
        using var doc = JsonDocument.Parse(data);
        return Version.Parse(doc.RootElement.GetProperty("version").GetString()!);
    }
    internal static readonly Version Bundled = ReadVersion(Resource("manifest.json"));
    internal static string Status {
        get {
            var current = report;
            var detail = !Enabled ? "未設定" : !Properties.Settings.Default.SyncChrome
                ? "自動更新已關閉" : DisplayState(current, state,
                    Interlocked.Read(ref nextReload) - Environment.TickCount64);
            return $"Chrome 回報 {current}　內建 {Bundled}　{detail}";
        }
    }

    // A different Chrome profile may report during the reload cooldown.
    // Only the latest report can justify showing a synchronized status.
    static string DisplayState(string current, string status, long cooldownLeft = ReloadCooldownMs) {
        if (status == "已要求重新載入" && current != Bundled.ToString() &&
            cooldownLeft <= ReloadCooldownMs - ReportWaitMs)
            return "尚未收到新版回報，請在播放用的 Chrome 設定檔確認擴充功能已啟用並重新載入";
        if (status != "已同步" || current == Bundled.ToString()) return status;
        if (!Version.TryParse(current, out var version)) return "等待同版回報";
        return version > Bundled ? "擴充功能較新" : "擴充功能較舊，等待重新載入";
    }

    static bool Matches(string dir) => Files.All(name => {
        var path = Path.Combine(dir, name);
        var data = Resource(name);
        return File.Exists(path) && new FileInfo(path).Length == data.Length &&
            File.ReadAllBytes(path).SequenceEqual(data);
    });
    static void CheckFolder(string dir) {
        if (!Directory.Exists(dir)) return;
        if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0 ||
            Directory.EnumerateFileSystemEntries(dir).Any(p => !Files.Contains(Path.GetFileName(p)) ||
                (File.GetAttributes(p) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0))
            throw new IOException("Unexpected extension files.");
    }
    // Move only complete bundles. If interrupted between renames, recover on next launch.
    static void Deploy(string root, bool repair, Action? beforeCommit = null) {
        lock (installLock) {
            Directory.CreateDirectory(root);
            if ((File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0) throw new IOException();
            var live = Path.Combine(root, "Extension");
            var backup = live + ".previous";
            CheckFolder(live);
            CheckFolder(backup);
            if (!Directory.Exists(live) && Directory.Exists(backup)) Directory.Move(backup, live);
            if (Matches(live)) return;
            if (!repair && (!Directory.Exists(live) ||
                ReadVersion(File.ReadAllBytes(Path.Combine(live, "manifest.json"))) >= Bundled))
                throw new IOException("Version conflict.");
            var stage = Path.Combine(root, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try {
                foreach (var name in Files) File.WriteAllBytes(Path.Combine(stage, name), Resource(name));
                if (!Matches(stage)) throw new IOException();
                if (Directory.Exists(live)) {
                    if (Directory.Exists(backup)) {
                        foreach (var name in Files) File.Delete(Path.Combine(backup, name));
                        Directory.Delete(backup);
                    }
                    Directory.Move(live, backup);
                }
                try {
                    beforeCommit?.Invoke();
                    Directory.Move(stage, live);
                    if (!Matches(live)) {
                        Directory.Move(live, stage);
                        throw new IOException();
                    }
                } catch {
                    if (!Directory.Exists(live) && Directory.Exists(backup)) Directory.Move(backup, live);
                    throw;
                }
            } finally {
                if (Directory.Exists(stage)) {
                    foreach (var name in Files) File.Delete(Path.Combine(stage, name));
                    Directory.Delete(stage);
                }
            }
        }
    }

    internal static void Sync() {
        if (!Enabled || Interlocked.Exchange(ref syncing, 1) != 0) return;
        state = "正在驗證";
        _ = Task.Run(async () => {
            try {
                using var doc = JsonDocument.Parse(File.ReadAllBytes(Manifest));
                if (!string.Equals(doc.RootElement.GetProperty("path").GetString(), Environment.ProcessPath,
                    StringComparison.OrdinalIgnoreCase)) throw new IOException();
                await Updates.VerifyRunning();
                if (!Enabled || !Properties.Settings.Default.SyncChrome || !Registered()) return;
                Deploy(Root, false);
                state = report == Bundled.ToString() ? "已同步" : "等待 Chrome 回報";
                ready = true;
            } catch (Exception ex) {
                state = "更新未完成，請檢查或修復 (" + ex.GetType().Name + ")";
            } finally { Interlocked.Exchange(ref syncing, 0); }
        });
    }

    static byte Respond(byte[] bytes) {
        using var doc = JsonDocument.Parse(bytes);
        var e = doc.RootElement;
        bool check = e.TryGetProperty("check", out var c) && c.ValueKind == JsonValueKind.True;
        if (!check && !Accept(bytes)) return 0;
        if (!e.TryGetProperty("version", out var v)) {
            report = "舊版，請重新載入一次";
            return 1;
        }
        if (!Version.TryParse(v.GetString(), out var current)) return 0;
        report = current.ToString();
        if (current == Bundled) Interlocked.Increment(ref connections);
        if (!ready || !Properties.Settings.Default.SyncChrome) return 1;
        if (current == Bundled) { state = "已同步"; return 1; }
        if (current > Bundled || Environment.TickCount64 < nextReload) return 1;
        if (!Matches(Folder)) { ready = false; state = "檔案不符，請修復"; return 1; }
        Interlocked.Exchange(ref nextReload, Environment.TickCount64 + ReloadCooldownMs);
        state = "已要求重新載入";
        return 2;
    }

    static bool DeploymentTest() {
        const long boundary = ReloadCooldownMs - ReportWaitMs;
        if (DisplayState("1.1.0", "已要求重新載入", boundary + 1) != "已要求重新載入" ||
            !DisplayState("1.1.0", "已要求重新載入", boundary).Contains("尚未收到新版回報") ||
            DisplayState(Bundled.ToString(), "已同步", 0) != "已同步" ||
            DisplayState("1.1.0", "檔案不符", 0) != "檔案不符") return false;
        if (DisplayState("1.0.1", "已同步") == "已同步" ||
            DisplayState("舊版", "已同步") == "已同步" ||
            DisplayState("99.0.0", "已同步") == "已同步" ||
            DisplayState(Bundled.ToString(), "已同步") != "已同步" ||
            DisplayState("1.0.1", "檔案不符") != "檔案不符") return false;
        var baseline = Connections;
        if (Respond("{\"check\":true,\"version\":\"0.0.1\"}"u8.ToArray()) != 1 || Connections != baseline) return false;
        if (Respond(JsonSerializer.SerializeToUtf8Bytes(new { check = true, version = Bundled.ToString() })) != 1 ||
            Connections != baseline + 1) return false;
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var live = Path.Combine(root, "Extension");
        Directory.CreateDirectory(live);
        try {
            var path = Path.Combine(live, "manifest.json");
            File.WriteAllText(path, "{\"version\":\"1.0.1\"}");
            try { Deploy(root, false, () => throw new IOException()); return false; }
            catch (IOException) { if (!File.Exists(path)) return false; }
            Deploy(root, false);
            Deploy(root, false);
            if (!Matches(live) || !File.Exists(live + ".previous/manifest.json")) return false;
            File.WriteAllText(path, "{\"version\":\"99.0.0\"}");
            try { Deploy(root, false); return false; } catch (IOException) { return true; }
        } finally { Directory.Delete(root, true); }
    }
}
