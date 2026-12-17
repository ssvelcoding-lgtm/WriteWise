using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Reflection;
using Forms=System.Windows.Forms;
[assembly:AssemblyVersion("1.2.0.0")]
[assembly:AssemblyProduct("WriteWise")]
partial class Editor {
    Window win;
    TextBox draft;
    Highlights highlights;
    StackPanel cards;
    Forms.NotifyIcon tray;
    System.Drawing.Icon trayIcon;
    static System.Drawing.Icon LoadTrayIcon(){
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("WriteWise.ico"))
        using(var icon=new System.Drawing.Icon(stream,Forms.SystemInformation.SmallIconSize))
            return (System.Drawing.Icon)icon.Clone();
    }
    DispatcherTimer delay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(430)};
    List<Edit> current=new List<Edit>();
    HashSet<string> ignored=new HashSet<string>();
    HashSet<string> dictionary=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    string dictFile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WriteCraft","words.txt");
    Target source;
    int version;
    string baseline="";
    bool quitting,working; string before,after;
    T Get<T>(string name) where T:class{return win.FindName(name) as T;}
    void On(string name,Action fn){Get<Button>(name).Click+=(s,e)=>fn();}
    void Label(string name,string text){Get<TextBlock>(name).Text=text;}
    void Status(string text){Label("Status",text);}
    bool Confirm(string text){return MessageBox.Show(win,text,"WriteWise",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;}
    bool Discard(){return draft.Text==baseline||Confirm("Discard the current unsaved draft?");}
    public Editor(){
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Editor.xaml"))win=(Window)XamlReader.Load(stream);
        using(var logo=Assembly.GetExecutingAssembly().GetManifestResourceStream("WriteWise.png")){
            var image=System.Windows.Media.Imaging.BitmapFrame.Create(logo,
                System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,
                System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            image.Freeze();
            win.Icon=image;
            Get<Image>("BrandMark").Source=image;
        }
        Get<ComboBox>("StyleChoice").SelectionChanged+=(s,e)=>Get<ComboBox>("Intensity").Visibility=Get<ComboBox>("StyleChoice").SelectedIndex==5?Visibility.Visible:Visibility.Collapsed;
        draft=Get<TextBox>("Draft");cards=Get<StackPanel>("Cards");
        try{if(File.Exists(dictFile))dictionary.UnionWith(File.ReadAllLines(dictFile));}catch{}
        On("ExitApp",()=>{if(Discard()){quitting=true;win.Close();}});On("Once",()=>Schedule(false));On("Watch",()=>Schedule(true));
        On("New",()=>{if(Discard())Load("",null);});
        On("Sample",()=>{if(Discard())Load("Hi team,\r\n\r\nWe is ready to share teh report. She go to the office every Monday. In order to finish on time, please review the draft.\r\n\r\nThanks,\r\nMaya",null);});
        On("Open",Open);On("Save",Save);On("Copy",Copy);On("Apply",Update);
        On("Undo",UndoEdit);
        On("Rewrite",Rewrite);On("Tray",()=>win.Hide());On("Pause",StopLive);
        On("Help",()=>{RegisterMissing();MessageBox.Show(win,
          "Use Review in 5s or Live in 5s, then focus a field in a different app within five seconds. For live mode, confirm the displayed process name.\n\n"+ShortcutText("\n")+"\n\nLive mode checks supported focused fields while you type. Click the floating badge to review. Stop live before entering sensitive text. Marked password controls are skipped.\n\nUpdate field replaces an unchanged plain edit field after confirmation. For documents and selections use Copy and paste manually. Save a draft before switching.\n\nAutomatic AI checks the edited sentence after a pause. For pasted paragraphs it starts with the first sentence. Learn priorities ranks categories using local counters. Reset clears these counters.\n\nSelect up to 3,000 characters for a local rewrite. Review names, facts and numbers before accepting. Tone is a keyword estimate.\n\nClosing hides to the tray. Right-click the tray icon to exit.","WriteWise 1.2.0");});
        draft.Loaded+=(s,e)=>{
            var layer=System.Windows.Documents.AdornerLayer.GetAdornerLayer(draft);
            if(layer!=null&&highlights==null){highlights=new Highlights(draft);layer.Add(highlights);Render();}
        };
        InitAssistant();draft.TextChanged+=(s,e)=>Changed();
        delay.Tick+=(s,e)=>{delay.Stop();QueueContext(draft.Text);Check();};
        win.Closing+=(s,e)=>{if(!quitting){e.Cancel=true;win.Hide();}};
        win.SourceInitialized+=(s,e)=>Hotkeys();
        win.Closed+=(s,e)=>{generation++;delay.Stop();StopLive();if(tray!=null)tray.Dispose();if(trayIcon!=null)trayIcon.Dispose();Engine.Close();};
        Changed();
    }
    void Run(){
        trayIcon=LoadTrayIcon();
        tray=new Forms.NotifyIcon{Icon=trayIcon,Text="WriteWise • Offline editor",Visible=true};
        var menu=new Forms.ContextMenuStrip();
        menu.Items.Add("Open WriteWise",null,(s,e)=>Show());
        menu.Items.Add("Review in 5 seconds",null,(s,e)=>Schedule(false));
        menu.Items.Add("Enable live in 5 seconds",null,(s,e)=>Schedule(true));
        menu.Items.Add("Stop live checking",null,(s,e)=>StopLive());
        menu.Items.Add("Exit",null,(s,e)=>{Show();if(Discard()){quitting=true;win.Close();}});
        tray.ContextMenuStrip=menu;tray.DoubleClick+=(s,e)=>Show();
        Application.Current.Run(win);
    }
    void Show(){win.Show();win.WindowState=WindowState.Normal;win.Activate();}
    void Load(string text,Target t){
        Engine.ResetContext();priorDraft="";before=after=null;source=t;draft.Text=text;baseline=draft.Text;
        draft.IsUndoEnabled=false;draft.IsUndoEnabled=true;
        Label("Source",t==null?"Personal draft":t.App+(t.Selection?"   /   Selection · copy back":t.Writable?"   /   Plain field":"   /   Document · copy back"));
        Changed();draft.Focus();
    }
    void Open(){
        var d=new Microsoft.Win32.OpenFileDialog{Filter="Plain text|*.txt;*.md"};
        if(!Discard()||d.ShowDialog(win)!=true)return;
        try{if(new FileInfo(d.FileName).Length>1000000)throw new IOException();Load(File.ReadAllText(d.FileName),null);}
        catch{Status("Could not open this file. Choose a UTF-8 text file under 1 MB.");}
    }
    void Save(){
        var d=new Microsoft.Win32.SaveFileDialog{Filter="Plain text|*.txt",FileName="Draft.txt"};
        if(d.ShowDialog(win)!=true)return;
        try{File.WriteAllText(d.FileName,draft.Text,new UTF8Encoding(false));baseline=draft.Text;Status("Saved to "+d.FileName);}
        catch{Status("Save failed. Choose a writable folder.");}
    }
    void Copy(){try{if(draft.Text.Length>0){Clipboard.SetText(draft.Text);Status("Copied to the Windows clipboard.");}}catch{Status("Clipboard busy. Try again.");}}
    async void Update(){
        var t=source;var text=draft.Text;
        if(t==null||!t.Writable||!Confirm("Replace the entire original text field in "+t.App+" with this draft?"))return;
        Get<Button>("Apply").IsEnabled=false;
        bool ok=await Task.Run(()=>t.Update(text));
        if(t!=source)return;
        if(ok){baseline=text;Status("Updated "+t.App+".");}
        else{t.Writable=false;Status("Could not verify the field or its contents. Check the original before pasting.");}
        Buttons();
    }
    void UndoEdit(){if(before!=null && after==draft.Text){string old=before;before=after=null;draft.Text=old;}else if(draft.CanUndo)draft.Undo();Buttons();}
    void ReplaceSelection(string next){string old=draft.Text;draft.SelectedText=next;before=old;after=draft.Text;Buttons();}
    void Buttons(){
        Get<Button>("Apply").IsEnabled=source!=null&&source.Writable&&draft.Text!=source.Original&&draft.Text.Length>0;
        Get<Button>("Rewrite").IsEnabled=!working&&draft.Text.Length>0;
        Get<Button>("Undo").IsEnabled=draft.CanUndo||before!=null;
    }
    void Changed(){Engine.ClearRewrite();
        version++;before=after=null;ignored.Clear();delay.Stop();Buttons();
        string text=draft.Text;
        TrackChange(text);Label("Metrics",Regex.Matches(text,@"\S+").Count+" words    ·    "+text.Length+" characters    ·    Tone: "+Engine.Tone(text));
        current=text.Length<=12000?Engine.Quick(text):new List<Edit>();Render();
        if(text.Length>12000)Status("Check up to 12,000 characters at once. Split longer drafts to enable proofreading.");
        else if(!string.IsNullOrWhiteSpace(text)){Status("Checking locally…");delay.Start();}
        else Status("Type or paste text, open a file, or try Sample. Drafts are not saved automatically.");
    }
    async void Check(){
        int id=version;string text=draft.Text;
        var list=await Task.Run(()=>id==version?Engine.Check(text):null);
        if(version!=id||list==null)return;
        current=Engine.Merge(list,contextualEdit);Render();Buttons();if(working)return;
        Status(Engine.Basic?"Basic checks only. Verify Runtime and LanguageTool-6.6 are beside WriteWise.exe.":"Checked locally   ·   LanguageTool + WriteWise   ·   Click a suggestion to locate it.");
    }
    static Brush Color(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
    static TextBlock Line(string text,int size,string color){
        return new TextBlock{Text=text,FontSize=size,TextWrapping=TextWrapping.Wrap,Foreground=Color(color),Margin=new Thickness(3,3,3,5)};
    }
    static Button Btn(string text,Action action){
        var b=new Button{Content=text,FontSize=13,Padding=new Thickness(9,6,9,6)};
        b.Click+=(s,e)=>action();return b;
    }
    void Render(){
        cards.Children.Clear();
        var visible=current.Where(x=>!ignored.Contains(x.Key)&&!(x.Kind=="Spelling"&&dictionary.Contains(x.Old))).OrderByDescending(x=>learning?Score(x.Kind):0).ToList();
        if(highlights!=null){highlights.Items=visible.ToArray();highlights.InvalidateVisual();}
        Label("Heading","Suggestions   "+visible.Count);
        if(visible.Count==0)cards.Children.Add(Line(draft.Text.Length==0?"Start with Sample to explore the editor. For other apps, use the shortcuts above.":"No suggestions to display.",14,"#516A61"));
        foreach(var x in visible){
            var box=new StackPanel();
            var tag=Line(x.Kind,13,"#217657");tag.FontWeight=FontWeights.SemiBold;
            box.Children.Add(tag);
            var diff=Line(x.Old+"  →  "+(x.Fix.Length==0?"Remove":x.Fix),17,"#183F34");
            diff.Cursor=System.Windows.Input.Cursors.Hand;
            diff.MouseLeftButtonUp+=(s,e)=>{draft.Focus();draft.Select(x.Start,x.End-x.Start);draft.ScrollToLine(draft.GetLineIndexFromCharacterIndex(x.Start));};
            box.Children.Add(diff);box.Children.Add(Line(x.Why,13,"#516A61"));
            var actions=new WrapPanel();
            actions.Children.Add(Btn("Accept",()=>{draft.Select(x.Start,x.End-x.Start);if(draft.SelectedText==x.Old){Feedback(x,1);ReplaceSelection(x.Fix);}Buttons();}));
            actions.Children.Add(Btn("Dismiss",()=>{Feedback(x,-1);ignored.Add(x.Key);Render();}));
            if(x.Kind=="Spelling")actions.Children.Add(Btn("Learn",()=>{
                try{Directory.CreateDirectory(Path.GetDirectoryName(dictFile));File.AppendAllText(dictFile,x.Old+Environment.NewLine);dictionary.Add(x.Old);Render();}
                catch{Status("Could not save your dictionary.");}
            }));
            if(x.Kind=="Style")actions.Children.Add(Btn("Humanize this sentence",()=>HumanizeSentence(x)));
            box.Children.Add(actions);
            cards.Children.Add(new Border{Background=Brushes.White,CornerRadius=new CornerRadius(10),Padding=new Thickness(11),Margin=new Thickness(0,0,6,10),Child=box});
        }
    }
    static readonly Regex SentenceBreak=new Regex(@"(?:[!?]+|(?<!\bMr)(?<!\bMs)(?<!\bDr)(?<!\bMrs)(?<!\be\.g)(?<!\bi\.e)\.)(?:[""”’)]*)(?=\s|$)|\r\n|[\r\n]", RegexOptions.IgnoreCase);
    internal static Tuple<int,int> SentenceSpan(string text,int position){
        int start=0,end=text.Length;
        foreach(Match boundary in SentenceBreak.Matches(text)){
            int next=boundary.Index+boundary.Length;
            if(next<=position){start=next;continue;}
            end=next;break;
        }
        while(start<end&&char.IsWhiteSpace(text[start]))start++;
        while(end>start&&char.IsWhiteSpace(text[end-1]))end--;
        return Tuple.Create(start,end-start);
    }
    void HumanizeSentence(Edit issue){
        if(working)return;
        var span=SentenceSpan(draft.Text,issue.Start);
        string sentence=draft.Text.Substring(span.Item1,span.Item2);
        string instruction="Rewrite this sentence in natural everyday English. Where appropriate, use '"+issue.Fix+"' for '"+issue.Old+"'. Preserve the writer's viewpoint and certainty";
        RewriteRange(span.Item1,sentence,instruction,true);
    }
    void Rewrite(){
        if(working)return;
        int start=draft.SelectionLength==0?0:draft.SelectionStart;
        string text=draft.SelectionLength==0?draft.Text:draft.SelectedText;

        var selectedStyle=(ComboBoxItem)Get<ComboBox>("StyleChoice").SelectedItem;
        string style=(string)selectedStyle.Tag;
        RewriteRange(start,text,style,false);
    }
    async void RewriteRange(int start,string text,string style,bool sentenceReview){
        if(working)return;
        if(text.Length>3000||string.IsNullOrWhiteSpace(text)){Status("Select 1 to 3,000 characters to rewrite.");return;}
        int id=version;
        if(style.Contains("everyday")){
            string[] levels={"Light edit. Keep sentence order and change only awkward wording","Use natural verbs and vary sentence length. Break up dense sentences and explain actions directly","Restructure each line substantially. Prefer active voice, shorter sentences and concrete verbs. Avoid jargon where a plain expression fits"};
            style+=". "+levels[Get<ComboBox>("Intensity").SelectedIndex];
        }
        Status("Rewriting offline with Nemotron 3 Nano 4B…");
        generation++;liveGeneration++;Label("AiStatus","Nemotron · Rewriting offline…");working=true;Buttons();Get<Button>("Rewrite").Content="Writing…";
        try{
            string result=await Task.Run(()=>Engine.Rewrite(text,style));
            if(id!=version){Engine.ClearRewrite();Status("Draft changed. Rewrite discarded.");return;}
            var panel=new DockPanel{Margin=new Thickness(16)};
            var preview=new Window{Owner=win,Icon=win.Icon,Title=sentenceReview?"Review sentence rewrite":"Review local AI output",Width=720,Height=570,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=panel};
            var accept=Btn("Use this version",()=>preview.DialogResult=true);
            DockPanel.SetDock(accept,Dock.Bottom);panel.Children.Add(accept);
            var note=Line(result==text?"No reliable change found. You can edit the text below.":"Check for changed meaning or missing details. Close to discard.",14,"#475E55");
            DockPanel.SetDock(note,Dock.Top);panel.Children.Add(note);
            {
                var original=new TextBox{Text=text,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,MaxHeight=160,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(8)};
                var label=Line(sentenceReview?"Original sentence":"Original passage",14,"#475E55");
                DockPanel.SetDock(label,Dock.Top);panel.Children.Add(label);
                DockPanel.SetDock(original,Dock.Top);panel.Children.Add(original);
                var revised=Line("Suggested rewrite",14,"#475E55");
                DockPanel.SetDock(revised,Dock.Top);panel.Children.Add(revised);
            }
            var output=new TextBox{Text=result,TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(10),FontSize=16};
            panel.Children.Add(output);
            Status("Review ready · Nemotron 3 Nano 4B · Offline");
            if(preview.ShowDialog()==true&&id==version){draft.Select(start,text.Length);ReplaceSelection(output.Text);}
        }catch(FileNotFoundException){Status("Missing Nemotron model. See THIRD-PARTY.md for the file to place in AI.");}
        catch(InvalidDataException){Status("Model checksum mismatch. Replace the Nemotron file before trying again.");}
        catch{Status("Local rewrite failed. Verify the AI folder and try a shorter selection.");}
        finally{working=false;Label("AiStatus",contextual?"Nemotron · Offline":"Automatic AI paused");Get<Button>("Rewrite").Content="Rewrite locally";Buttons();}
    }
}











