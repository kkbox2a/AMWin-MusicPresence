using AMWin_RichPresence;
using System.Diagnostics;

// Run on Windows with dotnet run --project tests/DesktopInstance.
// Use unique kernel objects, without starting AMWin or opening a real pipe.
if (args.Length == 2) {
    bool entered = false;
    int code = DesktopInstance.Run(args[0], args[1] == "restart", _ => entered = true);
    return code == 0 && entered == (args[1] == "restart") ? 0 : 1;
}

string key = "AMWin.Test." + Guid.NewGuid().ToString("N");
Process Child(string mode) => Process.Start(new ProcessStartInfo(Environment.ProcessPath!) {
    UseShellExecute = false, CreateNoWindow = true, ArgumentList = { key, mode }
})!;
void Check(bool ok, string name) {
    if (!ok) throw new Exception(name);
    Console.WriteLine(name + " PASS");
}
Process? successor = null;
DesktopInstance.Run(key, false, signal => {
    var copies = Enumerable.Range(0, 8).Select(_ => Child("second")).ToArray();
    foreach (var p in copies) {
        using (p) Check(p.WaitForExit(15000) && p.ExitCode == 0, "duplicate");
    }
    Check(signal.WaitOne(2000), "settings request");
    bool separate = false;
    DesktopInstance.Run(key + ".other", false, _ => separate = true);
    Check(separate, "independent scope");
    successor = Child("restart");
    Check(!successor.WaitForExit(700), "restart waits");
});
using (successor) Check(successor != null && successor.WaitForExit(15000) && successor.ExitCode == 0, "restart enters");
var scope = new NamedWaitHandleOptions { CurrentSessionOnly = true, CurrentUserOnly = true };
using var abandoned = new Mutex(false, key + ".Desktop", scope);
var thread = new Thread(() => abandoned.WaitOne());
thread.Start();
thread.Join();
bool recovered = false;
DesktopInstance.Run(key, false, _ => recovered = true);
Check(recovered, "abandoned owner");
return 0;
