using System;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Forms=System.Windows.Forms;
partial class Island{
 public class City{string local;public string name{get{return local;}set{local=Simplify(value);}}public string admin1,country;public double latitude,longitude;public override string ToString(){return Simplify(name+"   "+admin1+"  "+country);}}
 public class Results{public City[] results;}
 public class Now{public double temperature_2m,apparent_temperature;public int weather_code,relative_humidity_2m;public int? is_day{get;set;}}
 public class Days{public double[] temperature_2m_min,temperature_2m_max;public int[] weather_code,precipitation_probability_max;public string[] time;}
 public class Report{public Now current;public Days daily;}
 public class Cache{public bool automatic,useIp;public City city;public Report report;public DateTime updated;}
 static readonly HttpClient client=new HttpClient{Timeout=TimeSpan.FromSeconds(9)};
 JavaScriptSerializer serializer=new JavaScriptSerializer();
 Cache cache=new Cache();DateTime next;int request;string status="",power="";Window chooser;
 string CacheFile{get{return Path.Combine(Path.GetDirectoryName(settings),"forecast.json");}}
 string Temp(double n){return Math.Round(n)+"°";}
 string Condition(int n){return n==0?"晴":n==1?"少云":n==2?"多云":n==3?"阴":n<=48?"雾":n<=57?"细雨":n<=67?"雨":n<=77?"雪":n<=82?"阵雨":n<=86?"阵雪":"雷雨";}
 string Battery(){var p=Forms.SystemInformation.PowerStatus;var f=p.BatteryChargeStatus;if(f==Forms.BatteryChargeStatus.Unknown||(f&Forms.BatteryChargeStatus.NoSystemBattery)!=0||p.BatteryLifePercent>1||p.BatteryLifePercent<0)return "交流电";return ((f&Forms.BatteryChargeStatus.Charging)!=0?"⚡":"")+Math.Round(p.BatteryLifePercent*100)+"%";}
 async Task<City[]> Search(string q){return serializer.Deserialize<Results>(await client.GetStringAsync("https://geocoding-api.open-meteo.com/v1/search?language=zh&count=8&name="+Uri.EscapeDataString(q))).results??new City[0];}
 async Task Fetch(){if(cache.city==null)return;int id=++request;next=DateTime.Now.AddMinutes(5);status="更新中";Draw();
 try{string url=String.Format(System.Globalization.CultureInfo.InvariantCulture,"https://api.open-meteo.com/v1/forecast?latitude={0}&longitude={1}&timezone=auto&forecast_days=7&current=is_day,temperature_2m,apparent_temperature,relative_humidity_2m,weather_code&daily=weather_code,temperature_2m_min,temperature_2m_max,precipitation_probability_max",cache.city.latitude,cache.city.longitude);
 var report=serializer.Deserialize<Report>(await client.GetStringAsync(url));if(id!=request)return;
 if(!Valid(report))throw new InvalidDataException();cache.report=report;cache.updated=DateTime.Now;next=DateTime.Now.AddMinutes(30);status="";StoreWeather();}
 catch{if(id==request)status="离线";}if(id==request)Draw();}
 bool Valid(Report r){try{var d=r.daily;return r.current!=null&&d.time.Length>=3&&d.weather_code.Length>=3&&d.temperature_2m_min.Length>=3&&d.temperature_2m_max.Length>=3&&d.precipitation_probability_max.Length>=3;}catch{return false;}}
 void StoreWeather(){if(qa)return;try{Directory.CreateDirectory(Path.GetDirectoryName(settings));File.WriteAllText(CacheFile,serializer.Serialize(cache));}catch{}}
 void LoadWeather(){power=Battery();if(qa)return;try{cache=serializer.Deserialize<Cache>(File.ReadAllText(CacheFile))??new Cache();if(cache.city!=null&&(cache.city.name=="当前位置"||cache.city.name=="网络附近"))cache.city.name=Nearby(cache.city.latitude,cache.city.longitude);if(!Valid(cache.report))cache.report=null;else if(!cache.automatic&&cache.report.daily.time.Length>=7)next=cache.updated.AddMinutes(30);}catch{}}
 async void WeatherTick(){string v=Battery();if(power!=v){power=v;Draw();}if(!qa&&!locating&&DateTime.Now>=next){if(cache.automatic)await Auto(false);else if(cache.city!=null)await Fetch();}}
 void Choose(){
 if(chooser!=null){chooser.Activate();return;}
 var window=chooser=new Window{Title="天气城市",Width=355,Height=342,Background=B("#161619"),Topmost=true,WindowStartupLocation=WindowStartupLocation.CenterScreen,Owner=this,ResizeMode=ResizeMode.NoResize};
 var stack=new StackPanel{Margin=new Thickness(18)};window.Content=stack;
 var hint=new TextBlock{Text="输入城市名，按回车搜索",Foreground=white,Margin=new Thickness(0,0,0,10)};stack.Children.Add(hint);
 var row=new DockPanel();stack.Children.Add(row);var search=new Button{Content="搜索",Width=58,IsDefault=true};DockPanel.SetDock(search,Dock.Right);row.Children.Add(search);
 var input=new TextBox{Padding=new Thickness(6),MaxLength=80};row.Children.Add(input);
 var list=new ListBox{Height=152,Background=surface,Foreground=white,BorderThickness=new Thickness(0),Margin=new Thickness(0,10,0,10),FontSize=14};stack.Children.Add(list);
 var select=new Button{Content="使用所选城市",Height=32};stack.Children.Add(select);
 search.Click+=async delegate{var q=input.Text.Trim();if(q.Length<2){hint.Text="请输入至少两个字";return;}search.IsEnabled=false;list.ItemsSource=null;hint.Text="查询中…";try{var cities=await Search(q);list.ItemsSource=cities;list.SelectedIndex=0;hint.Text=cities.Length==0?"没有匹配结果，试试拼音":"请选择城市";}catch{hint.Text="搜索失败，请检查网络后重试";}finally{search.IsEnabled=true;}};
 Action apply=async ()=>{var city=list.SelectedItem as City;if(city==null)return;locationId++;locating=false;cache=new Cache{city=city};StoreWeather();window.Close();focus=false;Expand(true);await Fetch();};
 select.Click+=delegate{apply();};list.MouseDoubleClick+=delegate{apply();};window.Closed+=delegate{chooser=null;};window.Show();input.Focus();}
 void Weather(Canvas tile){
 var r=cache.report;var c=cache.city;
 Label(mini,c==null?"城市":c.name,67,6,13,white,54,true);if(r!=null){Sky(mini,124,5,22,r.current.weather_code,r.current.is_day==0);Label(mini,Condition(r.current.weather_code),151,6,13,white,32);Label(mini,Temp(r.current.temperature_2m),185,6,13,B("#96CEFF"),40,true);}else Label(mini,c==null?"设置天气":status,126,6,13,gray,90);Energy();
 var detail=Put(tile,new Canvas(),-6,-119);
 if(r==null){Label(detail,c!=null?c.name:cache.automatic?(status==""?"自动定位":status):"你的城市",22,145,18,white,175,true);Label(detail,c==null?"自动定位或选择城市查看天气":status=="离线"?"暂时无法连接，点击重试":"正在获取天气",22,176,12,gray,218);
 Btn(detail,c==null||cache.automatic?"位置":"重试",223,148,76,async ()=>{if(c==null||cache.automatic)Setup();else await Fetch();},"天气设置");}
 else{
 Label(detail,Temp(r.current.temperature_2m),20,132,25,B("#99D2FF"),61,true);
 Sky(detail,78,136,23,r.current.weather_code,r.current.is_day==0);Label(detail,c.name+"  "+Condition(r.current.weather_code),107,137,14,white,126,true);
 Label(detail,"体感 "+Temp(r.current.apparent_temperature)+"    湿度 "+r.current.relative_humidity_2m+"%    降水 "+r.daily.precipitation_probability_max[0]+"%",22,166,12,gray,244);
 Btn(detail,"位置",236,135,65,Setup,"切换城市");
 for(int i=0;i<3;i++){double x=21+i*95;var d=r.daily;Sky(detail,x,186,16,d.weather_code[i]);Label(detail,d.time[i].Substring(5).Replace("-","/")+" "+Condition(d.weather_code[i]),x+19,187,11,gray,76);Label(detail,Temp(d.temperature_2m_min[i])+" / "+Temp(d.temperature_2m_max[i]),x,204,14,white,93,true);}}
 Label(detail,"Open-Meteo  ·  GeoNames",22,228,10,gray,167);
 Label(detail,status+(r==null?"":"  "+cache.updated.ToString("MM/dd HH:mm")),160,227,10,gray,126).TextAlignment=TextAlignment.Right;}
}








