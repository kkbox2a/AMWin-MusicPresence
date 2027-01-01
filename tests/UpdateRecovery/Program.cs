using System.Net;

namespace AMWin_RichPresence;

// Test assembly only. No WPF, real IPC, credentials or network.
sealed class Logger {
    public void Log(string message) => File.AppendAllText("events.txt", message + "\n");
}

sealed class HttpClientHandler : HttpMessageHandler {
    public bool AllowAutoRedirect { get; set; }
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken token) {
        const string target = Constants.GithubReleasesUrl + "/download/v8.0.1/AMWin-MusicPresence.exe";
        HttpContent content = req.RequestUri!.AbsoluteUri switch {
            Constants.GithubReleasesApiUrl => new StringContent("""[{"draft":false,"tag_name":"v8.0.1"}]"""),
            target => new ByteArrayContent(File.ReadAllBytes("payload")),
            target + ".sig" => new ByteArrayContent(File.ReadAllBytes("payload.sig")),
            _ => throw new Exception("Unexpected test request")
        };
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
    }
}

static class Entry {
    internal const string RestartArg = "--restart-after-exit";
    static int Main(string[] args) {
        if (!Guid.TryParseExact(Environment.GetEnvironmentVariable("AMWIN_TEST_SCOPE"), "N", out var id))
            return 10;
        var scope = "AMWin.RecoveryTest." + id;
        var exe = Environment.ProcessPath!;
        string scenario = File.ReadAllText("scenario");
        int result = DesktopInstance.Run(scope, args.Length > 0, _ => {
            if (args.Length == 0) {
                Updates.Install("v8.0.1", () => true).GetAwaiter().GetResult();
                return;
            }
            Updates.RefreshChecksum(exe);
            var version = Constants.ProgramVersionBase;
            new Logger().Log("started " + version);
            if (version == "v8.0.0.0") {
                var tag = Updates.Next().GetAwaiter().GetResult();
                if (tag != "v8.0.1" || !Updates.IsPaused(exe, tag) || Updates.IsPaused(exe, "v8.0.2"))
                    Environment.Exit(11);
                File.WriteAllText("restored", version);
                return;
            }
            if (version != "v8.0.1.0") Environment.Exit(12);
            switch (scenario) {
                case "normal": return;
                case "survive":
                    Thread.Sleep(14000);
                    File.WriteAllText("survived", version);
                    return;
                case "tampered":
                    File.Move(exe + ".previous", "original");
                    File.WriteAllText(exe + ".previous", "invalid backup");
                    break;
                case "missing": File.Move(exe + ".previous", "original"); break;
                case "changed": File.WriteAllBytes(exe + ".sig", new byte[384]); break;
                case "blocked": Directory.CreateDirectory(exe + ".failed-update"); break;
                case "crash": break;
                default: throw new Exception("Unknown scenario");
            }
            // Abnormal termination without a Windows Error Reporting dialog.
            Environment.Exit(23);
        });
        Updates.FinishRestart(scope);
        return result;
    }
}
