using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Windows.Media;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Linq;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using System.Windows.Shapes;
using System.Runtime.InteropServices;

partial class Editor {
    DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(550)};
    Window badge,lines;
    Button review;
    TextBlock reviewLabel;
    Target seen;
    Process allowed;
    bool busy;
    int epoch;
    string hint="";
    readonly System.Collections.Generic.Dictionary<char,string> bindings=new System.Collections.Generic.Dictionary<char,string>();
    readonly string[] actions={"Review field","Toggle live checking","Show editor"};
    string ShortcutText(string separator){
        return string.Join(separator,"WLE".Select((key,i)=>actions[i]+"   "+(bindings.ContainsKey(key)?bindings[key]:"Unavailable")));
    }
    void RegisterMissing(){
        var h=new WindowInteropHelper(win).Handle;
        int error=0;
        foreach(char key in "WLE"){
            if(bindings.ContainsKey(key))continue;
            uint alternate=(uint)(0x77+"WLE".IndexOf(key));
            foreach(uint[] option in new[]{new uint[]{3,key},new uint[]{7,key},new uint[]{3,alternate},new uint[]{6,alternate}}){
                if(Target.RegisterHotKey(h,key,option[0]|0x4000,option[1])){
                    bindings[key]=(option[0]==3?"Ctrl + Alt + ":option[0]==7?"Ctrl + Alt + Shift + ":"Ctrl + Shift + ")+
                        (option[1]==key?key.ToString():"F"+(option[1]-111));
                    break;
                }
                error=Marshal.GetLastWin32Error();
                if(error==5)break;
            }
        }
        hint=ShortcutText("       ");
        if(bindings.Count<3)hint+="   (Windows error "+error+"). Open Shortcuts to retry.";
        if(allowed==null)Label("Live",hint);
    }
    [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32.dll")]static extern int SetWindowLong(IntPtr h,int index,int value);
    async void Schedule(bool live){
        if(allowed!=null)StopLive();
        int token=++epoch;
        win.Hide();
        Notify("Focus the target text field now. Checking in five seconds.");
        await Task.Delay(5000);
        if(token!=epoch||quitting)return;
        var w=Target.GetForegroundWindow();
        if(w==IntPtr.Zero||Target.Owner(w)==Process.GetCurrentProcess().Id){Show();Status("Select a field in another application during the countdown.");return;}
        if(live)StartLive(w);else Inspect(w);
    }
    void Hotkeys(){
        var h=new WindowInteropHelper(win).Handle;
        HwndSource.FromHwnd(h).AddHook(Receive);
        RegisterMissing();
        win.Closed+=(s,e)=>{foreach(char key in bindings.Keys)Target.UnregisterHotKey(h,key);};
        timer.Tick+=(s,e)=>Tick();
    }
    IntPtr Receive(IntPtr h,int msg,IntPtr key,IntPtr l,ref bool handled){
        if(msg!=0x312||!bindings.ContainsKey((char)key.ToInt32()))return IntPtr.Zero;
        handled=true;
        var w=Target.GetForegroundWindow();
        if(key.ToInt32()=='E')Show();
        if(key.ToInt32()=='W')Inspect(w);
        if(key.ToInt32()=='L'){
            if(allowed!=null){StopLive();Show();return IntPtr.Zero;}
            win.Dispatcher.BeginInvoke(new Action(()=>StartLive(w)));
        }
        return IntPtr.Zero;
    }
    void Notify(string message){
        Status(message);
        if(!win.IsActive&&tray!=null)tray.ShowBalloonTip(2500,"WriteWise",message,System.Windows.Forms.ToolTipIcon.Info);
    }
    async void Inspect(IntPtr w){
        int token=++epoch;HideBadge();seen=null;
        var snapshot=await Task.Run(()=>Target.Read(w,false));
        if(token!=epoch)return;
        if(snapshot==null){Show();Notify("No supported text found. Select a shorter passage or paste into WriteWise.");return;}
        Review(snapshot);
    }
    void Review(Target t){
        HideBadge();Show();if(Discard())Load(t.Original,t);
    }
    void StartLive(IntPtr w){
        try{
            int pid=Target.Owner(w);
            if(pid==Process.GetCurrentProcess().Id){Status("Use the live shortcut while the other application has focus.");return;}
            var p=Process.GetProcessById(pid);
            Show();if(MessageBox.Show(win,"Check focused text fields in "+p.ProcessName+" while you type? This includes other windows of this process. Sensitive fields may be mislabeled. Use only in trusted writing apps.\n\nUse Stop live in the editor or tray to stop checking.","WriteWise • Enable live checking",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            if(p.HasExited)return;win.Hide();
            allowed=p;epoch++;Label("Live","●   Live in "+p.ProcessName+"   ·   Stop live here or from the tray menu.");
            Get<Button>("Pause").IsEnabled=true;timer.Start();
            Notify("Live checking enabled for "+p.ProcessName+". Focus a supported field.");
        }catch{StopLive();}
    }
    void StopLive(){
        liveGeneration++;epoch++;timer.Stop();allowed=null;HideBadge();seen=null;
        Label("Live",hint);Get<Button>("Pause").IsEnabled=false;
        if(!quitting)Notify("Live checking stopped.");
    }
    void HideBadge(){if(badge!=null)badge.Hide();if(lines!=null)lines.Hide();}
    static Window Floating(){
        return new Window{WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,
            ShowActivated=false,ShowInTaskbar=false,Topmost=true,ResizeMode=ResizeMode.NoResize};
    }
    void Display(Target t,int count,Rect[] marks){
        if(badge==null){
            badge=Floating();badge.Title="WriteWise live review";badge.Width=145;badge.Height=44;
            review=Btn("Review",()=>{if(seen!=null)Review(seen);});
            var content=new StackPanel{Orientation=Orientation.Horizontal};
            var mark=new Image{Source=win.Icon,Width=23,Height=23,Margin=new Thickness(0,0,6,0)};
            RenderOptions.SetBitmapScalingMode(mark,BitmapScalingMode.HighQuality);
            content.Children.Add(mark);
            reviewLabel=new TextBlock{VerticalAlignment=VerticalAlignment.Center};
            content.Children.Add(reviewLabel);
            review.Content=content;
            review.Background=Color("#155747");review.Foreground=Brushes.White;badge.Content=review;
            lines=Floating();lines.IsHitTestVisible=false;
            lines.SourceInitialized+=(s,e)=>{
                var h=new WindowInteropHelper(lines).Handle;
                SetWindowLong(h,-20,GetWindowLong(h,-20)|0x20|0x08000000);
            };
        }
        var scale=PresentationSource.FromVisual(win).CompositionTarget.TransformFromDevice;
        var area=System.Windows.Forms.Screen.FromHandle(t.Window).WorkingArea;
        var r=t.Bounds;
        if(r.IsEmpty||r.Width<10||r.Height<8)return;
        var pos=scale.Transform(new Point(Math.Max(area.Left,Math.Min(area.Right-148/scale.M11,r.Right-145/scale.M11)),
            Math.Max(area.Top,Math.Min(area.Bottom-46/scale.M22,r.Bottom+2))));
        badge.Left=pos.X;badge.Top=pos.Y;
        reviewLabel.Text=count==0?"Review":"Review  "+count;
        badge.Show();
        if(marks.Length==0){lines.Hide();return;}
        var canvas=new Canvas();lines.Content=canvas;
        lines.Left=r.Left*scale.M11;lines.Top=r.Top*scale.M22;
        lines.Width=r.Width*scale.M11;lines.Height=r.Height*scale.M22;
        foreach(var m in marks){
            double y=(m.Bottom-r.Top)*scale.M22-1;
            canvas.Children.Add(new Line{X1=(m.Left-r.Left)*scale.M11,X2=(m.Right-r.Left)*scale.M11,Y1=y,Y2=y,Stroke=Color("#CF4054"),StrokeThickness=2});
        }
        lines.Show();
    }
    static Rect[] Marks(Target t,Edit[] issues){
        var rects=new System.Collections.Generic.List<Rect>();
        try{
            object obj;
            if(!t.Field.TryGetCurrentPattern(TextPattern.Pattern,out obj))return rects.ToArray();
            var tp=(TextPattern)obj;
            if(tp.DocumentRange.GetText(12001)!=t.Original)return rects.ToArray();
            foreach(var x in issues.Take(12)){
                var range=tp.DocumentRange;
                range.MoveEndpointByRange(TextPatternRangeEndpoint.End,range,TextPatternRangeEndpoint.Start);
                range.MoveEndpointByUnit(TextPatternRangeEndpoint.End,TextUnit.Character,x.End);
                range.MoveEndpointByUnit(TextPatternRangeEndpoint.Start,TextUnit.Character,x.Start);
                if(range.GetText(-1)==x.Old)rects.AddRange(range.GetBoundingRectangles().Where(r=>t.Bounds.Contains(r)));
            }
        }catch{}
        return rects.ToArray();
    }
    Edit[] last=new Edit[0];
    async void Tick(){
        if(allowed==null)return;
        try{
            if(allowed.HasExited){StopLive();return;}
            var w=Target.GetForegroundWindow();
            if(Target.Owner(w)!=allowed.Id){HideBadge();seen=null;return;}
            if(busy)return;
            busy=true;
            int token=epoch;
            try{
                var t=await Task.Run(()=>Target.Read(w,true));
                if(token!=epoch||w!=Target.GetForegroundWindow())return;
                if(t==null){HideBadge();seen=null;Label("Live","Live enabled · Focus a supported, nonempty field.");return;}
                bool changed=seen==null||seen.Original!=t.Original||seen.Window!=t.Window;
                int pos=0;
                if(changed){
                    if(seen!=null&&seen.Window==t.Window){
                        while(pos<seen.Original.Length&&pos<t.Original.Length&&seen.Original[pos]==t.Original[pos])pos++;
                        pos=Math.Min(pos,Math.Max(0,t.Original.Length-1));
                    }else Engine.ResetContext();
                    HideBadge();seen=null;
                    liveGeneration++;var found=await Task.Run(()=>Engine.Check(t.Original));
                    if(token!=epoch||w!=Target.GetForegroundWindow())return;
                    last=found.Where(x=>x.Kind!="Spelling"||!dictionary.Contains(x.Old)).ToArray();
                }
                var marks=await Task.Run(()=>Marks(t,last));
                var fresh=await Task.Run(()=>Target.Read(w,true));
                if(token!=epoch||fresh==null||fresh.Original!=t.Original||fresh.Bounds!=t.Bounds||w!=Target.GetForegroundWindow()){HideBadge();seen=null;return;}
                seen=fresh;if(changed)QueueLive(fresh,pos);Display(fresh,last.Length,marks);
                string status="Live in "+fresh.App+"   ·   "+last.Length+" suggestions   ·   "+marks.Length+" underlines";
                if(Get<TextBlock>("Live").Text!=status)Label("Live",status);
            }finally{busy=false;}
        }catch{HideBadge();seen=null;}
    }
}

