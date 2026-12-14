using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Threading.Tasks;
using System.Linq;

partial class Editor {
    static void Fixture(){
        var input=new TextBox{Text="We is ready.",FontSize=17,Height=50};
        var panel=new StackPanel();
        panel.Children.Add(input);
        panel.Children.Add(new PasswordBox());
        var h=new Window{ShowActivated=false,ShowInTaskbar=false,Content=panel,Width=350,Height=155,Title="WriteCraft isolated test"};
        var close=new DispatcherTimer{Interval=TimeSpan.FromSeconds(25)};
        close.Tick+=(s,e)=>h.Close();close.Start();
        h.Loaded+=(s,e)=>{
            using(var writer=new StreamWriter(Console.OpenStandardOutput()))writer.WriteLine(new WindowInteropHelper(h).Handle.ToInt64());
        };
        new Application().Run(h);
    }
    static void CrossTest(string log,Editor ui){
        var si=new ProcessStartInfo(Path.Combine(Engine.Root,"WriteCraft.exe"),"--fixture"){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true};
        using(var proc=Process.Start(si)){
            try{
                var line=proc.StandardOutput.ReadLineAsync();
                Assert(line.Wait(10000)&&line.Result!=null,"No test window handle");
                var hwnd=new IntPtr(long.Parse(line.Result));
                var root=AutomationElement.FromHandle(hwnd);
                var fields=root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit));
                Assert(fields.Count==2,"Separate UI process controls");
                var target=Target.Capture(fields[0],proc.Id,true);
                Assert(target!=null&&target.Writable&&target.Original=="We is ready.","Remote read");
                Assert(Target.Capture(fields[1],proc.Id,true)==null,"Remote password exclusion");
                target.Window=hwnd;
                var marks=Marks(target,Engine.Quick(target.Original).ToArray());
                ui.win.ShowActivated=false;ui.win.ShowInTaskbar=false;ui.win.Opacity=0;
                ui.win.Show();ui.win.Hide();ui.Display(target,1,marks);
                Assert(ui.badge!=null&&ui.badge.IsVisible,"Floating badge");
                ui.HideBadge();
                Assert(target.Update("We are ready."),"Remote update");
                target.Original="Stale";
                Assert(!target.Update("Stale replacement"),"Remote stale edit");
                Assert(Target.Capture(fields[0],proc.Id,true).Original=="We are ready.","Remote verification");
                File.AppendAllText(log,"PASS Separate process read, password, badge, update, stale rejection. Matched underline rectangles: "+marks.Length+". "+ui.hint+"\n");
            }finally{if(!proc.HasExited)proc.Kill();}
        }
    }
}
