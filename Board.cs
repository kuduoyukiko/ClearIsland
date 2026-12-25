using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Forms=System.Windows.Forms;
partial class Island{
 bool narrow; const double Wide=330; Canvas Tile(double x,double y,double w,double h,string color="#191A1D"){
 var panel=new Canvas();var border=Put(detail,new Border{Width=w,Height=h,CornerRadius=new CornerRadius(18),Background=B(color),Child=panel},x,y);
 return panel;}
 void Draw(){if(gaming||dragging||activeCard!=null){pendingPaint=true;return;}pendingPaint=false;
 mini=new Canvas();detail.Children.Clear();
 timeLabel=Label(mini,Active?(done?"时间到":TimeLeft):DateTime.Now.ToString("HH:mm"),14,5,15,Active?amber:white,49,true);
 var weather=Tile(10,9,310,134,"#15212C");Weather(weather);
 var timerCard=Tile(narrow?10:336,narrow?151:9,310,134,"#211E1A");
 Glyph(timerCard,"\uE916",15,16,16,amber);
 Label(timerCard,done?"计时结束":timer.IsRunning?"专注中":Active?"已暂停":"专注计时",39,14,13,amber,140,true);
 timerLabel=Label(timerCard,done?"时间到":TimeLeft,15,34,29,white,137,true);

 Btn(timerCard,"\uE72C",157,39,42,()=>ChangeTimer(seconds/60),"重置",true);
 Btn(timerCard,timer.IsRunning?"暂停":"开始",205,39,87,Toggle,"开始或暂停",false,true);
 int j=0;foreach(int m in new[]{5,15,25}){int v=m;Btn(timerCard,m+" 分钟",15+95*j++,87,89,()=>ChangeTimer(v),"重设计时");}
 double y=narrow?293:151;
 var perf=Tile(10,y,310,80);
 var net=Tile(narrow?10:336,narrow?y+88:y,310,80,"#151E20");
 y+=narrow?176:88;
 var sound=Tile(10,y,Wide-20,50);Stats(perf,net,sound);y+=58;
 Canvas media=null;if(session!=null||(qa||radio!=null)&&HasLyrics){
 media=Tile(10,y,Wide-20,HasLyrics?142:68,"#1E1A25");
 bool art=cover!=null;if(art)Put(media,new Border{Width=42,Height=42,CornerRadius=new CornerRadius(9),Background=new ImageBrush(cover){Stretch=Stretch.UniformToFill}},12,13);
 double start=art?64:14,end=radio!=null?Wide-24:Wide-164;
 Label(media,title==""?"系统媒体":title,start,11,14,white,end-start-6,true);
 Label(media,noticeUntil>DateTime.Now?notice:artist==""?(playing?"正在播放":"已暂停"):artist,start,36,12,gray,end-start-6);
 if(radio==null){Btn(media,"\uE892",end,18,39,()=>Control(-1),"上一首",true);Btn(media,playing?"\uE769":"\uE768",end+44,18,44,()=>Control(0),"播放或暂停",true,true);Btn(media,"\uE893",end+93,18,39,()=>Control(1),"下一首",true);}y+=76;}
 Separate(weather,timerCard,perf,net,sound,media);} 
 Border Wrap(Canvas c,double w,double h,string color="#191A1D"){return new Border{Width=w,Height=h,CornerRadius=new CornerRadius(18),Background=B(color),Child=c};}
 Border Pull(Canvas panel){var b=(Border)panel.Parent;detail.Children.Remove(b);return b;}
 Border horizontalBar,verticalBar;
 TextBlock sideCpu,sideRam,sideDown,sideUp,sideVol,sideSound;
 void UpdateSide(){
 if(verticalBar==null||sequence.Count==0||sequence[0].back!=verticalBar)return;
 SetText(sideCpu,Percent(cpu).TrimEnd((char)37));SetText(sideRam,Percent(ram).TrimEnd((char)37));
 SetText(sideDown,"↓"+Rate(down,true));SetText(sideUp,"↑"+Rate(up,true));
 SetText(sideVol,muted?"0":Percent(loud).TrimEnd((char)37));SetText(sideSound,muted||loud==0?"\uE74F":"\uE767");}
 Border SideBar(){
 if(verticalBar!=null)return verticalBar;
 var panel=new Canvas();
 var clock=Label(panel,"",1,9,12,white,42,true);clock.TextAlignment=TextAlignment.Center;
 clock.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding("Text"){Source=timeLabel});
 var r=cache.report;string city=cache.city==null?"天气":cache.city.name;
 if(String.IsNullOrEmpty(city))city="天气";
 if(city.Length>6){var name=Label(panel,city,2,31,10,gray,40,true);name.TextAlignment=TextAlignment.Center;name.TextWrapping=TextWrapping.Wrap;name.TextTrimming=TextTrimming.None;name.Measure(new Size(40,double.PositiveInfinity));city="";panel.Tag=(int)Math.Ceiling(name.DesiredSize.Height);}
 for(int i=0;i<city.Length;i++)Label(panel,city[i].ToString(),2,30+i*12,10,gray,40,true).TextAlignment=TextAlignment.Center;
 int y=33+(panel.Tag==null?city.Length*12:(int)panel.Tag);
 if(r!=null){Sky(panel,12,y,20,r.current.weather_code,r.current.is_day==0);
 Label(panel,Temp(r.current.temperature_2m),1,y+21,11,B("#96CEFF"),42,true).TextAlignment=TextAlignment.Center;}
 else Label(panel,"—",2,y+8,11,gray,40).TextAlignment=TextAlignment.Center;
 y+=r==null?28:43;
 foreach(int line in new[]{y-3,y+79})Put(panel,new Border{Background=B("#33FFFFFF"),Width=24,Height=1},10,line);
 MetricIcons(panel,4,y+5,2,y+24,14);
 sideCpu=Label(panel,"",21,y+4,11,mint,23,true);
 sideRam=Label(panel,"",21,y+25,11,B("#C9B0FF"),23,true);
 sideDown=Label(panel,"",1,y+45,10,B("#99D4FF"),42,true);sideDown.TextAlignment=TextAlignment.Center;
 sideUp=Label(panel,"",1,y+60,10,B("#99D4FF"),42,true);sideUp.TextAlignment=TextAlignment.Center;
 sideSound=Label(panel,"",5,y+89,12,gray,16);sideSound.FontFamily=new FontFamily("Segoe MDL2 Assets");
 sideVol=Label(panel,"",21,y+86,11,white,23,true);
 Glyph(panel,power.StartsWith("⚡")?"\uE945":"\uE83F",4,y+110,14,mint);
 Label(panel,power.Contains("%")?power.TrimStart((char)9889).TrimEnd((char)37):"AC",21,y+108,11,white,23,true);
 int count=Math.Min(3,visible.Count);
 for(int i=0;i<count;i++){var d=visible[(page*3+i)%visible.Count];PeripheralIcon(panel,4,y+131+i*21,14,Category(d),white);Label(panel,d.Level.ToString(),21,y+130+i*21,11,d.Level<=20?B("#FF776D"):mint,23,true);}
 verticalBar=Wrap(panel,44,y+134+21*count,"#FA090A0C");AlertBadge(panel,verticalBar.Width,verticalBar.Height,true);verticalBar.CornerRadius=new CornerRadius(21);verticalBar.BorderThickness=new Thickness(.7);verticalBar.BorderBrush=B("#45FFFFFF");return verticalBar;}
 void Orient(Float island,int side){
 var bar=side==0?horizontalBar:SideBar();
 if(island.back!=bar){island.back=bar;island.view.Child=bar;UpdateSide();}}
 void Separate(Canvas weather,Canvas timerCard,Canvas perf,Canvas net,Canvas sound,Canvas media){
 sequence.Clear();
 int count=Math.Min(3,visible.Count);
 for(int i=0;i<count;i++){
 var d=visible[(page*3+i)%visible.Count];double x=(narrow?(326-58*count)/2:630)+i*58;double y=narrow?60:0;
 PeripheralIcon(mini,x,y+7,18,Category(d),white);Label(mini,d.Level+"%",x+21,y+8,11,d.Level<=20?B("#FF776D"):mint,36,true);}
 var bar=Wrap(mini,narrow?326:632+58*count,narrow?(count>0?94:64):34,"#FA090A0C");
 bar.CornerRadius=new CornerRadius(17);bar.BorderThickness=new Thickness(.7);bar.BorderBrush=B("#45FFFFFF");PlaceLyrics(mini,media);AlertBadge(mini,bar.Width,bar.Height,false);horizontalBar=bar;verticalBar=null;Module("岛",bar);
 Module("天气",Pull(weather));Module("计时",Pull(timerCard));
 var ramPanel=new Canvas();foreach(UIElement e in System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Cast<UIElement>(perf.Children)))if(Canvas.GetLeft(e)>140){perf.Children.Remove(e);Canvas.SetLeft(e,Canvas.GetLeft(e)-150);ramPanel.Children.Add(e);}var cpuPanel=Pull(perf);cpuPanel.Width=149;Module("CPU",cpuPanel);Module("内存",Wrap(ramPanel,149,80));Module("网速",Pull(net));
 Module("音量",Pull(sound));
 var date=new Canvas();Label(date,DateTime.Now.ToString("M月d日  ddd",new System.Globalization.CultureInfo("zh-CN")),14,15,13,white,124,true);Module("日期",Wrap(date,149,50));
 var pc=new Canvas();Label(pc,"电量",13,15,12,gray,42);Label(pc,power,60,13,15,mint,86,true);Module("电量",Wrap(pc,149,50));
 if(media!=null)Module("媒体",Pull(media));
 foreach(var device in visible){
 var tint=device.Level<=20?B("#FF776D"):device.Level<=40?amber:mint;
 var big=new Canvas();PeripheralIcon(big,14,13,24,Category(device),white);Label(big,device.Name,47,15,13,white,109,true);Label(big,device.Level+"%",157,15,13,tint,43,true);
 Bar(big,16,51,159,tint).Width=device.Level*1.59;
 string id="usb_"+(device.SourceKey??device.ContainerId??device.HardwareId??"")+"_"+device.Name;
 while(sequence.Exists(a=>a.key==id))id+="_";
 Module(id,Wrap(big,202,74),device.Name);}
 foreach(var f in new System.Collections.Generic.List<Float>(floats.Values))if(!sequence.Contains(f)){f.Close();floats.Remove(f.key);}
 Position();}
}



