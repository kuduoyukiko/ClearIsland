using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

partial class Island {
 [ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface SessionManager {void A();void B();void Sessions(out AudioList list);}
 [ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface AudioList {void Count(out int count);void Get(int index,[MarshalAs(UnmanagedType.IUnknown)]out object item);}
 [ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface AudioItem {void State(out int state);void A();void B();void C();void D();void E();void F();void G();void H();void I();void J();void Pid(out uint pid);}
 static void FreeAudio(object o){if(o!=null)Marshal.ReleaseComObject(o);}
  [ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface PlayerPeak {void Peak(out float value);}
 static bool? CloudActive(HashSet<uint> ids,bool checkPeak=false){
  Enumerator e=null;Endpoint d=null;object mgr=null;AudioList list=null;
  try{
   e=(Enumerator)new MM();e.Default(0,1,out d);
   Guid iid=typeof(SessionManager).GUID;d.Activate(ref iid,23,IntPtr.Zero,out mgr);
   ((SessionManager)mgr).Sessions(out list);int count;list.Count(out count);bool seen=false;
   for(int i=0;i<count;i++){
    object o=null;
    try{list.Get(i,out o);var s=(AudioItem)o;uint pid;s.Pid(out pid);if(ids.Contains(pid)){seen=true;int state;s.State(out state);if(state==1){if(checkPeak){float peak;((PlayerPeak)o).Peak(out peak);if(peak<0.00001f)continue;}return true;}}}
    catch{}finally{FreeAudio(o);}
   }
   return seen?(bool?)false:null;
  }catch{return null;}finally{FreeAudio(list);FreeAudio(mgr);FreeAudio(d);FreeAudio(e);}
 }
 static class CloudDb {
  const string dll="winsqlite3.dll";
  [DllImport(dll)]static extern int sqlite3_open_v2(byte[] filename,out IntPtr db,int flags,IntPtr vfs);
  [DllImport(dll)]static extern int sqlite3_prepare16_v2(IntPtr db,[MarshalAs(UnmanagedType.LPWStr)]string sql,int size,out IntPtr stmt,IntPtr tail);
  [DllImport(dll)]static extern int sqlite3_step(IntPtr stmt);
  [DllImport(dll)]static extern IntPtr sqlite3_column_text16(IntPtr stmt,int i);
  [DllImport(dll)]static extern long sqlite3_column_int64(IntPtr stmt,int i);
  [DllImport(dll)]static extern int sqlite3_finalize(IntPtr stmt);
  [DllImport(dll)]static extern int sqlite3_close(IntPtr db);
  public class Track {public long id{get;set;}public string name{get;set;}public int duration{get;set;} public Artist[] artists{get;set;}}
  public class Artist {public string name{get;set;}}
  public class Entry {public Track track{get;set;}}
  public class QueueData {public Entry[] list{get;set;}}
  static bool Matches(Track t,RadioInfo r){
   return t!=null&&t.id>0&&t.duration>0&&LyricNorm(t.name)==LyricNorm(r.song)&&t.artists!=null&&
    Array.Exists(t.artists,x=>x!=null&&!String.IsNullOrWhiteSpace(x.name)&&r.who.IndexOf(x.name,StringComparison.OrdinalIgnoreCase)>=0);
  }
  public static void FromQueue(RadioInfo r){
   try{
    var file=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Netease\CloudMusic\webdata\file\playingList");
    if(!System.IO.File.Exists(file)||new System.IO.FileInfo(file).Length>12582912)return;
    var queue=new JavaScriptSerializer{MaxJsonLength=12582912}.Deserialize<QueueData>(System.IO.File.ReadAllText(file));
    Track match=null;
    foreach(var e in queue.list){
     if(e==null||!Matches(e.track,r))continue;
     if(match!=null&&match.id!=e.track.id)return;
     match=e.track;
    }
    if(match!=null){r.cloudId=match.id;r.total=match.duration/1000;}
   }catch{}
  }
  public static void Fill(RadioInfo r){
   IntPtr db=IntPtr.Zero,stmt=IntPtr.Zero;
   try{
    var path=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Netease\CloudMusic\Library\webdb.dat");
    if(sqlite3_open_v2(Encoding.UTF8.GetBytes(path+"\0"),out db,1,IntPtr.Zero)!=0)return;
    if(sqlite3_prepare16_v2(db,"SELECT playtime,jsonStr FROM historyTracks ORDER BY playtime DESC LIMIT 1",-1,out stmt,IntPtr.Zero)!=0||sqlite3_step(stmt)!=100)return;
    var t=new JavaScriptSerializer().Deserialize<Track>(Marshal.PtrToStringUni(sqlite3_column_text16(stmt,1)));
    if(t==null||t.id<=0||t.duration<=0||LyricNorm(t.name)!=LyricNorm(r.song)||t.artists==null||
      !Array.Exists(t.artists,x=>!String.IsNullOrWhiteSpace(x.name)&&r.who.IndexOf(x.name,StringComparison.OrdinalIgnoreCase)>=0))return;
    r.cloudId=t.id;r.total=t.duration/1000;
    long age=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()-sqlite3_column_int64(stmt,0);
    if(age>=0&&age<t.duration)r.history=(int)(age/1000);
   }catch{}finally{if(stmt!=IntPtr.Zero)sqlite3_finalize(stmt);if(db!=IntPtr.Zero)sqlite3_close(db);}
  }
 }
 static RadioInfo CloudRead(RadioInfo previous){
  IntPtr hwnd=IntPtr.Zero;string caption=null;var ids=new HashSet<uint>();
  foreach(var p in Process.GetProcessesByName("cloudmusic"))using(p)try{ids.Add((uint)p.Id);var c=p.MainWindowTitle;if(c.Contains(" - ")){caption=c;hwnd=p.MainWindowHandle;}}catch{}
  if(caption==null)hwnd=CloudWindow.Locate(ids,out caption);
  if(caption==null)return null;
  int split=caption.LastIndexOf(" - ",StringComparison.Ordinal);
  var r=new RadioInfo{cloud=true,song=caption.Substring(0,split).Trim(),who=caption.Substring(split+3).Trim(),pos=-1,app="网易云音乐"};
  if(r.song.Length==0||r.who.Length==0)return null;
  r.window=hwnd;
  bool same=previous!=null&&previous.cloud&&previous.window==hwnd&&previous.song==r.song&&previous.who==r.who;
  bool? active=CloudActive(ids,same&&previous.holdPause);
  if(same&&previous.holdPause&&Stopwatch.GetTimestamp()<previous.pauseUntil){active=false;r.pauseUntil=previous.pauseUntil;}
  r.holdPause=same&&previous.holdPause&&active!=true;r.active=active??true;r.stateKnown=active.HasValue;
  if(!same||previous.cloudId==0&&previous.attempts<5){CloudDb.Fill(r);if(!same&&r.cloudId==0)CloudDb.FromQueue(r);r.attempts=same?previous.attempts+1:1;}
  else{r.total=previous.total;r.cloudId=previous.cloudId;r.attempts=previous.attempts;}
  try{PlayerClock.CloudTime(hwnd,r);}catch{}
  ApplyReading(r,same?previous:null,!PlayerClock.IsWindowVisible(hwnd),Stopwatch.GetTimestamp(),previous==null);
  return r;
 }
 static void FollowClock(RadioInfo r,RadioInfo prior,long stamp,bool joining){
  r.stamp=stamp;
  r.measured=r.pos>=0;
  if(r.measured)r.clock=r.pos;
  else if(prior!=null){
   double step=Math.Max(0,(stamp-prior.stamp)/(double)Stopwatch.Frequency);
   r.clock=prior.clock+(prior.active&&r.active?step:0);
   if(r.total>0&&r.clock>=r.total&&prior.clock<r.total+1)r.clock%=r.total;
  }else r.clock=joining&&r.history>=0?r.history:0;
  r.pos=(int)r.clock;
 }
 static void CheckFollowClock(){
  var a=new RadioInfo{pos=37,active=true};long s=Stopwatch.Frequency;
  FollowClock(a,null,s,true);
  int[] input={-1,-1,-1,-1,-1,6,-1,94};
  int[] output={38,38,38,38,39,6,7,94};
  for(int i=0;i<input.Length;i++){
   var b=new RadioInfo{pos=input[i],active=i!=1&&i!=2,total=150};
   FollowClock(b,a,s*(i+2),false);
   if(b.pos!=output[i])throw new Exception("cloud playback "+i);
   a=b;
  }
  var next=new RadioInfo{pos=-1,history=95};FollowClock(next,null,s,false);
  if(next.pos!=0)throw new Exception("stale clock");
 }
 sealed class CloudText {public CloudText lrc{get;set;}public string lyric{get;set;}}
 static async Task<Cue[]> CloudLyrics(long id,CancellationToken token){
  if(id<=0)return none;
  try{
   using(var response=await LyricService.web.GetAsync("https://music.163.com/api/song/lyric?id="+id+"&lv=-1&kv=-1&tv=-1",token).ConfigureAwait(false)){
    response.EnsureSuccessStatusCode();
    var data=new JavaScriptSerializer().Deserialize<CloudText>(await response.Content.ReadAsStringAsync());
    if(data!=null&&data.lrc!=null&&!String.IsNullOrEmpty(data.lrc.lyric))return ParseLyrics(data.lrc.lyric);
   }
  }catch{token.ThrowIfCancellationRequested();}
  return none;
 }
}