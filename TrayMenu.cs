using System;
using Box=System.Drawing.Rectangle;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using Forms=System.Windows.Forms;
partial class Island{
 class Commands:Forms.ContextMenuStrip{
 public void RefreshItems(){OnOpening(new System.ComponentModel.CancelEventArgs());}
 }
 Window fly;StackPanel rows;Border shell;System.Drawing.Icon mark;
 System.Drawing.Point anchor;string currentPage;
 List<Border> entries=new List<Border>();List<Action> actions=new List<Action>();int selected;
 void LoadMark(){using(var s=typeof(Island).Assembly.GetManifestResourceStream("Island.ico"))using(var icon=new System.Drawing.Icon(s,32,32))mark=(System.Drawing.Icon)icon.Clone();}
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
 readonly System.Windows.Threading.DispatcherTimer outside=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(32)};
 bool wasDown;
 void CheckOutside(object sender,EventArgs args){
 if(fly==null)return;
 bool down=GetAsyncKeyState(1)<0||GetAsyncKeyState(2)<0;
 var pt=Forms.Cursor.Position;RECT r;
 if(GetAsyncKeyState(27)<0||(down&&!wasDown&&GetWindowRect(new WindowInteropHelper(fly).Handle,out r)&&(pt.X<r.left||pt.X>=r.right||pt.Y<r.top||pt.Y>=r.bottom)))Dismiss();
 wasDown=down;}
 void Dismiss(){if(fly!=null)fly.Close();}
 Float menuSource;
 Box menuSlot;bool menuCompressed,testTight;
 void OpenMenu(Float source=null){
 Dismiss();menuSource=source;menuSlot=Box.Empty;anchor=Forms.Cursor.Position;
 var w=fly=new Window{WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,Topmost=true,ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,Width=246,Height=100,Left=0,Top=0,ShowActivated=false,Title="灵动岛菜单",Language=System.Windows.Markup.XmlLanguage.GetLanguage("zh-CN")};
 shell=new Border{CornerRadius=new CornerRadius(19),BorderBrush=B("#52BEC8D5"),BorderThickness=new Thickness(1),Background=B("#FB15161A"),Padding=new Thickness(7)};
 rows=new StackPanel();shell.Child=new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};w.Content=shell;
 w.SourceInitialized+=delegate{var h=new WindowInteropHelper(w).Handle;SetWindowLong(h,-20,GetWindowLong(h,-20)|0x08000080);HwndSource.FromHwnd(h).AddHook(MenuMessages);};
 w.Closed+=delegate{if(w==fly){outside.Stop();outside.Tick-=CheckOutside;fly=null;menuSource=null;menuActive=false;rows=null;shell=null;entries.Clear();actions.Clear();if(menuCompressed){menuCompressed=false;Position();}if(opened)leave.Start();}};
 w.PreviewKeyDown+=(s,e)=>{
 e.Handled=true;
 if(e.Key==Key.Escape)Dismiss();
 else if(e.Key==Key.Left||e.Key==Key.Back){if(currentPage!="")Page("");else Dismiss();}
 else if(e.Key==Key.Up||e.Key==Key.Down){Pick((selected+(e.Key==Key.Up?-1:1)+entries.Count)%entries.Count);entries[selected].BringIntoView();}
 else if(e.Key==Key.Enter||e.Key==Key.Space){if(selected>=0)actions[selected]();}
 else e.Handled=false;};
 menuActive=true;Page("");w.Show();FitMenu();if(!qa){wasDown=true;outside.Tick+=CheckOutside;outside.Start();}}
 IntPtr MenuMessages(IntPtr h,int m,IntPtr w,IntPtr l,ref bool handled){if(m==0x21){handled=true;return new IntPtr(3);}return IntPtr.Zero;} void FitMenu(){
 if(fly==null)return;
 if(menuSource!=null&&menuSource.w.IsVisible){var origin=Bounds(menuSource);anchor=new System.Drawing.Point(origin.Left+origin.Width/2,origin.Top+origin.Height/2);}
 var area=Forms.Screen.FromPoint(anchor).WorkingArea;uint dpi=96,y;
 try{if(GetDpiForMonitor(MonitorFromPoint(anchor,2),0,out dpi,out y)!=0)dpi=96;}catch{dpi=96;}
 double scale=dpi/96.0;rows.Measure(new Size(230,double.PositiveInfinity));int width=(int)Math.Round(246*scale),height=Math.Min(area.Height-16,(int)Math.Ceiling((rows.DesiredSize.Height+16)*scale));
 int left=Math.Max(area.Left+6,Math.Min(area.Right-width-6,anchor.X-width+18));
 int top=anchor.Y+height+8<area.Bottom?anchor.Y+4:Math.Max(area.Top+6,anchor.Y-height-4);
 var preferred=new Box(left,top,width,height);
 var cards=sequence.Where(c=>c.w.IsVisible).Select(c=>Bounds(c)).Concat(qqSlot.IsEmpty?new Box[0]:new[]{qqSlot}).Where(r=>area.IntersectsWith(r)).ToArray();
 int gap=Math.Max(4,(int)Math.Round(10*scale));
 Box slot=preferred;
 if(menuSource!=null||cards.Any(c=>c.IntersectsWith(preferred))){
 var target=menuSource!=null&&menuSource.w.IsVisible?Bounds(menuSource):preferred;
 slot=FindSlot(area,cards,target,width,height,gap,menuSlot);
 if(slot.IsEmpty)slot=FindSlot(area,cards,target,width,height,1,menuSlot);
 if(slot.IsEmpty)slot=FindSlot(area,cards,target,(int)(width*.80),height,1,menuSlot);
 if(slot.IsEmpty)slot=FindSlot(area,cards,target,(int)(width*.70),height,0,menuSlot);
 if(slot.IsEmpty||qa&&testTight&&!menuCompressed){
 int reserve=Math.Min(width,area.Width/3);
 double fit=(area.Width-reserve-2*gap)/(double)area.Width;
 bool onLeft=target.Left+target.Width/2>=area.Left+area.Width/2;
 int offset=onLeft?reserve+2*gap:0;
 foreach(var card in sequence.Where(c=>c.w.IsVisible)){
 var r=Bounds(card);if(!area.IntersectsWith(r))continue;
 int px=area.Left+offset+(int)((r.Left-area.Left)*fit);
 int py=area.Top+(int)((r.Top-area.Top)*fit);
 SetWindowPos(new WindowInteropHelper(card.w).Handle,IntPtr.Zero,px,py,Math.Max(1,(int)(r.Width*fit)),Math.Max(1,(int)(r.Height*fit)),0x14);}
 menuCompressed=true;
 slot=new Box(onLeft?area.Left+gap:area.Right-reserve-gap,Math.Max(area.Top+4,Math.Min(area.Bottom-height-4,target.Top)),reserve,height);
 }}
 double ratio=slot.Width/(double)width;
 shell.LayoutTransform=ratio==1?Transform.Identity:new ScaleTransform(ratio,ratio);
 menuSlot=slot;
 SetWindowPos(new WindowInteropHelper(fly).EnsureHandle(),new IntPtr(-1),slot.Left,slot.Top,slot.Width,slot.Height,0x10);}
 static Box FindSlot(Box area,Box[] cards,Box target,int width,int height,int gap,Box previous){
 area.Inflate(-4,-4);
 if(width>area.Width)return Box.Empty;
 var blocks=cards.Select(c=>Box.Inflate(c,gap,gap)).OrderBy(c=>c.Top).ToArray();
 var xs=new HashSet<int>{area.Left,area.Right-width,target.Left,target.Right-width,target.Left+(target.Width-width)/2};
 if(!previous.IsEmpty)xs.Add(previous.Left);
 foreach(var c in blocks){xs.Add(c.Left-width);xs.Add(c.Right);xs.Add(c.Left+gap);xs.Add(c.Right-width-gap);}
 Box best=Box.Empty;double score=double.MaxValue;
 foreach(int x in xs){
 if(x<area.Left||x+width>area.Right)continue;
 int start=area.Top;
 for(int i=0;i<=blocks.Length;i++){
 var c=i<blocks.Length?blocks[i]:new Box(x,area.Bottom,width,1);
 if(x>=c.Right||x+width<=c.Left)continue;
 int h=Math.Min(height,Math.Min(area.Bottom,c.Top)-start);
 if(h>=Math.Min(height,Math.Max(54,width/4))){
 int desired=previous.IsEmpty?target.Top:previous.Top;
 int y=Math.Max(start,Math.Min(desired,Math.Min(area.Bottom,c.Top)-h));
 int dx=Math.Max(0,Math.Max(target.Left-x-width,x-target.Right)),dy=Math.Max(0,Math.Max(target.Top-y-h,y-target.Bottom));
 double value=(height-h)*6.0+dx+dy+.08*(Math.Abs(y-target.Top)+Math.Abs(x-target.Left));
 if(!previous.IsEmpty)value+=2.0*(Math.Abs(previous.Left-x)+Math.Abs(previous.Top-y));
 if(value<score){score=value;best=new Box(x,y,width,h);}}
 start=Math.Max(start,c.Bottom);if(start>=area.Bottom)break;}}
 return best;}
  void Pick(int i){selected=i;for(int j=0;j<entries.Count;j++)entries[j].Background=i==j?B("#303339"):Brushes.Transparent;}
 void Line(){rows.Children.Add(new Border{Background=B("#303137"),Height=1,Margin=new Thickness(10,5,10,5)});}
 void Item(string text,string glyph,Action action,string hint="",bool arrow=false,bool on=false,bool danger=false){
 var c=new Canvas();var b=new Border{Height=33,Background=Brushes.Transparent,CornerRadius=new CornerRadius(9),Child=c,Cursor=Cursors.Hand};
 Brush color=danger?B("#FFA09A"):on?mint:B("#BDC2CA");
 Glyph(c,on?"\uE73E":glyph,11,9,15,color);
 Label(c,text,39,7,13,danger?color:white,hint!=""?112:arrow?153:180);
 if(hint!="")Label(c,hint,151,8,12,gray,arrow?47:65).TextAlignment=TextAlignment.Right;
 if(arrow)Glyph(c,"\uE76C",205,11,11,gray);
 int index=entries.Count;entries.Add(b);actions.Add(action);
 b.MouseEnter+=delegate{Pick(index);};b.MouseLeave+=delegate{if(selected==index)Pick(-1);};
 b.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;action();};rows.Children.Add(b);}
 Forms.ToolStripMenuItem Command(string name){return mainMenu.Items.OfType<Forms.ToolStripMenuItem>().First(x=>x.Text==name);}
 void RunCommand(string name){var item=Command(name);bool close=name=="退出灵动岛"||name=="自动定位设置"||name=="选择天气城市"||name=="选择监控外设"||(name=="刷新天气"&&cache.city==null&&!cache.automatic);if(close)Dismiss();item.PerformClick();if(fly!=null)Page(currentPage);}
 void Page(string page){
 currentPage=page;selected=-1;entries.Clear();actions.Clear();rows.Children.Clear();
 ((Commands)mainMenu).RefreshItems();
 if(page==""){
 var header=new Canvas{Height=40};rows.Children.Add(header);
 BitmapSource icon;using(var stream=typeof(Island).Assembly.GetManifestResourceStream("Island.ico")){var decoder=new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);icon=decoder.Frames.First(i=>i.PixelWidth==64);}
 Put(header,new Image{Width=26,Height=26,Source=icon},8,7);
 Label(header,"灵动岛",41,9,15,white,105,true);
 Label(header,gaming?"游戏模式":hidden?"已隐藏":"运行中",146,11,12,hidden?gray:mint,69).TextAlignment=TextAlignment.Right;
 Line();
 Item(hidden?"显示灵动岛":"隐藏灵动岛",hidden?"\uE7B3":"\uED1A",()=>RunCommand("显示或隐藏"));
 Item("自动游戏模式","\uE7FC",ToggleGame,autoGame?"已开启":"已关闭",false,autoGame);
 Item("专注计时","\uE916",()=>RunCommand("专注计时"),Active?TimeLeft:"");
 Item("滚动歌词","\uE8D6",()=>Page("滚动歌词"),lyricPrefs.enabled?"开启":"关闭",true);
 Item("卡片管理","\uECA5",()=>Page("展开卡片"),"",true);
 Line();
 Item("显示屏","\uE7F4",()=>Page("显示屏"),display==""?"主屏":"",true);
 Item("缩放比例","\uE8A3",()=>Page("岛的大小"),zoom+"%",true);
 Item("天气与位置","\uE753",()=>Page("天气与位置"),cache.city==null?"":cache.city.name,true);
 Item("外设电量","\uE7FC",()=>Page("外设电量"),visible.Count+" 台",true);
 Line();Item("退出灵动岛","\uE7E8",()=>RunCommand("退出灵动岛"),"",false,false,true);
 }else{
 Item(page=="展开卡片"?"卡片管理":page=="岛的大小"?"缩放比例":page,"\uE72B",()=>Page(""));Line();
 if(page=="滚动歌词")LyricMenu();
 else if(page=="天气与位置"){
 Item("自动定位设置","\uE707",()=>RunCommand("自动定位设置"));
 Item("选择天气城市","\uE774",()=>RunCommand("选择天气城市"));
 Item("刷新天气","\uE72C",()=>RunCommand("刷新天气"));}
 else if(page=="外设电量"){
 Item("选择监控外设","\uE713",()=>RunCommand("选择监控外设"));
 Item("刷新外设电量","\uE72C",()=>RunCommand("刷新外设电量"));}
 else{
 foreach(Forms.ToolStripMenuItem entry in Command(page).DropDownItems){
 var item=entry;Item(item.Text,"",()=>{double scroll=((ScrollViewer)shell.Child).VerticalOffset;item.PerformClick();Page(page);((ScrollViewer)shell.Child).ScrollToVerticalOffset(scroll);},"",false,item.Checked);}
 if(page=="展开卡片"){Line();Item("重置布局、大小和组合","\uE777",()=>RunCommand("重置布局、大小和组合"));}}
 }
 ((ScrollViewer)shell.Child).ScrollToTop();FitMenu();}
 async System.Threading.Tasks.Task TestMenu(){
 OpenMenu();anchor=new System.Drawing.Point(Target().WorkingArea.Right-2,Target().WorkingArea.Bottom-2);FitMenu();await System.Threading.Tasks.Task.Delay(200);RECT wr;GetWindowRect(new WindowInteropHelper(fly).Handle,out wr);var area=Target().WorkingArea;if(wr.right>area.Right||wr.bottom>area.Bottom||wr.left<area.Left||wr.top<area.Top)throw new Exception("bounds");if(entries.Count!=10)throw new Exception("menu");
 Pick(2);fly.UpdateLayout();var bmp=new RenderTargetBitmap(492,(int)Math.Ceiling(shell.ActualHeight*2),192,192,PixelFormats.Pbgra32);bmp.Render(shell);
 var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));using(var stream=File.Create("tray-menu.png"))png.Save(stream);
 foreach(var s in new[]{"滚动歌词","天气与位置","外设电量","展开卡片","岛的大小","显示屏"}){Page(s);if(entries.Count<2)throw new Exception(s);}var first=fly;Page("展开卡片");actions[1]();actions[1]();Page("岛的大小");actions[1]();actions[3]();if(fly!=first||zoom!=100)throw new Exception("menu continuity");Page("");actions[0]();if(!hidden||fly==null)throw new Exception("hide");actions[0]();if(hidden||fly==null||(GetWindowLong(new WindowInteropHelper(fly).Handle,-20)&0x08000000)==0)throw new Exception("show");
 Dismiss();}
}



