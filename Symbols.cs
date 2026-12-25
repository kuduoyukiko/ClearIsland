using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Runtime.InteropServices;
partial class Island{
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int LCMapStringEx(string locale,uint flags,string source,int length,System.Text.StringBuilder dest,int size,IntPtr version,IntPtr reserved,IntPtr sort);
 static string Simplify(string s){
 if(String.IsNullOrEmpty(s))return s;
 var t=new System.Text.StringBuilder(s.Length*2+2);
 return LCMapStringEx("zh-CN",0x02000000,s,-1,t,t.Capacity,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero)>0?t.ToString():s;}
 void Icon(Canvas canvas,double x,double y,double size,Action<DrawingContext> paint){
 var group=new DrawingGroup();
 using(var d=group.Open()){d.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,24,24));paint(d);}
 group.Freeze();Put(canvas,new Image{Source=new DrawingImage(group),Width=size,Height=size,IsHitTestVisible=false},x,y);}
 void Sky(Canvas canvas,double x,double y,double size,int code,bool night=false){
 Icon(canvas,x,y,size,d=>{
 var sun=B("#FFD264");var cloud=B("#D6E3EE");var blue=B("#69BFFF");
 if(code<=2){
 d.PushTransform(new TranslateTransform(code==0?12:15,code==0?12:8));
 if(code!=0)d.PushTransform(new ScaleTransform(.72,.72));
 if(night)d.DrawGeometry(B("#E8E3FF"),null,Geometry.Parse("M 2,-9 A 9,9 0 1 0 9,4 A 8,8 0 0 1 2,-9 Z"));
 else{d.DrawEllipse(sun,null,new Point(),5.3,5.3);var pen=new Pen(sun,1.8){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
 for(int i=0;i<8;i++){double a=i*Math.PI/4;d.DrawLine(pen,new Point(7.8*Math.Cos(a),7.8*Math.Sin(a)),new Point(10.3*Math.Cos(a),10.3*Math.Sin(a)));}}
 if(code!=0)d.Pop();d.Pop();if(code==0)return;}
 d.PushTransform(new TranslateTransform(0,code<=3?3:-1));
 d.DrawGeometry(cloud,null,Geometry.Parse("M 6,16 A 4.5,4.5 0 0 1 5.6,7 A 6.5,6.5 0 0 1 18,8 A 4,4 0 0 1 18,16 Z"));d.Pop();
 var stroke=new Pen(blue,1.9){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
 if(code>=95)d.DrawGeometry(sun,null,Geometry.Parse("M 12,12 L 8,19 H 12 L 10,24 L 17,16 H 13 L 16,12 Z"));
 else if(code>=71&&code<=77||code>=85){for(int i=0;i<3;i++)d.DrawEllipse(white,null,new Point(6+6*i,19+i%2*2),1.6,1.6);}
 else if(code>=51){for(int i=0;i<3;i++)d.DrawLine(stroke,new Point(7+i*5,18),new Point(5+i*5,21+i%2));}
 else if(code>=45){d.DrawLine(stroke,new Point(4,18),new Point(19,18));d.DrawLine(stroke,new Point(7,22),new Point(16,22));}
 });}
 void Energy(){
 bool charging=power.StartsWith("⚡");string text=power.TrimStart('⚡');int pct;
 if(!int.TryParse(text.TrimEnd('%'),out pct)){Glyph(mini,"\uE945",236,9,15,gray);Label(mini,"交流电",256,7,12,gray,42);return;}
 Brush color=charging?mint:pct<=20?B("#FF6962"):white;
 Label(mini,text,223,7,12,color,39,true).TextAlignment=TextAlignment.Right;
 Icon(mini,267,4,25,d=>{
 d.DrawRoundedRectangle(null,new Pen(gray,1.25),new Rect(1,6,19,12),3,3);
 d.DrawRoundedRectangle(gray,null,new Rect(21.5,10,1.8,4),1,1);
 if(pct>0)d.DrawRoundedRectangle(color,null,new Rect(2.7,7.7,15.6*pct/100.0,8.6),1.6,1.6);
 if(charging)d.DrawGeometry(Brushes.Black,new Pen(mint,.65),Geometry.Parse("M 12,5 L 6,13 H 10 L 9,19 L 15,11 H 11 Z"));});}
}

