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
                    if(Decode(f[3])=="Spelling" && Regex.IsMatch(old,@"^[A-Z]{2,}$"))continue;
                    if(Decode(f[3])=="Spelling" && Regex.IsMatch(old,@"isation$",RegexOptions.IgnoreCase)
                       && Regex.Replace(old,"isation$","ization")==Decode(f[5])){
                        result.Add(new Edit{Start=i,End=j,Old=old,Kind="US spelling",Why="This British spelling is valid. Use this alternative for US English.",Fix=Decode(f[5])});
                        continue;
                    }
                    result.Add(new Edit{Start=i,End=j,Old=old,Kind=Decode(f[3]),Why=Decode(f[4]),Fix=Decode(f[5])});
                }
                Basic=false;
            }catch{Basic=true;Stop(proof);proof=null;}
        }
        return result.OrderBy(x=>x.Start).ToList();
    }
    static readonly Dictionary<string,string> words=new Dictionary<string,string>{
        {"rolebased","role-based"},{"teh","the"},{"recieved","received"},{"recieve","receive"},{"definately","definitely"},
        {"we is","we are"},{"they is","they are"},{"he don't knows","he doesn't know"},
        {"to wrote","to write"},{"a update","an update"},{"the the","the"}
    };
    static readonly Dictionary<string,string> stylePhrases=new Dictionary<string,string>{
        {"are presented as proposed extensions","are proposed extensions"},{"for the purposes of","for"},{"is described as implemented with","reportedly uses"},{"with regard to","about"},{"for the purpose of","for"},{"in close proximity to","near"},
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
        if(text.Length>3000||string.IsNullOrWhiteSpace(text))throw new ArgumentException();
        // Index terms are metadata and keep their original spelling and order.
        var terms=Regex.Match(text,@"\s+Index Terms\s*[—–:-]",RegexOptions.IgnoreCase);
        string suffix=terms.Success?text.Substring(terms.Index):"";
        string passage=terms.Success?text.Substring(0,terms.Index):text;
        if(passage.Length<500)return ReviewRewrite(passage,style)+suffix;
        if(Regex.Matches(passage,@"[.!?](?=\s)|\r?\n").Count>20)return ReviewRewrite(passage,style)+suffix;
        var rewritten=new StringBuilder(passage.Substring(0,passage.Length-passage.TrimStart().Length));
        foreach(Match part in Regex.Matches(passage,@"\S[\s\S]*?(?:(?:[!?]|(?<!\bDr)(?<!\bMr)(?<!\bMs)(?<!\bMrs)\.)(?=\s|$)|(?=\r?\n)|\z)\s*")){
            string section=part.Value.TrimEnd();
            rewritten.Append(ReviewRewrite(section,style));
            rewritten.Append(part.Value.Substring(section.Length));
        }
        return rewritten.ToString()+suffix;
    }
    static readonly Regex ProtectedTerms = new Regex(
        @"\b(?:[A-Z]{2,}[A-Za-z]*|[A-Za-z]*\d+(?:[.,]\d+)*|[A-Z][a-z]+[A-Z]\w*)\b");
    static readonly Regex Qualifications = new Regex(
        @"\b(?:proposed|pending|synthetic|provisional|prototype|simulation|records|fragmented|may|might|could|no|never|without|not|report|described|claimed)\b",
        RegexOptions.IgnoreCase);

    static string ReviewRewrite(string source,string style){
        string prefix=Regex.Match(source,@"^\s*(?:Abstract\s*[—–:-]\s*)?",RegexOptions.IgnoreCase).Value;
        string body=source.Substring(prefix.Length);
        if(string.IsNullOrWhiteSpace(body))return source;
        string original=Regex.Replace(body,@"\brolebased\b","role-based");
        string candidate=RewritePassage(original,style);
        bool shorten=style.Contains("Shorten");
        bool expand=style.Contains("Expand");
        bool grammar=style.Contains("Correct grammar");
        bool reject=(Regex.IsMatch(original,@"\b(?:are|is|was|were) claimed\b") && !Regex.IsMatch(candidate,@"\b(?:are|is|was|were) claimed\b")) ||
            candidate.Length>original.Length*2+35 || candidate.Length<original.Length*0.55 ||
            (shorten && candidate.Length>=original.Length) || (expand && candidate.Length<=original.Length) ||
            (grammar && Math.Abs(candidate.Length-original.Length)>Math.Max(8,original.Length/12));
        foreach(Regex pattern in new[]{ProtectedTerms,Qualifications}){
            var before=pattern.Matches(original).Cast<Match>().Select(m=>m.Value.ToLowerInvariant()).OrderBy(x=>x);
            var after=pattern.Matches(candidate).Cast<Match>().Select(m=>m.Value.ToLowerInvariant()).OrderBy(x=>x);
            if(!before.SequenceEqual(after))reject=true;
        }
        if(!reject && candidate!=original)return prefix+candidate;
        string fallback=original;
        if(shorten || style.Contains("everyday")){
            foreach(var edit in Quick(original).Where(x=>x.Kind=="Style").OrderByDescending(x=>x.Start))
                fallback=edit.Apply(fallback);
        }
        if(expand){
            fallback=Regex.Replace(original,@"\bAI-based\b",m=>m.Index==0?"Artificial intelligence–based":"artificial intelligence–based");
            fallback=Regex.Replace(fallback,@"\bHTML/CSS/JavaScript\b","HTML, CSS, and JavaScript");
            fallback=Regex.Replace(fallback,@"\bAI in\b","artificial intelligence (AI) in");
        }
        return prefix+fallback;
    }

    static string RewritePassage(string passage,string style){
        string sample="The team is currently in the process of planning a test. The results are not yet available.";
        string example="The team is planning a test. Results are pending.";
        if(style.Contains("professional"))example="The team is planning an evaluation. Results are pending.";
        else if(style.Contains("friendly"))example="The team is getting a test ready. There are no results yet.";
        else if(style.Contains("Shorten"))example="The team plans a test. Results are pending.";
        else if(style.Contains("Expand"))example="The team is planning how to run the test. Since results are still pending, it is too early to draw conclusions.";
        else if(style.Contains("Correct grammar")){sample="The team are planing a test.";example="The team is planning a test.";}
        string name="WriteCraft-"+Guid.NewGuid().ToString("N");
        string prompt="<|im_start|>system\n"+style+
            ". Use the example as a guide. Keep technical names, quantities and uncertainty. Keep proposed work distinct from completed work. Return only the rewritten passage.<|im_end|>\n<|im_start|>user\n"+
            sample+"<|im_end|>\n<|im_start|>assistant\n"+example+"<|im_end|>\n<|im_start|>user\n"+
            passage.Replace("<|","< |")+"<|im_end|>\n<|im_start|>assistant\n";
        using(var pipe=new NamedPipeServerStream(name,PipeDirection.Out,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous)){
            var pending=pipe.BeginWaitForConnection(null,null);
            model=Spawn(@"AI\llama-completion.exe",@"--offline -m AI\qwen.gguf -t 4 -c 8192 -n 1600 --temp 0 --no-display-prompt -no-cnv --no-escape -f \\.\pipe\"+name);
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





