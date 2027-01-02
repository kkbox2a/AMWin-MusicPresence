// Offline transport. No Discord process, credentials or real pipe required.
using System.Collections.Concurrent;
using System.Diagnostics;
using DiscordRPC;
using DiscordRPC.IO;
using DiscordRPC.Logging;
using Newtonsoft.Json.Linq;

foreach (bool youtube in new[] { false, true })
{
    var pipe = new FakePipe();
    using var client = new DiscordRpcClient("123456789123456789", client: pipe);
    client.SkipIdenticalPresence = !youtube;
    int count = 0;
    client.OnReady += (_, _) => Interlocked.Increment(ref count);
    client.Initialize();
    if (!SpinWait.SpinUntil(() => pipe.Attempted, 6000)) throw new Exception("No initial attempt");

    void Set(string name) => client.SetPresence(new RichPresence { Details = name });
    void Check(string label, string expected)
    {
        var timer = Stopwatch.StartNew();
        int target = count + 1;
        pipe.Online = true;
        if (!SpinWait.SpinUntil(() => Volatile.Read(ref count) >= target, 10000))
            throw new Exception("Missing READY");
        var ms = timer.ElapsedMilliseconds;
        // Observe a full additional polling interval for duplicate commands.
        Thread.Sleep(1250);
        string got = string.Join(",", pipe.Sent);
        string result = got == expected ? "PASS" : "FAIL";
        Console.WriteLine($"{(youtube ? "YT" : "Apple")} {label} READY={ms}ms got=[{got}] expected=[{expected}] {result}");
        if (got != expected) Environment.ExitCode = 1;
        if (label == "shutdown")
        {
            pipe.Sent.Clear();
            // The writer is idle after READY. A real track change should wake
            // it immediately instead of waiting for the one-second idle poll.
            var send = Stopwatch.StartNew();
            Set("live-change");
            bool prompt = SpinWait.SpinUntil(() => pipe.Sent.Contains("live-change"), 1500)
                && send.ElapsedMilliseconds < 500;
            Console.WriteLine($"Connected update {send.ElapsedMilliseconds}ms {(prompt ? "PASS" : "FAIL")}");
            if (!prompt) Environment.ExitCode = 1;
            pipe.Sent.Clear();
            client.Deinitialize();
            bool cleared = SpinWait.SpinUntil(() => pipe.Sent.Contains("close"), 4000)
                && string.Join(",", pipe.Sent) == "clear,close";
            Console.WriteLine($"Exit clear {(cleared ? "PASS" : "FAIL")}");
            if (!cleared) Environment.ExitCode = 1;
        }
        else pipe.Disconnect();
    }
    Set("old");
    Set("new");
    Check("late", "new");
    Check("reconnect", "new");
    Set("next");
    client.ClearPresence();
    Check("pause", "clear");
    Set("final");
    Check("shutdown", "final");
}

sealed class FakePipe : INamedPipeClient
{
    public ILogger Logger { get; set; } = null!;
    public volatile bool Online, Attempted;
    private volatile bool connected;
    private bool ready;
    public bool IsConnected => connected;
    public int ConnectedPipe => 0;
    public ConcurrentQueue<string> Sent { get; } = new();

    public bool Connect(int pipe)
    {
        connected = Online;
        Attempted = true;
        return connected;
    }

    public bool ReadFrame(out PipeFrame frame)
    {
        frame = default;
        if (!ready) return false;
        ready = false;
        frame = new PipeFrame
        {
            Opcode = (Opcode)1,
            Message = """
            {"cmd":"DISPATCH","evt":"READY","data":{"v":1,
             "config":{"cdn_host":"test.invalid","api_endpoint":"test.invalid","environment":"test"},
             "user":{"id":"123456789123456789","username":"qa","discriminator":"0001","avatar":null}}}
            """
        };
        return true;
    }

    public bool WriteFrame(PipeFrame frame)
    {
        if ((int)frame.Opcode == 0) ready = true;
        else if ((int)frame.Opcode == 2) Sent.Enqueue("close");
        else if ((int)frame.Opcode == 1)
        {
            var payload = JObject.Parse(frame.Message);
            if ((string?)payload["cmd"] == "SET_ACTIVITY")
                Sent.Enqueue((string?)payload.SelectToken("args.activity.details") ?? "clear");
        }
        return true;
    }

    public void Disconnect()
    {
        Online = false;
        connected = false;
        Sent.Clear();
    }

    public void Close() => connected = false;
    public void Dispose() => Close();
}
