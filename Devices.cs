using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;
partial class Island{
 List<Device> detected=new List<Device>(),visible=new List<Device>();
 HashSet<string> low=new HashSet<string>();
 bool scanning;int page;DateTime refreshAt=DateTime.MinValue;
 int Count{get{return Math.Max(0,Math.Min(3,visible.Count-page*3));}}

 string Category(Device d){
 var name=(d.Name+" "+d.Link).ToLowerInvariant();
 if(name.Contains("headsetcontrol")||name.Contains("headset")||name.Contains("headphone")||name.Contains("耳机")||name.Contains("梭鱼")||name.Contains("barracuda")||name.Contains("blackshark")||name.Contains("kraken")||name.Contains("cloud ii")||name.Contains("arctis"))return "headset";
 if(name.Contains("keyboard")||name.Contains("键盘")||name.Contains("keychron")||name.Contains("blackwidow")||name.Contains("huntsman"))return "keyboard";
 if(name.Contains("mouse")||name.Contains("鼠标")||name.Contains("deathadder")||name.Contains("viper")||name.Contains("basilisk")||name.Contains("superlight"))return "mouse";
 return d.Kind??"";}
 void PeripheralIcon(Canvas c,double x,double y,double n,string kind,Brush color){
 Icon(c,x,y,n,d=>{
 var pen=new Pen(color,1.8){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
 if(kind=="mouse"){d.DrawRoundedRectangle(null,pen,new Rect(5,1.6,14,20.8),7,7);d.DrawLine(pen,new Point(12,5),new Point(12,9));}
 else if(kind=="keyboard"){d.DrawRoundedRectangle(null,pen,new Rect(1,5,22,14),2.3,2.3);for(int i=0;i<5;i++)for(int j=0;j<2;j++)d.DrawRectangle(color,null,new Rect(4+i*3.6,8+j*3.4,1.7,1.6));d.DrawLine(pen,new Point(8,15.4),new Point(16,15.4));}
 else if(kind=="headset"){d.DrawGeometry(null,pen,Geometry.Parse("M 2,16 L 2,12 A 10,10 0 0 1 22,12 L 22,16"));foreach(int a in new[]{1,16})d.DrawRoundedRectangle(color,null,new Rect(a,12,7,10),2.8,2.8);}
 else d.DrawRoundedRectangle(null,pen,new Rect(5,2,14,20),3,3);
 });}
 void ApplyDevices(List<Device> list,DeviceSelection selection){
 detected=list;var before=visible;visible=selection.Apply(list).Where(d=>d.Level>=0&&d.Level<=100&&d.Link!="蓝牙"&&d.Link!="手动添加"&&Category(d)!="").ToList();if(before.Count==visible.Count&&before.Zip(visible,(a,b)=>a.Name==b.Name&&a.HardwareId==b.HardwareId&&a.SourceKey==b.SourceKey&&a.ContainerId==b.ContainerId&&a.Link==b.Link&&a.Kind==b.Kind&&a.Level==b.Level).All(same=>same))return;page=0;
 foreach(var d in visible){string key=d.HardwareId+" "+d.Name;if(d.Level>=25)low.Remove(key);if(d.Level<=20&&low.Add(key)&&!qa&&!gaming)tray.ShowBalloonTip(5000,"外设电量偏低",d.Name+" 剩余 "+d.Level+"%",Forms.ToolTipIcon.Warning);}

 Draw();}
 static List<Device> Scan(){
 var list=Reader.Scan();Extended.Merge(list);if(ReceiverFilter.Needed())MultiBrand.Merge(list);
 return list.Where(d=>d.Link!="蓝牙"&&d.Level>=0&&d.Level<=100).ToList();}
 async void RefreshDevices(){
 if(gaming||scanning||qa)return;scanning=true;int token=usbChanges;
 try{var data=await Task.Run(()=>Scan());ApplyDevices(data,DeviceSelection.Load());}
 catch{ApplyDevices(new List<Device>(),new DeviceSelection());}
 finally{scanning=false;refreshAt=DateTime.Now.AddSeconds(token==usbChanges?60:2);}}
 void InitDevices(Forms.ContextMenuStrip menu){
 menu.Items.Add("刷新外设电量",null,delegate{InvalidateDevices();RefreshDevices();});
 menu.Items.Add("选择监控外设",null,delegate{var selected=DeviceSelection.Load().Edit(null,detected);if(selected!=null){try{selected.Save();ApplyDevices(detected,selected);}catch(Exception ex){MessageBox.Show(ex.Message);}}});

 if(!qa)Loaded+=delegate{
 var src=(System.Windows.Interop.HwndSource)PresentationSource.FromVisual(this);
 src.AddHook(DeviceEvent);RefreshDevices();};}
 int usbChanges; void InvalidateDevices(){Reader.Invalidate();usbChanges++;refreshAt=DateTime.Now.AddSeconds(2);} IntPtr DeviceEvent(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled){
 if(msg==0x219&&(wp.ToInt32()==7||wp.ToInt32()==0x8000||wp.ToInt32()==0x8004)||msg==0x218&&wp.ToInt32()==18)InvalidateDevices();return IntPtr.Zero;}
}


