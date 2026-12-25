using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.RegularExpressions;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
partial class Island {
 static class PlayerClock {
  [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr hwnd,IntPtr dc,int flags);
  [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
  [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr hwnd);
  [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd,out Rectangle rect);
  static OcrEngine engine;
  internal static int Seconds(string t){
   var m=Regex.Match(t,@"^\s*(?:(\d{1,2}):)?(\d{1,3}):([0-5]\d)\s*$");
   return m.Success?(m.Groups[1].Success?int.Parse(m.Groups[1].Value)*3600:0)+int.Parse(m.Groups[2].Value)*60+int.Parse(m.Groups[3].Value):-1;
  }
  internal static string Scan(Bitmap b){
   if(engine==null)engine=OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language("en-US"))??OcrEngine.TryCreateFromUserProfileLanguages();
   if(engine==null)return "";
   int w=b.Width,h=b.Height;
   var raw=new byte[w*h*4];var data=b.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
   try{Marshal.Copy(data.Scan0,raw,0,raw.Length);}finally{b.UnlockBits(data);}
   for(int i=0;i<raw.Length;i+=4){int g=raw[i+1];byte c=(byte)Math.Max(0,Math.Min(255,435-3*g));raw[i]=raw[i+1]=raw[i+2]=c;raw[i+3]=255;}
   using(var map=new SoftwareBitmap(BitmapPixelFormat.Bgra8,w,h,BitmapAlphaMode.Ignore)){
    map.CopyFromBuffer(raw.AsBuffer());return engine.RecognizeAsync(map).AsTask().GetAwaiter().GetResult().Text.Replace(" ","").Replace('：',':');
   }
  }
  internal static string ReadStrip(Bitmap b){
   int h=b.Height,w=b.Width;
   using(var crop=new Bitmap(1000,Math.Min(140,h*2000/w))){
    using(var g=Graphics.FromImage(crop))g.DrawImage(b,new Rectangle(0,0,crop.Width,crop.Height),w/4,h-crop.Height*w/2000,w/2,crop.Height*w/2000,GraphicsUnit.Pixel);
    return Scan(crop);
   }
  }
  internal static bool Pair(string line,RadioInfo r){
   var matches=Regex.Matches(line,@"\d{1,2}:[0-5]\d");
   if(matches.Count!=2)return false;
   int a=Seconds(matches[0].Value),b=Seconds(matches[1].Value);
   if(b<=0||a<0||a>b||r.total>0&&Math.Abs(b-r.total)>2)return false;
   r.pos=a;if(r.total==0)r.total=b;return true;
  }
  internal static void CloudTime(IntPtr hwnd,RadioInfo r){
   Rectangle rect;if(IsIconic(hwnd)||!GetClientRect(hwnd,out rect)||rect.Width<600||rect.Height<300||(long)rect.Width*rect.Height>10000000)return;
   using(var b=new Bitmap(rect.Width,rect.Height)){
    using(var g=Graphics.FromImage(b)){var dc=g.GetHdc();try{if(!PrintWindow(hwnd,dc,3))return;}finally{g.ReleaseHdc(dc);}}
    Pair(ReadStrip(b),r);
   }
  }
 }
}