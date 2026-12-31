using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media.Control;

namespace AMWin_RichPresence;

internal static class MediaSessions {
    private static readonly SemaphoreSlim gate = new(1, 1);
    private static GlobalSystemMediaTransportControlsSessionManager? manager;

    // Both browser pollers share one Windows media manager. Never cache the
    // session list: a player may start, stop or be replaced between polls.
    internal static async Task<GlobalSystemMediaTransportControlsSession[]> SnapshotAsync() {
        await gate.WaitAsync().ConfigureAwait(false);
        try {
            manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            return manager.GetSessions().ToArray();
        } catch {
            // A disconnected manager must not poison future polls. Let the
            // caller apply its normal backoff before trying again.
            manager = null;
            throw;
        } finally {
            gate.Release();
        }
    }
}
