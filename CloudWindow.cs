using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Diagnostics;
partial class Island {
 static class CloudWindow {
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string caption);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder s,int cap);
  [DllImport("user32.dll",EntryPoint="GetWindowThreadProcessId")]internal static extern uint Owner(IntPtr h,out uint pid);
  internal static IntPtr Locate(HashSet<uint> ids,out string title){
   title=null;
   if(ids.Count==0)return IntPtr.Zero;
   IntPtr h=IntPtr.Zero;
   for(int i=0;i<32;i++){
    h=FindWindowEx(IntPtr.Zero,h,"OrpheusBrowserHost",null);
    if(h==IntPtr.Zero)break;
    uint pid;Owner(h,out pid);if(!ids.Contains(pid))continue;
    var s=new StringBuilder(512);GetWindowText(h,s,s.Capacity);
    if(s.ToString().Contains(" - ")){title=s.ToString();return h;}
   }
   return IntPtr.Zero;
  }
 }
 IntPtr musicWindow,musicTitleHook,musicRestoreHook;
 AlertEvent musicEvents;
 bool musicWakeQueued;
 void WatchCloud(IntPtr h){
  if(h==musicWindow)return;
  musicWindow=IntPtr.Zero;
  if(musicTitleHook!=IntPtr.Zero)UnhookWinEvent(musicTitleHook);
  if(musicRestoreHook!=IntPtr.Zero)UnhookWinEvent(musicRestoreHook);
  musicTitleHook=musicRestoreHook=IntPtr.Zero;
  if(h==IntPtr.Zero)return;
  uint pid;CloudWindow.Owner(h,out pid);if(pid==0)return;
  musicWindow=h;
  if(musicEvents==null)musicEvents=WakeCloud;
  musicTitleHook=SetWinEventHook(0x800c,0x800c,IntPtr.Zero,musicEvents,pid,0,2);
  musicRestoreHook=SetWinEventHook(0x17,0x17,IntPtr.Zero,musicEvents,pid,0,2);
 }
 void WakeCloud(IntPtr hook,uint kind,IntPtr h,int obj,int child,uint thread,uint at){
  if(h!=musicWindow||obj!=0||child!=0||musicWakeQueued||gaming||hidden||!ready)return;
  musicWakeQueued=true;
  Dispatcher.BeginInvoke(new Action(async ()=>{
   try{
    await System.Threading.Tasks.Task.Delay(150);
    if(h==musicWindow&&!gaming&&!hidden&&ready&&!Dispatcher.HasShutdownStarted){nextRadio=0;PollRadio();}
   }finally{musicWakeQueued=false;}
  }));
 }
 static void ApplyReading(RadioInfo r,RadioInfo previous,bool background,long stamp,bool joining=false){
  if(background&&r.pos>=0){
   int raw=r.pos;
   r.hiddenReading=raw;
   // A hidden browser can keep painting its last frame indefinitely.
   if(previous==null||previous.hiddenReading<0||previous.hiddenReading==raw)r.pos=-1;
  }
  FollowClock(r,previous,stamp,joining);
 }
 static void TestHiddenClock(){
  long f=Stopwatch.Frequency;
  var a=new RadioInfo{pos=53,active=true};ApplyReading(a,null,false,f);
  int[] readings={53,53,56,56,14,15,-1,77};
  int[] expected={54,55,56,57,14,15,16,77};
  for(int i=0;i<readings.Length;i++){
   var b=new RadioInfo{active=true,pos=readings[i]};
   ApplyReading(b,a,i!=7,(i+2)*f);
   if(b.pos!=expected[i])throw new Exception("hidden player "+i);
   a=b;
  }
 }
}