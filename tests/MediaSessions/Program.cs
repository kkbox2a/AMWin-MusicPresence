using AMWin_RichPresence;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;

var pending = Enumerable.Range(0, 32).Select(_ => MediaSessions.SnapshotAsync()).ToArray();
Manager.Ready.SetResult();
await Task.WhenAll(pending).WaitAsync(TimeSpan.FromSeconds(5));
if (Manager.Requests != 1 || Manager.Reads != 32) throw new Exception("Concurrent pollers");
Manager.Source = "Apple";
var first = await MediaSessions.SnapshotAsync();
Manager.Source = "Chrome";
var next = await MediaSessions.SnapshotAsync();
Manager.Source = null;
var empty = await MediaSessions.SnapshotAsync();
if (first.Single().Name != "Apple" || next.Single().Name != "Chrome" || empty.Length != 0)
    throw new Exception("Stale session");
Manager.Disconnected = true;
await ExpectFailure();
Manager.Disconnected = false;
Manager.RequestError = true;
await ExpectFailure();
Manager.RequestError = false;
Manager.Source = "Apple";
if ((await MediaSessions.SnapshotAsync()).Single().Name != "Apple" || Manager.Requests != 3)
    throw new Exception("Failed to reconnect");
Console.WriteLine("PASS concurrent acquisition, fresh sessions, disconnect, failed request, recovery");

static async Task ExpectFailure() {
    try { await MediaSessions.SnapshotAsync().WaitAsync(TimeSpan.FromSeconds(5)); }
    catch (InvalidOperationException) { return; }
    throw new Exception("Expected a failed poll");
}

namespace Windows.Media.Control {
    internal record GlobalSystemMediaTransportControlsSession(string Name);
    internal class GlobalSystemMediaTransportControlsSessionManager {
        internal static int Requests, Reads;
        internal static bool Disconnected, RequestError;
        internal static string? Source;
        internal static readonly TaskCompletionSource Ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal static async Task<GlobalSystemMediaTransportControlsSessionManager> RequestAsync() {
            Interlocked.Increment(ref Requests);
            await Ready.Task;
            if (RequestError) throw new InvalidOperationException();
            return new();
        }
        internal GlobalSystemMediaTransportControlsSession[] GetSessions() {
            Interlocked.Increment(ref Reads);
            if (Disconnected) throw new InvalidOperationException();
            return Source == null ? [] : [new(Source)];
        }
    }
}
