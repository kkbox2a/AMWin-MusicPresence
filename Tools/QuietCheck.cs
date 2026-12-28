using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Globalization;
using Handheld;
class QuietCheck {
 static bool remote;
 static string Mute(){
  try{return Handheld.Monitor.CheckMute(remote);}catch(Exception e){Console.WriteLine(e.GetType().Name);return "UNKNOWN";}
 }
 static string Media(){
  try{return Handheld.Monitor.Read();}catch(Exception e){Console.WriteLine(e.GetType().Name);return "ERROR,0,-1,-1,-1";}
 }
 static string Processes(){
  var items=Process.GetProcessesByName("AMWin-MusicPresence");
  try{
   if(items.Length>0){
    var p=items.OrderBy(x=>x.StartTime).First();
    return String.Join(",",items.Length,p.Id,p.WorkingSet64/1048576,(long)p.TotalProcessorTime.TotalSeconds,p.HandleCount,p.Responding);
   }
  }catch{}
  finally{foreach(var item in items)item.Dispose();}
  return items.Length+",0,0,0,0,False";
 }
 static int Main(string[] args){
  Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
  int minutes=0;
  remote=args.Length==2 && args[1]=="--rdp-receiver-muted";
  if(args.Length>(remote?2:1) || (args.Length>0 &&
      (!int.TryParse(args[0],out minutes)||minutes<0||minutes>(remote?10:720))))return 64;
  string expected=remote ? Handheld.Monitor.RemoteConfirmed : "MUTED";
  if(remote) Console.WriteLine("Attended RDP only. Receiver mute confirmed by operator, not measured. Stop playback if routing changes.");
  string state=Mute();
  Console.WriteLine("Default outputs: "+state);
  Console.WriteLine("Media: "+Media());
  Console.WriteLine("Processes: "+Processes());
  if(state!=expected){Console.WriteLine("STOP. No muted test permitted.");return 2;}
  if(minutes==0)return 0;
  var dir=Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","Results"));
  var output=Path.Combine(dir.FullName,"watch-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Process.GetCurrentProcess().Id+".csv");
  Console.WriteLine("Read-only; does NOT control playback. Ctrl+C stops sampling. "+output);
  var clock=Stopwatch.StartNew();
  using(var w=new StreamWriter(new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.Read))){
   w.AutoFlush=true;
   w.WriteLine("utc,mute,source,track,positionSec,durationSec,ageSec,processCount,oldestPid,workingSetMiB,cpuSeconds,handles,responding");
   while(clock.Elapsed.TotalMinutes<minutes){
    var utc=DateTime.UtcNow.ToString("o");
    state=Mute();
    if(state!=expected){
     w.WriteLine(utc+","+state+",STOP,0,-1,-1,-1,0,0,0,0,0,False");
     Console.WriteLine("Stop sampling; check output. The player is independent.");return 3;
    }
    w.WriteLine(utc+","+state+","+Media()+","+Processes());
    Thread.Sleep(remote ? 1000 : 5000);
   }
  }
  return 0;
 }
}
