using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace AMWin_RichPresence;
// Only this test assembly shadows the HTTP handler. No network or desktop launch.
sealed class HttpClientHandler : HttpMessageHandler {
    public bool AllowAutoRedirect { get; set; }
    internal static readonly Queue<(string Url, HttpResponseMessage Response)> Calls = new();
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct) {
        var expected = Calls.Dequeue();
        if (AllowAutoRedirect || req.RequestUri?.AbsoluteUri != expected.Url)
            throw new Exception("Unexpected route " + req.RequestUri);
        return Task.FromResult(expected.Response);
    }
}
sealed class Logger { public void Log(string s) => throw new Exception(s); }
static class Entry {
    internal const string RestartArg = "--unused";
    static void Assert(bool ok, string title) {
        if (!ok || HttpClientHandler.Calls.Count != 0) throw new Exception(title);
        Console.WriteLine("PASS " + title);
    }
    static void Return(string url, byte[] data) =>
        HttpClientHandler.Calls.Enqueue((url,new(HttpStatusCode.OK){Content=new ByteArrayContent(data)}));
    static void Redirect(string url, string target) {
        var r = new HttpResponseMessage(HttpStatusCode.Found);
        r.Headers.Location = new Uri(target);
        HttpClientHandler.Calls.Enqueue((url,r));
    }
    static void CheckSchedule() {
        var waits = new Queue<(TimeSpan Delay, TaskCompletionSource Gate, CancellationToken Token)>();
        var scheduler = new UpdateSchedule((delay, token) => {
            var gate = new TaskCompletionSource();
            waits.Enqueue((delay, gate, token));
            return gate.Task;
        });
        int checks = 0;
        Task Check(CancellationToken token) { checks++; return Task.CompletedTask; }
        scheduler.SetEnabled(false, Check);
        scheduler.SetEnabled(true, Check);
        scheduler.SetEnabled(true, Check);
        var first = waits.Dequeue();
        Assert(first.Delay == TimeSpan.FromSeconds(15) && waits.Count == 0, "single startup schedule");
        first.Gate.SetResult();
        var periodic = waits.Dequeue();
        Assert(checks == 1 && periodic.Delay == TimeSpan.FromHours(12), "12 hour interval");
        scheduler.SetEnabled(false, Check);
        scheduler.SetEnabled(true, Check);
        periodic.Gate.SetResult();
        Assert(periodic.Token.IsCancellationRequested && checks == 1 && waits.Count == 1, "stale timer ignored");
        waits.Dequeue().Gate.SetResult();
        Assert(checks == 2 && waits.Count == 1, "re-enable without restart");
        scheduler.SetEnabled(false, Check);
        waits.Dequeue().Gate.SetResult();
        Assert(checks == 2 && waits.Count == 0, "shutdown");
    }

    static void CheckChecksum(string input, bool trusted) {
        var root = Directory.CreateTempSubdirectory();
        try {
            string exe = Path.Combine(root.FullName, Path.GetFileName(input));
            string side = exe + ".sha256";
            File.Copy(input, exe);
            File.Copy(input + ".sig", exe + ".sig");
            Updates.RefreshChecksum(exe);
            Assert(!File.Exists(side), "no unsolicited checksum file");
            File.WriteAllText(side, "custom");
            Updates.RefreshChecksum(exe);
            Assert(File.ReadAllText(side) == "custom", "preserve unrelated contents");
            string stale = new string('0', 64) + "  AMWin-MusicPresence.exe\r\n";
            File.WriteAllText(side, stale);
            Updates.RefreshChecksum(exe);
            using (var file = File.OpenRead(exe)) {
                string expected = Convert.ToHexString(SHA256.HashData(file)) + stale[64..];
                Assert(File.ReadAllText(side) == (trusted ? expected : stale), "only trusted binary repairs checksum");
            }
            File.WriteAllText(side, stale);
            File.WriteAllBytes(exe + ".sig", new byte[384]);
            Updates.RefreshChecksum(exe);
            Assert(File.ReadAllText(side) == stale, "invalid signature leaves checksum alone");
        } finally { root.Delete(true); }
    }

    static async Task Main(string[] args) {
        CheckSchedule();

        const string s2 = "https://github.com/kkbox2a/AMWin-MusicPresence-Releases/releases";
        const string name = "AMWin-MusicPresence.exe";
        var old = Path.Combine(args[0],name);
        var next = Path.Combine(args[1],name);
        var sig = File.ReadAllBytes(next+".sig");
#if OTA_BRIDGE
        CheckChecksum(old, true);
        CheckChecksum(next, false);
#else
        CheckChecksum(next, true);
        CheckChecksum(old, false);
#endif
        bool Self(string path,string tag) {
            using var input = File.OpenRead(path);
            return Updates.Verify(tag,input,File.ReadAllBytes(path+".sig"));
        }
        const string api="https://api.github.com/repos/kkbox2a/AMWin-MusicPresence-Releases/releases";
        Return(api,"""[{"draft":false,"tag_name":"v1.11.9"},{"draft":true,"tag_name":"v9.0.0"},{"draft":false,"tag_name":"v2.0.0-beta"},{"draft":false,"prerelease":true,"tag_name":"v1.12.0"}]"""u8.ToArray());
#if OTA_BRIDGE
        const string self="https://github.com/kkbox2a/AMWin-MusicPresence/releases", version="v1.11.5";
        Assert(await Updates.Next()=="v1.12.0","bridge selects new channel");
        Assert(Self(old,"v1.11.3") && !Self(next,"v1.12.0"),"bridge self uses K1 only");
#else
        const string self=s2, version="v1.12.0";
        Assert(await Updates.Next()==null,"new client ignores drafts, equal and older versions");
        Assert(!Self(old,"v1.11.3") && Self(next,"v1.12.0"),"new self uses K2 only");
#endif
        Assert(!Updates.IsUpgrade("v1.11.9",new Version(1,11,5,0)) &&
               !Updates.IsUpgrade("v1.12.0",new Version(1,12,0,0)) &&
               Updates.IsUpgrade("v1.12.1",new Version(1,12,0,0)),"floor, equal and future");
        Assert(Updates.UserAgent == "AMWin-MusicPresence/" + version[1..], "versioned User-Agent");
        var own=Environment.ProcessPath!;
        Assert(Path.GetFileName(own)==name && Constants.ProgramVersionBase==version+".0","fixture identity");
        var url=self+"/download/"+version+"/"+name+".sig";
        if(File.Exists(own+".sig"))throw new Exception("Use clean test output");
        foreach(var stale in new[]{false,true}) {
            if(stale)File.WriteAllBytes(own+".sig",sig);
            Return(url,sig);
            try{await Updates.VerifyRunning();throw new Exception("foreign bytes accepted");}
            catch(CryptographicException){Assert(File.Exists(own+".sig")==stale,"pinned self repair, stale="+stale);}
            finally{if(stale)File.Delete(own+".sig");}
        }
        using var actual=File.OpenRead(next);
        Assert(!Updates.VerifyUpgrade("v1.12.1",actual,sig),"wrong tag rejected");
#if OTA_BRIDGE
        actual.Position=0;
        Assert(Updates.VerifyUpgrade("v1.12.0",actual,sig),"bridge accepts actual signed K2 target");
        using var previous=File.OpenRead(old);
        Assert(!Updates.VerifyUpgrade("v1.12.0",previous,File.ReadAllBytes(old+".sig")),"legacy rejected on upgrade");
        const string target=s2+"/download/v1.12.0/"+name;
        Redirect(target+".sig","https://example.invalid/other");
        try{await Updates.Install("v1.12.0",()=>false);throw new Exception("redirect");}
        catch(HttpRequestException){Assert(true,"foreign redirect rejected");}
        Return(target+".sig",new byte[385]);
        try{await Updates.Install("v1.12.0",()=>false);throw new Exception("size");}
        catch(HttpRequestException){Assert(true,"oversize signature rejected");}
        var original=SHA256.HashData(File.ReadAllBytes(own));
        var bytes=File.ReadAllBytes(next);
        foreach(var corrupt in new[]{true,false}) {
            var copy=sig.ToArray();if(corrupt)copy[0]^=1;
            Redirect(target+".sig","https://release-assets.githubusercontent.com/mock");
            Return("https://release-assets.githubusercontent.com/mock",copy);
            Return(target,bytes);
            bool reached=false;
            try {await Updates.Install("v1.12.0",()=>{reached=true;return false;});throw new Exception("unexpected install");}
            catch(CryptographicException) when(corrupt){}
            catch(OperationCanceledException) when(!corrupt){}
            Assert(reached!=corrupt && original.SequenceEqual(SHA256.HashData(File.ReadAllBytes(own))) &&
                !Directory.EnumerateFiles(Path.GetDirectoryName(own)!,name+".*.tmp").Any(),"install stops safely, corrupt="+corrupt);
        }
#else
        actual.Position=0;
        Assert(!Updates.VerifyUpgrade("v1.12.0",actual,sig),"signed replay rejected");
#endif
    }
}
