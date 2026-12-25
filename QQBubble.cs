using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

using System.Threading.Tasks;
using System.Runtime.InteropServices;
using Box=System.Drawing.Rectangle;
partial class Island {
    Window qqBubble;
    Border qqPill;
    TextBlock qqCount;
    Box qqSlot;
    double nextQQ;
    string qqTotal;
    DateTime qqClicked;
    int qqMisses;
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int command);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    bool OwnsQQPanel(IntPtr h) {
        return h!=IntPtr.Zero && ChatName(AlertProcess(h))=="QQ";
    }
    async void ActivateQQ(){
        var h=qqNavHandle;
        if(!OwnsQQPanel(h)){
            await Task.Run(()=>ReadQQNavigation());
            h=qqNavHandle;
        }
        if(!OwnsQQPanel(h))return;
        if(IsIconic(h)||!IsWindowVisible(h))ShowWindowAsync(h,9);
        await Task.Delay(75);
        if(!ready||!OwnsQQPanel(h))return;
        SetForegroundWindow(h);
        qqClicked=DateTime.UtcNow;
        RefreshUnread(IntPtr.Zero);
    }
    // Piggyback on the existing one-second status tick. Notifications still trigger immediately.
    void TickQQ(){
        if(!ready||qa||qqTotal==null||readingTray)return;
        bool active=GetForegroundWindow()==qqNavHandle||(DateTime.UtcNow-qqClicked).TotalSeconds<8;
        if(active||motionTime.Elapsed.TotalMilliseconds-nextQQ>=0)
            RefreshUnread(IntPtr.Zero,true);
    }
    void SetQQTotal(string value){
        if(gaming||!ready)return;
        if(value==null){
            if(qqTotal==null||++qqMisses<3)return;
            value="0";
        }
        qqMisses=0;
        if(value=="0"){
            qqTotal=null;
            if(qqBubble!=null)qqBubble.Hide();
            qqSlot=Box.Empty;return;
        }
        if(qqBubble==null){
            qqBubble=new Window{Title="灵动岛 · QQ 未读",ShowInTaskbar=false,WindowStyle=WindowStyle.None,
                AllowsTransparency=true,Background=Brushes.Transparent,Topmost=true,ShowActivated=false,
                ResizeMode=ResizeMode.NoResize,Left=0,Top=0,Width=1,Height=1,Cursor=Cursors.Hand};
            var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            if(!alertIcons.ContainsKey("QQ"))OwnsQQPanel(qqNavHandle);
            ImageSource icon;
            if(alertIcons.TryGetValue("QQ",out icon))row.Children.Add(new Image{Source=icon,Width=18,Height=18});
            else row.Children.Add(new TextBlock{Text="QQ",FontSize=11,Foreground=white});
            qqCount=new TextBlock{Foreground=white,FontFamily=new FontFamily("Segoe UI"),FontSize=13,FontWeight=FontWeights.SemiBold,
                Margin=new Thickness(6,0,0,0),VerticalAlignment=VerticalAlignment.Center};
            row.Children.Add(qqCount);
            qqPill=new Border{Child=row,Height=34,Background=B("#FA090A0C"),BorderBrush=B("#45FFFFFF"),BorderThickness=new Thickness(.7),CornerRadius=new CornerRadius(17)};
            qqBubble.Content=new Viewbox{Child=qqPill};
            qqBubble.MouseLeftButtonUp+=delegate{ActivateQQ();};
            qqBubble.MouseEnter+=delegate{qqPill.Background=B("#FF242528");};
            qqBubble.MouseLeave+=delegate{qqPill.Background=B("#FA090A0C");};
            var h=new WindowInteropHelper(qqBubble).EnsureHandle();
            SetWindowLong(h,-20,GetWindowLong(h,-20)|0x08000080);
        }
        if(qqTotal!=value){
            qqTotal=value;qqCount.Text=value;qqPill.Width=56+Math.Max(0,value.Length-1)*8;
            qqPill.ToolTip="QQ 未读 "+value+" 条 · 点击打开 QQ";
            System.Windows.Automation.AutomationProperties.SetName(qqPill,"QQ 未读 "+value+" 条");
            PlaceQQ();
        }
        nextQQ=motionTime.Elapsed.TotalMilliseconds+4700;
    }
    void PlaceQQ(){
        if(qqBubble==null||qqTotal==null)return;
        if(gaming||!ready||sequence.Count==0||!sequence[0].w.IsVisible||hidden||wasHidden){qqBubble.Hide();qqSlot=Box.Empty;return;}
        var a=Bounds(sequence[0]);var area=Target().WorkingArea;
        var cards=sequence.Where(t=>t.w.IsVisible).Select(t=>Bounds(t)).ToList();
        if(fly!=null&&fly.IsVisible&&!menuSlot.IsEmpty)cards.Add(menuSlot);
        int gap=Math.Max(4,(int)Math.Round(8*factor)),w=(int)Math.Round(qqPill.Width*factor),h=(int)Math.Round(34*factor);
        int y=a.Top+(a.Height-h)/2,x=Math.Max(area.Left,Math.Min(a.Left+(a.Width-w)/2,area.Right-w));
        var right=new Box(a.Right+gap,y,w,h);var left=new Box(a.Left-gap-w,y,w,h);
        var below=new Box(x,a.Bottom+gap,w,h);var above=new Box(x,a.Top-gap-h,w,h);
        var choices=a.Height>a.Width?new[]{below,above,right,left}:new[]{right,left,below,above};
        var slot=choices.FirstOrDefault(s=>area.Contains(s)&&!cards.Any(c=>s.IntersectsWith(c)));
        if(slot.IsEmpty)slot=FindSlot(area,cards.ToArray(),a,w,h,gap,Box.Empty);
        if(slot.IsEmpty){qqBubble.Hide();qqSlot=Box.Empty;return;}
        if(slot==qqSlot&&qqBubble.IsVisible)return;
        qqSlot=slot;
        bool show=!qqBubble.IsVisible;
        if(show)qqBubble.Show();
        SetWindowPos(new WindowInteropHelper(qqBubble).Handle,IntPtr.Zero,slot.X,slot.Y,w,h,0x14);
        if(show&&SystemParameters.ClientAreaAnimation){
            var ease=new SineEase{EasingMode=EasingMode.EaseInOut};
            qqPill.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(245)){EasingFunction=ease,FillBehavior=FillBehavior.Stop});
            var shift=new TranslateTransform();qqPill.RenderTransform=shift;
            shift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(-6,0,TimeSpan.FromMilliseconds(300)){EasingFunction=ease,FillBehavior=FillBehavior.Stop});
        }
    }
}