using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Threading;
using System.Windows.Automation;
using System.Diagnostics;
using System.Windows.Interop;
using System.Threading.Tasks;
using System.Windows.Threading;
using System.Windows.Controls;

partial class Editor {
    [STAThread]static void Main(string[] args){
        if(args.Contains("--smoke")){
            var testApp=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
            var editor=new Editor();
            editor.win.ShowActivated=false;editor.win.Opacity=0;editor.win.ShowInTaskbar=false;
            editor.Load("We is ready.\r\nTest teh report.",null);
            editor.win.ContentRendered+=(s,e)=>editor.win.Dispatcher.BeginInvoke(new Action(()=>{
                Assert(editor.tray.Visible&&editor.tray.Icon!=null,"Visible tray icon");editor.win.Hide();editor.win.Show();editor.quitting=true;editor.win.Close();
            }));
            editor.Run();return;
        }
        if(args.Contains("--fixture")){Fixture();return;}
        if(args.Contains("--test")){Test();return;}
        using(var mutex=new Mutex(false,@"Local\WriteCraft.Desktop.1.0.1")){
            try{if(!mutex.WaitOne(0)){MessageBox.Show("WriteWise is already running. Double-click its tray icon to see the active shortcuts.");return;}}catch(AbandonedMutexException){}
            try{var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};new Editor().Run();}finally{Engine.Close();}
        }
    }
    static void Assert(bool condition,string message){if(!condition)throw new Exception(message);}
    static void Test(){
        string log=Path.Combine(Engine.Root,"test-results.txt");
        try{
            File.WriteAllText(log,"Testing\n");
            var ui=new Editor();
            Assert(ui.win.Icon!=null&&ui.Get<Image>("BrandMark").Source==ui.win.Icon,"Editor branding");
            using(var icon=LoadTrayIcon())Assert(icon.Handle!=IntPtr.Zero,"Tray icon");
            File.AppendAllText(log,"PASS Window, editor and tray logo resources\n");
            ui.Load("We is ready to share teh report.",null);
            Assert(ui.current.Count==2,"Basic rule count");
            var card=(Border)ui.cards.Children[0];
            var actions=(WrapPanel)((StackPanel)card.Child).Children[3];
            ((Button)actions.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(ui.draft.Text=="We are ready to share teh report.","Accept");
            ui.UndoEdit();
            Assert(ui.draft.Text=="We is ready to share teh report.","Undo");
            ui.delay.Stop();
            File.AppendAllText(log,"PASS Editor, quick checks, accept, undo\n");
            var usage=new Edit{Kind="Usage"};
            Assert(ui.Score("Usage")==1,"Accept ranking");
            ui.Feedback(usage,-1);Assert(ui.Score("Usage")==0,"Dismiss ranking");
            Assert(!Engine.Eligible("password is 12345")&&!Engine.Eligible("test@example.com"),"Sensitive input");
            Assert(Engine.Context("I going home now.",0,()=>false)==null,"Stale check");
            var greeting=Engine.Context("hr may, how re you",0,()=>true);
            Assert(greeting!=null&&greeting.Fix=="Hi May, how are you?","Name preservation");
            var typo=Engine.Context("I left my keys over their.",6,()=>true);
            Assert(typo!=null&&typo.Kind=="AI grammar"&&typo.Apply("Test. I left my keys over their.")=="Test. I left my keys over there.","Contextual typo");
            var fragment=Engine.Context("She going to school yesterday.",0,()=>true);
            Assert(fragment!=null&&fragment.Fix.Contains("went to school yesterday"),"Fragment");
            Assert(Engine.Context("The report is ready.",0,()=>true)==null,"Correct control");
            File.AppendAllText(log,"PASS Ranking, sensitive input, stale check, greeting, contextual typo, fragment and clean control\n");
            var found=Engine.Check("She go to the offiice yesterday.");
            Assert(!Engine.Basic&&found.Any(x=>x.Old=="go")&&found.Any(x=>x.Old=="offiice"),"LanguageTool");
            var unicode=Engine.Check("🙂 Test.\r\nShe go to the offiice.");
            Assert(unicode.Any(x=>x.Old=="offiice"),"UTF-16");
            File.AppendAllText(log,"PASS LanguageTool grammar, spelling and UTF-16 offsets\n");
            var rewrite=Engine.Rewrite("She go home now.","Correct grammar");
            Assert(rewrite.Length>3&&!rewrite.Contains("<|"),"AI");
            File.AppendAllText(log,"PASS Local model: "+rewrite+"\n");
            string paragraph="First sentence. Dr. Lee needs 2.5 hours in order to finish. Last sentence.";
            var styleIssue=Engine.Quick(paragraph).Single(x=>x.Kind=="Style");
            var span=SentenceSpan(paragraph,styleIssue.Start);
            string original=paragraph.Substring(span.Item1,span.Item2);
            Assert(original=="Dr. Lee needs 2.5 hours in order to finish.","Sentence boundaries");
            string revised=Engine.Rewrite(original,"Use natural English and replace in order to with to");
            Assert(revised.Length>0,"Sentence rewrite");
            ui.Load(paragraph,null);
            ui.draft.Select(span.Item1,span.Item2);ui.ReplaceSelection(revised);
            Assert(ui.draft.Text=="First sentence. "+revised+" Last sentence.","Scoped replacement");
            ui.UndoEdit();Assert(ui.draft.Text==paragraph,"Undo sentence");
            File.AppendAllText(log,"PASS Style check, sentence range, local rewrite, scoped replacement and undo\n");
            Integration(log);CrossTest(log,ui);
            File.AppendAllText(log,"PASS All tests\n");
        }catch(Exception e){File.AppendAllText(log,e.ToString());Environment.ExitCode=1;}
        finally{Engine.Close();}
    }
    static void Integration(string log){
        var field=new TextBox{Text="We is ready."};
        var password=new PasswordBox();
        var stack=new StackPanel();stack.Children.Add(field);stack.Children.Add(password);
        var host=new Window{Title="WriteWise test fixture",ShowActivated=false,ShowInTaskbar=false,Width=300,Height=130,Content=stack};
        host.Show();
        IntPtr h=new WindowInteropHelper(host).Handle;
        int pid=Process.GetCurrentProcess().Id;
        var test=Task.Run(()=>{
            var root=AutomationElement.FromHandle(h);
            var fields=root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit));
            Assert(fields.Count==2,"Expected two test fields");
            var target=Target.Capture(fields[0],pid,true);
            Assert(target!=null&&target.Writable&&target.Original=="We is ready.","Read field");
            Assert(Target.Capture(fields[1],pid,true)==null,"Password exclusion");
            target.Window=h;
            Assert(target.Update("We are ready."),"Update field");
            target.Original="outdated";
            Assert(!target.Update("Stale replacement"),"Stale result rejected");
        });
        var frame=new DispatcherFrame();
        test.ContinueWith(t=>frame.Continue=false);
        Dispatcher.PushFrame(frame);
        test.GetAwaiter().GetResult();
        Assert(field.Text=="We are ready.","Incorrect final field");
        host.Close();
        File.AppendAllText(log,"PASS UI Automation read, password exclusion, update, stale edit refusal\n");
    }
}







