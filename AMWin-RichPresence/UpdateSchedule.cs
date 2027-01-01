using System;
using System.Threading;
using System.Threading.Tasks;

namespace AMWin_RichPresence;

// Owned by the WPF dispatcher. Each enabled period gets its own cancellation token.
internal sealed class UpdateSchedule {
    private CancellationTokenSource? current;
    internal bool Enabled => current != null;
    private readonly Func<TimeSpan, CancellationToken, Task> delay;

    internal UpdateSchedule(Func<TimeSpan, CancellationToken, Task>? delay = null) {
        this.delay = delay ?? Task.Delay;
    }

    internal void SetEnabled(bool enabled, Func<CancellationToken, Task> check) {
        if (enabled == (current != null)) return;
        if (!enabled) {
            var old = current!;
            current = null;
            old.Cancel();
            old.Dispose();
            return;
        }
        current = new CancellationTokenSource();
        _ = Run(check, current.Token);
    }

    private async Task Run(Func<CancellationToken, Task> check, CancellationToken token) {
        try {
            await delay(TimeSpan.FromSeconds(15), token);
            while (!token.IsCancellationRequested) {
                await check(token);
                if (token.IsCancellationRequested) return;
                await delay(TimeSpan.FromHours(12), token);
            }
        } catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }
}
