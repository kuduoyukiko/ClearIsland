using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

partial class Island {
 [ComImport,Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface MixClient {
  void Initialize(int share,uint flags,long buffer,long period,IntPtr format,IntPtr session);
  void BufferSize();void Latency();void Padding();void Supported();
  void Format(out IntPtr format);void Period();void Start();void Stop();void Reset();void Event();
  void Service(ref Guid guid,[MarshalAs(UnmanagedType.IUnknown)]out object service);
 }
 [ComImport,Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface MixPackets {
  void Read(out IntPtr data,out uint frames,out uint flags,IntPtr position,IntPtr timestamp);
  void Done(uint frames);void Next(out uint frames);
 }
 sealed class Spectrum {
  const int N=2048;
  internal const int Bands=48;
  readonly double[] samples=new double[N],x=new double[N],y=new double[N],win=new double[N],sin=new double[N/2],cos=new double[N/2];
  readonly int[] index=new int[N],edges=new int[Bands+1];
  readonly double[] levels=new double[Bands];
  int cursor;
  internal Spectrum(){
   for(int i=0;i<N;i++){
    win[i]=.5-.5*Math.Cos(2*Math.PI*i/N);
    if(i<N/2){sin[i]=-Math.Sin(2*Math.PI*i/N);cos[i]=Math.Cos(2*Math.PI*i/N);}
    int j=i;for(int a=N;a>1;a>>=1){index[i]=index[i]*2+(j&1);j>>=1;}
   }
  }
  void Rate(int hz){
   edges[0]=1;
   for(int i=1;i<=Bands;i++)edges[i]=Math.Min(N/2,Math.Max(edges[i-1]+1,(int)Math.Round(48*Math.Pow(300,i/(double)Bands)*N/hz)));
  }
  void Feed(double v){samples[cursor]=v;cursor=(cursor+1)&(N-1);}
  void Analyze(){
   for(int i=0;i<N;i++){x[index[i]]=samples[(cursor+i)&(N-1)]*win[i];y[index[i]]=0;}
   for(int len=2;len<=N;len*=2){
    int half=len/2;
    for(int k=0;k<N;k+=len)for(int i=k,t=0;i<k+half;i++,t+=N/len){
     int j=i+half;double a=x[j]*cos[t]-y[j]*sin[t],b=x[j]*sin[t]+y[j]*cos[t];
     x[j]=x[i]-a;y[j]=y[i]-b;x[i]+=a;y[i]+=b;
    }
   }
   for(int i=0;i<Bands;i++){
    double power=0;
    for(int j=edges[i];j<edges[i+1];j++)power=Math.Max(power,x[j]*x[j]+y[j]*y[j]);
    double v=(10*Math.Log10(1e-12+power*16/(N*N))+72+12.0*i/Bands)/68;
    levels[i]=double.IsNaN(v)?0:Math.Max(0,Math.Min(1,v));
   }
  }
  internal static void Test(){
   var fft=new Spectrum();fft.Rate(48000);
   int last=-1;
   foreach(int tone in new[]{120,1000,6000,0}){
    for(int n=0;n<N;n++)fft.Feed(.25*Math.Sin(n*2*Math.PI*tone/48000));
    fft.Analyze();int max=0;for(int i=1;i<Bands;i++)if(fft.levels[i]>fft.levels[max])max=i;
    if(tone==0?fft.levels[max]!=0:max<=last||fft.levels[max]<.5)throw new Exception("spectrum band "+tone);
    last=max;
   }
  }
  internal volatile bool stop;
  internal readonly double[] frame=new double[Bands];
  internal volatile int updates;
  internal void Run(){
   Enumerator e=null;Endpoint dev=null;object raw=null,tap=null;IntPtr fmt=IntPtr.Zero;bool started=false;
   try{
    e=(Enumerator)new MM();e.Default(0,1,out dev);Guid id=typeof(MixClient).GUID;
    dev.Activate(ref id,23,IntPtr.Zero,out raw);var client=(MixClient)raw;client.Format(out fmt);
    int type=(ushort)Marshal.ReadInt16(fmt),channels=Marshal.ReadInt16(fmt,2),hz=Marshal.ReadInt32(fmt,4),stride=Marshal.ReadInt16(fmt,12),bits=Marshal.ReadInt16(fmt,14);
    if(type==65534&&Marshal.ReadInt16(fmt,16)>=22)type=Marshal.ReadInt32(fmt,24);
    if(channels<1||channels>32||hz<8000||hz>384000||stride!=channels*bits/8||!(type==3&&bits==32||type==1&&(bits==16||bits==32)))return;
    Rate(hz);client.Initialize(0,0x20000,1600000,0,fmt,IntPtr.Zero);
    id=typeof(MixPackets).GUID;client.Service(ref id,out tap);var source=(MixPackets)tap;
    float[] floats=new float[0];short[] shorts=new short[0];int[] ints=new int[0];
    client.Start();started=true;
    while(!stop){
     Thread.Sleep(25);uint count;source.Next(out count);int received=0;
     while(count>0&&!stop){
      IntPtr data;uint size,flags;source.Read(out data,out size,out flags,IntPtr.Zero,IntPtr.Zero);
      try{
       if(size==0)break;
       int n=checked((int)size*channels);received+=(int)size;
       bool quiet=(flags&2)!=0||data==IntPtr.Zero;
       if(!quiet){
        if(type==3){if(floats.Length<n)floats=new float[n];Marshal.Copy(data,floats,0,n);}
        else if(bits==16){if(shorts.Length<n)shorts=new short[n];Marshal.Copy(data,shorts,0,n);}
        else{if(ints.Length<n)ints=new int[n];Marshal.Copy(data,ints,0,n);}
       }
       for(int j=0;j<n;j+=channels){
        double sum=0;
        if(!quiet)for(int k=j;k<j+channels;k++)sum+=type==3?floats[k]:bits==16?shorts[k]/32768.0:ints[k]/2147483648.0;
        Feed(sum/channels);
       }
      }finally{source.Done(size);}
      source.Next(out count);
     }
     if(received>0)Analyze();else{Array.Clear(samples,0,N);Array.Clear(levels,0,Bands);}
     lock(frame){Array.Copy(levels,frame,Bands);updates++;}
    }
   }catch{}finally{
    if(started)try{((MixClient)raw).Stop();}catch{}
    if(fmt!=IntPtr.Zero)Marshal.FreeCoTaskMem(fmt);
    FreeAudio(tap);FreeAudio(raw);FreeAudio(dev);FreeAudio(e);
   }
  }
 }
 sealed class WaveView:FrameworkElement {
  readonly double[] bars=new double[Spectrum.Bands];
  readonly LinearGradientBrush ink=new LinearGradientBrush();
  internal WaveView(double w,double h){
   Width=w;Height=h;IsHitTestVisible=false;
   ink.StartPoint=new Point(0,0);ink.EndPoint=new Point(w,0);ink.MappingMode=BrushMappingMode.Absolute;
   ink.GradientStops.Add(new GradientStop(Color.FromArgb(65,73,235,186),0));
   ink.GradientStops.Add(new GradientStop(Color.FromArgb(42,70,203,224),.52));
   ink.GradientStops.Add(new GradientStop(Color.FromArgb(66,122,154,255),1));ink.Freeze();
  }
  internal void Push(double[] frame){
   bool dirty=false;
   for(int i=0;i<bars.Length;i++){
    double old=bars[i],v=frame[i];double next=old+(v-old)*(v>old?.68:.2);
    if(next<.012)next=0;if(Math.Abs(next-old)>.002||next==0&&old!=0)dirty=true;
    bars[i]=next;
   }
   if(dirty)InvalidateVisual();
  }
  protected override void OnRender(DrawingContext dc){
   double pitch=Width/bars.Length,w=Math.Min(5,pitch*.62);
   for(int i=0;i<bars.Length;i++){
    double h=bars[i]*Height;if(h<.6)continue;
    dc.DrawRoundedRectangle(ink,null,new Rect(pitch*(i+.5)-w/2,(Height-h)/2,w,h),w/2,w/2);
   }
  }
 }
 bool testSpectrum;
 WaveView miniWave,cardWave;
 Spectrum spectrum;
 Thread waveWorker;
 DateTime retryWave;
 readonly DispatcherTimer waveTimer=new DispatcherTimer(DispatcherPriority.Background);
 bool WaveVisible(){return !gaming&&!hidden&&playing&&HasLyrics&&(miniWave!=null&&miniWave.IsVisible||cardWave!=null&&cardWave.IsVisible);}
 void WaveTick(object sender,EventArgs args){
  if(!WaveVisible()||waveWorker==null||!waveWorker.IsAlive){StopWave();return;}
  lock(spectrum.frame){
   if(miniWave!=null&&miniWave.IsVisible)miniWave.Push(spectrum.frame);
   if(cardWave!=null&&cardWave.IsVisible)cardWave.Push(spectrum.frame);
  }
 }
 void StopWave(){
  waveTimer.Stop();if(spectrum!=null)spectrum.stop=true;
  spectrum=null;waveWorker=null;
 }
 void WaveCheck(){
  if(qa&&!testSpectrum||!WaveVisible()){StopWave();return;}
  if(spectrum!=null||DateTime.UtcNow<retryWave)return;
  retryWave=DateTime.UtcNow.AddSeconds(2);
  spectrum=new Spectrum();
  waveWorker=new Thread(spectrum.Run){IsBackground=true,Name="ClearIsland Spectrum",Priority=ThreadPriority.BelowNormal};
  waveWorker.Start();waveTimer.Interval=TimeSpan.FromMilliseconds(33);
  waveTimer.Tick-=WaveTick;waveTimer.Tick+=WaveTick;waveTimer.Start();
 }
}
