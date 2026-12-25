using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Automation;

partial class Island {
    delegate bool QQWindowCallback(IntPtr window, IntPtr state);
    [DllImport("user32.dll")]
    static extern bool EnumWindows(QQWindowCallback callback, IntPtr state);

    // The visible main-window handle is zero when QQ is in the notification area.
    // Use only the navigation button. Conversation badges include muted chats.
    static readonly Regex qqNavLabel = new Regex(
        @"^\s*消息\s*[,，:：]?\s*[(（]?\s*([0-9]{1,5}\+?)\s*条未读(?:消息)?\s*[)）]?\s*$");
    static string NavCount(string label) {
        if (String.IsNullOrEmpty(label) || label.Length > 40) return null;
        var m = qqNavLabel.Match(label);
        if (m.Success) return m.Groups[1].Value;
        return label.Trim()=="消息" ? "0" : null;
    }

    IntPtr qqNavHandle;
    bool navHidden;
    readonly object navLock=new object();
    AutomationElement cachedNav;
    int cachedPid,navLookups,navHits;
    string ReadQQNavigation() {
        lock(navLock){
            if(cachedNav!=null){
                int owner;
                GetWindowThreadProcessId(qqNavHandle,out owner);
                if(owner==cachedPid){
                    try {
                        var count=NavCount(cachedNav.Current.Name);
                        if(count!=null){navHits++;return count;}
                    } catch(ElementNotAvailableException) {}
                      catch(InvalidOperationException) {}
                      catch(COMException) {}
                      catch(UnauthorizedAccessException) {}
                }
                cachedNav=null;
            }
            return FindQQNavigation();
        }
    }
    string FindQQNavigation() {
        navLookups++;
        var ids = new HashSet<int>();
        using (var current=Process.GetCurrentProcess()) {
            foreach (var name in new[]{"QQ","QQNT"})
                foreach (var process in Process.GetProcessesByName(name))
                    using (process) {
                        try { if (process.SessionId==current.SessionId) ids.Add(process.Id); }
                        catch (InvalidOperationException) {}
                        catch (System.ComponentModel.Win32Exception) {}
                    }
        }
        if (ids.Count==0) return null;
        var windows=new List<IntPtr>();
        EnumWindows(delegate(IntPtr h,IntPtr unused) {
            int pid; GetWindowThreadProcessId(h,out pid);
            if (!ids.Contains(pid)) return true;
            var type=new StringBuilder(64); GetClassName(h,type,64);
            if (type.ToString()!="Chrome_WidgetWin_1") return true;
            if (h==qqNavHandle) windows.Insert(0,h); else windows.Add(h);
            return true;
        },IntPtr.Zero);
        var nav=new AndCondition(new PropertyCondition(AutomationElement.ClassNameProperty,"nav-item"),
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button));
        foreach (var h in windows) {
            try {
                var root=AutomationElement.FromHandle(h);
                foreach (AutomationElement button in root.FindAll(TreeScope.Descendants,nav)) {
                    var count=NavCount(button.Current.Name);
                    if (count==null) continue;
                    cachedNav=button;cachedPid=button.Current.ProcessId;
                    qqNavHandle=h; navHidden=!IsWindowVisible(h);
                    return count;
                }
            } catch (ElementNotAvailableException) {}
              catch (InvalidOperationException) {}
              catch (COMException) {}
              catch (UnauthorizedAccessException) {}
        }
        return null;
    }

    async Task TestQQNavigation() {
        if (NavCount("消息 99+条未读")!="99+" || NavCount("消息")!="0" ||
            NavCount("12条未读")!=null || NavCount("消息 12345678")!=null)
            throw new Exception("navigation parsing");
        var count=await Task.Run(()=>ReadQQNavigation());
        if (!String.IsNullOrEmpty(count)) {
            var cold=Stopwatch.StartNew();
            for(int check=0;check<10;check++){cachedNav=null;await Task.Run(()=>ReadQQNavigation());}
            cold.Stop();
            var hits=navHits;
            var elapsed=Stopwatch.StartNew();
            for(int check=0;check<10;check++)await Task.Run(()=>ReadQQNavigation());
            elapsed.Stop();
            if(navHits-hits<9)throw new Exception("QQ cache miss");
            System.IO.File.WriteAllText("nav-cache-test.txt","fullScan10ms="+cold.ElapsedMilliseconds+" cached10ms="+elapsed.ElapsedMilliseconds+" cacheHits="+(navHits-hits));
        }
        if (!String.IsNullOrEmpty(count) && count!="0") {
            ShowAlert("QQ",count,false,true);
            await Task.Delay(400);
            if (AlertText()!="未读 "+count+" 条") throw new Exception("QQ live count");
            Capture("qq-navigation","岛");
            SetQQTotal(count);await Task.Delay(420);
            if(!qqBubble.IsVisible||qqCount.Text!=count||qqSlot.IntersectsWith(Bounds(sequence[0])))throw new Exception("live unread bubble");
            var pic=new System.Windows.Media.Imaging.RenderTargetBitmap((int)qqPill.Width*3,102,288,288,System.Windows.Media.PixelFormats.Pbgra32);
            pic.Render(qqPill);
            var enc=new System.Windows.Media.Imaging.PngBitmapEncoder();enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(pic));
            using(var file=System.IO.File.Create("qq-pill.png"))enc.Save(file);
            if(Environment.GetEnvironmentVariable("QA_ACTIVATE_QQ")=="yes"&&navHidden){
                var handle=qqNavHandle;
                try{
                    qqBubble.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,Environment.TickCount,System.Windows.Input.MouseButton.Left){RoutedEvent=System.Windows.UIElement.MouseLeftButtonUpEvent});
                    await Task.Delay(650);
                    if(!IsWindowVisible(handle)||IsIconic(handle)||!qqBubble.IsVisible)throw new Exception("open QQ");
                }finally{if(OwnsQQPanel(handle))ShowWindowAsync(handle,0);}
                await Task.Delay(320);
            }
            EndAlert(); await Task.Delay(320); rounds.Remove("QQ"); alertAt=-60000;
        }
        SetQQTotal("12");SetQQTotal("1");if(!qqBubble.IsVisible||qqCount.Text!="1")throw new Exception("partial unread");
        SetQQTotal("0");if(qqBubble.IsVisible)throw new Exception("zero unread");
        System.IO.File.WriteAllText("qq-navigation-test.txt","hidden="+navHidden+" count="+(count??"unavailable"));
    }
}