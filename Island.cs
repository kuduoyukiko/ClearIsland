using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Diagnostics;
using Windows.Media.Control;
using Forms=System.Windows.Forms;
using Session=Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
public partial class Island:Window{
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out RECT r);
 [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr h,int n);
 [DllImport("user32.dll")]static extern int SetWindowLong(IntPtr h,int n,int v);
 [DllImport("user32.dll")]static extern bool IsZoomed(IntPtr h);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,System.Text.StringBuilder s,int n);
 struct RECT{public int left,top,right,bottom;}
 
 static Brush white=Brushes.White,gray=B("#A5A5AE"),mint=B("#68E4B4"),amber=B("#FFB453"),surface=B("#232326");
 Canvas root=new Canvas(),mini=new Canvas(),detail=new Canvas();
 Border pill=new Border();Forms.NotifyIcon tray;
 DispatcherTimer tick=new DispatcherTimer(),anim=new DispatcherTimer(),hover=new DispatcherTimer(),leave=new DispatcherTimer();
 Stopwatch motion=new Stopwatch(),timer=new Stopwatch();
 double fromW,fromH,targetW,targetH;
 bool opened,locked,focus,done,qa,hidden,menuActive;
 int seconds=1500,last=-1;
 string title="",artist="",notice="";
 DateTime noticeUntil;
 GlobalSystemMediaTransportControlsSessionManager manager;Session session;bool playing;ImageSource cover;
 int version;
 static T Put<T>(Canvas c,T v,double x,double y) where T:UIElement{Canvas.SetLeft(v,x);Canvas.SetTop(v,y);c.Children.Add(v);return v;}
 TextBlock Label(Canvas c,string t,double x,double y,double z,Brush b,double width,bool bold=false){
 return Put(c,new TextBlock{Text=t,FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI"),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,FontSize=z,Foreground=b,Width=width,TextTrimming=TextTrimming.CharacterEllipsis,IsHitTestVisible=false},x,y);}
 void Glyph(Canvas c,string t,double x,double y,double z,Brush b){Label(c,t,x,y,z,b,40).FontFamily=new FontFamily("Segoe MDL2 Assets");}
 void Btn(Canvas c,string text,double x,double y,double w,Action action,string tip,bool symbol=false,bool accent=false){
 var t=new TextBlock{Text=text,FontSize=symbol?16:13,FontFamily=new FontFamily(symbol?"Segoe MDL2 Assets":"Segoe UI"),VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,Foreground=accent?Brushes.Black:white};
 var bg=accent?(focus?amber:mint):surface;
 var b=Put(c,new Border{Width=w,Height=32,CornerRadius=new CornerRadius(16),Background=bg,Child=t,Cursor=Cursors.Hand,ToolTip=tip},x,y);
 b.MouseEnter+=delegate{b.Opacity=.76;};b.MouseLeave+=delegate{b.Opacity=1;};
 b.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;action();};}
 int Remaining{get{return Math.Max(0,seconds-(int)timer.Elapsed.TotalSeconds);}}
 string TimeLeft{get{return (Remaining/60).ToString("00")+":"+(Remaining%60).ToString("00");}}
 bool Active{get{return timer.IsRunning||timer.ElapsedTicks>0||done;}}
 void ChangeTimer(int min){timer.Reset();seconds=min*60;done=false;last=-1;Draw();}
 void Toggle(){if(done)ChangeTimer(seconds/60);if(timer.IsRunning)timer.Stop();else timer.Start();Draw();}
 void Start(int m){focus=true;timer.Restart();seconds=m*60;done=false;last=-1;Draw();}
 async void Control(int op){var s=session;if(s==null){if(await SendLocal(op))return;}else try{bool ok=op<0?await s.TrySkipPreviousAsync():op>0?await s.TrySkipNextAsync():await s.TryTogglePlayPauseAsync();if(ok)return;}catch{}notice="当前应用不支持此操作";noticeUntil=DateTime.Now.AddSeconds(2);Draw();}
 async void InitMedia(){try{manager=await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();manager.CurrentSessionChanged+=(s,e)=>Dispatcher.BeginInvoke(new Action(Bind));Bind();}catch{}}
 void DetachMedia(){if(session==null)return;session.TimelinePropertiesChanged-=Timeline;session.MediaPropertiesChanged-=Metadata;session.PlaybackInfoChanged-=Playback;session=null;} Session PlayingSession(){if(manager==null)return null;try{var cur=manager.GetCurrentSession();if(cur!=null&&cur.GetPlaybackInfo().PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)return cur;foreach(var s in manager.GetSessions())try{if(s.GetPlaybackInfo().PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)return s;}catch{}}catch{}return null;} void Bind(){if(gaming){mediaPending=true;return;}version++;ResetLyrics();DetachMedia();WatchCloud(IntPtr.Zero);radio=null;session=PlayingSession()??manager.GetCurrentSession();title=artist="";cover=null;playing=false;if(session!=null){session.TimelinePropertiesChanged+=Timeline;session.MediaPropertiesChanged+=Metadata;session.PlaybackInfoChanged+=Playback;ReadMedia();}Draw();}
 void Metadata(Session s,MediaPropertiesChangedEventArgs e){Dispatcher.BeginInvoke(new Action(ReadMedia));}
 void Playback(Session s,PlaybackInfoChangedEventArgs e){Dispatcher.BeginInvoke(new Action(()=>{if(gaming){mediaPending=true;return;}if(s==session){try{playing=s.GetPlaybackInfo().PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;}catch{}if(playing&&waitingForPlay){loadedTrack="";LoadLyrics();}SyncLyrics();Draw();}}));}
 async void ReadMedia(){if(gaming){mediaPending=true;return;}int id=++version;var s=session;if(s==null)return;try{
 playing=s.GetPlaybackInfo().PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
 var p=await s.TryGetMediaPropertiesAsync();if(id!=version||s!=session)return;title=p.Title;artist=String.IsNullOrWhiteSpace(p.Artist)?p.AlbumArtist:p.Artist;bool changedAlbum=lyricAlbum!=p.AlbumTitle;lyricAlbum=p.AlbumTitle;videoSession=p.PlaybackType==Windows.Media.MediaPlaybackType.Video;cover=null;if(changedAlbum)loadedTrack="";LoadLyrics();SyncLyrics();Draw();
 if(p.Thumbnail!=null){using(var stream=await p.Thumbnail.OpenReadAsync())using(var input=stream.AsStreamForRead()){var img=new BitmapImage();img.BeginInit();img.DecodePixelWidth=96;img.CacheOption=BitmapCacheOption.OnLoad;img.StreamSource=input;img.EndInit();img.Freeze();if(id==version&&s==session){cover=img;Draw();}}}
 }catch{}}
 void Update(){if(!qa)CheckGame(true);if(gaming)return;PollRadio();WaveCheck();Sample();if(!qa&&DateTime.Now>=refreshAt)RefreshDevices();WeatherTick();if(timer.IsRunning&&Remaining==0){timer.Stop();done=true;focus=true;Draw();if(IsVisible){Expand(true);leave.Interval=TimeSpan.FromSeconds(4);leave.Start();}}
 TickText();if(!qa){CheckLayout();TickQQ();}}
  [DllImport("user32.dll")]static extern IntPtr MonitorFromPoint(System.Drawing.Point p,int flags);
 [DllImport("shcore.dll")]static extern int GetDpiForMonitor(IntPtr h,int mode,out uint x,out uint y);
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,int flags);
 string display="";int zoom=100;
 string settings=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClearIsland","display.txt");
 Forms.Screen Target(){foreach(var s in Forms.Screen.AllScreens)if(s.DeviceName==display)return s;return Forms.Screen.PrimaryScreen;}
 void Save(){if(qa)return;try{Directory.CreateDirectory(Path.GetDirectoryName(settings));File.WriteAllLines(settings,new[]{display,zoom.ToString(),autoGame?"on":"off"});}catch{}}
 void Read(){if(qa)return;try{var lines=File.ReadAllLines(settings);display=lines[0];autoGame=lines.Length<3||lines[2]!="off";int n=int.Parse(lines[1]);if(n>=75&&n<=150)zoom=n;}catch{}}
 void Options(Forms.ContextMenuStrip menu){
 var displays=new Forms.ToolStripMenuItem("显示屏");var sizes=new Forms.ToolStripMenuItem("岛的大小");menu.Items.Add(displays);menu.Items.Add(sizes);
 menu.Opening+=delegate{
 displays.DropDownItems.Clear();sizes.DropDownItems.Clear();
 var primary=new Forms.ToolStripMenuItem("跟随主屏幕");primary.Checked=display=="";primary.Click+=delegate{display="";Save();Position();};displays.DropDownItems.Add(primary);
 foreach(var s in Forms.Screen.AllScreens){var screen=s;var option=new Forms.ToolStripMenuItem(screen.DeviceName.Replace(@"\\.\","")+"   "+screen.Bounds.Width+" × "+screen.Bounds.Height+(screen.Primary?"  主屏":""));option.Checked=screen.DeviceName==display;option.Click+=delegate{display=screen.DeviceName;Save();Position();};displays.DropDownItems.Add(option);}
 foreach(int v in new[]{75,85,100,115,130,150}){int n=v;var size=new Forms.ToolStripMenuItem(n+"%"+(n==100?"  系统比例":""));size.Checked=n==zoom;size.Click+=delegate{zoom=n;Save();Position();};sizes.DropDownItems.Add(size);}
 };}
 Island(bool test){System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;Language=System.Windows.Markup.XmlLanguage.GetLanguage("zh-CN");qa=test;Title="灵动岛";Width=1;Height=1;Opacity=0;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;ShowActivated=false;Topmost=true;AllowsTransparency=true;Background=Brushes.Transparent;Read();InitLyrics();LoadWeather();Left=0;Top=0;Loaded+=delegate{Position();};
 SourceInitialized+=delegate{var h=new WindowInteropHelper(this).Handle;HwndSource.FromHwnd(h).AddHook(LayoutEvent);StartAlerts(h);SetWindowLong(h,-20,GetWindowLong(h,-20)|0x08000080);};
 LoadMark();tray=new Forms.NotifyIcon{Text="灵动岛",Icon=mark,Visible=!qa};
 var menu=new Commands();InitFloats(menu);
 menu.Items.Add("专注计时",null,delegate{hidden=false;Show();focus=true;Expand(true);Draw();});
 menu.Items.Add("自动定位设置",null,delegate{Setup();});menu.Items.Add("选择天气城市",null,delegate{Choose();});menu.Items.Add("刷新天气",null,async delegate{if(cache.automatic)await Auto(true);else if(cache.city==null)Setup();else await Fetch();});InitStats(menu);InitDevices(menu);Options(menu);menu.Items.Add("显示或隐藏",null,delegate{hidden=!hidden;Update();SyncLyrics();});
 menu.Items.Add("退出灵动岛",null,delegate{Close();});menu.Opening+=delegate{menuActive=true;};menu.Closed+=delegate{menuActive=false;};
 tray.MouseUp+=(s,e)=>{if(e.Button==Forms.MouseButtons.Right)OpenMenu();};tray.DoubleClick+=delegate{hidden=false;Position();};
 pill.MouseRightButtonUp+=delegate{OpenMenu();};
 Closed+=delegate{StopWave();WatchCloud(IntPtr.Zero);ResetLyrics();if(session!=null)session.TimelinePropertiesChanged-=Timeline;StopAlerts();StopMonitoring();Dismiss();tray.Visible=false;tray.Dispose();mark.Dispose();menu.Dispose();tick.Stop();anim.Stop();leave.Stop();hover.Stop();};
 tick.Interval=TimeSpan.FromSeconds(1);tick.Tick+=delegate{Update();};tick.Start();Draw();
 if(!qa)InitMedia();else Loaded+=delegate{Test();};if(Environment.GetCommandLineArgs().Length>1&&Environment.GetCommandLineArgs()[1]=="--idle"){var stop=new DispatcherTimer{Interval=TimeSpan.FromSeconds(10)};stop.Tick+=delegate{stop.Stop();Close();};stop.Start();}}
 [STAThread]static void Main(string[] args){bool test=args.Length>0&&args[0]=="--qa";bool first;using(var m=new System.Threading.Mutex(true,test?"Island.Test":"ClearDesk.Island.1",out first)){if(!first){if(!test)MessageBox.Show("灵动岛正在运行。请先右键旧版灵动岛，选择退出，再启动天气版。","灵动岛");return;}RenderOptions.ProcessRenderMode=RenderMode.SoftwareOnly;var a=new Application();a.Run(new Island(test));}}
}
















