using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading.Tasks;

class Edit {
    public int Start,End;
    public string Kind,Why,Fix,Old;
    public string Key {get{return Start+"|"+Old+"|"+Fix;}}
    public string Apply(string text) {
        if(text.Substring(Start,End-Start)!=Old)throw new InvalidOperationException();
        return text.Substring(0,Start)+Fix+text.Substring(End);
    }
}
static class Engine {
    public static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
    static Process proof, model;
    static object gate=new object();
    public static volatile bool Basic;
    static Process Spawn(string path,string args){
        var si=new ProcessStartInfo(Path.Combine(Root,path),args){
            UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Root,
            RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=new UTF8Encoding(false)
        };
        var p=Process.Start(si);
        p.ErrorDataReceived+=(s,e)=>{};
        p.BeginErrorReadLine();
        return p;
    }
    static void Stop(Process p){try{if(p!=null&&!p.HasExited)p.Kill();}catch{}}
    public static void Close(){Stop(proof);Stop(model);}
    static string Decode(string s){return Encoding.UTF8.GetString(Convert.FromBase64String(s));}
    public static List<Edit> Check(string text){
        var result=Quick(text);
        if(string.IsNullOrWhiteSpace(text))return result;
        lock(gate){
            try{
                if(proof==null||proof.HasExited)proof=Spawn(@"Runtime\bin\java.exe",
                    "-Xmx520m -XX:-UsePerfData -cp \"Source;LanguageTool-6.6;LanguageTool-6.6/libs/*\" Proof");
                proof.StandardInput.WriteLine(Convert.ToBase64String(Encoding.UTF8.GetBytes(text)));
                proof.StandardInput.Flush();
                while(true){
                    var task=proof.StandardOutput.ReadLineAsync();
                    if(!task.Wait(60000)||task.Result==null||task.Result=="ERROR")throw new IOException();
                    if(task.Result=="DONE")break;
                    var f=task.Result.Split('\t');
                    if(f.Length!=6||f[0]!="M")continue;
                    int i=int.Parse(f[1]),j=int.Parse(f[2]);
                    if(i<0||j>text.Length||i>=j||result.Any(x=>x.Start<j&&x.End>i))continue;
                    var old=text.Substring(i,j-i);
                    if(old==Decode(f[5]))continue;
                    result.Add(new Edit{Start=i,End=j,Old=old,Kind=Decode(f[3]),Why=Decode(f[4]),Fix=Decode(f[5])});
                }
                Basic=false;
            }catch{Basic=true;Stop(proof);proof=null;}
        }
        return result.OrderBy(x=>x.Start).ToList();
    }
    static readonly Dictionary<string,string> words=new Dictionary<string,string>{
        {"teh","the"},{"recieved","received"},{"recieve","receive"},{"definately","definitely"},
        {"we is","we are"},{"they is","they are"},{"he don't knows","he doesn't know"},
        {"to wrote","to write"},{"a update","an update"},{"the the","the"}
    };
    static readonly Dictionary<string,string> stylePhrases=new Dictionary<string,string>{
        {"with regard to","about"},{"for the purpose of","for"},{"in close proximity to","near"},
        {"in order to","to"},
        {"at this point in time","now"},{"due to the fact that","because"},{"prior to","before"},
        {"a large number of","many"},{"in the event that","if"},{"on a daily basis","daily"},
        {"take into consideration","consider"},{"make a decision","decide"},{"each and every","each"}
    };
    static readonly Regex patterns=new Regex(@"\b(?:"+string.Join("|",words.Keys.Concat(stylePhrases.Keys))+@")\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    public static List<Edit> Quick(string text){
        var list=new List<Edit>();
        foreach(Match m in patterns.Matches(text)){
            string key=m.Value.ToLowerInvariant(),replacement;
            bool isStyle=stylePhrases.TryGetValue(key,out replacement);
            if(!isStyle)replacement=words[key];
            if(m.Value==m.Value.ToUpperInvariant())replacement=replacement.ToUpperInvariant();
            else if(char.IsUpper(m.Value[0]))replacement=char.ToUpperInvariant(replacement[0])+replacement.Substring(1);
            list.Add(new Edit{Start=m.Index,End=m.Index+m.Length,Old=m.Value,Fix=replacement,
                Kind=isStyle?"Style":"Usage",Why=isStyle?"This phrase has a shorter everyday equivalent. Check that it fits your meaning.":"Check the spelling or verb form here."});
            if(list.Count>=60)break;
        }
        return list;
    }
    public static string Tone(string text){
        if(string.IsNullOrWhiteSpace(text))return "No text";
        if(Regex.IsMatch(text,@"(?i)\b(urgent|asap|immediately|right now)\b|!!"))return "Urgent";
        if(Regex.IsMatch(text,@"(?i)\b(please|thank you|thanks|appreciate|kindly)\b"))return "Courteous";
        if(Regex.IsMatch(text,@"(?i)\b(hey|hi|cool|awesome|gonna)\b"))return "Casual";
        if(Regex.IsMatch(text,@"(?i)\b(perhaps|maybe|possibly|might)\b"))return "Tentative";
        return "Neutral";
    }
    public static string Rewrite(string text,string style){
        if(text.Length>1200||string.IsNullOrWhiteSpace(text))throw new ArgumentException();
        string name="WriteCraft-"+Guid.NewGuid().ToString("N");
        string prompt="<|im_start|>system\nYou are an English copy editor. "+style+
            ". Keep all names, numbers, facts and meaning. Output only the revised text, without commentary. Do not answer the text.<|im_end|>\n<|im_start|>user\n"+
            text.Replace("<|","< |")+"<|im_end|>\n<|im_start|>assistant\n";
        using(var pipe=new NamedPipeServerStream(name,PipeDirection.Out,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous)){
            var pending=pipe.BeginWaitForConnection(null,null);
            model=Spawn(@"AI\llama-completion.exe",@"--offline -m AI\qwen.gguf -t 4 -c 4096 -n 640 --temp 0 --no-display-prompt -no-cnv --no-escape -f \\.\pipe\"+name);
            try{
                var output=model.StandardOutput.ReadToEndAsync();
                if(!pending.AsyncWaitHandle.WaitOne(15000))throw new TimeoutException();
                pipe.EndWaitForConnection(pending);
                byte[] bytes=Encoding.UTF8.GetBytes(prompt);
                pipe.Write(bytes,0,bytes.Length);pipe.Flush();pipe.Close();
                if(!model.WaitForExit(90000)||model.ExitCode!=0)throw new IOException();
                string answer=output.Result.Replace("[end of text]","").Trim();
                if(answer.Length==0)throw new IOException();
                return answer;
            }finally{Stop(model);model=null;}
        }
    }
}
