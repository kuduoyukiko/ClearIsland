using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;
class Mark{
 static GraphicsPath Pill(float x,float y,float w,float h){
 var p=new GraphicsPath();p.AddArc(x,y,h,h,90,180);p.AddArc(x+w-h,y,h,h,-90,180);p.CloseFigure();return p;}
 static void Main(){
 int[] sizes={16,20,24,32,40,48,64,128,256};
 var images=new List<byte[]>();
 foreach(int n in sizes)using(var b=new Bitmap(n,n,PixelFormat.Format32bppArgb))using(var g=Graphics.FromImage(b))using(var ms=new MemoryStream()){
 g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(n/32f,n/32f);
 using(var edge=Pill(.4f,5.4f,31.2f,21.2f))using(var core=Pill(2.6f,7.6f,26.8f,16.8f)){
 g.FillPath(Brushes.White,edge);g.FillPath(new SolidBrush(Color.FromArgb(14,18,23)),core);}
 using(var pen=new Pen(Color.FromArgb(117,241,195),3.5f)){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLine(pen,9.8f,18.7f,14,13.3f);g.DrawLine(pen,17.8f,18.7f,22,13.3f);}
 b.Save(ms,ImageFormat.Png);images.Add(ms.ToArray());}
 using(var f=new BinaryWriter(File.Create("Island.ico"))){f.Write((ushort)0);f.Write((ushort)1);f.Write((ushort)sizes.Length);int offset=6+16*sizes.Length;
 for(int i=0;i<sizes.Length;i++){f.Write((byte)sizes[i]);f.Write((byte)sizes[i]);f.Write((ushort)0);f.Write((ushort)1);f.Write((ushort)32);f.Write(images[i].Length);f.Write(offset);offset+=images[i].Length;}
 foreach(var data in images)f.Write(data);}
 }}
