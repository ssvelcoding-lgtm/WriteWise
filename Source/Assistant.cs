using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

partial class Editor {
    readonly string prefPath=Environment.GetCommandLineArgs().Any(a=>a=="--test"||a=="--smoke")?null:Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WriteCraft","preferences-v120.txt");
    static readonly string[] categories={"AI grammar","Greeting","Usage","Grammar","Style","Spelling","Capitalization","US spelling"};
    readonly Dictionary<string,int> scores=new Dictionary<string,int>();
    bool contextual=true,learning=true;
    volatile int generation;
    volatile int liveGeneration;
    string priorDraft="";
    int changedAt;
    Edit contextualEdit;
    void InitAssistant(){
        try{
            var data=File.ReadAllLines(prefPath);
            contextual=data[0]=="1";learning=data[1]=="1";
            for(int i=0;i<categories.Length;i++){
                int n;if(int.TryParse(data[i+2],out n)&&Math.Abs((long)n)<=8)scores[categories[i]]=n;
            }
        }catch{}
        var ai=Get<CheckBox>("Contextual");ai.IsChecked=contextual;
        var learn=Get<CheckBox>("LearnPrefs");learn.IsChecked=learning;
        ai.Click+=(s,e)=>{
            contextual=ai.IsChecked==true;liveGeneration++;seen=null;Engine.ResetContext();SavePreferences();
            Changed();
        };
        learn.Click+=(s,e)=>{learning=learn.IsChecked==true;SavePreferences();Render();};
        On("ResetPrefs",()=>{scores.Clear();SavePreferences();Render();Status("Suggestion priorities reset.");});
    }
    int Score(string kind){int n;return scores.TryGetValue(kind,out n)?n:0;}
    void Feedback(Edit issue,int vote){
        if(!learning||!categories.Contains(issue.Kind))return;
        scores[issue.Kind]=Math.Max(-8,Math.Min(8,Score(issue.Kind)+vote));SavePreferences();
    }
    void SavePreferences(){if(prefPath==null)return;
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(prefPath));
            File.WriteAllLines(prefPath,new[]{contextual?"1":"0",learning?"1":"0"}.Concat(categories.Select(k=>Score(k).ToString())));
        }catch{Status("Preferences apply for this session only.");}
    }
    void TrackChange(string text){
        generation++;contextualEdit=null;
        int i=0;
        while(i<priorDraft.Length&&i<text.Length&&priorDraft[i]==text[i])i++;
        changedAt=Math.Min(i,Math.Max(0,text.Length-1));priorDraft=text;
        Label("AiStatus",contextual?"Nemotron · Offline":"Automatic AI paused");
    }
    static Tuple<int,string> FocusSentence(string text,int pos){
        while(pos>0&&char.IsWhiteSpace(text[pos]))pos--;
        var span=SentenceSpan(text,pos);
        var s=text.Substring(span.Item1,span.Item2);
        return Tuple.Create(span.Item1,s);
    }
    async void QueueContext(string text){
        if(!contextual||working||text.Length==0||text.Length>12000||quitting)return;
        var part=FocusSentence(text,changedAt);
        if(!Engine.Eligible(part.Item2)){Label("AiStatus","AI checks sentences of 5–280 characters");return;}
        int ticket=generation;
        await Task.Delay(1100);
        if(ticket!=generation||quitting||working||!win.IsVisible)return;
        Label("AiStatus","Nemotron · Checking sentence…");
        try{
            var result=await Task.Run(()=>Engine.Context(part.Item2,part.Item1,()=>ticket==generation));
            if(ticket!=generation||quitting)return;
            contextualEdit=result;
            current=Engine.Merge(current,result);Render();
            Label("AiStatus","Nemotron · Sentence checked offline");
        }catch{if(ticket==generation&&!quitting)Label("AiStatus","AI unavailable · Basic checks continue");}
    }
    // Live edits are displayed only after another matching read of the focused field.
    async void QueueLive(Target t,int position){
        int ticket=++liveGeneration;
        if(!contextual||working||t.Original.Length==0||t.Original.Length>12000)return;
        var part=FocusSentence(t.Original,position);
        if(!Engine.Eligible(part.Item2))return;
        await Task.Delay(1300);
        if(ticket!=liveGeneration||working||allowed==null||seen==null||seen.Original!=t.Original||Target.GetForegroundWindow()!=t.Window)return;
        try{
            var result=await Task.Run(()=>Engine.Context(part.Item2,part.Item1,()=>ticket==liveGeneration));
            if(result==null||ticket!=liveGeneration||allowed==null||seen==null||seen.Original!=t.Original||
                seen.Window!=t.Window||Target.GetForegroundWindow()!=t.Window)return;
            last=Engine.Merge(last,result).ToArray();
        }catch{ /* Rules remain available even when the optional model fails. */ }
    }
}

