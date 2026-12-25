using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using System.Threading.Tasks;
partial class Island{
 void Capture(string path,params string[] ids){
 var dv=new DrawingVisual();double x=0,max=0;
 using(var ctx=dv.RenderOpen()){if(path=="row2")ctx.DrawRectangle(Brushes.Black,null,new Rect(0,0,640,80));
 foreach(var id in ids){var f=floats[id];f.w.UpdateLayout();var b=(System.Windows.Controls.Border)f.view.Child;
 ctx.DrawRectangle(new VisualBrush(b),null,new Rect(x,0,b.Width,b.Height));x+=b.Width+12;max=Math.Max(max,b.Height);}}
 var image=new RenderTargetBitmap((int)(x-12)*2,(int)max*2,192,192,PixelFormats.Pbgra32);image.Render(dv);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));using(var fs=File.Create(path+".png"))png.Save(fs);}
 async void Test(){
 try{
 if(!ShouldRefresh())throw new Exception("initial refresh");TestLocation();if(sequence.Count!=9||sequence.Where(f=>f.w.IsVisible).Select(f=>new WindowInteropHelper(f.w).Handle).Distinct().Count()!=1)throw new Exception("handles");
 try{cache.city=(await Search("上海"))[0];await Fetch();}catch{}
 await Task.Delay(1200);CheckStats();
 if(alertMsg==0||alertHook==IntPtr.Zero||ChatName("other")!=null||ChatName("qq")!="QQ")throw new Exception("alert registration");
 foreach(var source in new[]{"微信","QQ","Codex"}){var path=Environment.GetEnvironmentVariable("QA_ICON_"+source);if(path!=null){LoadAlertIcon(source,path);if(!alertIcons.ContainsKey(source))throw new Exception("icon "+source);}}
 await TestTrayNumber();await TestDelivery();await TestQQNavigation();var savedBar=horizontalBar;ShowAlert(ChatName("weixin"));await Task.Delay(95);
 var layer=(System.Windows.Controls.Canvas)mini.Children[mini.Children.Count-1];
 if(SystemParameters.ClientAreaAnimation&&(layer.Opacity<=0||layer.Opacity>=1))throw new Exception("alert entry");
 var slide=(TranslateTransform)layer.Children[0].RenderTransform;
 double firstY=slide.Y;await Task.Delay(105);
 if(SystemParameters.ClientAreaAnimation&&(firstY>=slide.Y||slide.Y>=0))throw new Exception("slide direction");
 await Task.Delay(195);if(slide.Y!=0)throw new Exception("slide stop");Capture("alert","岛");
 if(alertSource!="微信")throw new Exception("alert");alertAt=-5000;ShowAlert("Windows");await Task.Delay(310);
 if(alertSource!="Windows")throw new Exception("windows alert");Capture("alert-windows","岛");
 ShowAlert(ChatName("qq"));if(alertSource!="QQ")throw new Exception("qq alert");await Task.Delay(385);Capture("alert-qq","岛");
 if(!QQPopup(8,320,110,12,14)||QQPopup(8,880,660,10,12)||QQPopup(8,310,110,600,500)||QQPopup(0,310,110,15,12))throw new Exception("popup filter");
 var qqLayer=(System.Windows.Controls.Canvas)mini.Children[mini.Children.Count-1];
 var qqIcon=((System.Windows.Controls.Canvas)qqLayer.Children[0]).Children[0];
 double firstQQ=alertAt;ShowAlert("QQ");if(alertAt<=firstQQ||!alertExpiry.IsEnabled)throw new Exception("qq burst");
 if(rounds["QQ"].count!=2)throw new Exception("count two");double afterQQ=alertAt;ShowAlert("Windows");ShowAlert("QQ");if(alertSource!="QQ"||alertAt!=afterQQ)throw new Exception("qq duplicate");
 await Task.Delay(340);ShowAlert("QQ");if(alertAt<=afterQQ)throw new Exception("qq repeated");
 await Task.Delay(85);
 if(mini.Children[mini.Children.Count-1]!=qqLayer||!qqIcon.RenderTransform.Value.IsIdentity||qqIcon.RenderTransform.HasAnimatedProperties||!alertExpiry.IsEnabled)throw new Exception("repeat icon changed");
 if(AlertText()!="有新消息")throw new Exception("fallback");
 if(rounds["QQ"].count!=3)throw new Exception("count three");Capture("alert-3","岛");
 ApplyTrayNumber(QQNumber("会话消息: 12条未读消息"));if(AlertText()!="未读 12 条"||ParseUnread("QQ (0)")!=null||ParseUnread("QQ")!=null)throw new Exception("unread number");
 Capture("alert-unread","岛");
 var qq=System.Diagnostics.Process.GetProcessesByName("QQ");
 foreach(var p in qq)using(p){if(p.MainWindowHandle!=IntPtr.Zero){
 bool handled=false;alertAt=-5000;LayoutEvent(IntPtr.Zero,alertMsg,new IntPtr(0x8006),p.MainWindowHandle,ref handled);
 if(alertAt<0||alertSource!="QQ")throw new Exception("qq window lookup");
 File.WriteAllText("qq-route.txt","QQ window identified, simulated flash passed");}}
 ShowAlert(ChatName("codex"));if(alertSource!="Codex")throw new Exception("codex alert");await Task.Delay(385);Capture("alert-codex","岛");
 alertAt=-5000;var lastBadge=mini.Children[mini.Children.Count-1];EndAlert();await Task.Delay(80);
 if(SystemParameters.ClientAreaAnimation&&(lastBadge.Opacity<=0||lastBadge.Opacity>=1))throw new Exception("alert exit");
 await Task.Delay(255);if(mini.Children.Contains(lastBadge)||horizontalBar!=savedBar)throw new Exception("alert cleanup");
 Capture("modules","岛");PrepareCards();await Task.Delay(145);Expand(true);await TestMotion();if(sequence.Count(f=>f.w.IsVisible)!=9)throw new Exception("expand");await TestEdit();await Task.Delay(200);Capture("row1","天气","计时");Capture("row2","CPU","内存","网速");Capture("row3","音量","日期","电量");
 var net=floats["网速"];int prev=net.cx;
 var weather=floats["天气"];weather.pos.x=.3;weather.pos.y=.4;weather.pos.pin=true;Position();
 if(prev!=net.cx||weather.view.Child!=weather.back||net.view.Child!=net.back)throw new Exception("separate");
 var stored=serializer.Deserialize<Dictionary<string,Place>>(serializer.Serialize(places));if(stored["天气"].x!=.3||!stored["天气"].pin)throw new Exception("positions");
 net.pos.hide=true;Position();if(net.w.IsVisible)throw new Exception("hide");net.pos.hide=false;
 await Task.Delay(300);Capture("floating-weather","天气");Expand(false);await Settle();if(!weather.w.IsVisible||net.w.IsVisible)throw new Exception("pin");weather.pos.pin=false;weather.pos.x=-1;Position();await Settle();if(sequence.Count(a=>a.w.IsVisible)!=1)throw new Exception("single island");
 ApplyDevices(new List<Device>{new Device{Name="Mouse",Level=50},new Device{Name="Keyboard",Level=66},new Device{Name="Barracuda X",Level=29}},new DeviceSelection());
 if(sequence.Count!=12)throw new Exception("devices");await Task.Delay(200);Capture("modules-devices","岛");Expand(true);await Task.Delay(300);Capture("row4",sequence.Skip(9).Select(a=>a.key).ToArray());
 ApplyDevices(new List<Device>(),new DeviceSelection());if(sequence.Count!=9)throw new Exception("remove");
 Start(5);var original=timeLabel;var clock=timerLabel;var barText=timeLabel.Text;await Task.Delay(1100);TickText();if(original!=timeLabel||clock!=timerLabel||barText==timeLabel.Text||timeLabel.Text!=timerLabel.Text)throw new Exception("timer reuse");Toggle();if(Remaining!=299)throw new Exception("timer");
 Expand(true);
 await Task.Delay(200);Capture("float-test","CPU","内存","网速");Capture("timer-test","计时","音量");
  foreach(string name in new[]{"CPU","内存","天气","计时","日期","音量","网速","电量"})ScaleOne(floats[name],1.9);
 await Task.Delay(1100);Capture("adaptive","CPU","内存","网速");Capture("adaptive-weather","天气","计时");Capture("adaptive-sound","日期","电量","音量");
 foreach(string name in new[]{"CPU","内存","天气","计时","日期","音量","网速","电量"})ScaleOne(floats[name],1.27);
 await Task.Delay(150);Capture("medium","天气","CPU","音量");await TestMenu();await TestGameMode();await TestLyrics();if(!ReceiverFilter.Needed(null)||ReceiverFilter.Needed("VID_1532&PID_00B7")||!ReceiverFilter.Needed("VID_1532&PID_00B7\0VID_1532&PID_0552")||!ReceiverFilter.Needed("vid_046d&pid_1111"))throw new Exception("HID filter");File.WriteAllText("monitor-test.txt","Volume "+subscribed+" Endpoint "+endpointEvents+" MultiBrand "+ReceiverFilter.Needed()+" rate "+down+" RAM "+ram);File.WriteAllText("result.txt","PASS");}catch(Exception e){File.WriteAllText("result.txt",e.ToString());}Close();}
}








