using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Net.NetworkInformation;
using System.Linq;
partial class Island{
 static class PaintCache{internal static readonly Dictionary<string,Brush> Store=new Dictionary<string,Brush>();}
 static Brush B(string code){Brush b;if(!PaintCache.Store.TryGetValue(code,out b)){b=(Brush)new BrushConverter().ConvertFromString(code);b.Freeze();PaintCache.Store[code]=b;}return b;}
 TextBlock timeLabel,timerLabel;
 DateTime lastDate=DateTime.Today;
 bool pendingPaint,wasHidden;
 void TickText(){
 var now=DateTime.Now;
 if(lastDate!=now.Date||pendingPaint||notice!=""&&now>=noticeUntil){
 lastDate=now.Date;if(now>=noticeUntil)notice="";Draw();}
 int mark=Active?Remaining:now.Minute;
 if(last!=mark&&timeLabel!=null){last=mark;timeLabel.Text=Active?(done?"时间到":TimeLeft):now.ToString("HH:mm");timerLabel.Text=done?"时间到":TimeLeft;}}
 void CheckLayout(){
 if(!ready||activeCard!=null)return;
 if(wasHidden!=hidden)Position();}
 IntPtr LayoutEvent(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled){
 if(!gaming&&alertMsg!=0&&msg==alertMsg&&wp.ToInt64()==0x8006){var source=ChatName(AlertProcess(lp));ShowAlert(source,source=="QQ"||source=="微信"?WindowUnread(lp):null);}
 if(msg==0x7e||msg==0x1a||msg==0x2e0)Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(Position));
 return IntPtr.Zero;}
 volatile bool changedNic=true;
 void NetChanged(object o,EventArgs e){changedNic=true;}
 void RebuildNetwork(){
 changedNic=false;var list=new List<NetworkInterface>();
 foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()){
 if(nic.OperationalStatus!=OperationalStatus.Up||nic.NetworkInterfaceType==NetworkInterfaceType.Loopback||nic.NetworkInterfaceType==NetworkInterfaceType.Tunnel)continue;
 try{if(nic.GetIPProperties().GatewayAddresses.Count>0)list.Add(nic);}catch(NetworkInformationException){changedNic=true;}}
 adapters=list.ToArray();foreach(var id in previous.Keys.ToArray())if(!adapters.Any(n=>n.Id==id))previous.Remove(id);}
 [ComVisible(true),Guid("657804FA-D6AD-4496-8A60-352752AF4F89"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 public interface IVolNotify{[PreserveSig]int OnNotify(IntPtr info);}
 [ComVisible(true),Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 public interface IDeviceNotify{
 [PreserveSig]int State(IntPtr id,uint state);
 [PreserveSig]int Added(IntPtr id);
 [PreserveSig]int Removed(IntPtr id);
 [PreserveSig]int Default(int flow,int role,IntPtr id);
 [PreserveSig]int Property(IntPtr id,PropertyKey key);}
 [StructLayout(LayoutKind.Sequential)] public struct PropertyKey{public Guid format;public uint id;}
 [ComVisible(true),ClassInterface(ClassInterfaceType.None)]
 public class AudioEvents:IVolNotify,IDeviceNotify{
 internal Action<bool> signal;
 public int OnNotify(IntPtr p){signal(false);return 0;}
 public int State(IntPtr id,uint s){return 0;}
 public int Added(IntPtr id){return 0;}
 public int Removed(IntPtr id){return 0;}
 public int Default(int flow,int role,IntPtr id){if(flow==0&&role==1)signal(true);return 0;}
 public int Property(IntPtr id,PropertyKey key){return 0;}}
 AudioEvents callbacks;bool subscribed,endpointEvents,stopping;
 void SignalAudio(bool reset){
 if(gaming||stopping||Dispatcher.HasShutdownStarted)return;
 Dispatcher.BeginInvoke(new Action(()=>{if(gaming||stopping)return;if(reset)StopWave();Audio(reset);Values();}));}
 void ReleaseAudio(){
 if(volume!=null){if(subscribed)try{volume.Unregister(callbacks);}catch{}subscribed=false;Marshal.ReleaseComObject(volume);volume=null;}}
 void StopMonitoring(){stopping=true;NetworkChange.NetworkAddressChanged-=NetChanged;ReleaseAudio();
 if(audio!=null){if(endpointEvents)try{audio.Unlisten(callbacks);}catch{}Marshal.ReleaseComObject(audio);audio=null;}}
}

