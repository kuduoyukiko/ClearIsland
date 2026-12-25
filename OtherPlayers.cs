using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Windows.Automation;
partial class Island {
 sealed class MusicApp {
  public string exe,label,titleId,artistId;
  public MusicApp(string p,string n,string t,string a){exe=p;label=n;titleId=t;artistId=a;}
  public RadioInfo Parse(string caption,string song,string singer){
   caption=Regex.Replace(caption??"",@"\s*[-|－_]\s*"+Regex.Escape(label)+@"(?:播放器)?\s*$","",RegexOptions.IgnoreCase);
   caption=Regex.Replace(caption,@"^"+Regex.Escape(label)+@"\s*[-|－_]\s*","",RegexOptions.IgnoreCase);
   string[] parts=Regex.Split(caption,@"\s+[-–—－]\s+");
   if(string.IsNullOrWhiteSpace(song)&&parts.Length>=2){
    bool artistFirst=exe=="Spotify"||exe=="KuGou"||exe=="KwMusic";
    song=artistFirst?String.Join(" - ",parts,1,parts.Length-1):parts[0];
    singer=artistFirst?parts[0]:String.Join(" - ",parts,1,parts.Length-1);
   }
   if(string.IsNullOrWhiteSpace(song)||string.IsNullOrWhiteSpace(singer)||song.Length>160||singer.Length>140||song==label||singer==label)return null;
   return new RadioInfo{app=label,song=song.Trim(),who=singer.Trim(),pos=-1,active=true,stateKnown=true};
  }
  public RadioInfo Read(RadioInfo previous){
   var ids=new HashSet<uint>();IntPtr hwnd=IntPtr.Zero;string caption="";
   foreach(var p in Process.GetProcessesByName(exe))using(p)try{
    ids.Add((uint)p.Id);
    if(p.MainWindowHandle!=IntPtr.Zero){hwnd=p.MainWindowHandle;caption=p.MainWindowTitle;}
   }catch{}
   if(ids.Count==0||hwnd==IntPtr.Zero)return null;
   bool same=previous!=null&&previous.app==label&&previous.window==hwnd;
   if(same&&previous.holdPause&&Stopwatch.GetTimestamp()<previous.pauseUntil||CloudActive(ids,same&&previous.holdPause)!=true){
    if(!same)return null;
    return new RadioInfo{song=previous.song,who=previous.who,app=label,active=false,stateKnown=true,window=hwnd,pos=previous.pos,total=previous.total,holdPause=previous.holdPause,pauseUntil=previous.pauseUntil};
   }
   string song=null,singer=null;int pos=-1,total=-1;var pairs=new List<int>();
   try{
    var root=AutomationElement.FromHandle(hwnd);
    var req=new CacheRequest();req.Add(AutomationElement.NameProperty);req.Add(AutomationElement.AutomationIdProperty);req.AutomationElementMode=AutomationElementMode.None;
    using(req.Activate()){
     var items=root.FindAll(TreeScope.Descendants,new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Slider),new PropertyCondition(AutomationElement.AutomationIdProperty,titleId),new PropertyCondition(AutomationElement.AutomationIdProperty,artistId)));
     foreach(AutomationElement item in items){
      string id=item.Cached.AutomationId,n=item.Cached.Name??"";
      if(id==titleId)song=n;if(id==artistId)singer=n;
      if(n.Length>40)continue;
      var pair=Regex.Match(n,@"^(\d{1,3}:[0-5]\d)\s*/\s*(\d{1,3}:[0-5]\d)$");
      if(pair.Success){pos=PlayerClock.Seconds(pair.Groups[1].Value);total=PlayerClock.Seconds(pair.Groups[2].Value);}
      int sec=PlayerClock.Seconds(n);if(sec<0)continue;
      if(id=="playback-position"||id=="currentTime")pos=sec;
      if(id=="playback-duration"||id=="totalTime")total=sec;
      pairs.Add(sec);
     }
    }
   }catch{}
   var r=Parse(caption,song,singer);if(r==null)return null;r.window=hwnd;
   if(pos<0&&total<0&&pairs.Count==2){pos=pairs[0];total=pairs[1];}
   if(pos>=0&&total>0&&pos<=total){r.pos=pos;r.total=total;}
   return r;
  }
 }
 static readonly MusicApp[] musicApps={
  new MusicApp("QQMusic","QQ音乐","songName","singerName"),
  new MusicApp("KuGou","酷狗音乐","songname","singername"),
  new MusicApp("KwMusic","酷我音乐","musicName","artistName"),
  new MusicApp("Spotify","Spotify","nowplaying-track-link","nowplaying-artist")
 };
 static RadioInfo LocalPlayer(RadioInfo previous){
  var cloud=CloudRead(previous);
  if(cloud!=null&&cloud.active&&cloud.stateKnown)return cloud;
  foreach(var app in musicApps){try{var r=app.Read(previous);if(r!=null)return r;}catch{}}
  return RadioRead()??cloud;
 }
 static void CheckPlayers(){
  string[] samples={"样本 - 甲 - QQ音乐","甲 - 样本 - 酷狗音乐","甲 - 样本 - 酷我音乐","甲 - 样本"};
  for(int i=0;i<samples.Length;i++){
   var app=musicApps[i];var r=app.Parse(samples[i],null,null);
   if(r==null||r.song!="样本"||r.who!="甲"||r.pos!=-1||app.Parse(app.label,null,null)!=null)throw new Exception(app.label);
   r.total=144;if(!PlayerClock.Pair("01:28c02:24",r)||r.pos!=88||!PlayerClock.Pair("00:03/02:24",r)||r.pos!=3||PlayerClock.Pair("01:10/06:00",r))throw new Exception("clock "+app.label);
  }
 }
}