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
static partial class Engine {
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
    public static void Close(){ResetContext();ClearRewrite();Stop(proof);Stop(model);}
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
    public const string ModelFile="NVIDIA-Nemotron-3-Nano-4B-Q4_K_M.gguf";
    public const string ModelHash="e515c9ceb10ae503db22a201fade92167f757510d1247a65987f8b6ae9e296e7";
    static readonly Regex Anchors=new Regex(
        @"https?://[^\s]+|\[[^\]\r\n]+\]|\b(?:[A-Z]{2,}[A-Za-z]*|[A-Za-z]*\d+(?:[.,]\d+)*%?|[A-Z][a-z]+[A-Z]\w*)\b");
    static readonly Regex Limits=new Regex(
        @"\b(?:proposed|pending|synthetic|provisional|prototype|simulation|may|might|could|no|never|without|not|claimed|described|reports|reportedly|allegedly|planned|estimated|only|at least|at most)\b",
        RegexOptions.IgnoreCase);
    static bool Matches(Regex pattern,string a,string b){
        return pattern.Matches(a).Cast<Match>().Select(m=>m.Value).SequenceEqual(
               pattern.Matches(b).Cast<Match>().Select(m=>m.Value));
    }
    static bool Suitable(string source,string result,string style){
        if(result.Length<source.Length*.50||result.Length>source.Length*1.9+18 ||
           Regex.IsMatch(result,@"<\||<think|^\s*(?:Here is|Sure[,!]|Rewritten|Output:|Note:)|\*\*|[\r\n]") ||
           (Regex.IsMatch(source,@"[.?!]$")&&!Regex.IsMatch(result,@"[.?!]$")))return false;
        if(Regex.IsMatch(result,@"\[\d+\]")&&!Regex.IsMatch(source,@"\[\d+\]"))return false;
        if(!Matches(Anchors,source,result)||!Matches(Limits,source.ToLowerInvariant(),result.ToLowerInvariant()))return false;
        if(style.Contains("Restructure each line")){
            // Strong paraphrases can lose technical modifiers or substitute a different concept.
            foreach(Match term in Regex.Matches(source,@"(?i)\b(?:\w{6,}ities|\w{5,}ical|\w{5,}tic|\w{4,}-based)\b"))
                if(result.IndexOf(term.Value,StringComparison.OrdinalIgnoreCase)<0)return false;
            if(Regex.IsMatch(result,@", (?:outlines|defines|describes|includes|specifies|provides) ") &&
               !Regex.IsMatch(source,@", (?:outlines|defines|describes|includes|specifies|provides) "))return false;
        }
        if(style.Contains("Shorten")&&result.Length>=source.Length)return false;
        if(style.Contains("Expand")&&result.Length<=source.Length)return false;
        var tokens=Regex.Matches(source.ToLowerInvariant(),@"\b\w{4,}\b").Cast<Match>().Select(m=>m.Value).Distinct().ToList();
        int shared=tokens.Count(t=>result.ToLowerInvariant().Contains(t));
        if(tokens.Count>=5 && shared<tokens.Count*(style.Contains("Correct grammar")?.85:.50))return false;
        if(style.Contains("Correct grammar")&&Math.Abs(result.Length-source.Length)>Math.Max(10,source.Length/12))return false;
        return true;
    }
    static string Polish(string text,string style){
        bool simpler=style.Contains("everyday")||style.Contains("Shorten")||style.Contains("friendly");
        foreach(var e in Quick(text).Where(e=>simpler||e.Kind!="Style").OrderByDescending(e=>e.Start))
            text=e.Apply(text);
        if(simpler && !style.Contains("Light edit")){
            text=Regex.Replace(text,@"; ((?:it|its|they|we|this|these|the|he|she|however|empirical)\b)",m=>". "+char.ToUpperInvariant(m.Groups[1].Value[0])+m.Groups[1].Value.Substring(1));
            if(text.StartsWith("It ") && !style.Contains("Shorten"))text=Regex.Replace(text,@", and (includes|specifies|explains|provides|examines|describes) ", ". It also $1 ");
            text=Regex.Replace(text,@"\bto demonstrate\b","to show");
            text=Regex.Replace(text,@"\b(framework|system|tool|method|process) for (connecting|matching|finding|improving|tracking|managing|reviewing)\b",m=>m.Groups[1].Value+" to "+new Dictionary<string,string>{
                {"connecting","connect"},{"matching","match"},{"finding","find"},{"improving","improve"},{"tracking","track"},{"managing","manage"},{"reviewing","review"}
            }[m.Groups[2].Value]);
            text=Regex.Replace(text,@"\bThis paper presents\b","This paper introduces");
            text=Regex.Replace(text,@"\breviews literature on\b","reviews research on");
            if(style.Contains("everyday")||style.Contains("friendly"))text=Regex.Replace(text,@", while ([a-z][a-z-]+(?: and [a-z]+)? may )",m=>". "+char.ToUpperInvariant(m.Groups[1].Value[0])+m.Groups[1].Value.Substring(1));
            text=Regex.Replace(text,@"\bmay lack a (shared|common) (process|method) for\b","may have no $1 way of");
            text=Regex.Replace(text,@"\bfor the purposes of\b","for");
            text=Regex.Replace(text,@"\bthe manner in which\b","how");
            text=Regex.Replace(text,@"\b(?:utilizes|makes use of)\b","uses");
        }
        if(style.Contains("Shorten")){
            text=Regex.Replace(text,@"\b(?:The current|This current) (prototype|version|system|model)\b","The $1");
            text=Regex.Replace(text,@"\bare (?:presented as )?proposed (?:as )?extensions\b","are proposed extensions");
        }
        if(style.Contains("professional")){
            text=Regex.Replace(text,@"\bThis paper presents\b","This paper introduces");
            text=Regex.Replace(text,@"\breviews literature on\b","reviews the literature on");
        }
        if(style.Contains("Expand")){
            text=Regex.Replace(text,@"\bAI-based\b",m=>m.Index==0?"Artificial intelligence (AI)–based":"artificial intelligence (AI)–based");
            text=text.Replace("HTML/CSS/JavaScript","HTML, CSS, and JavaScript");
        }
        return text;
    }
    // One draft only. Never write rewrite history to disk.
    static volatile string[] lastRewrite;
    public static void ClearRewrite(){lastRewrite=null;}
    public static string Rewrite(string text,string style){
        var last=lastRewrite;
        if(last!=null && last[0]==text && last[1]==style)return last[2];
        string result; ResetContext();lock(inference)result=RewriteCore(text,style);
        lastRewrite=new[]{text,style,result};
        return result;
    }
    static bool PreserveList(string line){
        return line.Count(c=>c==',')>=4 && Regex.IsMatch(line,@", (?:and|or) ");
    }
    static string StrongEdit(string text){
        // Move long enumerations behind their subject without reordering the items.
        text=Regex.Replace(text,@"^(?:It is (?:important|worthwhile) to (?:note|mention) that |It should be noted that )([a-z])",m=>m.Groups[1].Value.ToUpperInvariant());
        text=Regex.Replace(text,@"\b([Ww]e|[Tt]hey|[Yy]ou) (?:are in a position to|have the ability to) ","$1 can ");
        text=Regex.Replace(text,@"\b([Ww]e|[Tt]hey) (?:conducted|carried out) (?:an analysis|a review|an assessment) of ",m=>m.Groups[1].Value+(m.Value.Contains("analysis")?" analysed ":m.Value.Contains("review")?" reviewed ":" assessed "));
        text=Regex.Replace(text,@"\b([Ww]e|[Tt]hey) (?:made the decision|decided upon a plan) to ","$1 decided to ");
        text=Regex.Replace(text,@"\b(?:on a regular basis|at regular intervals)\b","regularly");
        text=Regex.Replace(text,@"\b(?:with the exception of)\b","except for");
        var list=Regex.Match(text,@"^(.+?) are (?:presented as )?proposed (extensions|changes|features|improvements|measures|solutions)\.$");
        if(list.Success && PreserveList(text)){
            string items=list.Groups[1].Value;
            if(Regex.IsMatch(items,@"^(?:New|Additional|Improved|Better|Automated|Enhanced|More) "))
                items=char.ToLowerInvariant(items[0])+items.Substring(1);
            return "Proposed "+list.Groups[2].Value+" include "+items+".";
        }
        text=Regex.Replace(text,@"\b([Tt]his|[Tt]he) (paper|study|report|article) (?:presents|introduces) ([A-Z][A-Z0-9-]+), (an? [^,;]+?),? and (an? (?:research |evaluation |conceptual )?framework)\b",
            "$1 $2 introduces $3, $4. It also presents $5");
        text=Regex.Replace(text,@"\b([Tt]he|[Aa]) ([\w-]+) is designed to\b","$1 $2 aims to");
        text=Regex.Replace(text,@"\b(?:in an effort to|with the aim of being able to)\b","to");
        text=Regex.Replace(text,@"\bhas the ability to\b","can");
        text=Regex.Replace(text,@"\b(?:conduct|carry out) an evaluation of\b","evaluate");
        text=Regex.Replace(text,@"\b(?:make|provide) a comparison of\b","compare");
        return text;
    }
    static string RewriteCore(string text,string style){
        if(text.Length>3000||string.IsNullOrWhiteSpace(text))throw new ArgumentException();
        var terms=Regex.Match(text,@"(?:^|\s+)Index Terms\s*[—–:-]",RegexOptions.IgnoreCase);
        string passage=terms.Success?text.Substring(0,terms.Index):text;
        string prefix=Regex.Match(passage,@"^\s*(?:Abstract\s*[—–:-]\s*)?",RegexOptions.IgnoreCase).Value;
        string body=passage.Substring(prefix.Length);
        var parts=Regex.Matches(body,@"\S[\s\S]*?(?:(?:[!?]|(?<!\bDr)(?<!\bMr)(?<!\bMs)(?<!\bMrs)(?<!\be\.g)(?<!\bi\.e)\.)(?=\s|$)|(?=\r?\n)|\z)\s*").Cast<Match>().ToArray();
        if(parts.Length==0)return text;
        var output=new StringBuilder(prefix);
        for(int start=0;start<parts.Length;){
            var group=new List<string>();
            while(start+group.Count<parts.Length && group.Count<10 && group.Sum(s=>s.Length)<1500)
                group.Add(parts[start+group.Count].Value.TrimEnd());
            bool strong=style.Contains("Restructure each line");
            var ids=Enumerable.Range(0,group.Count)
                .Where(i=>style.Contains("Correct grammar") || (!PreserveList(group[i]) && !(strong && Regex.IsMatch(group[i],@"(?i)\b(?:no|not|never)\b.*\b(?:claimed|reported|observed|demonstrated|proven)\b")))).ToArray();
            var lines=ids.Select((index,i)=>"["+(i+1)+"] "+Regex.Replace(group[index],@"\brolebased\b","role-based"));
            string answer=ids.Length==0?"":RewritePassage(string.Join("\n",lines),style);
            var candidates=Regex.Matches(answer,@"(?m)^[ \t]*\[(\d{1,3})\][ \t]*(.+)$").Cast<Match>().ToArray();
            var proposed=new string[group.Count];
            if(candidates.Length==ids.Length && candidates.Select((m,i)=>m.Groups[1].Value==(i+1).ToString()).All(b=>b)){
                for(int n=0;n<ids.Length;n++)proposed[ids[n]]=candidates[n].Groups[2].Value.Trim();
            }else if(ids.Length==1 && candidates.Length==0)proposed[ids[0]]=answer;
            for(int i=0;i<group.Count;i++){
                string source=group[i],next=proposed[i]??"";
                string revised=Suitable(source,next,style)?next:source;
                string polish=Polish(revised,style);
                if(strong){
                    string simple=Polish(source,style),direct=StrongEdit(simple);
                    polish=StrongEdit(polish);
                    if(direct!=simple && (direct.Length<polish.Length || direct.Contains(". It also")))polish=direct;
                }
                if(style.Contains("Correct grammar"))polish=Greeting(source)??polish;
                if(!Matches(Anchors,revised,polish) && !style.Contains("Expand"))polish=revised;
                if(style.Contains("Shorten")&&polish.Length>source.Length)polish=Polish(source,style);
                output.Append(polish).Append(parts[start+i].Value.Substring(source.Length));
            }
            start+=group.Count;
        }
        return output.Append(text.Substring(passage.Length)).ToString();
    }

    static DateTime verifiedAt;
    static void VerifyModel(){
        var file=new FileInfo(Path.Combine(Root,"AI",ModelFile));
        if(!file.Exists)throw new FileNotFoundException("Missing Nemotron weights");
        if(verifiedAt==file.LastWriteTimeUtc)return;
        using(var hash=System.Security.Cryptography.SHA256.Create())
        using(var stream=file.OpenRead()){
            if(!string.Equals(BitConverter.ToString(hash.ComputeHash(stream)).Replace("-",""),ModelHash,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Unexpected Nemotron checksum");
        }
        verifiedAt=file.LastWriteTimeUtc;
    }
    static string RewritePassage(string passage,string style){
        VerifyModel();
        string name="WriteWise-"+Guid.NewGuid().ToString("N");
        string directive=style.Contains("Restructure each line")&&!style.Contains("Where appropriate")?
            "Write like a person explaining the work to a colleague. Lead with the actor and use direct verbs. Vary rhythm, split dense clauses, drop empty framing. Retain technical terms and the original viewpoint. Never invent a subject or evidence":style;
        string prompt="<|im_start|>system\nEdit quoted English. "+directive+
            ". Preserve facts, names, numbers, citations, negation, attribution and uncertainty. Keep proposals distinct from results. "+
            "Return only the edits, one per numbered line, retaining [numbers].<|im_end|>\n<|im_start|>user\n"+
            passage.Replace("<|","< |")+"<|im_end|>\n<|im_start|>assistant\n<think></think>";

        using(var pipe=new NamedPipeServerStream(name,PipeDirection.Out,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous)){
            var pending=pipe.BeginWaitForConnection(null,null);
            model=Spawn(@"AI\llama-completion.exe",@"--offline -m AI\"+ModelFile+@" -t 8 -tb 8 -c 4096 -n 1300 --no-warmup -fit off --temp 0 --no-display-prompt -no-cnv --no-escape -f \\.\pipe\"+name);
            try{
                var output=model.StandardOutput.ReadToEndAsync();
                if(!pending.AsyncWaitHandle.WaitOne(15000))throw new TimeoutException();
                pipe.EndWaitForConnection(pending);
                byte[] bytes=Encoding.UTF8.GetBytes(prompt);
                pipe.Write(bytes,0,bytes.Length);pipe.Flush();pipe.Close();
                if(!model.WaitForExit(300000)||model.ExitCode!=0)throw new IOException();
                string answer=output.Result.Replace("[end of text]","").Trim();
                if(answer.Length==0||answer.Contains("<think>")||answer.Contains("</think>"))throw new IOException();
                return answer;
            }finally{Stop(model);model=null;}
        }
    }
}




