using System;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Collections.Generic;
using System.Windows.Media.Animation;
using System.Windows.Media;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Threading.Tasks;
partial class Island{
 [DllImport("user32.dll")]static extern bool RegisterShellHookWindow(IntPtr h);
 [DllImport("user32.dll")]static extern bool DeregisterShellHookWindow(IntPtr h);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int RegisterWindowMessage(string key);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
 delegate void AlertEvent(IntPtr hook,uint kind,IntPtr hwnd,int obj,int child,uint thread,uint time);
 [DllImport("user32.dll")]static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr dll,AlertEvent cb,uint pid,uint thread,uint flags);
 [DllImport("user32.dll")]static extern bool UnhookWinEvent(IntPtr h);
 AlertEvent alertHandler;IntPtr alertHook,shellHost;int alertMsg;
 readonly DispatcherTimer alertExpiry=new DispatcherTimer{Interval=TimeSpan.FromSeconds(4)};
 string alertSource;double alertAt=-5000;
 const string qqLog="Microsoft-Windows-PushNotification-Platform/Operational";
 const string qqQuery="*[System[EventID=3052] and EventData[Data[@Name='AppUserModelId']='QQ']]";
 readonly System.Security.Principal.SecurityIdentifier alertUser=System.Security.Principal.WindowsIdentity.GetCurrent().User;
 readonly Queue<Guid> delivered=new Queue<Guid>();
 EventLogWatcher qqWatcher;
 double lastDelivery=-60000;
 bool qqFallback;
 int subscriptionAttempts;
 Guid DeliveryId(EventRecord record){
 if(record==null||record.Id!=3052||!alertUser.Equals(record.UserId))return Guid.Empty;
 var data=record.Properties;
 if(data.Count<4||!Equals(data[1].Value,"QQ")||!(data[3].Value is Guid))return Guid.Empty;
 return (Guid)data[3].Value;}
 void DeliverQQ(Guid id){
 if(id==Guid.Empty||delivered.Contains(id))return;
 delivered.Enqueue(id);if(delivered.Count>128)delivered.Dequeue();
 lastDelivery=motionTime.Elapsed.TotalMilliseconds;
 ShowAlert("QQ",null,true);}
 void CloseDelivery(){
 var w=qqWatcher;qqWatcher=null;
 if(w!=null){w.EventRecordWritten-=OnDelivery;w.Dispose();}}
 void SubscribeDelivery(){
 try{
 qqWatcher=new EventLogWatcher(new EventLogQuery(qqLog,PathType.LogName,qqQuery),null,false);
 qqWatcher.EventRecordWritten+=OnDelivery;qqWatcher.Enabled=true;
 }catch{CloseDelivery();RetryDelivery();}}
 async void RetryDelivery(){
 if(++subscriptionAttempts>4||qa)return;
 await Task.Delay(15000*subscriptionAttempts);
 if(ready&&qqWatcher==null)SubscribeDelivery();}
 void OnDelivery(object sender,EventRecordWrittenEventArgs args){
 try{
 using(var e=args.EventRecord){
 if(args.EventException!=null){Dispatcher.BeginInvoke(new Action(()=>{if(sender==qqWatcher){CloseDelivery();RetryDelivery();}}));return;}
 if(gaming)return;var id=DeliveryId(e);if(id!=Guid.Empty)Dispatcher.BeginInvoke(new Action(()=>{if(ready&&sender==qqWatcher){subscriptionAttempts=0;DeliverQQ(id);}}));}
 }catch(Exception ex){Debug.WriteLine(ex.GetType().Name);}}
 async void QueueQQ(){
 if(qqFallback)return;
 qqFallback=true;await Task.Delay(450);qqFallback=false;
 if(ready&&motionTime.Elapsed.TotalMilliseconds-lastDelivery>4000)ShowAlert("QQ",null,false,true);}
 async Task TestDelivery(){
 if(qqWatcher==null||!qqWatcher.Enabled)throw new Exception("QQ subscription");
 var ids=new HashSet<Guid>();long first=long.MaxValue;
 using(var reader=new EventLogReader(new EventLogQuery(qqLog,PathType.LogName,qqQuery){ReverseDirection=true})){
 for(int i=0;i<100;i++)using(var e=reader.ReadEvent()){
 if(e==null)break;
 Guid id=DeliveryId(e);if(id!=Guid.Empty){ids.Add(id);first=Math.Min(first,e.RecordId.Value);}}}
 rounds.Remove("QQ");delivered.Clear();
 int actual=ids.Count;
 if(actual>0){
 CloseDelivery();
 var replay=qqQuery.Replace("EventID=3052","EventID=3052 and EventRecordID >= "+first);
 qqWatcher=new EventLogWatcher(new EventLogQuery(qqLog,PathType.LogName,replay),null,true);
 qqWatcher.EventRecordWritten+=OnDelivery;qqWatcher.Enabled=true;
 for(int i=0;i<120&&delivered.Count<actual;i++)await Task.Delay(30);
 if(!ids.SetEquals(delivered))throw new Exception("event callbacks "+delivered.Count+"/"+actual);
 CloseDelivery();SubscribeDelivery();
 }else ids.Add(Guid.NewGuid());
 foreach(var id in ids){DeliverQQ(id);DeliverQQ(id);}
 if(alertSource!="QQ"||rounds["QQ"].count!=ids.Count)throw new Exception("QQ replay");
 await Task.Delay(400);Capture("qq-replay","岛");
 System.IO.File.WriteAllText("delivery-test.txt","listener="+qqWatcher.Enabled+" callbacks="+actual+" unique="+ids.Count+" shown="+rounds["QQ"].count);
 EndAlert();await Task.Delay(310);rounds.Remove("QQ");delivered.Clear();lastDelivery=alertAt=-60000;}
 void StartAlerts(IntPtr h){SubscribeDelivery();
 alertExpiry.Tick+=delegate{EndAlert();};
 shellHost=h;alertMsg=RegisterWindowMessage("SHELLHOOK");
 if(!RegisterShellHookWindow(h))alertMsg=0;
 alertHandler=CheckToast;alertHook=SetWinEventHook(0x8002,0x8002,IntPtr.Zero,alertHandler,0,0,2);}
 void StopAlerts(){CloseDelivery();
 alertExpiry.Stop();
 if(alertHook!=IntPtr.Zero)UnhookWinEvent(alertHook);
 if(shellHost!=IntPtr.Zero)DeregisterShellHookWindow(shellHost);}
 static string AlertProcess(IntPtr h){
 try{int id;GetWindowThreadProcessId(h,out id);using(var p=Process.GetProcessById(id)){
 var app=p.ProcessName.ToLowerInvariant();var chat=ChatName(app);
 if(chat!=null&&!alertIcons.ContainsKey(chat))try{LoadAlertIcon(chat,p.MainModule.FileName);}catch{}
 return app;}}catch{return "";}}
 static string ChatName(string process){
 switch(process){case "weixin":case "wechat":case "wechatapp":return "微信";case "codex":return "Codex";case "qq":case "qqnt":return "QQ";default:return null;}}
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr hwnd);
 [DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr hwnd);
 static bool QQPopup(int style,double width,double height,double rightGap,double bottomGap){
 return (style&8)!=0&&width>=190&&width<=520&&height>=48&&height<=255&&rightGap>=-24&&rightGap<=96&&bottomGap>=-24&&bottomGap<=360;}
 async void CheckQQPopup(IntPtr h){
 if((GetWindowLong(h,-20)&8)==0){RECT bounds;if(!GetWindowRect(h,out bounds)||bounds.right-bounds.left>1400||bounds.bottom-bounds.top>1400)return;}
 await Task.Delay(95);
 if(gaming||!ready||!IsWindowVisible(h)||h==GetForegroundWindow())return;
 RECT r;if(!GetWindowRect(h,out r))return;
 var area=System.Windows.Forms.Screen.FromHandle(h).WorkingArea;
 double s=Math.Max(1,GetDpiForWindow(h)/96.0);
 if(ChatName(AlertProcess(h))!="QQ")return;
 if((r.right-r.left)/s<530&&(r.bottom-r.top)/s<600&&area.Bottom-r.bottom<430*s)RefreshUnread(h);
 if(QQPopup(GetWindowLong(h,-20),(r.right-r.left)/s,(r.bottom-r.top)/s,(area.Right-r.right)/s,(area.Bottom-r.bottom)/s))ShowAlert("QQ");}
 void CheckToast(IntPtr hook,uint kind,IntPtr h,int obj,int child,uint thread,uint time){
 if(gaming||!ready||obj!=0||child!=0||h==IntPtr.Zero)return;
 var name=new System.Text.StringBuilder(64);GetClassName(h,name,64);
 if(name.ToString()=="tooltips_class32"||name.ToString()=="Xaml_WindowedPopupClass"){CheckTipWindow(h);return;}
 if(name.ToString()=="TopLevelWindowForOverflowXamlIsland"||name.ToString()=="NotifyIconOverflowWindow"){RefreshUnread(IntPtr.Zero);return;}
 if(name.ToString()=="Chrome_WidgetWin_1"){CheckQQPopup(h);return;}
 if(name.ToString()!="Windows.UI.Core.CoreWindow"&&name.ToString()!="Windows.UI.Composition.DesktopWindowContentBridge")return;
 string app=AlertProcess(h);if(app!="shellexperiencehost"&&app!="shellhost"&&app!="sihost")return;
 CheckToastTree(h);}
 async void CheckToastTree(IntPtr h){
 await Task.Delay(120);if(!ready||gaming)return;
 string found=await Task.Run(()=>{try{
 var root=AutomationElement.FromHandle(h);
 var query=new OrCondition(new PropertyCondition(AutomationElement.AutomationIdProperty,"ToastView"),new PropertyCondition(AutomationElement.ClassNameProperty,"ToastView"),new PropertyCondition(AutomationElement.ClassNameProperty,"ToastViewHost"),new PropertyCondition(AutomationElement.AutomationIdProperty,"ToastCenterScrollViewer"));
 var toast=root.FindFirst(TreeScope.Subtree,query);if(toast==null)return null;
 var app=toast.FindFirst(TreeScope.Subtree,new OrCondition(new PropertyCondition(AutomationElement.AutomationIdProperty,"AppName"),new PropertyCondition(AutomationElement.AutomationIdProperty,"ToastAppName")));
 if(app!=null){string name=app.Current.Name;
 if(name=="Codex"||name=="QQ"||name=="微信")return name;
 if(name=="WeChat"||name=="Weixin")return "微信";}
 return "Windows";
 }catch{return null;}});
 if(found!=null&&ready)ShowAlert(found);}
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string type,string title);
 static string QQNumber(string value){
 if(String.IsNullOrEmpty(value)||value.Length>1024)return null;
 var m=System.Text.RegularExpressions.Regex.Match(value,@"(?:^|[\s,，:：;；（(\[])\s*(?:共|有|共有|您有|你有)?\s*([1-9]\d{0,4}\+?)\s*条\s*(?:未读(?:消息|信息)?|新消息|新信息)|(?:未读消息|未读数|未读|新消息|会话消息)\s*[:：]?\s*[（(\[]?\s*([1-9]\d{0,4}\+?)\s*(?:条|[\]）)]|$)|^\s*QQ\s*[（(]([1-9]\d{0,4}\+?)[）)]\s*$");
 return m.Success?m.Groups[1].Value+m.Groups[2].Value+m.Groups[3].Value:null;}
 static bool IsQQLabel(string label){
 return !String.IsNullOrEmpty(label)&&System.Text.RegularExpressions.Regex.IsMatch(label,@"^\s*(?:腾讯)?QQ(?:\s|[:：\(（]|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase);}
 static string QQMetadata(AutomationElement item){
 var c=item.Current;return QQNumber(c.Name)??QQNumber(c.ItemStatus)??QQNumber(c.HelpText);}


 static bool QQToolTip(AutomationElement item){
 var c=item.Current;
 using(var p=Process.GetProcessById(c.ProcessId)){
 if(ChatName(p.ProcessName.ToLowerInvariant())=="QQ")return true;
 return p.ProcessName.Equals("explorer",StringComparison.OrdinalIgnoreCase)&&IsQQLabel(c.Name);}}
 async void CheckTipWindow(IntPtr h){
 await Task.Delay(85);if(gaming||!ready||qa)return;
 string number=await Task.Run(()=>{try{
 var tip=AutomationElement.FromHandle(h);
 return tip!=null&&QQToolTip(tip)?QQMetadata(tip):null;
 }catch{return null;}});
 if(ready&&number!=null)ApplyTrayNumber(number);}
  int matchedTray;
 string ReadTrayNumber(IntPtr popup){
 try{
 if(popup!=IntPtr.Zero&&IsWindowVisible(popup)){
 var root=AutomationElement.FromHandle(popup);
 if(root!=null){
 string text=QQMetadata(root);
 if(text!=null)return text;
 foreach(AutomationElement label in root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text))){
 var v=label.Current.Name;
 if(v!=null&&v.Length<42&&(v.Contains("未读")||v.Contains("条新消息"))){
 var num=QQNumber(v);if(num!=null)return num;}}
 }}
 }catch{}
 foreach(var type in new[]{"TopLevelWindowForOverflowXamlIsland","NotifyIconOverflowWindow","Shell_TrayWnd"}){
 var h=FindWindow(type,null);if(h==IntPtr.Zero)continue;
 try{
 var root=AutomationElement.FromHandle(h);
 var items=root.FindAll(TreeScope.Descendants,new OrCondition(new PropertyCondition(AutomationElement.ClassNameProperty,"SystemTray.NormalButton"),new PropertyCondition(AutomationElement.ClassNameProperty,"Taskbar.TaskListButtonAutomationPeer"),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button)));
 foreach(AutomationElement item in items){
 if(!IsQQLabel(item.Current.Name))continue;
 matchedTray++;

 var count=QQMetadata(item);if(count!=null)return count;}
 }catch{}}
 return null;}
 bool readingTray;int trayRevision;IntPtr queuedPopup;
 async void RefreshUnread(IntPtr popup,bool periodic=false){
 if(gaming||qa||!ready)return;
 if(popup!=IntPtr.Zero)queuedPopup=popup;
 trayRevision++;if(readingTray)return;
 readingTray=true;
 try{
 int version;
 do{
 if(!periodic)await Task.Delay(120);version=trayRevision;
 if(!ready||gaming)return;
 var handle=queuedPopup;queuedPopup=IntPtr.Zero;
 string number=await Task.Run(()=>ReadQQNavigation()??ReadTrayNumber(handle));
 if(!ready||gaming)return;
 if(version!=trayRevision){periodic=false;continue;}
 SetQQTotal(number);
 if(number!=null&&number!="0"&&alertSource=="QQ")ApplyTrayNumber(number);
 if(!periodic&&version==trayRevision&&alertSource=="QQ"){
 await Task.Delay(680);
 if(!gaming&&ready&&version==trayRevision&&alertSource=="QQ"){
 var latest=await Task.Run(()=>ReadQQNavigation());
 if(!gaming&&ready&&version==trayRevision&&latest!=null){SetQQTotal(latest);if(alertSource=="QQ"&&latest!="0")ApplyTrayNumber(latest);}
 }}
 }while(version!=trayRevision);
 }catch(Exception ex){Debug.WriteLine(ex.GetType().Name);}finally{readingTray=false;}}
 void ApplyTrayNumber(string number){if(gaming)return;
 if(!qa&&qqTotal!=number)SetQQTotal(number);
 if(alertSource=="QQ"){rounds["QQ"].unread=number;UpdateCount(horizontalBar,false);UpdateCount(verticalBar,true);}
 else if(alertSource==null&&number!=null&&(!rounds.ContainsKey("QQ")||rounds["QQ"].unread!=number)){
 ShowAlert("QQ",number,false,true);}}
 async Task TestTrayNumber(){
 
 if(QQNumber("QQ: 123456789\n会话消息: 12条未读消息")!="12"||QQNumber("QQ: 12345678\n会话消息: 无")!=null||QQNumber("未读消息：99+")!="99+"||QQNumber("共 3 条新消息")!="3"||QQNumber("QQ (18)")!="18"||QQNumber("QQ:12345")!=null)throw new Exception("QQ metadata");
 string n=await Task.Run(()=>ReadTrayNumber(IntPtr.Zero));
 System.IO.File.WriteAllText("tray-number-test.txt","matched="+matchedTray+" explicitCount="+(n!=null));
 }
 sealed class AlertRound{public int count;public double at=-60000;public string unread;}
 readonly System.Collections.Generic.Dictionary<string,AlertRound> rounds=new System.Collections.Generic.Dictionary<string,AlertRound>();
 static string ParseUnread(string text){
 if(String.IsNullOrEmpty(text))return null;
 var m=System.Text.RegularExpressions.Regex.Match(text,@"(?:^|[ ,，:：])([1-9][0-9]{0,4}\+?)\s*条(?:未读消息|未读通知)|^\s*(?:QQ|微信|WeChat)\s*[（\(]([1-9][0-9]{0,4}\+?)[）\)]\s*$|^[（\(]([1-9][0-9]{0,4}\+?)[）\)]\s*(?:QQ|微信|WeChat)$");
 return m.Success?m.Groups[1].Value+m.Groups[2].Value+m.Groups[3].Value:null;}
 static string WindowUnread(IntPtr h){
 var text=new System.Text.StringBuilder(96);GetWindowText(h,text,text.Capacity);return ParseUnread(text.ToString());}
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,System.Text.StringBuilder text,int count);
 string AlertText(){
 var round=rounds[alertSource];
 if(round.unread!=null)return "未读 "+round.unread+" 条";
 return alertSource=="Windows"||alertSource=="Codex"?"有新通知":"有新消息";}
 void RecordAlert(string source,string unread,double now,bool exact){
 AlertRound r;if(!rounds.TryGetValue(source,out r))rounds[source]=r=new AlertRound();
 if(now-r.at>=60000)r.count=0;
 if(exact||now-r.at>=280){r.at=now;r.count++;r.unread=unread;}
 if(unread!=null)r.unread=unread;}
 void UpdateCount(Border bar,bool side){
 if(bar==null)return;
 foreach(UIElement e in ((Canvas)bar.Child).Children){
 var badge=e as Canvas;if(badge==null||!Equals(badge.Tag,badgeKey))continue;
 var content=(Canvas)badge.Children[0];
 if(side)SideCount(content);
 else ((TextBlock)content.Children[2]).Text=AlertText();}}
 void SideCount(Canvas content){
 var text=AlertText().Split(' ');
 while(content.Children.Count>2)content.Children.RemoveAt(2);
 for(int i=0;i<text[0].Length;i++)Label(content,text[0][i].ToString(),1,74+i*17,12,white,38,true).TextAlignment=TextAlignment.Center;
 if(text.Length==1)return;
 Label(content,text[1],0,137,text[1].Length>4?10:14,mint,40,true).TextAlignment=TextAlignment.Center;
 Label(content,text[2],1,159,12,white,38,true).TextAlignment=TextAlignment.Center;}
 void ShowAlert(string source,string unread=null,bool exact=false,bool fallback=false){if(gaming)return;
 if(source=="QQ"&&!qa&&!exact&&!fallback&&qqWatcher!=null){
 if(unread!=null&&alertSource=="QQ"){rounds["QQ"].unread=unread;UpdateCount(horizontalBar,false);UpdateCount(verticalBar,true);}
 if(motionTime.Elapsed.TotalMilliseconds-lastDelivery>4000)QueueQQ();return;}
 if(source==null||!ready||hidden||gaming)return;
 if(source=="QQ"&&(exact||unread==null))RefreshUnread(IntPtr.Zero);
 double now=motionTime.Elapsed.TotalMilliseconds;
 if(source==alertSource){
 RecordAlert(source,unread,now,exact);UpdateCount(horizontalBar,false);UpdateCount(verticalBar,true);
 alertExpiry.Stop();alertExpiry.Start();
 if(now-alertAt>=280)alertAt=now;
 return;}
 if(source=="Windows"&&alertSource!=null&&now-alertAt<650)return;
 if(!qa&&source!="Windows"&&!alertIcons.ContainsKey(source)){
 string[] names=source=="微信"?new[]{"Weixin","WeChat"}:new[]{source};
 foreach(string n in names)foreach(var proc in Process.GetProcessesByName(n))using(proc){
 try{if(!alertIcons.ContainsKey(source)){var path=proc.MainModule.FileName;
 if(source=="Codex"&&System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(path))=="resources")path=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path),"..","Codex.exe");
 LoadAlertIcon(source,path);}}catch{}}}
 RecordAlert(source,unread,now,exact);
 alertSource=source;alertAt=now;alertExpiry.Stop();alertExpiry.Start();SwapBadge(horizontalBar,false);SwapBadge(verticalBar,true);}
 void EndAlert(){alertExpiry.Stop();alertSource=null;SwapBadge(horizontalBar,false);SwapBadge(verticalBar,true);}
 static readonly System.Collections.Generic.Dictionary<string,System.Windows.Media.ImageSource> alertIcons=new System.Collections.Generic.Dictionary<string,System.Windows.Media.ImageSource>();
 static void LoadAlertIcon(string chat,string path){
 if(String.IsNullOrEmpty(path))return;
 if(chat=="Codex"){
 var folder=System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path));
 if(System.IO.Path.GetFileName(folder)=="resources")folder=System.IO.Path.GetDirectoryName(folder);
 foreach(var filename in new[]{"icon.png","Square150x150Logo.png"}){
 var png=System.IO.Path.Combine(folder,"..","assets",filename);
 if(!System.IO.File.Exists(png))continue;
 var img=new System.Windows.Media.Imaging.BitmapImage();img.BeginInit();img.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;img.DecodePixelWidth=48;img.UriSource=new Uri(System.IO.Path.GetFullPath(png));img.EndInit();img.Freeze();alertIcons[chat]=img;return;}}
 using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(path)){
 if(icon==null)return;
 var bitmap=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
 bitmap.Freeze();alertIcons[chat]=bitmap;}}
 void AlertSymbol(Canvas panel,double x,double y,double size,System.Windows.Media.Brush color){
 System.Windows.Media.ImageSource icon;
 if(alertIcons.TryGetValue(alertSource,out icon)){
 Put(panel,new Image{Source=icon,Width=size,Height=size,IsHitTestVisible=false},x,y);return;}
 Glyph(panel,"\uE8BD",x,y,size,color);}
 const string badgeKey="alert-layer";
 void SwapBadge(Border bar,bool side){
 if(bar==null)return;
 var host=(Canvas)bar.Child;
 bool animate=SystemParameters.ClientAreaAnimation&&sequence.Count>0&&sequence[0].back==bar&&sequence[0].w.IsVisible;
 for(int i=host.Children.Count-1;i>=0;i--){
 var old=host.Children[i] as Canvas;
 if(old==null||!Equals(old.Tag,badgeKey))continue;
 if(!animate||old.Opacity<.01){host.Children.RemoveAt(i);continue;}
 old.Tag=null;
 var fade=new DoubleAnimation(old.Opacity,0,TimeSpan.FromMilliseconds(alertSource==null?245:180)){EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}};
 fade.Completed+=delegate{host.Children.Remove(old);};
 if(alertSource==null)old.BeginAnimation(UIElement.OpacityProperty,fade);
 else{
 old.BeginAnimation(UIElement.OpacityProperty,null);
 fade.Duration=TimeSpan.FromMilliseconds(220);
 old.Children[0].BeginAnimation(UIElement.OpacityProperty,fade);}
 var shift=(TranslateTransform)old.Children[0].RenderTransform;
 shift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(shift.Y,-9,fade.Duration){EasingFunction=fade.EasingFunction});}
 AlertBadge(host,bar.Width,bar.Height,side,animate);}
 void AlertBadge(Canvas panel,double w,double h,bool side,bool animate=false){
 if(alertSource==null)return;
 var badge=new Canvas{Width=w-4,Height=h-4,Background=B("#090A0C"),ClipToBounds=true};
 badge.Clip=new System.Windows.Media.RectangleGeometry(new Rect(0,0,w-4,h-4),side?19:15,side?19:15);
 badge.Tag=badgeKey;badge.IsHitTestVisible=false;
 Put(panel,badge,1,1);
 var shift=new TranslateTransform();
 var content=Put(badge,new Canvas{Width=w-4,Height=h-4,RenderTransform=shift},0,0);
 if(animate){
 var ease=new SineEase{EasingMode=EasingMode.EaseInOut};
 badge.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(255)){EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut},FillBehavior=FillBehavior.Stop});
 shift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(side?-22:-16,0,TimeSpan.FromMilliseconds(330)){EasingFunction=ease,FillBehavior=FillBehavior.Stop});}
 badge=content;

 var color=alertSource=="微信"?mint:B("#91CAFF");
 if(side){
 AlertSymbol(badge,10,18,20,color);
 Label(badge,alertSource=="Windows"?"系统":alertSource,1,46,alertSource=="Codex"?10:12,color,38,true).TextAlignment=TextAlignment.Center;
 SideCount(badge);}
 else{
 double x=(w-180)/2,y=(h-20)/2;
 AlertSymbol(badge,x,y-1,alertSource=="Windows"?16:18,color);
 Label(badge,alertSource,x+23,y-2,13,color,61,true);
 Label(badge,AlertText(),x+85,y-2,13,white,116,true);}}
}