using System.Threading.Tasks;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using R=System.Drawing.Rectangle;
using P=System.Drawing.Point;
partial class Island{
 static readonly Brush rim=B("#42C2CAD5"),bright=B("#76D4DFEE"),joined=B("#62ADBFE0"),snapBrush=B("#A47BCBD9"),pinnedRim=B("#8275CFAD"),gripInk=B("#78B7BFCA");
 Float activeCard,snapCard;
 Dictionary<Float,R> origins=new Dictionary<Float,R>();
 bool resize,solo;
 double startScale;
 R Bounds(Float f){
 RECT r;GetWindowRect(new WindowInteropHelper(f.w).Handle,out r);return R.FromLTRB(r.left,r.top,r.right,r.bottom);}
 void Frame(Float f){
 if(f.key=="岛"||f.back==null)return;
 bool match=snapCard!=null&&(f==snapCard||f==activeCard);
 f.back.BorderBrush=match?snapBrush:f.w.IsMouseOver?bright:f.pos.pin?pinnedRim:!String.IsNullOrEmpty(f.pos.group)?joined:rim;
 f.back.BorderThickness=new Thickness(match?1.15:.85);
 }
 void Decorate(Float f){
 if(f.key=="岛")return;
 var c=f.back.Child as Canvas;
 if(c==null)return;
 var grip=new Border{Width=19,Height=19,Background=Brushes.Transparent,Cursor=Cursors.SizeNWSE,ToolTip="拖动缩放 · 双击恢复原大小"};
 var path=new System.Windows.Shapes.Path{Data=Geometry.Parse("M 6,14 L 14,6 M 11,14 L 14,11"),Stroke=gripInk,StrokeThickness=1.4,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
 grip.Child=path;Put(c,grip,f.back.Width-24,f.back.Height-23);
 grip.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;if(e.ClickCount==2){ScaleOne(f,1);return;}f.Begin(true);};
 f.back.ToolTip="拖动吸附组合 · 按住 Shift 单独拖动 · 单击空白固定或取消固定";
 Frame(f);}
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr BeginDeferWindowPos(int count);
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr DeferWindowPos(IntPtr batch,IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool EndDeferWindowPos(IntPtr batch);
 readonly Dictionary<Float,R> targets=new Dictionary<Float,R>();
 readonly Dictionary<Float,IntPtr> handles=new Dictionary<Float,IntPtr>();
 R moveArea,moveBox;
 int lastDx,lastDy;
 void BeginMove(Float f,bool sizing,bool single){
 activeCard=f;resize=sizing;solo=single;startScale=f.pos.scale;
 origins.Clear();origins[f]=Bounds(f);
 if(f.key=="岛"&&!sizing){
 foreach(var card in sequence)if(card!=f&&card.w.IsVisible)origins[card]=Bounds(card);}
 else if(!sizing&&!single&&!String.IsNullOrEmpty(f.pos.group))
 foreach(var a in sequence.Where(a=>a!=f&&a.w.IsVisible&&a.pos.group==f.pos.group))origins[a]=Bounds(a);
 moveArea=Target().WorkingArea;moveBox=origins[f];lastDx=lastDy=0;
 targets.Clear();handles.Clear();
 foreach(var item in origins){moveBox=R.Union(moveBox,item.Value);handles[item.Key]=new WindowInteropHelper(item.Key.w).Handle;
 if(item.Key.motion.active)EndMotion(item.Key,true);}
 if(f.key=="岛")moveBox=origins[f];
 shifted.Clear();
 if(f.key!="岛"){reservedBar=Bounds(sequence[0]);foreach(var t in sequence)if(t.key!="岛"&&t.w.IsVisible&&!origins.ContainsKey(t)){
 if(t.motion.active)EndMotion(t,true);targets[t]=Bounds(t);handles[t]=new WindowInteropHelper(t.w).Handle;}}
 }
 void Remember(Float f){
 var area=Target().WorkingArea;var r=Bounds(f);f.cx=r.Left+r.Width/2;f.cy=r.Top;
 if(f.key=="岛"){f.pos.edgeX=f.back==horizontalBar?0:r.Left==area.Left?-1:r.Right==area.Right?1:0;f.pos.edgeY=r.Top==area.Top?-1:r.Bottom==area.Bottom?1:0;}
 f.pos.x=(f.cx-area.Left)/(double)area.Width;f.pos.y=(f.cy-area.Top)/(double)area.Height;}
 void ScaleOne(Float f,double scale){
 var r=Bounds(f);f.pos.scale=Math.Min(2,Math.Max(.65,scale));f.cx=r.Left+(int)Math.Round(f.back.Width*factor*f.pos.scale)/2;f.cy=r.Top;
 Reflow(f);f.Locate();Remember(f);WritePlaces();}
 void MoveCard(int dx,int dy){
 var f=activeCard;if(f==null)return;
 var src=origins[f];var area=moveArea;
 if(resize){
 double oldScale=f.pos.scale;int oldCx=f.cx,oldCy=f.cy;
 double change=(dx*src.Width+dy*src.Height)/(double)(src.Width*src.Width+src.Height*src.Height);
 f.pos.scale=Math.Min(2,Math.Max(.65,startScale*(1+change)));
 f.cx=src.Left+(int)Math.Round(f.back.Width*factor*f.pos.scale)/2;f.cy=src.Top;Reflow(f);f.Locate();
 if(f.key!="岛"&&!AvoidCards(0,0,Bounds(f))){f.pos.scale=oldScale;f.cx=oldCx;f.cy=oldCy;Reflow(f);f.Locate();}return;}
 var before=snapCard;snapCard=null;
 if(!solo&&f.key!="岛"){
 int gap=(int)Math.Round(10*factor),tol=(int)Math.Round(13*factor),best=int.MaxValue,sx=0,sy=0;
 foreach(var item in origins){
 var rect=item.Value;rect.Offset(dx,dy);
 foreach(var candidate in targets){
 var target=candidate.Key;var other=candidate.Value;
 for(int i=0;i<4;i++){
 bool side=i<2;
 int near=i==0?other.Right+gap-rect.Left:i==1?other.Left-gap-rect.Right:i==2?other.Bottom+gap-rect.Top:other.Top-gap-rect.Bottom;
 if(Math.Abs(near)>tol)continue;
 int[] edges=side?new[]{other.Top-rect.Top,other.Bottom-rect.Bottom,(other.Top+other.Bottom-rect.Top-rect.Bottom)/2}:new[]{other.Left-rect.Left,other.Right-rect.Right,(other.Left+other.Right-rect.Left-rect.Right)/2};
 int align=edges.OrderBy(v=>Math.Abs(v)).First();
 int overlap=side?Math.Min(rect.Bottom,other.Bottom)-Math.Max(rect.Top,other.Top):Math.Min(rect.Right,other.Right)-Math.Max(rect.Left,other.Left);
 if(Math.Abs(align)>tol&&overlap<20*factor)continue;
 if(Math.Abs(align)>tol)align=0;
 int score=Math.Abs(near)*2+Math.Abs(align);
 if(score>=best)continue;
 int ax=side?near:align,ay=side?align:near;
 var test=moveBox;test.Offset(dx+ax,dy+ay);if(!area.Contains(test))continue;
 best=score;snapCard=target;sx=ax;sy=ay;
 }}}
 dx+=sx;dy+=sy;}
 int left=area.Left-moveBox.Left,right=area.Right-moveBox.Right,top=area.Top-moveBox.Top,bottom=area.Bottom-moveBox.Bottom;
 if(f.key=="岛"&&!solo){
 int reach=(int)Math.Round(16*factor);
 if(dx<=left+reach&&(left==0||dx<0||left+reach<0))dx=left;else if(dx>=right-reach&&(right==0||dx>0||right-reach>0))dx=right;
 if(dy<=top+reach&&(top==0||dy<0||top+reach<0))dy=top;else if(dy>=bottom-reach&&(bottom==0||dy>0||bottom-reach>0))dy=bottom;}
 dx=Math.Max(left,Math.Min(right,dx));dy=Math.Max(top,Math.Min(bottom,dy));
 if(f.key!="岛"&&!AvoidCards(dx,dy,R.Empty)){snapCard=before;return;}
 if(before!=snapCard){if(before!=null)Frame(before);if(snapCard!=null)Frame(snapCard);Frame(f);}
 if(dx==lastDx&&dy==lastDy)return;
 lastDx=dx;lastDy=dy;
 bool islandDrag=f.key=="岛";
 int iw=src.Width,ih=src.Height;int transition=2;
 if(islandDrag){
 int side=dx==left?-1:dx==right?1:0;
 if((f.back==horizontalBar)!=(side==0))transition=side;
 changingOrientation=transition!=2;
 Orient(f,side);
 double sc=Math.Min(factor*f.pos.scale,Math.Min((area.Width-6)/f.Width,(area.Height-6)/f.back.Height));
 iw=(int)Math.Round(f.Width*sc);ih=(int)Math.Round(f.back.Height*sc);
 f.cx=side<0?area.Left+iw/2:side>0?area.Right-iw+iw/2:Math.Max(area.Left+iw/2,Math.Min(area.Right-iw+iw/2,src.Left+dx+src.Width/2));
 f.cy=dy==top?area.Top:dy==bottom?area.Bottom-ih:Math.Max(area.Top,Math.Min(area.Bottom-ih,src.Top+dy+(src.Height-ih)/2));
 if(origins.Count>1)LayoutRows(area,f.cx,f.cy,iw,ih,side);}
 IntPtr batch=origins.Count>1?BeginDeferWindowPos(origins.Count):IntPtr.Zero;
 foreach(var pair in origins){
 var a=pair.Key;var r=pair.Value;
 if(!islandDrag||a!=f&&a.pos.x>=0){
 int tx=dx,ty=dy;
 if(islandDrag&&a!=f){
 var box=r;
 if(a.pos.group!=null)foreach(var other in origins)if(other.Key.pos.group==a.pos.group)box=R.Union(box,other.Value);
 tx=Math.Max(area.Left-box.Left,Math.Min(area.Right-box.Right,dx));
 ty=Math.Max(area.Top-box.Top,Math.Min(area.Bottom-box.Bottom,dy));}
 a.cx=r.Left+tx+r.Width/2;a.cy=r.Top+ty;}
 bool bar=islandDrag&&a==f;
 if(batch!=IntPtr.Zero)batch=DeferWindowPos(batch,handles[a],IntPtr.Zero,a.cx-(bar?iw:r.Width)/2,a.cy,iw,ih,bar?0x214u:0x215u);}
 if(batch==IntPtr.Zero||!EndDeferWindowPos(batch))
 foreach(var pair in origins){bool bar=islandDrag&&pair.Key==f;SetWindowPos(handles[pair.Key],IntPtr.Zero,pair.Key.cx-(bar?iw:pair.Value.Width)/2,pair.Key.cy,iw,ih,bar?0x214:0x215);}
 PlaceQQ();
 if(transition!=2){try{StartMorph(f,transition);}finally{changingOrientation=false;}}}
  void FinishMove(bool commit){
 var f=activeCard;if(f==null)return;
 if(commit){
 foreach(var card in shifted.Keys)Remember(card);
 if(solo&&!resize)f.pos.group=null;
 if(snapCard!=null){
 string old=f.pos.group;string group=snapCard.pos.group??Guid.NewGuid().ToString("N");
 if(old!=null)foreach(var p in places.Values.Where(p=>p.group==old))p.group=group;
 snapCard.pos.group=group;Remember(snapCard);foreach(var a in origins.Keys)a.pos.group=group;}
 foreach(var a in origins.Keys)if(f.key!="岛"||a==f||a.pos.x>=0)Remember(a);
 foreach(var p in places.Values.Where(p=>p.group!=null).GroupBy(p=>p.group).Where(g=>g.Count()==1).ToList())p.First().group=null;
 WritePlaces();}
 else {f.pos.scale=startScale;if(resize)Reflow(f);}
 shifted.Clear();snapCard=null;activeCard=null;origins.Clear();targets.Clear();handles.Clear();foreach(var a in sequence)Frame(a);Position();}
 async System.Threading.Tasks.Task TestEdit(){
 var island=sequence[0];var work=Target().WorkingArea;
 BeginMove(island,false,false);
 for(int step=1;step<=12;step++){
 MoveCard(step*3,step*2);
 foreach(var card in sequence.Where(t=>t.w.IsVisible)){
 var prior=origins[card];prior.Offset(step*3,step*2);
 if(Bounds(card)!=prior)throw new Exception("live drag "+card.key+" "+step+" "+Bounds(card)+" expected "+prior);}}
 FinishMove(true);
 if(SystemParameters.ClientAreaAnimation){
 BeginMove(island,false,false);var anchorRect=Bounds(island);
 int edgeDx=work.Right-anchorRect.Right,edgeDy=work.Top-anchorRect.Top;
 MoveCard(edgeDx,edgeDy);TestMorphPixels();await Task.Delay(85);
 double halfway=morphValue;
 if(morphOwner==null||halfway<=0||halfway>=1)throw new Exception("partial morph");
 MoveCard(0,edgeDy);
 if(Math.Abs(morphFrom-halfway)>.001)throw new Exception("morph discontinuity "+halfway+" "+morphFrom+" "+morphValue);
 FinishMove(true);await CheckMorph(island);}
 for(int i=0;i<4;i++){
 var start=Bounds(island);BeginMove(island,false,false);
 MoveCard(i==0?work.Left-start.Left+2:i==1?work.Right-start.Right-2:work.Left+(work.Width-start.Width)/2-start.Left,i==2?work.Top-start.Top+2:i==3?work.Bottom-start.Bottom-2:work.Top+work.Height/2-start.Top);
 var live=origins.Keys.ToDictionary(t=>t,t=>Bounds(t));
 FinishMove(true);foreach(var item in live)if(Bounds(item.Key)!=item.Value)throw new Exception("release jump "+item.Key.key+" "+i);
 var moved=Bounds(island);if((i<2)!=(moved.Height>moved.Width))throw new Exception("orientation");
 if(i<3)await CheckMorph(island);
 SetQQTotal("2");
 if(!qqBubble.IsVisible||!work.Contains(qqSlot)||sequence.Any(t=>t.w.IsVisible&&qqSlot.IntersectsWith(Bounds(t))))throw new Exception("qq edge "+i);
 OpenMenu(island);
 foreach(string testPage in new[]{"","展开卡片","天气与位置","外设电量","岛的大小","显示屏"}){
 Page(testPage);await Task.Delay(24);
 RECT menuRect;GetWindowRect(new WindowInteropHelper(fly).Handle,out menuRect);
 var box=R.FromLTRB(menuRect.left,menuRect.top,menuRect.right,menuRect.bottom);
 if(qqSlot.IntersectsWith(box)||!work.Contains(box)||sequence.Any(card=>card.w.IsVisible&&box.IntersectsWith(Bounds(card))))throw new Exception("overlap "+i+" "+testPage+" "+box);
 System.IO.File.AppendAllText("motion-test.txt"," "+i+"-"+testPage+" OK");}
 Dismiss();SetQQTotal("0");
 if(i==0){
 testTight=true;OpenMenu(island);await Task.Delay(50);
 if(!menuCompressed||sequence.Any(t=>t.w.IsVisible&&menuSlot.IntersectsWith(Bounds(t))))throw new Exception("crowded");
 Dismiss();testTight=false;
 foreach(var item in live)if(Bounds(item.Key)!=item.Value)throw new Exception("restore "+item.Key.key);}
 Expand(false);await Settle();OpenMenu(island);await Task.Delay(35);
 RECT wr;GetWindowRect(new WindowInteropHelper(fly).Handle,out wr);
 var compactBox=R.FromLTRB(wr.left,wr.top,wr.right,wr.bottom);
 if(!work.Contains(compactBox)||compactBox.IntersectsWith(Bounds(island)))throw new Exception("collapsed menu "+i);
 Dismiss();Expand(true);await Settle();
 if(i==0){await Task.Delay(80);Capture("side-bar","岛");
 ShowAlert("微信");await Task.Delay(95);
 var sidePanel=(Canvas)verticalBar.Child;var sideLayer=sidePanel.Children[sidePanel.Children.Count-1];
 if(SystemParameters.ClientAreaAnimation&&(sideLayer.Opacity<=0||sideLayer.Opacity>=1))throw new Exception("side fade");
 if(SystemParameters.ClientAreaAnimation&&((TranslateTransform)((Canvas)sideLayer).Children[0].RenderTransform).Y>=0)throw new Exception("side direction");
 await Task.Delay(300);Capture("side-alert","岛");EndAlert();await Task.Delay(330);
 if(sidePanel.Children.Contains(sideLayer))throw new Exception("side exit");
 BeginMove(island,false,false);MoveCard(4,28);
 if(island.back!=verticalBar)throw new Exception("side slide");
 MoveCard((int)(40*factor),28);var detached=Bounds(island);FinishMove(true);
 await CheckMorph(island);
 if(Bounds(island)!=detached||island.back!=horizontalBar)throw new Exception("detach side");}
 if(i==0&&moved.Left!=work.Left||i==1&&moved.Right!=work.Right||i==2&&moved.Top!=work.Top||i==3&&moved.Bottom!=work.Bottom)throw new Exception("edge "+i);}
 island.pos.x=-1;island.pos.edgeX=island.pos.edgeY=0;Position();
 var cpu=floats["CPU"];var ram=floats["内存"];var r=Bounds(cpu);var b=Bounds(ram);
 BeginMove(cpu,false,false);MoveCard(b.Left-r.Right-(int)Math.Round(factor*10),0);if(snapCard!=ram)throw new Exception("snap");FinishMove(true);
 if(cpu.pos.group==null||cpu.pos.group!=ram.pos.group)throw new Exception("join");
 Expand(false);await Settle();Expand(true);
 if(SystemParameters.ClientAreaAnimation){
 if(!cpu.motion.grouped||cpu.motion.start!=ram.motion.start)throw new Exception("group timing");
 await Task.Delay(72);
 if(cpu.motion.slide.Y!=ram.motion.slide.Y||cpu.view.Opacity!=ram.view.Opacity)throw new Exception("group alignment");
 await Settle();
 System.IO.File.AppendAllText("motion-test.txt"," groupMs="+(lastFrame-expandStart).ToString("F1")+" groupMaxIntervalMs="+worst.ToString("F1"));
 }
 b=Bounds(ram);BeginMove(cpu,false,false);var sw=System.Diagnostics.Stopwatch.StartNew();
 for(int i=0;i<120;i++)MoveCard(i%60,20);
 sw.Stop();MoveCard(46,33);
 if(Bounds(cpu).X-origins[cpu].X!=Bounds(ram).X-origins[ram].X||Bounds(cpu).Y-origins[cpu].Y!=Bounds(ram).Y-origins[ram].Y)throw new Exception("drag drift");
 System.IO.File.AppendAllText("motion-test.txt"," drag120Ms="+sw.Elapsed.TotalMilliseconds.ToString("F2"));FinishMove(true);
 if(Bounds(ram).X==b.X)throw new Exception("group motion");
 BeginMove(cpu,false,true);MoveCard(-30,10);FinishMove(true);if(cpu.pos.group!=null)throw new Exception("detach");
 r=Bounds(cpu);BeginMove(cpu,true,false);MoveCard(55,30);FinishMove(true);if(Bounds(cpu).Width<=r.Width)throw new Exception("size");
 var copy=serializer.Deserialize<Dictionary<string,Place>>(serializer.Serialize(places));if(copy["CPU"].scale<=1)throw new Exception("save scale");
 ScaleOne(cpu,1);places.Clear();Draw();TestAvoid(floats["CPU"],floats["内存"]);places.Clear();Draw();}
}



