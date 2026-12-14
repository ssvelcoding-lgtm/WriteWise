using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Runtime.InteropServices;

class Target {
    public AutomationElement Field;
    public string Original, App;
    public bool Writable,Selection;
    public IntPtr Window;
    public Rect Bounds;
    public int Pid;
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w,out int pid);
    [DllImport("user32.dll",SetLastError=true)] public static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h,int id);
    public static int Owner(IntPtr w){int pid;GetWindowThreadProcessId(w,out pid);return pid;}
    public static bool Eligible(AutomationElement e,int pid){
        if(e==null || e.Current.ProcessId!=pid || !e.Current.IsEnabled ||
           e.Current.IsOffscreen || !object.Equals(e.GetCurrentPropertyValue(AutomationElement.IsPasswordProperty,true),false))return false;
        var type=e.Current.ControlType;
        if(type!=ControlType.Edit&&type!=ControlType.Document)return false;
        string label=e.Current.AutomationId+" "+e.Current.Name;
        return !System.Text.RegularExpressions.Regex.IsMatch(label,@"(?i)password|passcode|credit.?card|card.?number|security.?code|one.?time.?code|\b(?:pin|otp|cvv|cvc|secret|token)\b");
    }
    public static Target Read(IntPtr w,bool live){
        try{
            int pid=Owner(w);
            if(pid==0||pid==Process.GetCurrentProcess().Id||GetForegroundWindow()!=w)return null;
            var app=Process.GetProcessById(pid).ProcessName;
            if(System.Text.RegularExpressions.Regex.IsMatch(app,@"(?i)keepass|1password|bitwarden|lastpass|credential|logonui|windowsTerminal|powershell|cmd$|pwsh|dashlane"))return null;
            var e=AutomationElement.FocusedElement;
            if(!Eligible(e,pid)||!e.Current.HasKeyboardFocus)return null;
            var t=Capture(e,pid,live);
            if(t==null||GetForegroundWindow()!=w||!e.Current.HasKeyboardFocus)return null;
            t.App=app;t.Window=w;return t;
        }catch{return null;}
    }
    static bool PlainControl(AutomationElement e,int pid){
        if(e.Current.ControlType==ControlType.Edit)return true;
        if(e.Current.ControlType!=ControlType.Document)return false;
        return string.Equals(Process.GetProcessById(pid).ProcessName,"Notepad",StringComparison.OrdinalIgnoreCase)
            && e.Current.ClassName.StartsWith("RichEdit",StringComparison.OrdinalIgnoreCase);
    }
    public static Target Capture(AutomationElement e,int pid,bool live){
        if(!Eligible(e,pid))return null;
        var t=new Target{Field=e,Pid=pid,Bounds=e.Current.BoundingRectangle};
        object obj;
        TextPattern tp=e.TryGetCurrentPattern(TextPattern.Pattern,out obj)?(TextPattern)obj:null;
        if(!live&&tp!=null){
            var ranges=tp.GetSelection();
            if(ranges.Length==1){
                string selected=ranges[0].GetText(12001);
                if(!string.IsNullOrWhiteSpace(selected)){
                    t.Selection=true;t.Original=selected;
                }
            }
        }
        if(t.Original==null&&PlainControl(e,pid)&&e.TryGetCurrentPattern(ValuePattern.Pattern,out obj)){
            var value=(ValuePattern)obj;
            if(value.Current.IsReadOnly)return null;
            t.Original=value.Current.Value;
            t.Writable=true;
        }
        if(t.Original==null&&tp!=null){
            var range=tp.DocumentRange;
            var readOnly=range.GetAttributeValue(TextPattern.IsReadOnlyAttribute);
            if(!object.Equals(readOnly,false))return null;
            t.Original=range.GetText(12001);
        }
        return string.IsNullOrWhiteSpace(t.Original)||t.Original.Length>12000?null:t;
    }
    public bool Update(string next){
        try{
            if(!Writable||Owner(Window)!=Pid||!Eligible(Field,Pid)||!PlainControl(Field,Pid))return false;
            var p=(ValuePattern)Field.GetCurrentPattern(ValuePattern.Pattern);
            if(p.Current.IsReadOnly||p.Current.Value!=Original)return false;
            p.SetValue(next);
            // Chromium publishes accessibility changes asynchronously. Never write twice.
            for(int attempt=0;attempt<12;attempt++){
                if(attempt!=0)System.Threading.Thread.Sleep(75);
                if(Owner(Window)!=Pid||!Eligible(Field,Pid))return false;
                var current=((ValuePattern)Field.GetCurrentPattern(ValuePattern.Pattern)).Current.Value;
                if(current==next){Original=next;return true;}
                if(current!=Original)return false;
            }
            return false;
        }catch{return false;}
    }
}

