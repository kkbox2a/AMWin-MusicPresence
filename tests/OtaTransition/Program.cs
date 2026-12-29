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
    static async Task Main(string[] args) {

        const string s2 = "https://github.com/kkbox2a/AMWin-MusicPresence-Releases/releases";
        const string name = "AMWin-MusicPresence.exe";
        var old = Path.Combine(args[0],name);
        var next = Path.Combine(args[1],name);
        var sig = File.ReadAllBytes(next+".sig");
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
