using System;
using System.Threading;

namespace AMWin_RichPresence;

internal static class DesktopInstance {
    // Only the desktop entry point participates. Native messaging hosts and
    // command-line diagnostics must remain independently launchable.
    internal static int Run(string name, bool restarting, Action<EventWaitHandle> run, bool notifyExisting = true) {
        var scope = new NamedWaitHandleOptions { CurrentUserOnly = true, CurrentSessionOnly = true };
        using var request = new EventWaitHandle(false, EventResetMode.AutoReset, name + ".Settings", scope);
        using var owner = new Mutex(false, name + ".Desktop", scope);
        bool acquired;
        try { acquired = owner.WaitOne(restarting ? 30000 : 0); }
        catch (AbandonedMutexException) { acquired = true; }
        if (!acquired) {
            if (restarting || !notifyExisting) return 1;
            request.Set();
            return 0;
        }
        try { run(request); }
        finally { owner.ReleaseMutex(); }
        return 0;
    }
}
