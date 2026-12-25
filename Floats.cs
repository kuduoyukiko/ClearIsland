using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using System.Collections.Generic;
using Forms=System.Windows.Forms;
using P=System.Drawing.Point;
partial class Island{
 public class Place{public double x,y;public int edgeX,edgeY;public double scale=1;public string group;public bool hide,pin;}
 Dictionary<string,Place> places=new Dictionary<string,Place>();
 Dictionary<string,Float> floats=new Dictionary<string,Float>();
 List<Float> sequence=new List<Float>();
 string posFile{get{return Path.Combine(Path.GetDirectoryName(settings),"modules.json");}}
 void WritePlaces(){if(qa)return;try{Directory.CreateDirectory(Path.GetDirectoryName(posFile));File.WriteAllText(posFile,serializer.Serialize(places));}catch{}}
 void ReadPlaces(){if(qa)return;try{places=serializer.Deserialize<Dictionary<string,Place>>(File.ReadAllText(posFile))??places;}catch{}}
 Forms.ContextMenuStrip mainMenu;
 class Float{
 public readonly MotionState motion=new MotionState();public Window w;public Island app;public string key,label;public Border back;public Canvas body,host;public Action refresh;public Viewbox view=new Viewbox();
 public int cx,cy;public bool moving,pressed;public Place pos;P start;int oldx,oldy;DispatcherTimer wait=new DispatcherTimer();
 public Float(Island a,string id){
 app=a;key=id;w=new Window{Title="灵动岛 · "+id,AllowsTransparency=true,Background=Brushes.Transparent,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowActivated=false,ShowInTaskbar=false,Topmost=true,Width=1,Height=1,Content=view,Left=0,Top=0,Language=System.Windows.Markup.XmlLanguage.GetLanguage("zh-CN")};
 w.SourceInitialized+=delegate{var h=new WindowInteropHelper(w).Handle;SetWindowLong(h,-20,GetWindowLong(h,-20)|0x08000080);};
 w.MouseEnter+=delegate{app.Frame(this);if(app.qa)return;app.leave.Stop();if(key=="岛"&&!app.opened)app.StartHover();else if(motion.active&&!motion.show)app.Expand(true);};
 w.MouseLeave+=delegate{app.Frame(this);if(app.qa)return;app.hover.Stop();app.leave.Stop();app.leave.Interval=TimeSpan.FromMilliseconds(380);app.leave.Start();};
 w.PreviewMouseWheel+=(s,e)=>{if(key!="岛"&&(Keyboard.Modifiers&ModifierKeys.Control)!=0){app.ScaleOne(this,pos.scale+Math.Sign(e.Delta)*.1);e.Handled=true;return;}if(key=="岛"&&app.visible.Count>3){app.page=(app.page+1)%((app.visible.Count+2)/3);app.Draw();e.Handled=true;}};
 w.MouseLeftButtonDown+=(s,e)=>{if(!app.dragging)Begin(false);};
 w.MouseMove+=delegate{if(!pressed)return;var cur=Forms.Cursor.Position;int dx=cur.X-start.X,dy=cur.Y-start.Y;if(Math.Abs(dx)+Math.Abs(dy)>4)moving=true;if(moving)app.MoveCard(dx,dy);};
 w.MouseLeftButtonUp+=delegate{if(!pressed)return;pressed=false;bool changed=moving,handle=app.resize;app.FinishMove(changed);w.ReleaseMouseCapture();moving=false;
 if(!changed&&!handle){if(key=="岛"){app.locked=!app.locked;app.Expand(app.locked);}else{pos.pin=!pos.pin;app.Frame(this);app.WritePlaces();}}
 app.Position();};
 w.LostMouseCapture+=delegate{if(pressed){pressed=false;app.FinishMove(false);}moving=false;};
 w.MouseRightButtonUp+=delegate{app.OpenMenu(this);};
 }
 public void Begin(bool sizing){if(motion.active)app.EndMotion(this,true);app.hover.Stop();start=Forms.Cursor.Position;pressed=true;moving=false;app.BeginMove(this,sizing,(Keyboard.Modifiers&ModifierKeys.Shift)!=0);w.CaptureMouse();} public double Width{get{return back.Width;}}
 public void Render(){if(pressed)return;if(view.Child!=back)view.Child=back;Locate();} public void Locate(){if(view.Child==null)return;var b=(Border)view.Child;var area=app.Target().WorkingArea;
 double sc=Math.Min(app.factor*pos.scale,Math.Min((area.Width-6)/b.Width,(area.Height-6)/b.Height));
 int width=(int)Math.Round(b.Width*sc),height=(int)Math.Round(b.Height*sc);
 int left=Math.Max(area.Left,Math.Min(area.Right-width,cx-width/2)),top=Math.Max(area.Top,Math.Min(area.Bottom-height,cy));
 var h=new WindowInteropHelper(w).EnsureHandle();RECT r;
 if(!GetWindowRect(h,out r)||r.left!=left||r.top!=top||r.right-r.left!=width||r.bottom-r.top!=height)
 SetWindowPos(h,IntPtr.Zero,left,top,width,height,0x14);}
 public void Close(){wait.Stop();w.Close();}
 }
 double factor=1;bool ready;
 List<List<Float>> layoutRows;
 int rowLimit;
 void LayoutRows(System.Drawing.Rectangle b,int center,int top,int iw,int ih,int side){
 var rows=layoutRows;
 int first=top+ih+(int)(10*factor);
 int limit=rowLimit;
 bool lateral=side!=0&&rows.All(row=>iw+(row.Sum(f=>f.Width)+row.Count*12)*factor<=b.Width);
 if(lateral)first=Math.Max(b.Top,Math.Min(b.Bottom-limit,top+(ih-limit)/2));
 else if(first+limit>b.Bottom)first=Math.Max(b.Top,top-limit);
 foreach(var row in rows){
 double width=(row.Sum(f=>f.Width)+(row.Count-1)*12)*factor;
 double left=Math.Max(b.Left,Math.Min(b.Right-width,center-width/2));
 if(lateral)left=side<0?b.Left+iw+12*factor:b.Right-iw-12*factor-width;
 foreach(var f in row){if(!f.pressed){f.cx=(int)(left+f.Width*factor/2);f.cy=first;}left+=(f.Width+12)*factor;}
 first+=(int)((row.Max(f=>f.back.Height)+10)*factor);}
 }
 void Position(){
 if(activeCard!=null||!ready||sequence.Count==0)return;
 var b=Target().WorkingArea;uint dpi=96,y;
 try{if(GetDpiForMonitor(MonitorFromPoint(new P(b.Left+b.Width/2,b.Top+b.Height/2),2),0,out dpi,out y)!=0)dpi=96;}catch{dpi=96;}
 double preferred=dpi/96.0*zoom/100;
 bool small=b.Width-12<(640+58*Math.Min(visible.Count,3))*preferred;
 if(narrow!=small){narrow=small;Draw();return;}
 bool hide=hidden||gaming;wasHidden=hide;
 var island=sequence[0];Orient(island,island.pos.x>=0?island.pos.edgeX:0);double max=narrow?310:632;
 var rows=new List<List<Float>>();double sum=0;
 foreach(var f in sequence.Skip(1).Where(a=>!a.pos.hide)){
 if(rows.Count==0||sum+f.Width>max){rows.Add(new List<Float>());sum=0;}
 rows.Last().Add(f);sum+=f.Width+12;}
 double total=rows.Sum(row=>row.Max(f=>f.back.Height)+10)+horizontalBar.Height+16;
 factor=Math.Min(preferred,Math.Min((b.Width-10)/horizontalBar.Width,(b.Height-8)/total));
 int center=b.Left+b.Width/2,top=b.Top+(int)(8*factor);
 if(island.pos.x>=0){center=b.Left+(int)Math.Round(island.pos.x*b.Width);top=b.Top+(int)Math.Round(island.pos.y*b.Height);}
 int iw=(int)Math.Round(island.Width*factor*island.pos.scale),ih=(int)Math.Round(island.back.Height*factor*island.pos.scale);
 int side=island.pos.x>=0?island.pos.edgeX:0;
 if(side!=0)center=side<0?b.Left+iw/2:b.Right-iw+iw/2;
 if(island.pos.x>=0&&island.pos.edgeY!=0)top=island.pos.edgeY<0?b.Top:b.Bottom-ih;
 if(!island.pressed){island.cx=center;island.cy=top;}
 layoutRows=rows;rowLimit=(int)((total-horizontalBar.Height-16)*factor);
 LayoutRows(b,center,top,iw,ih,side);
 foreach(var f in sequence){
 if(hide||f!=island&&(f.pos.hide||!opened&&!f.pos.pin)){Display(f,false,hide||f.pos.hide,0);continue;}
 if(f!=island&&f.pos.x>=0&&!f.pressed){f.cx=b.Left+(int)Math.Round(b.Width*f.pos.x);f.cy=b.Top+(int)Math.Round(b.Height*f.pos.y);}
 if(f!=island&&!f.w.IsVisible){UpdateDetail(f.key);if(f.refresh!=null)f.refresh();}
 f.Render();Display(f,true,f.pos.pin,Math.Abs(f.cy-island.cy)/(int)Math.Max(1,100*factor));}
 PlaceQQ();
 if(fly!=null&&rows!=null&&shell!=null&&menuActive)FitMenu();
 }
 void Module(string id,Border large,string label=null){
 Float f;if(!floats.TryGetValue(id,out f)){f=new Float(this,id);floats.Add(id,f);}
 Place p;if(!places.TryGetValue(id,out p)){p=new Place{x=-1};places[id]=p;}if(p.scale<.65||p.scale>2)p.scale=1;f.pos=p;f.label=label??id;if(!f.w.IsVisible&&f.view.Child!=null)f.view.Child=null;f.back=large;sequence.Add(f);
 if(id!="岛"){f.body=(Canvas)large.Child;large.Child=null;var outer=new Canvas();large.Child=outer;f.host=Put(outer,new Canvas(),0,0);Reflow(f);}Decorate(f);}
 void InitFloats(Forms.ContextMenuStrip menu){mainMenu=menu;ReadPlaces();
 var mods=new Forms.ToolStripMenuItem("展开卡片");menu.Items.Add(mods);
 menu.Opening+=delegate{mods.DropDownItems.Clear();foreach(var item in sequence.Skip(1)){var f=item;var t=new Forms.ToolStripMenuItem(f.label){Checked=!f.pos.hide};t.Click+=delegate{f.pos.hide=!f.pos.hide;WritePlaces();Position();};mods.DropDownItems.Add(t);}};
 menu.Items.Add("重置布局、大小和组合",null,delegate{places.Clear();WritePlaces();Draw();});
 hover.Interval=TimeSpan.FromMilliseconds(145);hover.Tick+=delegate{hover.Stop();if(!sequence[0].pressed)Expand(true);};
 leave.Interval=TimeSpan.FromMilliseconds(380);leave.Tick+=delegate{if(!locked&&!menuActive&&!dragging&&!sequence.Any(f=>f.w.IsMouseOver||f.pressed)){leave.Stop();Expand(false);}};
 Loaded+=delegate{ready=true;WatchGames();if(session!=null)LoadLyrics(true);Position();RefreshUnread(IntPtr.Zero);};
 Closing+=delegate{ready=false;StopGameWatch();if(qqBubble!=null)qqBubble.Close();StopMorph();if(morphWindow!=null)morphWindow.Close();StopFrames();foreach(var f in sequence.ToArray())f.Close();};
 }
 bool ShouldRefresh(){return DateTime.Now.AddSeconds(45)>=refreshAt;} void Expand(bool state){if(gaming)return;if(state)expandStart=motionTime.Elapsed.TotalMilliseconds;opened=state;openingBatch=state;changingBatch=true;batchStart=motionTime.Elapsed.TotalMilliseconds;try{Position();}finally{openingBatch=changingBatch=false;}if(state&&!qa){if(ShouldRefresh())RefreshDevices();leave.Start();}}
}







