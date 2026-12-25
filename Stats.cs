using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Net.NetworkInformation;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using Forms=System.Windows.Forms;
partial class Island{
 [DllImport("kernel32.dll")]static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
 [StructLayout(LayoutKind.Sequential)]struct Mem{public uint length,load;public ulong total,free,page,pageFree,virt,virtFree,ext;}
 [DllImport("kernel32.dll")]static extern bool GlobalMemoryStatusEx(ref Mem m);
 [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]class MM{}
 [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Enumerator{void Skip();void Default(int flow,int role,out Endpoint d);void SkipId();void Listen(IDeviceNotify cb);void Unlisten(IDeviceNotify cb);}
 [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Endpoint{void Activate(ref Guid id,int ctx,IntPtr param,[MarshalAs(UnmanagedType.IUnknown)]out object v);}
 [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Volume{
 void Register(IVolNotify cb);void Unregister(IVolNotify cb);void Channels();void SetDb();
 void Set(float value,IntPtr id);void GetDb();void Get(out float value);
 void SetChannel();void SetChannelScalar();void GetChannel();void GetChannelScalar();
 void Mute([MarshalAs(UnmanagedType.Bool)]bool value,IntPtr id);
 void Muted([MarshalAs(UnmanagedType.Bool)]out bool value);}
 Enumerator audio;Volume volume;
 int cpu=-1,ram=-1,loud=-1;bool muted,dragging;
 long totalPrev,idlePrev;double down=-1,up=-1;long stamp;
 int probe;NetworkInterface[] adapters;
 Dictionary<string,long[]> previous=new Dictionary<string,long[]>();
 TextBlock cpuVal,ramVal,rxVal,txVal,volVal,speaker,smallCpu,smallRam,smallNet,smallVol;
 Border cpuFill,ramFill,volFill;string modePath{get{return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(settings),"system-mini.txt");}}
 void Audio(bool bind,Action<Volume> command=null){
 try{
 if(bind||volume==null){
 ReleaseAudio();
 if(audio==null){audio=(Enumerator)new MM();try{audio.Listen(callbacks);endpointEvents=true;}catch{endpointEvents=false;}}
 Endpoint dev;audio.Default(0,1,out dev);
 try{object raw;Guid id=typeof(Volume).GUID;dev.Activate(ref id,23,IntPtr.Zero,out raw);volume=(Volume)raw;try{volume.Register(callbacks);subscribed=true;}catch{subscribed=false;}}finally{Marshal.ReleaseComObject(dev);}}
 if(command!=null)command(volume);
 float value;volume.Get(out value);volume.Muted(out muted);loud=(int)Math.Round(100*value);
 }catch{loud=-1;muted=false;ReleaseAudio();}}
 void Traffic(){
 long now=Stopwatch.GetTimestamp();double elapsed=(now-stamp)/(double)Stopwatch.Frequency;long rx=0,tx=0;bool any=false;
 if(adapters==null||changedNic||probe%60==0)RebuildNetwork();
 foreach(var nic in adapters){try{
 var s=nic.GetIPStatistics();long[] prev;
 if(previous.TryGetValue(nic.Id,out prev)){rx+=Math.Max(0,s.BytesReceived-prev[0]);tx+=Math.Max(0,s.BytesSent-prev[1]);any=true;}
 else previous[nic.Id]=prev=new long[2];
 prev[0]=s.BytesReceived;prev[1]=s.BytesSent;
 }catch(NetworkInformationException){changedNic=true;previous.Remove(nic.Id);}}
 if(elapsed>0){down=any?rx/elapsed:-1;up=any?tx/elapsed:-1;}
 stamp=now;}
 void Sample(){
 long idle,k,u;if(GetSystemTimes(out idle,out k,out u)){
 long delta=k+u-totalPrev;if(totalPrev!=0&&delta>0)cpu=Math.Max(0,Math.Min(100,(int)Math.Round(100.0*(delta-idle+idlePrev)/delta)));
 totalPrev=k+u;idlePrev=idle;}
 var m=new Mem{length=(uint)Marshal.SizeOf(typeof(Mem))};
 if(GlobalMemoryStatusEx(ref m)&&m.total>0)ram=(int)Math.Round((m.total-m.free)*100.0/m.total);
 try{Traffic();}catch{down=up=-1;adapters=null;}
 ramTotal=m.total/1073741824.0;ramUsed=(m.total-m.free)/1073741824.0;if(!dragging&&(!subscribed||!endpointEvents&&probe%5==0||probe%60==0))Audio(!endpointEvents&&probe%5==0);probe++;Values();RecordStats();}
 void MetricIcons(Canvas perf,double x,double y,double rx,double ry,double size){
 var violet=B("#B199FF");
 Icon(perf,x,y,size,d=>{
 var pin=new Pen(mint,1.65){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
 d.DrawRoundedRectangle(null,pin,new Rect(4.5,4.5,15,15),3,3);
 d.DrawRoundedRectangle(mint,null,new Rect(8.5,8.5,7,7),1.5,1.5);
 for(int j=8;j<=16;j+=4){
 d.DrawLine(pin,new Point(j,2),new Point(j,4));d.DrawLine(pin,new Point(j,20),new Point(j,22));
 d.DrawLine(pin,new Point(2,j),new Point(4,j));d.DrawLine(pin,new Point(20,j),new Point(22,j));}});
 Icon(perf,rx,ry,size+4,d=>{
 var edge=new Pen(violet,1.6){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
 d.DrawRoundedRectangle(null,edge,new Rect(1.5,6.5,21,10),1.7,1.7);
 for(int j=4;j<=16;j+=6)d.DrawRoundedRectangle(violet,null,new Rect(j,9,4,5),.7,.7);
 foreach(int j in new[]{4,7,10,15,18,21})d.DrawLine(edge,new Point(j,17),new Point(j,19));});
 }
 static readonly string[] shortRates={"B","K","M","G"},longRates={" B/s"," KB/s"," MB/s"," GB/s"};string Rate(double v,bool tiny=false){if(v<0)return "—";int i=0;while(v>=1024&&i<3){i++;v/=1024;}return v.ToString(i>0&&v<10?"0.0":"0")+(tiny?shortRates:longRates)[i];}
 string Percent(int n){return n<0?"—":n+"%";}
 void UpdateDetail(string key){
 if(cpuVal==null)return;
 switch(key){
 case "CPU":SetText(cpuVal,Percent(cpu));cpuFill.Width=Math.Max(cpu,0)*1.06;break;
 case "内存":SetText(ramVal,Percent(ram));ramFill.Width=Math.Max(0,ram)*1.06;break;
 case "网速":SetText(rxVal,Rate(down));SetText(txVal,Rate(up));break;
 case "音量":
 SetText(speaker,muted||loud==0?"\uE74F":"\uE767");SetText(volVal,muted?"静音":Percent(loud));
 volFill.Width=Math.Max(loud,0)*(Wide-120)/100.0;volFill.Opacity=muted?.35:1;break;
 }}
 void Values(bool building=false){
 if(cpuVal==null)return;
 if(building){UpdateDetail("CPU");UpdateDetail("内存");UpdateDetail("网速");UpdateDetail("音量");}
 else foreach(var card in sequence)if(card.w.IsVisible)UpdateDetail(card.key);
 UpdateSide();
 if(smallCpu!=null){SetText(smallCpu,"CPU "+Percent(cpu));SetText(smallRam,"内存 "+Percent(ram));SetText(smallNet,"↓"+Rate(down,true)+"  ↑"+Rate(up,true));SetText(smallVol,muted?"静音":Percent(loud));}}
 Border Bar(Canvas c,double x,double y,double width,Brush color){
 Put(c,new Border{Width=width,Height=4,Background=B("#3B3B40"),CornerRadius=new CornerRadius(2)},x,y);
 return Put(c,new Border{Height=4,Background=color,CornerRadius=new CornerRadius(2)},x,y);}
 void Adjust(double pct){float v=(float)Math.Min(1,Math.Max(0,pct));Audio(false,a=>{a.Set(v,IntPtr.Zero);if(muted&&v>0)a.Mute(false,IntPtr.Zero);});Values();}
 void Stats(Canvas perf,Canvas net,Canvas box){
 double x=narrow?0:302,y=narrow?29:0;
 smallCpu=Label(mini,"",x+10,y+7,12,mint,68,true);smallRam=Label(mini,"",x+81,y+7,12,white,69,true);
 smallNet=Label(mini,"",x+157,y+7,12,B("#93CBFF"),105,true);Glyph(mini,"\uE767",x+263,y+9,13,gray);
 smallVol=Label(mini,"",x+281,y+7,12,white,40,true);
 MetricIcons(perf,15,9,165,7,18);
 var violet=B("#B199FF");
 Label(perf,"CPU",39,10,12,gray,86);Label(perf,"内存",192,10,12,gray,86);
 cpuVal=Label(perf,"",16,26,21,white,121,true);ramVal=Label(perf,"",166,26,21,white,121,true);
 cpuFill=Bar(perf,16,62,106,mint);ramFill=Bar(perf,166,62,106,violet);
 Label(net,"↓  下载",16,10,12,mint,90,true);Label(net,"↑  上传",166,10,12,B("#93CBFF"),90,true);
 rxVal=Label(net,"",16,32,18,white,132,true);txVal=Label(net,"",166,32,18,white,132,true);
 double track=Wide-120; speaker=Label(box,"",16,16,16,white,25);speaker.FontFamily=new FontFamily("Segoe MDL2 Assets");
 var mute=Put(box,new Border{Width=36,Height=32,Background=Brushes.Transparent,Cursor=Cursors.Hand,ToolTip="静音或取消静音"},5,9);
 mute.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;Audio(true,a=>a.Mute(!muted,IntPtr.Zero));Values();};
 volFill=Bar(box,47,23,track,white);volVal=Label(box,"",track+51,15,12,white,42,true);volVal.TextAlignment=TextAlignment.Center;
 var hit=Put(box,new Border{Width=track,Height=28,Background=Brushes.Transparent,Cursor=Cursors.Hand,ToolTip="拖动或滚轮调整系统音量"},47,11);
 hit.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;dragging=true;hit.CaptureMouse();Adjust(e.GetPosition(hit).X/track);};
 hit.MouseMove+=(s,e)=>{if(hit.IsMouseCaptured)Adjust(e.GetPosition(hit).X/track);};
 hit.MouseLeftButtonUp+=(s,e)=>{hit.ReleaseMouseCapture();dragging=false;};hit.LostMouseCapture+=delegate{dragging=false;if(!pill.IsMouseOver)leave.Start();};
 hit.MouseWheel+=(s,e)=>{e.Handled=true;if(loud<0)return;Adjust((loud+Math.Sign(e.Delta)*2)/100.0);};
 Values(true);}
 void CheckStats(){if(cpu<0||cpu>100||ram<0||ram>100||Rate(1048576)!="1.0 MB/s")throw new Exception("meter");if(loud>=0){float before,after;volume.Get(out before);volume.Set(before,IntPtr.Zero);volume.Get(out after);if(Math.Abs(after-before)>.001)throw new Exception("volume");}} void InitStats(Forms.ContextMenuStrip menu){callbacks=new AudioEvents{signal=SignalAudio};NetworkChange.NetworkAddressChanged+=NetChanged;
 Sample();}
}







