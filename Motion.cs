using System;
using System.Diagnostics;
using System.Windows.Controls;
using System.Windows.Interop;
using Box=System.Drawing.Rectangle;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using System.Linq;
using System.Threading.Tasks;
partial class Island{
 Window morphWindow;
 Canvas morphCanvas,morphStage;
 TextBlock morphClock;
 Box stageRect;
 Border morphBody,morphWide,morphTall;
 Float morphOwner;
 double lastMorphPaint,morphFrom,morphValue,morphStart,morphTo,morphDuration;
 int morphFrames,morphEdge;bool changingOrientation;
 void StopMorph(){
 if(morphOwner==null)return;
 CompositionTarget.Rendering-=MorphFrame;
 morphOwner.view.Opacity=1;morphOwner=null;
 morphWide.Background=morphTall.Background=null;
 morphWindow.Hide();}
 void PrepareMorph(){
 if(morphWindow!=null)return;
 morphStage=new Canvas{ClipToBounds=true};
 morphCanvas=new Canvas();morphStage.Children.Add(morphCanvas);
 morphBody=new Border{Background=B("#FA090A0C"),BorderBrush=B("#45FFFFFF"),BorderThickness=new Thickness(1)};
 morphWide=new Border();morphTall=new Border();
 morphCanvas.Children.Add(morphBody);morphCanvas.Children.Add(morphWide);morphCanvas.Children.Add(morphTall);
 morphClock=Label(morphCanvas,"",0,0,15,white,70,true);morphClock.TextAlignment=TextAlignment.Center;
 morphWindow=new Window{WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,Topmost=true,ShowActivated=false,ShowInTaskbar=false,Focusable=false,IsHitTestVisible=false,ResizeMode=ResizeMode.NoResize,Width=1,Height=1,Left=0,Top=0,Content=new Viewbox{Stretch=Stretch.Fill,Child=morphStage}};
 var h=new WindowInteropHelper(morphWindow).EnsureHandle();
 SetWindowLong(h,-20,GetWindowLong(h,-20)|0x080000A0);}
 void StartMorph(Float f,int edge){
 if(!SystemParameters.ClientAreaAnimation||!f.w.IsVisible)return;
 PrepareMorph();
 if(morphOwner==null){
 if(edge==0)morphEdge=origins[f].Left<moveArea.Left+moveArea.Width/2?-1:1;
 stageRect=Box.Empty;morphClock.Text=timeLabel.Text;
 morphOwner=f;morphValue=edge==0?1:0;
 morphWide.Background=new VisualBrush(horizontalBar.Child as Visual){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,horizontalBar.Width,horizontalBar.Height)};
 morphTall.Background=new VisualBrush(verticalBar.Child as Visual){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,verticalBar.Width,verticalBar.Height)};
 CompositionTarget.Rendering+=MorphFrame;}
 morphFrom=morphValue;morphTo=edge==0?0:1;morphFrames=0;
 if(edge!=0)morphEdge=edge;
 morphDuration=265*Math.Max(.35,Math.Abs(morphFrom-morphTo));
 morphStart=lastMorphPaint=motionTime.Elapsed.TotalMilliseconds;
 PaintMorph();if(!morphWindow.IsVisible)morphWindow.Show();f.view.Opacity=0;}
 void MorphFrame(object sender,EventArgs args){
 if(morphOwner==null||changingOrientation)return;
 double t=(motionTime.Elapsed.TotalMilliseconds-morphStart)/morphDuration;
 if(t>=1||!morphOwner.w.IsVisible||morphOwner.back!=(morphTo==1?verticalBar:horizontalBar)){StopMorph();return;}
 double now=motionTime.Elapsed.TotalMilliseconds;
 if(now-lastMorphPaint<5.5)return;
 lastMorphPaint=now;morphFrames++;
 double p=t*t*(3-2*t);
 morphValue=morphFrom+(morphTo-morphFrom)*p;
 PaintMorph();}
 void PaintMorph(){
 var r=Bounds(morphOwner);double u=morphValue;
 double sc=factor*morphOwner.pos.scale;
 int wide=(int)Math.Round(horizontalBar.Width*sc),tall=(int)Math.Round(verticalBar.Height*sc);
 int w=(int)Math.Round(wide+(verticalBar.Width*sc-wide)*(1-Math.Pow(1-u,2)));
 int h=(int)Math.Round(horizontalBar.Height*sc+(tall-horizontalBar.Height*sc)*u*u);
 int x=morphEdge<0?r.Left:r.Right-w;
 int y=r.Top==moveArea.Top?r.Top:r.Bottom==moveArea.Bottom?r.Bottom-h:r.Top+(r.Height-h)/2;
 x=Math.Max(moveArea.Left,Math.Min(moveArea.Right-w,x));
 y=Math.Max(moveArea.Top,Math.Min(moveArea.Bottom-h,y));
 int stageX=morphEdge<0?r.Left:r.Right-wide;
 int stageY=r.Top==moveArea.Top?r.Top:r.Bottom==moveArea.Bottom?r.Bottom-tall:r.Top+(r.Height-tall)/2;
 stageX=Math.Max(moveArea.Left,Math.Min(moveArea.Right-wide,stageX));
 stageY=Math.Max(moveArea.Top,Math.Min(moveArea.Bottom-tall,stageY));
 var next=new Box(stageX,stageY,wide,tall);
 if(stageRect!=next){
 morphStage.Width=wide;morphStage.Height=tall;
 SetWindowPos(new WindowInteropHelper(morphWindow).Handle,IntPtr.Zero,stageX,stageY,wide,tall,0x14);
 stageRect=next;}
 Canvas.SetLeft(morphCanvas,x-stageX);Canvas.SetTop(morphCanvas,y-stageY);
 morphCanvas.Width=morphBody.Width=w;morphCanvas.Height=morphBody.Height=h;
 double radius=Math.Min(w,h)*.5;
 morphCanvas.Clip=new RectangleGeometry(new Rect(0,0,w,h),radius,radius);
 morphBody.CornerRadius=new CornerRadius(radius);
 morphWide.Width=wide;morphWide.Height=horizontalBar.Height*sc;
 morphTall.Width=verticalBar.Width*sc;morphTall.Height=tall;
 Canvas.SetLeft(morphWide,morphEdge<0?0:w-wide);Canvas.SetTop(morphWide,(h-morphWide.Height)/2);
 Canvas.SetLeft(morphTall,(w-morphTall.Width)/2);Canvas.SetTop(morphTall,(h-tall)/2);
 morphWide.Opacity=1-Fade(.12,.40,u);morphTall.Opacity=Fade(.59,.89,u);
 morphClock.FontSize=15*sc;morphClock.Width=70*sc;
 Canvas.SetLeft(morphClock,(w-morphClock.Width)/2);Canvas.SetTop(morphClock,(h-21*sc)/2);
 morphClock.Opacity=1-morphWide.Opacity-morphTall.Opacity;}
 static double Fade(double lo,double hi,double u){double z=Math.Min(1,Math.Max(0,(u-lo)/(hi-lo)));return z*z*(3-2*z);}
  void TestMorphPixels(){
 double saved=morphValue;
 for(int i=0;i<=10;i++){
 morphValue=i/10.0;PaintMorph();
 morphStage.Measure(new Size(morphStage.Width,morphStage.Height));
 morphStage.Arrange(new Rect(0,0,morphStage.Width,morphStage.Height));
 int width=(int)morphStage.Width,height=(int)morphStage.Height;
 var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
 bmp.Render(morphStage);
 byte[] pixels=new byte[width*height*4];bmp.CopyPixels(pixels,width*4,0);
 int lit=0;for(int p=0;p<pixels.Length;p+=4)if(pixels[p]>110||pixels[p+1]>110||pixels[p+2]>110)lit++;
 if(lit<10)throw new Exception("empty frame "+i+" lit "+lit);
 if(i==5){var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));using(var file=System.IO.File.Create("morph-mid.png"))png.Save(file);}
 }
 morphValue=saved;PaintMorph();morphStart=lastMorphPaint=motionTime.Elapsed.TotalMilliseconds;}
 async Task CheckMorph(Float f){
 if(!SystemParameters.ClientAreaAnimation)return;
 if(morphOwner!=f)throw new Exception("missing morph");
 for(int i=0;i<50&&morphOwner!=null;i++)await Task.Delay(15);
 if(morphOwner!=null||morphFrames<2||morphWindow.IsVisible||f.view.Opacity!=1)throw new Exception("morph cleanup");
 System.IO.File.AppendAllText("motion-test.txt"," morphFrames="+morphFrames);}
 sealed class MotionState{
 public readonly ScaleTransform scale=new ScaleTransform();
 public double value,from,start,duration;
 public readonly TranslateTransform slide=new TranslateTransform();
 public bool active,show,grouped;
 }
 readonly Stopwatch motionTime=Stopwatch.StartNew();
 bool rendering,stepping,openingBatch,changingBatch;
 double batchStart;
 int frames;
 double frameStart,lastFrame,worst,expandStart;
 void PrepareCards(){
 if(gaming||!ready||opened||rendering||activeCard!=null||!SystemParameters.ClientAreaAnimation)return;
 foreach(var f in sequence.Skip(1)){
 if(f.pos.hide||f.w.IsVisible||f.pos.pin||f.view.Child==f.back)continue;
 f.view.Opacity=0;f.Render();f.view.Measure(new Size(f.Width,f.back.Height));f.view.Arrange(new Rect(0,0,f.Width,f.back.Height));
 Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(PrepareCards));break;
 }}
 void StartHover(){
 if(rendering&&!opened){hover.Stop();Expand(true);return;}
 hover.Start();Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(PrepareCards));}
 void SetProgress(Float f,double value){
 var m=f.motion;m.value=value;
 double scale=1-.064*(1-value);
 if(m.grouped)m.slide.Y=5*(value-1);
 else {m.scale.ScaleX=scale;m.scale.ScaleY=scale;}
 f.view.Opacity=Math.Min(1,value*1.22);
 }
 void EndMotion(Float f,bool show){
 var m=f.motion;m.active=false;m.show=show;m.value=show?1:0;
 f.view.RenderTransform=Transform.Identity;f.view.Opacity=show?1:0;f.view.CacheMode=null;
 if(!show&&f.w.IsVisible)f.w.Hide();}
 void Display(Float f,bool show,bool instant,int rank){
 if(f.key=="岛"){if(show&&!f.w.IsVisible){f.w.Show();f.Locate();}else if(!show&&f.w.IsVisible)f.w.Hide();return;}
 var m=f.motion;
 if(instant||!SystemParameters.ClientAreaAnimation||f.pressed){
 if(m.active||f.w.IsVisible!=show)EndMotion(f,show);
 if(show&&!f.w.IsVisible){f.w.Show();f.Locate();}return;}
 if(m.active&&m.show==show||!m.active&&f.w.IsVisible==show)return;
 bool reverse=m.active;
 m.show=show;m.from=m.value;
 if(Math.Abs((show?1:0)-m.value)<.001&&!show){EndMotion(f,false);return;}
 m.duration=(show?224:146)*(reverse?Math.Max(.45,Math.Sqrt(show?1-m.value:m.value)):1);
 m.grouped=!String.IsNullOrEmpty(f.pos.group);
 m.start=m.grouped?(changingBatch?batchStart:motionTime.Elapsed.TotalMilliseconds):(openingBatch&&show&&!reverse?expandStart:motionTime.Elapsed.TotalMilliseconds)+(show&&!reverse?Math.Min(3,rank)*13:0);
 var island=sequence[0];
 f.view.RenderTransformOrigin=new Point(.5+Math.Max(-.22,Math.Min(.22,(island.cx-f.cx)/(1600*factor))),f.cy>=island.cy?0:1);
 f.view.RenderTransform=m.grouped?(Transform)m.slide:m.scale;
 if(f.view.CacheMode==null)f.view.CacheMode=new BitmapCache{SnapsToDevicePixels=true};
 SetProgress(f,m.from);m.active=true;
 if(!f.w.IsVisible){f.w.Show();f.Locate();}
 if(!rendering){
 rendering=true;frames=0;frameStart=lastFrame=motionTime.Elapsed.TotalMilliseconds;worst=0;
 CompositionTarget.Rendering+=NextFrame;
 }}
 void StopFrames(){if(rendering){CompositionTarget.Rendering-=NextFrame;rendering=false;}}
 void NextFrame(object sender,EventArgs args){
 if(stepping)return;stepping=true;
 try{
 double now=motionTime.Elapsed.TotalMilliseconds;
 if(now-lastFrame<.25)return;
 worst=Math.Max(worst,now-lastFrame);lastFrame=now;frames++;
 bool more=false;
 foreach(var f in sequence){
 var m=f.motion;if(!m.active)continue;
 double t=(now-m.start)/m.duration;
 if(t>=1){EndMotion(f,m.show);continue;}
 more=true;if(t<=0)continue;
 double p=m.show?1-Math.Pow(1-t,3.6):t*t*(3-2*t);
 SetProgress(f,m.from+((m.show?1:0)-m.from)*p);
 }
 if(!more)StopFrames();
 }finally{stepping=false;}}
 async Task Settle(){for(int i=0;i<60&&rendering;i++)await Task.Delay(16);if(rendering)throw new Exception("animation did not stop");}
 async Task TestMotion(){
 await Settle();
 string log="wallMs="+(lastFrame-expandStart).ToString("F1")+" enabled="+SystemParameters.ClientAreaAnimation+" firstFrames="+frames+" durationMs="+(lastFrame-frameStart).ToString("F1")+" maxIntervalMs="+worst.ToString("F1");
 var cpuCard=floats["CPU"];
 Expand(false);await Task.Delay(55);double before=cpuCard.motion.value;Expand(true);
 if(SystemParameters.ClientAreaAnimation&&Math.Abs(before-cpuCard.motion.value)>.002)throw new Exception("discontinuous reversal");
 await Settle();
 if(!cpuCard.w.IsVisible||cpuCard.view.Opacity!=1||cpuCard.view.CacheMode!=null)throw new Exception("final state");
 Expand(false);await Settle();
 if(sequence.Skip(1).Any(f=>f.w.IsVisible||f.motion.active||f.view.CacheMode!=null))throw new Exception("hidden state");
 Expand(true);await Settle();
 System.IO.File.WriteAllText("motion-test.txt",log+" warmWallMs="+(lastFrame-expandStart).ToString("F1")+" warmFrames="+frames+" durationMs="+(lastFrame-frameStart).ToString("F1")+" maxIntervalMs="+worst.ToString("F1")+" idle="+!rendering);
 }
}

