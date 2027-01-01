using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace AMWin_RichPresence;

internal static partial class Updates {
    private const string FailureSuffix = ".failed-update";
    private const int ObservationMs = 12000;
    private sealed record Restart(Process Child, string Path, string Target, byte[] TargetSignature,
                                  string Previous, byte[] PreviousSignature);
    private static Restart? pendingRestart;

    // Only automatic checks consult this local marker. Explicit, confirmed retries
    // still pass through the normal download, version and signature checks.
    internal static bool IsPaused(string exe, string tag) {
        var path = exe + FailureSuffix;
        if (!File.Exists(path) || new FileInfo(path).Length > 64) return false;
        var failed = Parse(File.ReadAllText(path).Trim());
        return failed != null && Parse(tag) is Version candidate && candidate <= failed;
    }

    private static void Pause(string exe, string tag) =>
        SaveSidecar(exe + FailureSuffix, Encoding.ASCII.GetBytes(tag));

    private static Process Launch(string exe) =>
        Process.Start(new ProcessStartInfo(exe, Entry.RestartArg) { UseShellExecute = false })
        ?? throw new InvalidOperationException("Unable to start the updated application.");

    internal static void InstallAndWatch(string exe, string stage, string tag, byte[] signature,
                                         string previousTag, byte[] previousSignature) {
        ReplaceVerified(exe, stage, signature, () => {
            try {
                pendingRestart = new Restart(Launch(exe), exe, tag, signature, previousTag, previousSignature);
            } catch {
                Pause(exe, tag);
                throw;
            }
        });
    }

    // Called on the outgoing main thread after WPF shutdown. No polling service,
    // scheduled task or executable path supplied by an external caller.
    internal static void FinishRestart(string scope) {
        var update = pendingRestart;
        pendingRestart = null;
        if (update == null) return;
        using var child = update.Child;
        try {
            if (!child.WaitForExit(ObservationMs) || child.ExitCode == 0) return;
            RecoveryLog($"Early exit {child.ExitCode} from {update.Target}");
            // Persist the block before relaunch. Do not race a different desktop
            // instance, or open its settings as a side effect of recovery.
            Pause(update.Path, update.Target);
            int result = DesktopInstance.Run(scope, false, _ => Restore(update), notifyExisting: false);
            if (result != 0) RecoveryLog("Recovery skipped: desktop already active");
        } catch (Exception ex) {
            RecoveryLog($"Recovery stopped: {ex.GetType().Name}");
        }
    }

    private static void RecoveryLog(string message) {
        try { new Logger().Log(message); }
        catch { Trace.WriteLine(message); }
    }

    private static void Restore(Restart update) {
        string exe = update.Path, side = exe + ".sig";
        string stage = exe + "." + Guid.NewGuid().ToString("N") + ".tmp";
        // Trust only the exact pair held in memory by the outgoing updater.
        // Never execute a file just because it has a .previous extension.
        if (Parse(update.Previous) is not Version previous || !IsUpgrade(update.Target, previous))
            throw new InvalidOperationException();
        using (var current = File.OpenRead(exe)) {
            if (!VerifyWith("UpdateKey", update.Target, current, update.TargetSignature) ||
                !File.ReadAllBytes(side).AsSpan().SequenceEqual(update.TargetSignature))
                throw new CryptographicException();
        }
        try {
            File.Copy(exe + ".previous", stage);
            using (var backup = File.OpenRead(stage)) {
                if (!Verify(update.Previous, backup, update.PreviousSignature) ||
                    Version.Parse(FileVersionInfo.GetVersionInfo(stage).FileVersion!) != previous)
                    throw new CryptographicException();
            }
            SaveSidecar(side, update.PreviousSignature);
            try { File.Move(stage, exe, true); }
            catch {
                SaveSidecar(side, update.TargetSignature);
                throw;
            }
            // A locked optional checksum must not keep a verified app offline.
            try { RefreshChecksum(exe); }
            catch (Exception ex) { RecoveryLog($"Checksum deferred: {ex.GetType().Name}"); }
            using var restored = Launch(exe);
            RecoveryLog($"Restored {update.Previous}, paused {update.Target}");
        } finally { File.Delete(stage); }
    }
}
