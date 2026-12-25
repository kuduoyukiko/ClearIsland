using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Windows.Media.Control;
using Forms=System.Windows.Forms;
using Session=Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
partial class Island {
    sealed class Cue {
        public long at;
        public string line;
    }
    public sealed class LyricPreferences {
        public bool enabled=true,online=true;
        public string folder="";
        public int shift;
        public Dictionary<string,string> files=new Dictionary<string,string>();
    }
    LyricPreferences lyricPrefs=new LyricPreferences();
    string lyricSettings { get {return Path.Combine(Path.GetDirectoryName(settings),"lyrics.json");} }
    static readonly Cue[] none=new Cue[0];
    Cue[] cues=none;
    int lyricLoad,lyricIndex=-2;
    string loadedTrack="", lyricStatus="未选择歌词";
    Canvas lyricStrip,lyricPanel;
    readonly DispatcherTimer lyricDue=new DispatcherTimer(DispatcherPriority.Normal);
    double anchorMs,clockAt,speed=1;
    bool hasClock;
    bool HasLyrics {get{return lyricPrefs.enabled&&cues.Length>0&&(radio==null||radio.pos>=0);}}
    string TrackKey {get{return (artist??"").Trim()+"\n"+(title??"").Trim();}}
    void InitLyrics(){
        lyricDue.Tick+=delegate{lyricDue.Stop();AdvanceLyrics();};
        if(qa)return;
        try{
            var p=serializer.Deserialize<LyricPreferences>(File.ReadAllText(lyricSettings));
            if(p!=null&&p.files!=null){lyricPrefs=p;p.shift=Math.Max(-10000,Math.Min(10000,p.shift));}
        }catch{}
    }
    void SaveLyrics(){
        if(qa)return;
        try{Directory.CreateDirectory(Path.GetDirectoryName(settings));File.WriteAllText(lyricSettings,serializer.Serialize(lyricPrefs));}
        catch{MessageBox.Show("无法保存歌词设置，本次选择仍有效。","灵动岛");}
    }
    static readonly Regex tags=new Regex(@"\[(\d{1,4}):([0-5]?\d)(?:[.:](\d{1,3}))?\]");
    static Cue[] ParseLyrics(string text){
        var offset=Regex.Match(text,@"(?i)\[offset:\s*([+-]?\d{1,7})\s*\]");
        int delta=offset.Success?int.Parse(offset.Groups[1].Value):0;
        var list=new List<Cue>();
        foreach(var raw in text.Split('\n')){
            if(raw.Length>4096)continue;
            var stamps=tags.Matches(raw);
            if(stamps.Count==0)continue;
            string line=Regex.Replace(tags.Replace(raw,""),@"<\d{1,4}:\d\d(?:[.:]\d{1,3})?>","").Trim();
            foreach(Match m in stamps){
                long ms=60000L*int.Parse(m.Groups[1].Value)+1000L*int.Parse(m.Groups[2].Value)
                    +int.Parse(m.Groups[3].Value.PadRight(3,'0'))-delta;
                list.Add(new Cue{at=ms,line=line});
            }
        }
        if(!list.Any(c=>c.line.Length>0))return none;
        return list.GroupBy(c=>c.at).OrderBy(g=>g.Key).Select(g=>new Cue{at=g.Key,
            line=String.Join("   /   ",g.Select(v=>v.line).Where(t=>t!="").Distinct())}).ToArray();
    }
    static Cue[] ReadLrc(string file){
        if(String.IsNullOrEmpty(file)||!file.EndsWith(".lrc",StringComparison.OrdinalIgnoreCase))return none;
        var info=new FileInfo(file);
        if(!info.Exists||info.Length>2097152)return none;
        string text;
        try{text=File.ReadAllText(file,new UTF8Encoding(false,true));}
        catch(DecoderFallbackException){text=File.ReadAllText(file,Encoding.GetEncoding(936));}
        return ParseLyrics(text);
    }
    static string MatchLrc(string dir,string song,string performer){
        if(String.IsNullOrWhiteSpace(dir)||String.IsNullOrWhiteSpace(song))return null;
        var keys=new[]{performer+" - "+song,song+" - "+performer,song};
        foreach(string key in keys){
            if(key.IndexOfAny(Path.GetInvalidFileNameChars())>=0)continue;
            string p=Path.Combine(dir,key+".lrc");if(File.Exists(p))return p;
        }
        return null;
    }
    void ResetLyrics(){
        lyricLoad++;waitingForPlay=false;CancelLyricRequest();lyricDue.Stop();loadedTrack="";cues=none;lyricIndex=-2;
        hasClock=false;miniWave=cardWave=null;lyricStrip=lyricPanel=null;
    }
    async void LoadLyrics(bool force=false){
        var key=TrackKey;
        if(!force&&key==loadedTrack)return;
        ResetLyrics();loadedTrack=key;
        if(!lyricPrefs.enabled||String.IsNullOrWhiteSpace(title)){lyricStatus="等待歌曲";if(force)Draw();return;}
        string file;lyricPrefs.files.TryGetValue(key,out file);
        string dir=lyricPrefs.folder,song=title.Trim(),performer=(artist??"").Trim();
        
        int token=lyricLoad;
        lyricStatus="正在读取";
        if(force)Draw();
        Cue[] read=none;
        if(file!=null||!String.IsNullOrEmpty(dir)){
            try{read=await Task.Run(()=>ReadLrc(file??MatchLrc(dir,song,performer)));}catch{}
        }
        if(token!=lyricLoad||key!=TrackKey||!ready||gaming)return;
        lyricStatus=read.Length>0?"本地同步":"未匹配";
        if(read.Length==0&&lyricPrefs.online&&!videoSession&&(!qa||qaNet)){
            read=await LookupOnline(song,performer,lyricAlbum,token,force);
        }
        if(token!=lyricLoad||key!=TrackKey||!ready)return;
        if(gaming)return;cues=read;
        SyncLyrics();Draw();
        if(currentPage=="滚动歌词"&&fly!=null)Page(currentPage);
    }
    void Timeline(Session sender,TimelinePropertiesChangedEventArgs args){
        if(gaming||cues.Length==0)return;
        Dispatcher.BeginInvoke(new Action(()=>{if(sender==session&&ready)SyncLyrics();}));
    }
    void SyncLyrics(){
        lyricDue.Stop();
        if(!HasLyrics||gaming)return;if(session==null){if(radio!=null){hasClock=true;speed=radio.cloud&&playing?1:0;anchorMs=(radio.cloud?radio.clock:radio.pos)*1000;clockAt=motionTime.Elapsed.TotalMilliseconds;AdvanceLyrics();}return;}
        try{
            var info=session.GetTimelineProperties();
            var state=session.GetPlaybackInfo();
            playing=state.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            speed=state.PlaybackRate.GetValueOrDefault(1);
            if(speed<=0||speed>8)speed=1;
            double age=(DateTimeOffset.Now-info.LastUpdatedTime).TotalMilliseconds;
            hasClock=info.LastUpdatedTime.Year>2000||info.EndTime>TimeSpan.Zero||info.Position>TimeSpan.Zero;
            anchorMs=info.Position.TotalMilliseconds+(playing&&age>0&&age<86400000?age*speed:0);
            clockAt=motionTime.Elapsed.TotalMilliseconds;
            if(info.EndTime>TimeSpan.Zero&&anchorMs>info.EndTime.TotalMilliseconds+1000)anchorMs=info.Position.TotalMilliseconds;
            AdvanceLyrics();
        }catch{hasClock=false;lyricDue.Stop();}
    }
    static int CueIndex(Cue[] data,double time){
        int lo=0,hi=data.Length;
        while(lo<hi){int mid=(lo+hi)/2;if(data[mid].at<=time)lo=mid+1;else hi=mid;}
        return lo-1;
    }
    void AdvanceLyrics(){
        lyricDue.Stop();
        if(!hasClock||!HasLyrics||gaming||hidden)return;
        double ms=anchorMs+(playing?(motionTime.Elapsed.TotalMilliseconds-clockAt)*speed:0)+lyricPrefs.shift;
        int next=CueIndex(cues,ms);
        if(next!=lyricIndex){
            bool smooth=next==lyricIndex+1&&lyricIndex>=-1;
            lyricIndex=next;RenderLyrics(smooth);
        }
        if(playing&&speed>0&&next+1<cues.Length){
            lyricDue.Interval=TimeSpan.FromMilliseconds(Math.Max(12,Math.Min(30000,(cues[next+1].at-ms)/speed)));
            lyricDue.Start();
        }
    }
    string LineAt(int i){return i>=0&&i<cues.Length?cues[i].line:"";}
    void RenderLyrics(bool animate){
        bool move=animate&&SystemParameters.ClientAreaAnimation&&!gaming;
        if(lyricStrip!=null)RenderLines(lyricStrip,false,move);
        if(lyricPanel!=null)RenderLines(lyricPanel,true,move);
    }
    void RenderLines(Canvas view,bool detailView,bool move){
        double step=detailView?23:26;
        var old=view.Children.Count>0?view.Children[view.Children.Count-1] as Canvas:null;
        view.Children.Clear();
        var next=new Canvas{Width=view.Width,Height=view.Height};
        int depth=detailView?1:0;
        for(int n=-depth;n<=depth;n++){
            var value=LineAt(lyricIndex+n);
            if(n==0&&value=="")value=hasClock?title:"播放器未提供进度";
            double size=n==0?(detailView?14:14):11;
            var line=Label(next,value,0,(view.Height-size*1.46)*.5+step*n,size,n==0?white:gray,view.Width,n==0);
            line.TextAlignment=TextAlignment.Center;
            line.Measure(new Size(view.Width,double.PositiveInfinity));
            if(n==0&&value.Length>0){
                var measure=new FormattedText(value,System.Globalization.CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
                    new Typeface(line.FontFamily,line.FontStyle,line.FontWeight,line.FontStretch),size,white);
                if(measure.Width>view.Width)line.FontSize=Math.Max(10,size*view.Width/measure.Width);
            }
        }
        if(!move||old==null||!view.IsVisible){view.Children.Add(next);return;}
        var duration=TimeSpan.FromMilliseconds(285);
        var ease=new SineEase{EasingMode=EasingMode.EaseInOut};
        view.Children.Add(old);view.Children.Add(next);
        var outgoing=new TranslateTransform();var incoming=new TranslateTransform();
        old.RenderTransform=outgoing;next.RenderTransform=incoming;
        outgoing.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(0,-step,duration){EasingFunction=ease});
        incoming.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(step,0,duration){EasingFunction=ease,FillBehavior=FillBehavior.Stop});
        var fade=new DoubleAnimation(1,0,duration){EasingFunction=ease};
        fade.Completed+=delegate{view.Children.Remove(old);};
        old.BeginAnimation(UIElement.OpacityProperty,fade);
        next.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,duration){EasingFunction=ease,FillBehavior=FillBehavior.Stop});
    }
    void PlaceLyrics(Canvas bar,Canvas card){
        miniWave=cardWave=null;lyricStrip=lyricPanel=null;
        if(!HasLyrics){if(playing&&lyricPrefs.enabled&&!videoSession&&!String.IsNullOrWhiteSpace(title)){double width=narrow?248:498;var nowBar=Put(bar,new Canvas{Width=width,Height=29,Background=B("#090A0C"),IsHitTestVisible=false},65,1);Glyph(nowBar,"\uE8D6",4,8,13,mint);var caption=Label(nowBar,title+(String.IsNullOrWhiteSpace(artist)?"":" · "+artist),22,4,14,white,width-29,true);caption.TextTrimming=TextTrimming.CharacterEllipsis;caption.TextAlignment=TextAlignment.Center;}return;}
        if(card!=null){
            if(playing)cardWave=Put(card,new WaveView(280,60),14,69);
            lyricPanel=Put(card,new Canvas{Width=280,Height=69,ClipToBounds=true,IsHitTestVisible=false},14,65);
        }
        if(playing){
            double x=65,w=narrow?248:498;
            var mask=Put(bar,new Canvas{Width=w,Height=29,Background=B("#090A0C"),IsHitTestVisible=false},x,1);
            Glyph(mask,"\uE8D6",4,8,13,mint);
            miniWave=Put(mask,new WaveView(w-30,26),22,1.5);
            lyricStrip=Put(mask,new Canvas{Width=w-30,Height=27,ClipToBounds=true},22,1);
        }
        RenderLyrics(false);
    }
    void ChooseLyricSource(bool folder){
        Dismiss();
        if(folder){
            using(var picker=new Forms.FolderBrowserDialog{Description="选择存放 LRC 歌词的目录，支持 歌手 - 歌名.lrc 或 歌名.lrc",SelectedPath=lyricPrefs.folder??""}){
                if(picker.ShowDialog()!=Forms.DialogResult.OK)return;
                lyricPrefs.folder=picker.SelectedPath;
            }
        }else{
            if(String.IsNullOrWhiteSpace(title)){MessageBox.Show("请先在播放器中播放歌曲。","滚动歌词");return;}
            var key=TrackKey;
            using(var picker=new Forms.OpenFileDialog{Title="为当前歌曲选择歌词",Filter="时间轴歌词 (*.lrc)|*.lrc",CheckFileExists=true}){
                if(picker.ShowDialog()!=Forms.DialogResult.OK)return;
                try{
                    if(ReadLrc(picker.FileName).Length==0)throw new InvalidDataException();
                    lyricPrefs.files[key]=picker.FileName;
                }catch{MessageBox.Show("未找到可用的歌词时间戳，请选择带时间标记的 LRC 文件。","滚动歌词");return;}
            }
        }
        lyricPrefs.enabled=true;SaveLyrics();LoadLyrics(true);
    }
    void ShiftLyrics(int amount){
        lyricPrefs.shift=amount==0?0:Math.Max(-10000,Math.Min(10000,lyricPrefs.shift+amount));
        SaveLyrics();SyncLyrics();Page("滚动歌词");
    }
    void LyricMenu(){
        Item("显示滚动歌词","\uE8D6",()=>{lyricPrefs.enabled=!lyricPrefs.enabled;SaveLyrics();if(!lyricPrefs.enabled&&radio!=null){WatchCloud(IntPtr.Zero);radio=null;playing=false;title=artist="";}LoadLyrics(true);Page("滚动歌词");},"",false,lyricPrefs.enabled);
        Item("在线自动匹配","\uE774",()=>{lyricPrefs.online=!lyricPrefs.online;SaveLyrics();LoadLyrics(true);Page("滚动歌词");},lyricPrefs.online?"开启":"关闭",false,lyricPrefs.online);
        Item("选择歌词文件夹","\uE8B7",()=>ChooseLyricSource(true),String.IsNullOrEmpty(lyricPrefs.folder)?"未设置":"已设置");
        Item("为当前歌曲选词","\uE8A5",()=>ChooseLyricSource(false),String.IsNullOrWhiteSpace(title)?"待播放":lyricStatus);
        if(lyricPrefs.files.ContainsKey(TrackKey))Item("取消当前歌曲绑定","\uE711",()=>{lyricPrefs.files.Remove(TrackKey);SaveLyrics();LoadLyrics(true);Page("滚动歌词");});
        Item("重新匹配","\uE72C",()=>LoadLyrics(true));
        Line();
        Item("歌词提前 0.2 秒","\uE893",()=>ShiftLyrics(200));
        Item("歌词延后 0.2 秒","\uE892",()=>ShiftLyrics(-200));
        Item("重置时间偏移","\uE72C",()=>ShiftLyrics(0),(lyricPrefs.shift/1000.0).ToString("+0.0;-0.0;0")+" 秒");
    }
    async Task TestLyrics(){TestTransport();Spectrum.Test();CheckPlayers();CheckFollowClock();TestHiddenClock();
        string folder=Path.Combine(Path.GetTempPath(),"IslandLyrics-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string file=Path.Combine(folder,"同步测试 - 播放进度.lrc");
        try{
            var sample="[offset:100]\n[00:00.10]上一行\n[00:00.80][00:09.1]当前行 · 滚动显示测试\n[00:03.100]下一行\n[00:06.00]长文本排版检查 0123456789 ABCDEFGHIJKLMN 0123456789";
            File.WriteAllText(file,sample,Encoding.GetEncoding(936));
            var selected=MatchLrc(folder,"播放进度","同步测试");
            var list=ReadLrc(selected);
            if(list.Length!=5||list[0].at!=0||list[1].at!=700||list[4].at!=9000||CueIndex(list,699)!=0||
               CueIndex(list,700)!=1||CueIndex(list,-1)!=-1||list[2].line!="下一行"||MatchLrc(folder,"无匹配","")!=null)
                throw new Exception("lyric parse");
            if(ParseLyrics("[00:01.00]A\n[00:01.00]B").Length!=1||ParseLyrics("plain").Length!=0)throw new Exception("lyric tags");
            title="播放进度";artist="同步测试";cues=list;playing=true;hasClock=true;anchorMs=0;clockAt=motionTime.Elapsed.TotalMilliseconds;
            testSpectrum=Environment.GetEnvironmentVariable("QA_SPECTRUM")=="1";
            lyricIndex=-2;Draw();Expand(true);AdvanceLyrics();await Task.Delay(1150);
            if(testSpectrum){
                if(spectrum==null||spectrum.updates<2||miniWave==null||cardWave==null)throw new Exception("spectrum startup");
                File.WriteAllText("spectrum-test.txt","Real output frames="+spectrum.updates+" bands="+Spectrum.Bands);
            }
            if(lyricIndex!=1||!lyricDue.IsEnabled||lyricPanel==null||lyricStrip==null)throw new Exception("lyric timing "+lyricIndex);
            Capture("lyrics-compact","岛");Capture("lyrics-card","媒体");
            playing=false;WaveCheck();if(waveTimer.IsEnabled||spectrum!=null)throw new Exception("spectrum pause");anchorMs=3100;AdvanceLyrics();
            if(lyricIndex!=2||lyricDue.IsEnabled)throw new Exception("lyric pause");
            anchorMs=550;AdvanceLyrics();if(lyricIndex!=0)throw new Exception("seek");
            lyricPrefs.shift=200;AdvanceLyrics();if(lyricIndex!=1)throw new Exception("shift");
            lyricPrefs.shift=0;anchorMs=6100;playing=true;clockAt=motionTime.Elapsed.TotalMilliseconds;AdvanceLyrics();
            await Task.Delay(340);Capture("lyrics-long","媒体");
            radio=new RadioInfo{cloud=true,app="网易云音乐",pos=6,active=true};Draw();await Task.Delay(100);
            foreach(bool run in new[]{true,false}){
                playing=run;Draw();await Task.Delay(80);
                var buttons=floats["媒体"].body.Children.OfType<Border>().Where(b=>b.ToolTip!=null).ToList();
                if(buttons.Count!=3||((TextBlock)buttons[1].Child).Text!=(run?"\uE769":"\uE768"))throw new Exception("local controls "+buttons.Count);
                Capture(run?"local-playing":"local-paused","媒体");
            }
            radio=null;playing=true;Draw();
            if(testSpectrum){retryWave=DateTime.MinValue;WaveCheck();if(spectrum==null)throw new Exception("spectrum resume");}
            SetGameMode(true);if(spectrum!=null||waveTimer.IsEnabled)throw new Exception("game spectrum");testSpectrum=false;if(lyricDue.IsEnabled)throw new Exception("game lyrics");SetGameMode(false);
            ResetLyrics();if(lyricDue.IsEnabled||HasLyrics)throw new Exception("stale lyrics");
            title=artist="";playing=false;Draw();await Settle();
            await TestOnline();await CheckWindowsLyrics(folder);
            File.WriteAllText("lyrics-test.txt","PASS LRC GBK repeat timestamps offset matching advance pause seek shift game reset");
        }finally{if(File.Exists(file))File.Delete(file);Directory.Delete(folder);}
    }
    async Task CheckWindowsLyrics(string folder){
        if(Environment.GetEnvironmentVariable("QA_LYRIC_SESSION")!="1")return;
        var sessions=await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        var activeSession=sessions.GetCurrentSession();
        if(activeSession!=null){
            var p=await activeSession.TryGetMediaPropertiesAsync();
            var timeline=activeSession.GetTimelineProperties();
            File.WriteAllText("lyric-session.txt","active session: type="+p.PlaybackType+" status="+activeSession.GetPlaybackInfo().PlaybackStatus+" hasTitle="+!String.IsNullOrWhiteSpace(p.Title)+" hasArtist="+!String.IsNullOrWhiteSpace(p.Artist)+" albumArtist="+!String.IsNullOrWhiteSpace(p.AlbumArtist)+" hasAlbum="+!String.IsNullOrWhiteSpace(p.AlbumTitle)+" split="+Regex.IsMatch(p.Title??"",@"\s+[-–—]\s+")+" duration="+(timeline.EndTime>TimeSpan.Zero));
            return;
        }
        using(var player=new Windows.Media.Playback.MediaPlayer()){
            player.CommandManager.IsEnabled=false;
            var controls=player.SystemMediaTransportControls;
            var update=controls.DisplayUpdater;
            var timeline=new Windows.Media.SystemMediaTransportControlsTimelineProperties{
                StartTime=TimeSpan.Zero,MinSeekTime=TimeSpan.Zero,MaxSeekTime=TimeSpan.FromSeconds(25),
                EndTime=TimeSpan.FromSeconds(25),Position=TimeSpan.FromSeconds(1.2)};
            try{
                controls.IsPlayEnabled=true;controls.IsPauseEnabled=true;controls.IsEnabled=true;
                update.Type=Windows.Media.MediaPlaybackType.Music;
                update.MusicProperties.Title="播放进度";update.MusicProperties.Artist="同步测试";update.Update();
                controls.PlaybackStatus=Windows.Media.MediaPlaybackStatus.Playing;
                controls.UpdateTimelineProperties(timeline);
                for(int attempt=0;attempt<30&&sessions.GetCurrentSession()==null;attempt++)await Task.Delay(100);
                if(sessions.GetCurrentSession()==null){File.WriteAllText("lyric-session.txt","no published session");return;}
                manager=sessions;lyricPrefs.folder=folder;Bind();
                for(int attempt=0;attempt<25&&!HasLyrics;attempt++)await Task.Delay(80);
                if(!HasLyrics||!playing||!hasClock||lyricIndex!=1)throw new Exception("SMTC start "+HasLyrics+" "+playing+" "+hasClock+" "+lyricIndex);
                controls.PlaybackStatus=Windows.Media.MediaPlaybackStatus.Paused;
                timeline.Position=TimeSpan.FromSeconds(3.5);controls.UpdateTimelineProperties(timeline);
                await Task.Delay(650);
                if(lyricIndex!=2||playing||lyricDue.IsEnabled)throw new Exception("SMTC pause seek "+lyricIndex);
                timeline.Position=TimeSpan.FromSeconds(0.3);controls.UpdateTimelineProperties(timeline);
                await Task.Delay(620);
                if(lyricIndex!=0)throw new Exception("SMTC backward "+lyricIndex);
                controls.PlaybackStatus=Windows.Media.MediaPlaybackStatus.Playing;
                controls.UpdateTimelineProperties(timeline);
                await Task.Delay(950);
                if(!playing||lyricIndex!=1)throw new Exception("SMTC resume "+lyricIndex);
                update.MusicProperties.Title="无匹配";update.Update();
                await Task.Delay(610);
                if(HasLyrics||lyricDue.IsEnabled)throw new Exception("SMTC change");
                if(Environment.GetEnvironmentVariable("QA_LYRICS_NET")=="1"){
                    qaNet=true;
                    timeline.EndTime=TimeSpan.FromSeconds(258);timeline.MaxSeekTime=timeline.EndTime;
                    timeline.Position=TimeSpan.FromSeconds(45);controls.UpdateTimelineProperties(timeline);
                    update.MusicProperties.Title="Amazing Grace";update.MusicProperties.Artist="Kenny Rogers";update.Update();
                    for(int n=0;n<220&&!HasLyrics;n++)await Task.Delay(100);
                    if(!HasLyrics||!hasClock||!playing||lyricStatus!="在线同步"||lyricStrip==null||lyricPanel==null)throw new Exception("SMTC online "+lyricStatus);
                    controls.PlaybackStatus=Windows.Media.MediaPlaybackStatus.Paused;
                    await Task.Delay(550);
                    if(lyricDue.IsEnabled||playing)throw new Exception("SMTC online pause");
                    File.WriteAllText("sm-online-test.txt","PASS automatic Windows media -> LRCLIB -> timed lyrics -> pause");
                }
                File.WriteAllText("lyric-session.txt","PASS Windows session, LRC auto match, pause, seek, resume, change");
            }finally{
                if(session!=null){session.TimelinePropertiesChanged-=Timeline;session.MediaPropertiesChanged-=Metadata;session.PlaybackInfoChanged-=Playback;}
                session=null;manager=null;qaNet=false;version++;ResetLyrics();lyricPrefs.folder="";
                controls.IsEnabled=false;title=artist="";playing=false;Draw();
            }
        }
    }
}
