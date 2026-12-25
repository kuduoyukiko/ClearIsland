using System;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Automation;
partial class Island {
 sealed class RadioInfo {public string song,who,app;public int pos,total,attempts;public bool cloud,active,stateKnown;public IntPtr window;public int hiddenReading=-1;public long cloudId,stamp;public double clock;public int history=-1;public bool measured,holdPause;public long pauseUntil;}
 static RadioInfo RadioRead(){
  IntPtr h=IntPtr.Zero;
  foreach(var p in Process.GetProcessesByName("Mineradio"))using(p){try{if(h==IntPtr.Zero&&p.MainWindowTitle=="Mineradio")h=p.MainWindowHandle;}catch{}}
  if(h==IntPtr.Zero)return null;
  var root=AutomationElement.FromHandle(h);
  var req=new CacheRequest();req.Add(AutomationElement.NameProperty);req.Add(AutomationElement.AutomationIdProperty);
  req.AutomationElementMode=AutomationElementMode.None;
  var r=new RadioInfo{window=h};string field="";
  using(req.Activate()){
   var nodes=root.FindAll(TreeScope.Descendants,new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text),new PropertyCondition(AutomationElement.AutomationIdProperty,"control-title"),new PropertyCondition(AutomationElement.AutomationIdProperty,"control-artist")));
   foreach(AutomationElement node in nodes){
    var c=node.Cached;string n=(c.Name??"").Trim();
    if(c.AutomationId=="control-title"||c.AutomationId=="control-artist"){field=c.AutomationId;continue;}
    if(field=="control-title")r.song=n;
    else if(field=="control-artist")r.who=n;
    field="";
    if(r.song==null||!n.Contains("/"))continue;
    var m=Regex.Match(n,@"^(\d{1,3}):(\d\d)\s*/\s*(\d{1,3}):(\d\d)$");
    if(!m.Success)continue;
    r.pos=int.Parse(m.Groups[1].Value)*60+int.Parse(m.Groups[2].Value);
    r.total=int.Parse(m.Groups[3].Value)*60+int.Parse(m.Groups[4].Value);
    if(r.total>0&&r.pos<=r.total&&!String.IsNullOrEmpty(r.song))return r;
   }
  }
  return null;
 }
 sealed class RadioSong { public long id{get;set;}public string name{get;set;}public string artist{get;set;}public double duration{get;set;} }
 sealed class RadioResults {public RadioSong[] songs{get;set;}public string lyric{get;set;}public int port{get;set;}}
 static async Task<Cue[]> RadioLyrics(string song,string who,double seconds,System.Threading.CancellationToken token){
  try{
   if(string.IsNullOrWhiteSpace(who))return none;
   var json=new System.Web.Script.Serialization.JavaScriptSerializer();
   string file=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"Mineradio\startup-state.json");
   int port=json.Deserialize<RadioResults>(System.IO.File.ReadAllText(file)).port;
   if(port<1024||port>65535)return none;
   string api="http://127.0.0.1:"+port+"/api/";
   using(var response=await LyricService.web.GetAsync(api+"search?limit=6&keywords="+Uri.EscapeDataString(song+" "+who),token).ConfigureAwait(false)){
    response.EnsureSuccessStatusCode();
    var list=json.Deserialize<RadioResults>(await response.Content.ReadAsStringAsync()).songs;
    foreach(var s in list){
     if(s.id<=0||Math.Abs(s.duration/1000-seconds)>3||LyricNorm(s.name)!=LyricNorm(song)||LyricNorm(s.artist)!=LyricNorm(who))continue;
     using(var result=await LyricService.web.GetAsync(api+"lyric?id="+s.id,token).ConfigureAwait(false)){
      result.EnsureSuccessStatusCode();
      var text=json.Deserialize<RadioResults>(await result.Content.ReadAsStringAsync()).lyric;
      if(!string.IsNullOrEmpty(text))return ParseLyrics(text);
     }
    }
   }
  }catch{token.ThrowIfCancellationRequested();}
  return none;
 }
 RadioInfo radio;bool readingRadio;double nextRadio,lastStep;
 async void PollRadio(){
  if(qa||readingRadio||!ready||hidden)return;
  if(session!=null&&playing)return;if(PlayingSession()!=null){Bind();return;}if(!lyricPrefs.enabled||motionTime.Elapsed.TotalMilliseconds<nextRadio)return;int id=version;readingRadio=true;RadioInfo r=null;var previous=radio;
  try{r=await Task.Run(()=>LocalPlayer(previous));}catch{}finally{readingRadio=false;}
  if(sendingTransport||!ready||gaming||hidden||session!=null&&playing||version!=id||!lyricPrefs.enabled)return;
  double now=motionTime.Elapsed.TotalMilliseconds;
  if(r==null){
   if(radio!=null&&now-lastStep<4500)return;
   nextRadio=now+4500;
   if(radio!=null){WatchCloud(IntPtr.Zero);radio=null;ResetLyrics();playing=false;title=artist="";Draw();}
   return;
  }
  if(session!=null){if(r.cloud&&!r.active){nextRadio=now+1800;return;}DetachMedia();ResetLyrics();version++;}bool changed=radio==null||radio.app!=r.app||radio.cloud!=r.cloud||radio.cloudId!=r.cloudId||title!=r.song||artist!=r.who||(r.app==null||r.cloud)&&radio.total!=r.total;
  bool moved=!changed&&r.pos!=radio.pos;
  if(moved||changed)lastStep=now;
  bool run=r.cloud||r.app!=null?r.active:moved||(!changed&&playing&&now-lastStep<1900);
  bool redraw=changed||playing!=run||(radio.pos<0)!=(r.pos<0);
  WatchCloud(r.cloud?r.window:IntPtr.Zero);radio=r;playing=run;
  if(changed){title=r.song;artist=r.who;lyricAlbum="";videoSession=false;cover=null;}
  if(changed||waitingForPlay&&run){loadedTrack="";LoadLyrics();}
  if(moved||redraw)SyncLyrics();
  if(redraw)Draw();
 }
}