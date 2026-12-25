using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Input;
using Forms=System.Windows.Forms;
using Box=System.Drawing.Rectangle;
using Pt=System.Drawing.Point;
partial class Island {
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out RECT r);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h,ref Pt point);
    bool autoGame=true, mediaPending;
    volatile bool gaming;
    IntPtr foregroundHook;
    AlertEvent gameEvent;
    readonly DispatcherTimer gameSwitch=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(180)};
    static bool Covers(Box r,Box screen,int tol){
        return r.Left<=screen.Left+tol && r.Top<=screen.Top+tol &&
            r.Right>=screen.Right-tol && r.Bottom>=screen.Bottom-tol;
    }
    static bool IsGameSurface(string name,Box client,Box bounds,Box work,int style,int ex,bool maximized){
        switch(name){
            case "Progman":case "WorkerW":case "Shell_TrayWnd":case "Shell_SecondaryTrayWnd":
            case "MultitaskingViewFrame":case "Windows.UI.Input.InputSite.WindowClass":
            case "TaskSwitcherWnd":case "#32768":case "tooltips_class32":return false;
        }
        // Ignore tool windows, transparent overlays and child controls.
        if((ex&0x080000a0)!=0||(style&0x40000000)!=0)return false;
        bool gameClass=name=="UnityWndClass"||name=="UnrealWindow"||name=="SDL_app"||
            name=="SDL3_app"||name=="GLFW30"||name=="LWJGL"||name=="Valve001";
        bool framed=(style&0x00c00000)==0x00c00000;
        if(Covers(client,bounds,2)){
            if(maximized&&framed&&!gameClass&&Covers(bounds,work,0)&&bounds==work)return false;
            return true;
        }
        if(!Covers(client,work,2))return false;
        if(gameClass)return true;
        // A normal maximized browser often custom-draws its title bar.
        return !framed&&(style&0x00040000)==0&&!name.StartsWith("Chrome_WidgetWin_")&&
            name!="MozillaWindowClass"&&name!="ApplicationFrameWindow";
    }
    bool GameWindow(IntPtr h){
        if(h==IntPtr.Zero||!IsWindowVisible(h)||IsIconic(h))return false;
        RECT r;var origin=new Pt();
        if(!GetClientRect(h,out r)||!ClientToScreen(h,ref origin))return false;
        var screen=Forms.Screen.FromHandle(h);
        var client=new Box(origin.X,origin.Y,r.right-r.left,r.bottom-r.top);
        if(!Covers(client,screen.WorkingArea,2))return false;
        var name=new System.Text.StringBuilder(100);GetClassName(h,name,name.Capacity);
        return IsGameSurface(name.ToString(),client,screen.Bounds,screen.WorkingArea,
            GetWindowLong(h,-16),GetWindowLong(h,-20),IsZoomed(h));
    }
    void WatchGames(){
        if(qa)return;
        gameSwitch.Tick+=delegate{gameSwitch.Stop();CheckGame(true);};
        gameEvent=delegate{
            if(!ready||!autoGame)return;
            Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>CheckGame(false)));
        };
        foregroundHook=SetWinEventHook(3,3,IntPtr.Zero,gameEvent,0,0,0);
        CheckGame(true);
    }
    void StopGameWatch(){
        gameSwitch.Stop();
        if(foregroundHook!=IntPtr.Zero)UnhookWinEvent(foregroundHook);
    }
    void CheckGame(bool immediate){
        if(!ready||qa)return;
        var h=GetForegroundWindow();
        bool next=autoGame&&GameWindow(h);
        if(gaming&&autoGame&&!next&&!immediate){
            if(!gameSwitch.IsEnabled)gameSwitch.Start();
            return;
        }
        if(next||!autoGame)gameSwitch.Stop();
        SetGameMode(next);
    }
    void SetGameMode(bool enter){
        if(gaming==enter)return;
        gaming=enter;
        tick.Interval=TimeSpan.FromSeconds(enter?3:1);
        if(enter){
            StopWave();version++;CancelLyricRequest();lyricDue.Stop();if(session!=null||radio!=null)mediaPending=true;
            Dismiss();StopMorph();StopFrames();
            if(activeCard!=null||dragging)Mouse.Capture(null);
            if(activeCard!=null)FinishMove(false);
            if(alertSource!=null)EndAlert();
            opened=locked;
            foreach(var f in sequence)Display(f,false,true,0);
            if(qqBubble!=null)qqBubble.Hide();
            qqSlot=Box.Empty;wasHidden=true;
            hover.Stop();leave.Stop();anim.Stop();
            tray.Text="灵动岛 · 游戏模式";
            return;
        }
        tray.Text="灵动岛";
        // Avoid averaging the entire game session into the first live sample.
        previous.Clear();stamp=0;changedNic=true;
        long idle,kernel,user;
        if(GetSystemTimes(out idle,out kernel,out user)){idlePrev=idle;totalPrev=kernel+user;}
        if(!qa){
            Audio(true);
            if(manager!=null&&mediaPending)Bind();
            mediaPending=false;SyncLyrics();
            RefreshUnread(IntPtr.Zero);
        }
        if(timer.IsRunning&&Remaining==0){timer.Stop();done=true;focus=true;}
        if(pendingPaint||done)Draw();
        Position();TickText();Values();
        if(!qa){WeatherTick();if(DateTime.Now>=refreshAt)RefreshDevices();}
    }
    void ToggleGame(){
        autoGame=!autoGame;Save();CheckGame(true);
        if(fly!=null)Page("");
    }
    async System.Threading.Tasks.Task TestGameMode(){
        var target=Target();var b=target.Bounds;var work=target.WorkingArea;
        const int popup=unchecked((int)0x80000000);
        var screen2=new Box(-2560,0,2560,1440);var work2=new Box(-2560,0,2560,1390);
        if(!IsGameSurface("UnityWndClass",screen2,screen2,work2,popup,0,true)||
            !IsGameSurface("UnrealWindow",work2,screen2,work2,0x00cf0000,0,true)||
            !IsGameSurface("CustomEngine",screen2,screen2,work2,popup,0,false)||
            IsGameSurface("Chrome_WidgetWin_1",work2,screen2,work2,0x00cf0000,0,true)||
            IsGameSurface("WorkerW",screen2,screen2,work2,popup,0,false)||
            IsGameSurface("Tool",screen2,screen2,work2,popup,0x80,false)||
            IsGameSurface("Small",new Box(0,0,800,600),screen2,work2,popup,0,false))
            throw new Exception("game classifier");
        using(var test=new Forms.Form()){
            test.FormBorderStyle=Forms.FormBorderStyle.None;test.ShowInTaskbar=false;
            test.StartPosition=Forms.FormStartPosition.Manual;test.Bounds=b;test.Opacity=0.01;
            var hwnd=test.Handle;ShowWindowAsync(hwnd,4);await System.Threading.Tasks.Task.Delay(100);
            if(!GameWindow(hwnd))throw new Exception("borderless native "+GetWindowLong(hwnd,-20)+" "+test.Bounds);
            test.WindowState=Forms.FormWindowState.Maximized;await System.Threading.Tasks.Task.Delay(100);
            if(!GameWindow(hwnd))throw new Exception("max borderless "+test.Bounds);
            test.WindowState=Forms.FormWindowState.Normal;test.FormBorderStyle=Forms.FormBorderStyle.Sizable;
            test.WindowState=Forms.FormWindowState.Maximized;await System.Threading.Tasks.Task.Delay(100);
            if(GameWindow(test.Handle))throw new Exception("ordinary maximized");
        }
        var pinned=sequence[1];var wasPinned=pinned.pos.pin;pinned.pos.pin=true;
        hidden=false;locked=false;opened=true;Position();SetQQTotal("2");OpenMenu(sequence[0]);
        int priorProbe=probe;
        SetGameMode(true);ShowAlert("QQ");Update();Update();
        if(!gaming||probe!=priorProbe||sequence.Any(f=>f.w.IsVisible)||qqBubble.IsVisible||
            fly!=null||rendering||alertSource!=null||tick.Interval.TotalSeconds!=3)
            throw new Exception("game idle");
        SetGameMode(false);
        if(!sequence[0].w.IsVisible||!pinned.w.IsVisible||!qqBubble.IsVisible||tick.Interval.TotalSeconds!=1)
            throw new Exception("game resume");
        pinned.pos.pin=wasPinned;SetQQTotal("0");
        hidden=true;Position();SetGameMode(true);SetGameMode(false);
        if(sequence.Any(f=>f.w.IsVisible))throw new Exception("manual hidden");
        hidden=false;locked=true;opened=true;Position();SetGameMode(true);SetGameMode(false);
        if(!opened||!locked||!sequence[0].w.IsVisible)throw new Exception("locked resume");
        locked=false;Expand(false);await Settle();
        System.IO.File.WriteAllText("game-test.txt","PASS borderless/maximized/regular/secondary/pinned/QQ/menu/locked/hidden; samples during game=0");
    }
}