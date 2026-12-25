using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Net.Http;
using System.Web.Script.Serialization;
using System.IO;

partial class Island {
    public sealed class LyricMatch {
        public long id {get;set;}
        public string trackName {get;set;}
        public string artistName {get;set;}
        public string albumName {get;set;}
        public double? duration {get;set;}
        public bool instrumental {get;set;}
        public bool hasSyncedLyrics {get;set;}
        public string syncedLyrics {get;set;}
    }
    static class LyricService {
        internal static readonly HttpClient web=new HttpClient(new HttpClientHandler{
            AllowAutoRedirect=false,UseCookies=false,
            AutomaticDecompression=System.Net.DecompressionMethods.GZip|System.Net.DecompressionMethods.Deflate
        }){BaseAddress=new Uri("https://lrclib.net/"),Timeout=TimeSpan.FromSeconds(9),MaxResponseContentBufferSize=2097152};
        internal static readonly SemaphoreSlim gate=new SemaphoreSlim(1,1);
        internal static DateTime next;
        static LyricService(){
            web.DefaultRequestHeaders.UserAgent.ParseAdd("ClearIsland/1.1 (Windows desktop lyrics)");
            web.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        }
    }
    CancellationTokenSource lyricRequest;
    string lyricAlbum="";
    bool videoSession,waitingForPlay,qaNet;
    readonly Dictionary<string,Cue[]> lyricCache=new Dictionary<string,Cue[]>();
    readonly Queue<string> lyricOrder=new Queue<string>();
    void CancelLyricRequest(){
        var current=lyricRequest;lyricRequest=null;
        if(current!=null)current.Cancel();
    }
    static string LyricNorm(string s){
        return Regex.Replace((s??"").Normalize(NormalizationForm.FormKC).ToLowerInvariant(),@"[^\p{L}\p{Nd}]","");
    }
    static bool SameArtist(string a,string b){
        string x=LyricNorm(a),y=LyricNorm(b);
        if(x==""||y=="")return false;
        if(x==y)return true;
        string split=@"(?i)\s*(?:,|、|;|/|&|\bfeat\.?\s+|\bft\.?\s+)\s*";
        return Regex.Split(a,split).Select(LyricNorm).Contains(y)||Regex.Split(b,split).Select(LyricNorm).Contains(x);
    }
    static LyricMatch BestLyrics(IEnumerable<LyricMatch> rows,string song,string who,string album,double seconds){
        LyricMatch best=null;double score=Double.MaxValue;
        string key=LyricNorm(song),record=LyricNorm(album);
        if(key.Length==0)return null;
        bool unknown=String.IsNullOrWhiteSpace(who);
        string singer=null;bool ambiguous=false;
        foreach(var entry in rows){
            if(entry==null||entry.id<1||entry.instrumental||!entry.hasSyncedLyrics||key!=LyricNorm(entry.trackName))continue;
            if(!unknown&&!SameArtist(who,entry.artistName))continue;
            bool timed=seconds>0&&entry.duration.GetValueOrDefault()>0;
            double distance=timed?Math.Abs(seconds-entry.duration.Value):0;
            if(distance>3.5)continue;
            if(unknown){
                if(!timed||distance>1.8||String.IsNullOrWhiteSpace(entry.artistName))continue;
                if(record.Length>0&&record!=LyricNorm(entry.albumName))continue;
                var candidate=LyricNorm(entry.artistName);
                if(singer!=null&&singer!=candidate)ambiguous=true;
                singer=candidate;
            }
            double rank=distance+(timed?0:4)+(record!=""&&record!=LyricNorm(entry.albumName)?2:0)
                +(LyricNorm(who)==LyricNorm(entry.artistName)?0:1);
            if(rank<score){score=rank;best=entry;}
        }
        return ambiguous?null:best;
    }
    static async Task<T> LyricsJson<T>(string relative,CancellationToken cancellation) where T:class {
        await LyricService.gate.WaitAsync(cancellation).ConfigureAwait(false);
        try{
            var delay=LyricService.next-DateTime.UtcNow;
            if(delay.TotalSeconds>10)throw new HttpRequestException("rate");
            if(delay.TotalMilliseconds>0)await Task.Delay(delay,cancellation).ConfigureAwait(false);
            using(var response=await LyricService.web.GetAsync(relative,cancellation).ConfigureAwait(false)){
                if((int)response.StatusCode==429||(int)response.StatusCode==503){
                    var retry=response.Headers.RetryAfter;
                    double seconds=retry==null?30:retry.Delta.HasValue?retry.Delta.Value.TotalSeconds:
                        (retry.Date.GetValueOrDefault()-DateTimeOffset.UtcNow).TotalSeconds;
                    LyricService.next=DateTime.UtcNow.AddSeconds(Math.Max(1,seconds)+.5+new Random().NextDouble());
                    throw new HttpRequestException("rate");
                }
                if((int)response.StatusCode==404)return null;
                response.EnsureSuccessStatusCode();
                string text=await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                cancellation.ThrowIfCancellationRequested();
                return new JavaScriptSerializer{MaxJsonLength=2097152,RecursionLimit=20}.Deserialize<T>(text);
            }
        }finally{
            if(LyricService.next<DateTime.UtcNow)LyricService.next=DateTime.UtcNow.AddMilliseconds(300);
            LyricService.gate.Release();
        }
    }
    static async Task<Cue[]> FindOnlineLyrics(string song,string who,string album,double seconds,CancellationToken cancel){
        string query="api/v2/search?track_name="+Uri.EscapeDataString(song);
        if(!String.IsNullOrEmpty(who))query+="&artist_name="+Uri.EscapeDataString(who);
        var matches=await LyricsJson<LyricMatch[]>(query,cancel).ConfigureAwait(false);
        var selected=BestLyrics(matches??new LyricMatch[0],song,who,album,seconds);
        if(selected==null&&LyricNorm(who).Length>0&&Regex.IsMatch(who,@"[,、;/&]")){
            var artist1=Regex.Split(who,@"[,、;/&]")[0].Trim();
            if(artist1.Length>0){
                matches=await LyricsJson<LyricMatch[]>("api/v2/search?track_name="+Uri.EscapeDataString(song)+"&artist_name="+Uri.EscapeDataString(artist1),cancel).ConfigureAwait(false);
                selected=BestLyrics(matches??new LyricMatch[0],song,who,album,seconds);
            }
        }
        if(selected==null&&String.IsNullOrEmpty(who)){
            var parts=Regex.Split(song,@"\s+[-–—]\s+");
            if(parts.Length==2&&parts[0].Length>0&&parts[1].Length>0){
                for(int index=0;index<2&&selected==null;index++){
                    string query2="api/v2/search?track_name="+Uri.EscapeDataString(parts[index])+"&artist_name="+Uri.EscapeDataString(parts[1-index]);
                    var splitMatches=await LyricsJson<LyricMatch[]>(query2,cancel).ConfigureAwait(false);
                    selected=BestLyrics(splitMatches??new LyricMatch[0],parts[index],parts[1-index],album,seconds);
                }
            }
        }
        if(selected==null)return none;
        var result=await LyricsJson<LyricMatch>("api/get/"+selected.id,cancel).ConfigureAwait(false);
        if(result==null||result.id!=selected.id||String.IsNullOrWhiteSpace(result.syncedLyrics)||result.syncedLyrics.Length>262144)return none;
        cancel.ThrowIfCancellationRequested();
        return ParseLyrics(result.syncedLyrics);
    }
    double TrackSeconds(){if(session==null&&radio!=null)return radio.total;
        try{var info=session.GetTimelineProperties();return (info.EndTime-info.StartTime).TotalSeconds;}catch{return 0;}
    }
    async Task<Cue[]> LookupOnline(string song,string who,string album,int generation,bool refresh){
        if(!playing){waitingForPlay=true;lyricStatus="待播放";return none;}
        if(song.Length>240||who.Length>180||song.Contains(@":\")||song.Contains("://")||who.Contains("://")){
            lyricStatus="缺少信息";return none;
        }
        var cts=new CancellationTokenSource();
        lyricRequest=cts;
        try{
            lyricStatus="在线匹配";
            await Task.Delay(420,cts.Token);
            if(generation!=lyricLoad||gaming||!ready)return none;
            if(!playing){waitingForPlay=true;lyricStatus="待播放";return none;}
            double seconds=TrackSeconds();
            if(String.IsNullOrEmpty(who)&&seconds<=0&&!Regex.IsMatch(song,@"\s+[-–—]\s+")){lyricStatus="缺少信息";return none;}
            string key=TrackKey+"\n"+album+"\n"+Math.Round(seconds);
            Cue[] found;
            if(!refresh&&lyricCache.TryGetValue(key,out found)){lyricStatus="在线缓存";return found;}
            long cloudTrack=radio!=null&&radio.cloud?radio.cloudId:0;
            found=radio==null||!radio.cloud&&radio.app!=null?none:radio.cloud?await CloudLyrics(cloudTrack,cts.Token):await RadioLyrics(song,who,seconds,cts.Token);
            if(found.Length==0){
                try{found=await FindOnlineLyrics(song,who,album,seconds,cts.Token);}
                catch{if(cloudTrack<=0||cts.IsCancellationRequested)throw;}
            }
            if(found.Length==0&&cloudTrack>0){
                foreach(int delay in new[]{4500,18000}){
                    await Task.Delay(delay,cts.Token);
                    if(generation!=lyricLoad||gaming||!ready)return none;
                    if(!playing){waitingForPlay=true;return none;}
                    found=await CloudLyrics(cloudTrack,cts.Token);
                    if(found.Length>0)break;
                }
            }
            if(cts.IsCancellationRequested||generation!=lyricLoad||gaming)return none;
            if(found.Length>0){
                if(!lyricCache.ContainsKey(key))lyricOrder.Enqueue(key);
                lyricCache[key]=found;
                while(lyricOrder.Count>12)lyricCache.Remove(lyricOrder.Dequeue());
                lyricStatus="在线同步";
            }else lyricStatus="未匹配";
            return found;
        }catch(OperationCanceledException){if(generation==lyricLoad&&!gaming)lyricStatus="请求超时";}
        catch(HttpRequestException e){if(generation==lyricLoad)lyricStatus=e.Message=="rate"?"稍后重试":"网络异常";}
        catch{if(generation==lyricLoad)lyricStatus="匹配失败";}
        finally{if(lyricRequest==cts)lyricRequest=null;cts.Dispose();}
        return none;
    }
    async Task TestOnline(){
        var items=new[]{
            new LyricMatch{id=1,artistName="甲",trackName="示例",duration=222,hasSyncedLyrics=true},
            new LyricMatch{id=2,artistName="乙",trackName="示例",duration=200,hasSyncedLyrics=true},
            new LyricMatch{id=3,artistName="甲",trackName="示例 (Live)",duration=200,hasSyncedLyrics=true},
            new LyricMatch{id=4,artistName="甲",trackName="示例",duration=201,hasSyncedLyrics=true}};
        if(BestLyrics(items,"示例","甲","",200).id!=4||BestLyrics(items,"示例","丙","",200)!=null||
            BestLyrics(items,"示例","甲","",180)!=null)throw new Exception("match ranking");
        if(BestLyrics(items,"示例","","",222).id!=1||BestLyrics(items,"示例","","",200)!=null||BestLyrics(items,"示例","","",0)!=null)throw new Exception("artist fallback");
        var abort=new CancellationTokenSource();abort.Cancel();
        try{await FindOnlineLyrics("测试","测试","",100,abort.Token);throw new Exception("cancel");}
        catch(OperationCanceledException){}finally{abort.Dispose();}
        if(Environment.GetEnvironmentVariable("QA_LYRICS_NET")!="1")return;
        qaNet=true;title="Amazing Grace";artist="Kenny Rogers";playing=true;
        LoadLyrics();
        await Task.Delay(80);ResetLyrics();
        if(lyricRequest!=null||HasLyrics)throw new Exception("old track");
        LoadLyrics();
        for(int i=0;i<215&&!HasLyrics;i++){await Task.Delay(100);if(lyricRequest==null)break;}
        if(cues.Length<2)throw new Exception("no timed text "+lyricStatus);
        int lines=cues.Length;
        ResetLyrics();LoadLyrics();
        await Task.Delay(680);
        if(cues.Length!=lines||lyricStatus!="在线缓存")throw new Exception("cache");
        File.WriteAllText("online-test.txt","PASS auto-match, metadata ranking, cancellation, cache, timed lines="+lines);
        ResetLyrics();lyricCache.Clear();lyricOrder.Clear();title=artist="";playing=false;qaNet=false;Draw();
    }
}