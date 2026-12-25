using System;
using System.IO;
using System.Reflection;
partial class Island{
 // Approximate nearest populated place. Derived from GeoNames via geonamescache 3.0.2, CC BY 4.0.
 string Nearby(double lat,double lon){
 double best=10000;string name="附近";double scale=Math.Cos(lat*Math.PI/180);
 using(var reader=new BinaryReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("cities.bin"))){
 while(reader.BaseStream.Position<reader.BaseStream.Length){
 double y=reader.ReadSingle()-lat,x=Math.Abs(reader.ReadSingle()-lon);int pop=reader.ReadInt32();int len=reader.ReadByte();
 x=Math.Min(x,360-x)*scale;double dist=(x*x+y*y)*12321;
 double score=dist+ (pop<100000?144:pop<500000?100:pop<2000000?64:pop<10000000?25:0);
 if(score<best){best=score;name=System.Text.Encoding.UTF8.GetString(reader.ReadBytes(len));}
 else reader.BaseStream.Position+=len;
 }}return name;}
}

