using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Windows.Devices.Geolocation;
partial class Island{
 bool locating;int locationId;
 public class IpResult{public bool success{get;set;} public string city{get;set;}public double? latitude{get;set;}public double? longitude{get;set;}}
 City Approx(double lat,double lon,string name){
 if(double.IsNaN(lat)||double.IsNaN(lon)||Math.Abs(lat)>90||Math.Abs(lon)>180)throw new ArgumentException();
 return new City{name=name,latitude=Math.Round(lat,1),longitude=Math.Round(lon,1)};}
 City IpCity(string json){var ip=serializer.Deserialize<IpResult>(json);if(!ip.success||!ip.latitude.HasValue||!ip.longitude.HasValue)throw new Exception();
 return Approx(ip.latitude.Value,ip.longitude.Value,String.IsNullOrWhiteSpace(ip.city)?Nearby(ip.latitude.Value,ip.longitude.Value):ip.city);}
 async Task<City> Locate(bool ask,bool fallback){
 try{
 if(ask&&await Geolocator.RequestAccessAsync()!=GeolocationAccessStatus.Allowed)throw new UnauthorizedAccessException();
 var locator=new Geolocator{DesiredAccuracy=PositionAccuracy.Default};
 var pos=await locator.GetGeopositionAsync(TimeSpan.FromMinutes(10),TimeSpan.FromSeconds(8));
 var p=pos.Coordinate.Point.Position;
 return Approx(p.Latitude,p.Longitude,Nearby(p.Latitude,p.Longitude));
 }catch{if(!fallback)throw;}
 return IpCity(await client.GetStringAsync("https://ipwho.is/"));}
 async Task Auto(bool ask){
 if(locating)return;locating=true;int id=++locationId;++request;next=DateTime.Now.AddMinutes(5);status="定位中";Draw();
 try{
 var city=await Locate(ask,cache.useIp);if(id!=locationId)return;
 if(cache.city==null||city.latitude!=cache.city.latitude||city.longitude!=cache.city.longitude){cache.report=null;cache.updated=default(DateTime);}
 cache.city=city;StoreWeather();await Fetch();
 }catch{if(id==locationId){status="定位失败";next=DateTime.Now.AddMinutes(5);Draw();}}
 finally{if(id==locationId)locating=false;}}
 void Setup(){
 if(chooser!=null){chooser.Activate();return;}
 var w=chooser=new Window{Title="天气位置",Owner=this,WindowStartupLocation=WindowStartupLocation.CenterScreen,Width=364,SizeToContent=SizeToContent.Height,Topmost=true,Background=B("#17171A"),ResizeMode=ResizeMode.NoResize};
 var stack=new StackPanel{Margin=new Thickness(21)};w.Content=stack;
 stack.Children.Add(new TextBlock{Text="跟随电脑位置",Foreground=white,FontSize=19});
 stack.Children.Add(new TextBlock{Text="优先使用 Windows 定位，城市名按附近城市离线估算。每 30 分钟更新天气，仅保存并向 Open-Meteo 发送取整到 0.1° 的坐标。",TextWrapping=TextWrapping.Wrap,Foreground=gray,Margin=new Thickness(0,10,0,14)});
 var ip=new CheckBox{Content="定位不可用时，用公网 IP 估算城市",Foreground=white,IsChecked=cache.useIp};stack.Children.Add(ip);
 stack.Children.Add(new TextBlock{Text="勾选后会访问 ipwho.is。使用代理或 VPN 时，城市可能不准确。",TextWrapping=TextWrapping.Wrap,Foreground=gray,Margin=new Thickness(0,6,0,18)});
 var start=new Button{Content="开启自动定位",Height=34,IsDefault=true};var manual=new Button{Content="手动选择城市",Height=32,Margin=new Thickness(0,8,0,0)};stack.Children.Add(start);stack.Children.Add(manual);
 start.Click+=delegate{cache=new Cache{automatic=true};cache.useIp=ip.IsChecked==true;StoreWeather();locating=false;var pending=Auto(true);w.Close();focus=false;Expand(true);};
 manual.Click+=delegate{w.Close();Choose();};w.Closed+=delegate{chooser=null;};w.Show();w.Activate();}
 void TestLocation(){if(Nearby(31.23,121.47)!="上海"||Nearby(39.904,116.407)!="北京")throw new Exception("city names");
 var c=IpCity("{\"success\":true,\"city\":\"Test\",\"latitude\":31.23456,\"longitude\":121.4643}");
 if(c.latitude!=31.2||c.longitude!=121.5)throw new Exception("round");
 bool rejected=false;try{IpCity("{\"success\":false}");}catch{rejected=true;}if(!rejected)throw new Exception("ip");
 var saved=serializer.Deserialize<Cache>(serializer.Serialize(new Cache{automatic=true,useIp=true,city=c}));
 if(!saved.automatic||!saved.useIp||saved.city.name!="Test"||serializer.Deserialize<Cache>("{}").automatic)throw new Exception("settings");}
}



