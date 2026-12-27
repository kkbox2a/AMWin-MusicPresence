using System;
using System.Runtime.InteropServices;
using Windows.Media.Control;
using System.Collections.Generic;
using System.Threading;

namespace Handheld {
 [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Devices {}
 [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Enumerator {
    void Skip0();
    void GetDefaultAudioEndpoint(int flow,int role,out Device device);
 }
 [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Device {
    void Activate(ref Guid iid,uint context,IntPtr parameters,[MarshalAs(UnmanagedType.IUnknown)]out object result);
    void OpenPropertyStore(uint access, out PropertyStore store);
    void GetId([MarshalAs(UnmanagedType.LPWStr)]out string id);
 }
 [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Volume {
    void Skip0(); void Skip1(); void Skip2(); void Skip3(); void Skip4(); void Skip5();
    void Skip6(); void Skip7(); void Skip8(); void Skip9(); void Skip10(); void Skip11();

    void GetMute([MarshalAs(UnmanagedType.Bool)]out bool muted);
 }
 [StructLayout(LayoutKind.Sequential)]
 struct PropertyKey { public Guid Format; public uint Id; }
 [StructLayout(LayoutKind.Explicit, Size=24)]
 struct PropertyValue {
    [FieldOffset(0)] public ushort Type;
    [FieldOffset(8)] public uint Data;
 }
 [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface PropertyStore {
    void Skip0(); void Skip1();
    void GetValue(ref PropertyKey key, out PropertyValue value);
 }
 public static class Monitor {
    [DllImport("ole32.dll")]
    static extern int PropVariantClear(ref PropertyValue value);
    // PKEY_AudioEndpoint_FormFactor. Do not parse opaque endpoint IDs
    // or match the localized display name of a remote audio device.
    internal static string FormStatus(ushort type, uint form) {
        if(type != 19) return "UNVERIFIED_OUTPUT"; // VT_UI4
        if(form == 0) return "REMOTE_OUTPUT";
        // Speakers, headphones and headsets still require a physical check.
        return form == 1 || form == 3 || form == 5 ? null : "UNVERIFIED_OUTPUT";
    }
    static string OutputStatus(Device device) {
        PropertyStore store=null;
        try {
            device.OpenPropertyStore(0, out store);
            var key=new PropertyKey { Format=new Guid("1DA5D803-D492-4EDD-8C23-E0C0FFEE7F0E"), Id=0 };
            PropertyValue value;
            store.GetValue(ref key, out value);
            try { return FormStatus(value.Type,value.Data); }
            finally { PropVariantClear(ref value); }
        } finally { if(store!=null) Marshal.ReleaseComObject(store); }
    }
    static string initial;
    public static string CheckMute() {
        Enumerator list = (Enumerator)new Devices();
        string output = "";
        string warning = null;
        try {
            for (int role=0;role<3;role++) {
                Device device=null;
                object volume=null;
                try {
                    list.GetDefaultAudioEndpoint(0,role,out device);
                    var id=typeof(Volume).GUID;
                    device.Activate(ref id,23,IntPtr.Zero,out volume);
                    bool muted;
                    ((Volume)volume).GetMute(out muted);
                    if (!muted) return "UNMUTED";
                    string status = OutputStatus(device);
                    if(warning == null || status == "REMOTE_OUTPUT") warning = status;
                    string name; device.GetId(out name); output+=name+";";
                } finally {
                    if(volume!=null) Marshal.ReleaseComObject(volume);
                    if(device!=null) Marshal.ReleaseComObject(device);
                }
            }
        } finally { Marshal.ReleaseComObject(list); }
        if(warning!=null) return warning;
        if(initial==null) initial=output;
        return initial==output ? "MUTED" : "ROUTE_CHANGED";
    }
    static T Wait<T>(Windows.Foundation.IAsyncOperation<T> op) {
        for(int i=0;i<200 && op.Status==Windows.Foundation.AsyncStatus.Started;i++) Thread.Sleep(10);
        if(op.Status!=Windows.Foundation.AsyncStatus.Completed)throw new TimeoutException();
        return op.GetResults();
    }
    static string previous;
    static int trackNumber;
    public static string Read() {
        // Refresh the session list after Chrome changes its player identity.
        var manager=Wait(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
        var active=new List<GlobalSystemMediaTransportControlsSession>();
        foreach(var s in manager.GetSessions()) {
            string app=s.SourceAppUserModelId;
            if(!app.StartsWith("Chrome",StringComparison.OrdinalIgnoreCase) && !app.StartsWith("AppleInc.AppleMusicWin_",StringComparison.OrdinalIgnoreCase))continue;
            if(s.GetPlaybackInfo().PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)active.Add(s);
        }
        if(active.Count!=1)return active.Count==0?"IDLE,0,-1,-1,-1":"MULTIPLE,0,-1,-1,-1";
        var current=active[0];
        string appId=current.SourceAppUserModelId;
        string source=appId.StartsWith("AppleInc.")?"APPLE":appId=="Chrome"?"CHROME":"CHROME_APP";
        var props=Wait(current.TryGetMediaPropertiesAsync());
        var tl=current.GetTimelineProperties();
        if(String.IsNullOrWhiteSpace(props.Title))return "NO_TITLE,0,-1,-1,-1";
        string key=appId+"\n"+props.Title+"\n"+props.Artist+"\n"+props.AlbumTitle;
        if(previous!=key){trackNumber++;previous=key;}
        long age=tl.LastUpdatedTime.Year<=1601 ? -1 : (long)(DateTimeOffset.UtcNow-tl.LastUpdatedTime).TotalSeconds;
        return source+","+trackNumber+","+(long)tl.Position.TotalSeconds+","+(long)tl.EndTime.TotalSeconds+","+age;
    }
 }
}

