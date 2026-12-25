using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Input;
using Forms=System.Windows.Forms;
partial class Island{
 readonly Queue<double>[] series={new Queue<double>(),new Queue<double>(),new Queue<double>(),new Queue<double>()};
 double ramTotal,ramUsed;
 void RecordStats(){
 var values=new double[]{cpu,ram,down,up};
 for(int i=0;i<4;i++){series[i].Enqueue(values[i]);if(series[i].Count>60)series[i].Dequeue();}
 foreach(var f in sequence)if(f.w.IsVisible&&f.refresh!=null)f.refresh();}
 static void SetText(TextBlock text,string value){if(text.Text!=value)text.Text=value;} Polyline Trend(Canvas canvas,double x,double y,Brush color){return Put(canvas,new Polyline{Stroke=color,StrokeThickness=1.65,StrokeLineJoin=PenLineJoin.Round,IsHitTestVisible=false},x,y);} void Plot(Polyline line,int index,double width,double height){
 var data=series[index];if(data.Count<2)return;var max=index<2?100:Math.Max(1,data.Max());
 var points=new PointCollection(data.Count);
 int i=0;foreach(double v in data){points.Add(new Point(i++*width/(data.Count-1),height*(1-Math.Max(0,v)/max)));}
 points.Freeze();line.Points=points;}
 void Quick(Canvas c,string text,double x,double y,double w,Action a){
 var b=Put(c,new Border{Width=w,Height=20,Background=B("#33353D"),CornerRadius=new CornerRadius(9),Cursor=Cursors.Hand},x,y);
 b.Child=new TextBlock{Text=text,FontSize=11,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,Foreground=white};
 b.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;a();};}
 void Reflow(Float f){
 if(f.key=="岛"||f.body==null)return;
 var host=f.host;host.Children.Clear();f.refresh=null;
 var src=f.body;double z=f.pos.scale;double w=f.back.Width,h=f.back.Height;
 double div=z<1.25?1:Math.Pow(z,.64);
 var layout=Put(host,new Canvas{Width=w*div,Height=h*div,RenderTransform=new ScaleTransform(1/div,1/div)},0,0);
 double wide=w*div,high=h*div;
 if(z<.85&&f.key=="天气"&&cache.report!=null){
 var r=cache.report.current;Sky(layout,18,20,43,r.weather_code,r.is_day==0);
 Label(layout,Temp(r.temperature_2m)+"  "+Condition(r.weather_code),78,18,27,white,218,true);
 Label(layout,cache.city.name,80,58,19,gray,212);
 Label(layout,"体感 "+Temp(r.apparent_temperature)+"    湿度 "+r.relative_humidity_2m+"%",19,94,17,gray,245);
 }else{
 if(src.Parent!=null)((Canvas)src.Parent).Children.Remove(src);
 Put(layout,src,0,0);
 }
 if(z<1.25)return;
 bool full=z>=1.65;
 string id=f.key;
 if(id=="CPU"||id=="内存"||id=="网速"){
 var violet=B("#B199FF");var blue=B("#93CBFF");
 if(id=="网速"){
 double a=wide/2;
 var rx=Trend(layout,14,59,mint);var tx=Trend(layout,a+3,59,blue);
 var peakRx=full?Label(layout,"",15,high-22,11,gray,a-25):null;
 var peakTx=full?Label(layout,"",a+5,high-22,11,gray,a-32):null;
 f.refresh=delegate{
 Plot(rx,2,a-35,high-(full?86:71));Plot(tx,3,a-35,high-(full?86:71));
 if(full){SetText(peakRx,"下载峰值  "+Rate(series[2].Max()));SetText(peakTx,"上传峰值  "+Rate(series[3].Max()));}};
 }else{
 int k=id=="CPU"?0:1;var color=k==0?mint:violet;var chart=Trend(layout,90,13,color);
 var summary=Label(layout,"",16,71,12,gray,wide-39);
 var info=full?Label(layout,k==0?Environment.ProcessorCount+" 个逻辑处理器":"",16,90,12,color,wide-42):null;
 f.refresh=delegate{
 Plot(chart,k,wide-106,36);
 SetText(summary,k==0?"近 60 秒峰值  "+Percent((int)series[0].Max()):String.Format("{0:0.0} / {1:0.0} GB",ramUsed,ramTotal));
 if(full&&k==1)SetText(info,String.Format("可用  {0:0.0} GB",ramTotal-ramUsed));};}
 if(probe>0)f.refresh();
 }else if(id=="天气"){
 var r=cache.report;
 if(r!=null&&r.daily.time.Length>=7&&r.daily.weather_code.Length>=7&&r.daily.temperature_2m_min.Length>=7&&r.daily.temperature_2m_max.Length>=7){
 layout.Children.Clear();
 var d=r.daily;
 Sky(layout,14,10,27,r.current.weather_code,r.current.is_day==0);
 Label(layout,Temp(r.current.temperature_2m)+"  "+cache.city.name+"  "+Condition(r.current.weather_code),49,10,17,white,wide-191,true);
 Quick(layout,"位置",wide-118,12,45,Setup);
 Label(layout,"体感 "+Temp(r.current.apparent_temperature)+"     湿度 "+r.current.relative_humidity_2m+"%     降水 "+d.precipitation_probability_max[0]+"%",16,40,12,gray,wide-32);
 double cell=(wide-22)/7;
 for(int n=0;n<7;n++){
 double x=11+n*cell;
 Label(layout,n==0?"今天":d.time[n].Substring(5).Replace("-","/"),x,62,11,n==0?mint:gray,cell).TextAlignment=TextAlignment.Center;
 Sky(layout,x+cell/2-10,80,20,d.weather_code[n]);
 Label(layout,Temp(d.temperature_2m_max[n]),x,102,13,white,cell,true).TextAlignment=TextAlignment.Center;
 Label(layout,Temp(d.temperature_2m_min[n]),x,119,11,gray,cell).TextAlignment=TextAlignment.Center;
 if(full)Label(layout,d.precipitation_probability_max[n]+"%",x,139,11,B("#96CEFF"),cell).TextAlignment=TextAlignment.Center;
 }
 Label(layout,"Open-Meteo  ·  GeoNames",16,high-19,9,gray,145);
 Label(layout,status+"  "+cache.updated.ToString("MM/dd HH:mm"),wide-161,high-19,9,gray,130).TextAlignment=TextAlignment.Right;
 
 }
 Quick(layout,"刷新",wide-65,12,45,async ()=>{if(cache.automatic)await Auto(false);else if(cache.city!=null)await Fetch();else Setup();});
 }else if(id=="计时"){
 int j=0;foreach(int v in new[]{30,45,60,90}){int n=v;Quick(layout,n+" 分钟",15+j++*(wide-38)/4,126,(wide-38)/4-7,()=>ChangeTimer(n));}
 if(full)Label(layout,timer.IsRunning?"预计结束  "+DateTime.Now.AddSeconds(Remaining).ToString("HH:mm"):"已计时  "+timer.Elapsed.ToString(@"mm\:ss"),16,157,13,gray,200);
 }else if(id=="音量"){
 Quick(layout,"−",w-12,12,22,()=>Adjust((loud-5)/100.0));Quick(layout,"+",w+13,12,22,()=>Adjust((loud+5)/100.0));
 if(full){Quick(layout,"25%",w+40,12,31,()=>Adjust(.25));Quick(layout,"50%",w+75,12,31,()=>Adjust(.5));}
 }else if(id=="日期"){
 Label(layout,DateTime.Now.ToString("yyyy 年  ·  第 ")+DateTime.Now.DayOfYear+" 天",14,35,11,gray,wide-40);
 if(full)Label(layout,"今年剩余 "+(new DateTime(DateTime.Today.Year,12,31)-DateTime.Today).Days+" 天",14,51,11,gray,wide-40);
 }else if(id=="电量"){
 var p=Forms.SystemInformation.PowerStatus;
 Label(layout,p.PowerLineStatus==Forms.PowerLineStatus.Online?"已接通电源":"电池供电",14,35,11,gray,wide-34);
 if(full&&p.BatteryLifeRemaining>0)Label(layout,"约剩 "+TimeSpan.FromSeconds(p.BatteryLifeRemaining).ToString(@"hh\:mm"),14,50,11,gray,wide-34);
 }else if(id=="媒体"&&(session!=null||radio!=null)&&!HasLyrics){
 Label(layout,radio==null?session.SourceAppUserModelId:(radio.app??"Mineradio"),14,60,11,gray,wide-47);
 }else if(id.StartsWith("usb_")){
 Label(layout,"2.4G  ·  "+f.label,16,60,11,gray,wide-45);
 if(full)Quick(layout,"刷新电量",w,14,58,RefreshDevices);
 }
 }
}


