using System;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Diagnostics;
partial class Island {
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]
 static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr w,IntPtr l,uint flags,uint ms,out IntPtr result);
 static bool TransportMessage(IntPtr h,int op){
  int command=op<0?12:op>0?11:14;
  IntPtr result;
  return SendMessageTimeout(h,0x319,h,new IntPtr(command<<16),0x22,600,out result)!=IntPtr.Zero&&result!=IntPtr.Zero;
 }
 [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
 static byte MediaKey(int op){return (byte)(op<0?0xB1:op>0?0xB0:0xB3);}
 static bool MediaTap(int op){
  byte key=MediaKey(op);
  keybd_event(key,0,1,UIntPtr.Zero);keybd_event(key,0,3,UIntPtr.Zero);
  return true;
 }
 static bool LocalTransport(RadioInfo r,int op){
  try{
   IntPtr h=r.window;uint pid;
   if(h==IntPtr.Zero||CloudWindow.Owner(h,out pid)==0)return false;
   string name;using(var proc=Process.GetProcessById((int)pid))name=proc.ProcessName;
   if(r.cloud){if(!name.Equals("cloudmusic",StringComparison.OrdinalIgnoreCase))return false;return MediaTap(op);}
   else if(r.app==null){
    if(!name.Equals("Mineradio",StringComparison.OrdinalIgnoreCase))return false;
    var element=AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,op<0?"prev-btn":op>0?"next-btn":"play-btn"));
    object pattern;if(element!=null&&element.TryGetCurrentPattern(InvokePattern.Pattern,out pattern)){((InvokePattern)pattern).Invoke();return true;}
   }else if(!Array.Exists(musicApps,a=>a.label==r.app&&a.exe.Equals(name,StringComparison.OrdinalIgnoreCase)))return false;
   return r.app==null?TransportMessage(h,op):MediaTap(op);
  }catch{return false;}
 }
 bool sendingTransport;
 async Task<bool> SendLocal(int op){
  var r=radio;if(r==null)return false;if(sendingTransport)return true;
  if(PlayingSession()!=null){Bind();return false;}
  sendingTransport=true;bool pause=playing;
  try{
   bool ok=await Task.Run(()=>LocalTransport(r,op));
   if(ok&&op==0&&radio!=null&&radio.window==r.window&&session==null&&radio.song==r.song){
    radio.holdPause=pause;radio.pauseUntil=pause?Stopwatch.GetTimestamp()+Stopwatch.Frequency*3/2:0;radio.active=playing=!pause;
    if(pause)StopWave();SyncLyrics();Draw();
   }
   await Task.Delay(320);
   sendingTransport=false;if(!gaming&&ready&&session==null&&radio!=null&&radio.window==r.window){nextRadio=0;PollRadio();}
   return ok;
  }finally{sendingTransport=false;}
 }
 static void TestTransport(){
  var w=new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("Transport test"){WindowStyle=0,Width=1,Height=1});
  if(MediaKey(-1)!=177||MediaKey(0)!=179||MediaKey(1)!=176)throw new Exception("media keys");
  int value=0;
  try{
   w.AddHook(delegate(IntPtr hwnd,int msg,IntPtr a,IntPtr b,ref bool handled){
    if(msg==0x319&&a==hwnd){value=(int)b>>16;handled=true;return new IntPtr(1);}return IntPtr.Zero;
   });
   foreach(int op in new[]{-1,0,1}){
    if(!TransportMessage(w.Handle,op)||value!=(op==-1?12:op==0?14:11))throw new Exception("transport "+op);
   }
  }finally{w.Dispose();}
 }
}