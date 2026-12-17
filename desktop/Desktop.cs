using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using System.Threading;

internal static class Desktop {
    internal static readonly Dictionary<string,string> Sites = new Dictionary<string,string>{
        {"youtube","https://www.youtube.com/"},{"google","https://www.google.com/"},{"github","https://github.com/"},
        {"gmail","https://mail.google.com/"},{"chatgpt","https://chatgpt.com/"},{"reddit","https://www.reddit.com/"},
        {"wikipedia","https://www.wikipedia.org/"},{"maps","https://maps.google.com/"},{"netflix","https://www.netflix.com/"},
        {"spotify","https://open.spotify.com/"},{"linkedin","https://www.linkedin.com/"},{"whatsapp","https://web.whatsapp.com/"},
        {"google drive","https://drive.google.com/"},{"google docs","https://docs.google.com/"}};
    static readonly Dictionary<string,string> Apps=new Dictionary<string,string>{
        {"notepad","notepad"},{"calculator","calc"},{"paint","mspaint"},{"file explorer","explorer"},
        {"word","winword"},{"excel","excel"},{"powerpoint","powerpnt"},{"outlook","outlook"},
        {"visual studio code","code"},{"vs code","code"},{"discord","discord"},{"slack","slack"},
        {"brave","brave"},{"chrome","chrome"},{"edge","msedge"},{"firefox","firefox"}};
    static readonly Dictionary<string,string> Browsers=new Dictionary<string,string>{
        {"brave",@"BraveSoftware\Brave-Browser\Application\brave.exe"},
        {"chrome",@"Google\Chrome\Application\chrome.exe"},
        {"edge",@"Microsoft\Edge\Application\msedge.exe"},
        {"firefox",@"Mozilla Firefox\firefox.exe"}};
    static readonly Dictionary<string,string> Keys=new Dictionary<string,string>{
        {"new tab","^t"},{"next tab","^{TAB}"},{"previous tab","^+{TAB}"},{"close tab","^w"},
        {"reopen tab","^+t"},{"switch tab","^{TAB}"},{"go back","%{LEFT}"},{"go forward","%{RIGHT}"},
        {"refresh","{F5}"},{"reload","{F5}"},{"address bar","^l"},{"find","^f"},
        {"zoom in","^="},{"zoom out","^-"},{"reset zoom","^0"},{"undo","^z"},{"redo","^y"},
        {"copy","^c"},{"paste","^v"},{"select all","^a"},{"save","^s"},
        {"press enter","{ENTER}"},{"new line","{ENTER}"},{"press tab","{TAB}"},{"press escape","{ESC}"},
        {"press space"," "},{"press backspace","{BACKSPACE}"},{"page down","{PGDN}"},{"page up","{PGUP}"},
        {"go to top","^{HOME}"},{"go to bottom","^{END}"},{"press up","{UP}"},{"press down","{DOWN}"},
        {"press left","{LEFT}"},{"press right","{RIGHT}"},{"full screen","{F11}"}};
    internal static IEnumerable<string> Phrases(){
        foreach(string s in new[]{"show grid","hide grid","click here","grid one","grid two","grid three","grid four","grid five","grid six","grid seven","grid eight","grid nine"})yield return s;
        foreach(string key in Keys.Keys)yield return key;
        yield return "open a new tab";
        yield return "open another one";
        foreach(string b in Browsers.Keys){
            yield return "open a new tab in "+b;
            yield return "open new tab in "+b;
            yield return "new tab in "+b;
        }
        foreach(string key in Apps.Keys){yield return "open "+key; yield return "switch to "+key;}
        foreach(string name in new[]{"you tube","google","git hub","gmail","reddit","wikipedia","maps","netflix","spotify","google drive","google docs"}){
            yield return "open "+name;
            foreach(string b in Browsers.Keys){
                yield return "open "+name+" in "+b;
                yield return "open "+name+" tab in "+b;
            }
        }
        foreach(string s in new[]{"open you tube in a new tab in brave","open a new you tube tab in brave","open you tube tab","open you tube in brave browser","minimize window","maximize window","restore window","pause listening","resume listening","confirm action","cancel action","show free fall","switch window","show commands"})yield return s;
    }
    internal static string Normalize(string text){
        return Regex.Replace(text.Trim().ToLowerInvariant(),@"\s+"," ").TrimEnd('.','!','?')
            .Replace("you tube","youtube").Replace("git hub","github").Replace("g mail","gmail")
            .Replace("whats app","whatsapp").Replace("chat gpt","chatgpt").Replace("new-line","new line")
            .Replace("note pad","notepad").Replace("google chrome","chrome").Replace("microsoft edge","edge")
            .Replace("open brave browser","open brave");
    }
    static string BrowserPath(string key){
        string rel=Browsers[key];
        foreach(string root in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)}){
            if(root.Length>0 && File.Exists(Path.Combine(root,rel)))return Path.Combine(root,rel);
        }
        return Registered(Path.GetFileName(rel));
    }
    static string Registered(string exe){
        foreach(string hive in new[]{"HKEY_LOCAL_MACHINE","HKEY_CURRENT_USER"}){
            string value=Registry.GetValue(hive+@"\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\"+exe,"",null) as string;
            if(String.IsNullOrEmpty(value))continue;
            value=value.Trim('"');
            if(Path.IsPathRooted(value)&&File.Exists(value)&&String.Equals(Path.GetFileName(value),exe,StringComparison.OrdinalIgnoreCase))return value;
        }
        throw new InvalidOperationException("Could not find "+exe+" on this PC.");
    }
    internal sealed class BrowserPlan {
        internal string Name {get;private set;}
        internal readonly string Url;
        internal BrowserPlan(string name,string url){Name=name;Url=url;}
        internal ProcessStartInfo StartInfo(){
            if(Name=="")Name=Browsers.Keys.FirstOrDefault(BrowserAvailable);
            if(Name==null)throw new InvalidOperationException("Install Brave, Chrome, Edge or Firefox first.");
            return new ProcessStartInfo(BrowserPath(Name),Url){UseShellExecute=false};
        }
    }
    // Parse without touching the desktop. Only known browser names and fixed URLs
    // (or escaped search terms) ever reach the process launcher.
    internal static BrowserPlan ParseBrowser(string text,string recent=""){
        string key=Normalize(text);
        if(key=="new tab")return null; // Preserve Ctrl+T for the foreground browser.
        const string names=@"(brave|chrome|edge|firefox)(?: browser)?";
        var suffix=Regex.Match(key,@" (?:in|using|on|with) (?:the )?"+names+"$");
        string browser=suffix.Success?suffix.Groups[1].Value:"";
        if(suffix.Success)key=key.Substring(0,suffix.Index);
        // Resolve an explicit browser plus destination in a single launch.
        var prefix=Regex.Match(key,@"^(?:(?:open|start|launch)(?: up)? )?"+names+@",? (?:and then |and |then )?(.+)$");
        const string tab=@"(?:(?:open(?: up)?|create|make|launch|start|give me) )?(?:(?:a|one|another|the) )?(?:(?:new|blank|fresh) )?tab";
        var compound=Regex.Match(key,"^"+tab+@" (?:in|on|using|with) "+names+@",? (?:and then |and |then )(.+)$");
        var lead=compound.Success?compound:prefix;
        if(lead.Success){
            if(browser!="")return null;
            browser=lead.Groups[1].Value;
            key=lead.Groups[2].Value;
            if(key=="in a new tab" || key=="in new tab")key="open a new tab";
        }
        var destination=Regex.Match(key,"^"+tab+@"(?:,? (?:and then|and|then) | (?:for|to) )(.+)$");
        if(destination.Success){
            key=destination.Groups[1].Value;
            if(Sites.ContainsKey(key))key="open "+key;
        }
        if(browser=="" && Browsers.ContainsKey(recent))browser=recent;
        if(key=="open another one" || key=="another one"){
            if(browser=="")return null;
            key="open another tab";
        }
        if(key!="tab" && Regex.IsMatch(key,"^"+tab+"$"))
            return new BrowserPlan(browser,"about:blank");
        string url;
        var search=Regex.Match(key,@"^(?:search (youtube|google)(?: for)?|search for|look up|google) (.+)$");
        if(search.Success){
            url=(search.Groups[1].Value=="youtube"?"https://www.youtube.com/results?search_query=":"https://www.google.com/search?q=")+Uri.EscapeDataString(search.Groups[2].Value);
        }else{
            var open=Regex.Match(key,@"^(?:open|launch|go to|visit)(?: up)? (?:(?:a |the )?(?:new )?)?(.+?)(?: in (?:a )?new tab| tab| website)?$");
            if(!open.Success)return null;
            string site=open.Groups[1].Value;
            if(!Sites.TryGetValue(site,out url)){
                if(!Browsers.ContainsKey(site) || suffix.Success || lead.Success || destination.Success)return null;
                browser=site;url="";
            }
        }
        return new BrowserPlan(browser,url);
    }
    internal static ProcessStartInfo Browser(string text){
        var plan=ParseBrowser(text);
        return plan==null?null:plan.StartInfo();
    }
    static bool BrowserAvailable(string key){try{BrowserPath(key);return true;}catch(InvalidOperationException){return false;}}
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int id);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd,int cmd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    internal static Process Target(IntPtr hwnd){
        int id;
        if(hwnd==IntPtr.Zero||GetForegroundWindow()!=hwnd||GetWindowThreadProcessId(hwnd,out id)==0)
            throw new InvalidOperationException("Window changed. Please repeat the command.");
        var p=Process.GetProcessById(id);
        if(id==Process.GetCurrentProcess().Id || Regex.IsMatch(p.ProcessName,@"^(cmd|pwsh|powershell.*|windowsterminal|conhost|mintty|regedit|taskmgr|credentialuibroker|keepass.*|1password|bitwarden|winlogon|consent|logonui|lockapp)$",RegexOptions.IgnoreCase)){
            p.Dispose();throw new InvalidOperationException("Choose a regular app window first.");
        }
        return p;
    }
    internal static void FocusSelection(string binding){
        var parts=binding.Split(':');
        using(var p=Process.GetProcessById(Int32.Parse(parts[0]))){
            if(p.StartTime.ToUniversalTime().ToFileTimeUtc().ToString()!=parts[1]||p.MainWindowHandle==IntPtr.Zero)
                throw new InvalidOperationException("Choose the running app again.");
            var hwnd=p.MainWindowHandle;
            if(IsIconic(hwnd))ShowWindowAsync(hwnd,9);
            if(GetForegroundWindow()!=hwnd && !SetForegroundWindow(hwnd))
                throw new InvalidOperationException("Bring the selected app forward and try again.");
            using(var check=Target(hwnd)){
                if(check.Id!=p.Id)throw new InvalidOperationException("App changed. Choose it again.");
            }
        }
    }
    static string AppCommand(string name,bool onlySwitch,CancellationToken token){
        string exe;
        if(!Apps.TryGetValue(name,out exe))exe=name;
        IntPtr handle=IntPtr.Zero;
        foreach(var p in Process.GetProcesses())using(p){
            try{
                if(p.MainWindowHandle==IntPtr.Zero)continue;
                if(p.ProcessName.Equals(exe,StringComparison.OrdinalIgnoreCase)||p.MainWindowTitle.Equals(name,StringComparison.OrdinalIgnoreCase)){
                    if(handle!=IntPtr.Zero)throw new InvalidOperationException("More than one window matches. Use switch window.");
                    handle=p.MainWindowHandle;
                }
            }catch(System.ComponentModel.Win32Exception){}
        }
        if(handle!=IntPtr.Zero){
            token.ThrowIfCancellationRequested();
            if(IsIconic(handle)) ShowWindowAsync(handle,9);
            if(!SetForegroundWindow(handle))throw new InvalidOperationException("Windows kept the current app in front. Try switch window.");
            return "Switched to "+name;
        }
        if(onlySwitch || !Apps.ContainsKey(name))return null;
        string path=exe=="explorer"?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"):
           new[]{"calc","notepad","mspaint"}.Contains(exe)?Path.Combine(Environment.SystemDirectory,exe+".exe"):Registered(exe+".exe");
        token.ThrowIfCancellationRequested();
        using(var opened=Process.Start(new ProcessStartInfo(path){UseShellExecute=false})){}
        return "Opened "+name;
    }

    [StructLayout(LayoutKind.Explicit,Size=40)]
    struct Stroke {
        [FieldOffset(0)] public uint kind;
        [FieldOffset(8)] public ushort vk;
        [FieldOffset(10)] public ushort code;
        [FieldOffset(12)] public uint flags;
        [FieldOffset(20)] public uint mouseFlags;
    }
    [DllImport("user32.dll")] static extern uint SendInput(uint count, Stroke[] strokes,int size);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [StructLayout(LayoutKind.Sequential)] struct Pixel {public int X,Y;}
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Pixel point);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr handle,uint ancestor);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Pixel point);
    internal static void ClickPoint(IntPtr hwnd,int x,int y){
        using(Target(hwnd)){}
        var point=new Pixel{X=x,Y=y};
        Pixel cursor;
        if(GetAncestor(WindowFromPoint(point),2)!=hwnd || new[]{1,2,16,17,18,91,92}.Any(k=>GetAsyncKeyState(k)<0)
            ||!SetCursorPos(x,y)||!GetCursorPos(out cursor)||cursor.X!=x||cursor.Y!=y
            ||GetAncestor(WindowFromPoint(cursor),2)!=hwnd||GetForegroundWindow()!=hwnd)
            throw new InvalidOperationException("The spot is covered or the window changed. Try again.");
        var pair=new[]{new Stroke{mouseFlags=2},new Stroke{mouseFlags=4}};
        if(SendInput(2,pair,40)!=2)throw new InvalidOperationException("Windows blocked the click.");
    }
    static void CheckFocus(IntPtr window,CancellationToken token){
        using(var p=Target(window)){
            var focused=AutomationElement.FocusedElement;
            if(focused==null || focused.Current.IsPassword)
                throw new InvalidOperationException("No ordinary input field is focused.");
            if(new[]{16,17,18,91,92}.Any(k=>GetAsyncKeyState(k)<0)) throw new InvalidOperationException("Release the modifier keys and try again.");
            if(GetForegroundWindow()!=window)throw new InvalidOperationException("The active window changed.");
            token.ThrowIfCancellationRequested();
        }
    }
    static void Type(IntPtr window,string text,CancellationToken token){
        if(text.Length==0||text.Length>500||text.Any(Char.IsControl))throw new InvalidOperationException("Use a short, single line of text.");
        var keys=new List<Stroke>();
        foreach(char c in text){
            keys.Add(new Stroke {kind=1,code=c,flags=4});
            keys.Add(new Stroke {kind=1,code=c,flags=6});
        }
        CheckFocus(window,token);
        if(SendInput((uint)keys.Count,keys.ToArray(),40)!=keys.Count)throw new InvalidOperationException("Windows could not finish typing.");
    }
    internal static bool NeedsConfirmation(string key){
        return key.StartsWith("click ")||new[]{"press enter","new line","paste","close tab","save","press space","press backspace","undo","redo"}.Contains(key);
    }
    static void Click(IntPtr window,string name,CancellationToken token){
        CheckFocus(window,token);
        var root=AutomationElement.FromHandle(window);
        var matches=root.FindAll(TreeScope.Descendants,new AndCondition(
            new PropertyCondition(AutomationElement.IsOffscreenProperty,false),
            new PropertyCondition(AutomationElement.IsEnabledProperty,true),
            new PropertyCondition(AutomationElement.NameProperty,name,PropertyConditionFlags.IgnoreCase),
            new PropertyCondition(AutomationElement.IsInvokePatternAvailableProperty,true)));
        if(matches.Count!=1 || matches[0].Current.IsPassword)
            throw new InvalidOperationException("I need one visible button or link named “"+name+"”.");
        var invoke=(InvokePattern)matches[0].GetCurrentPattern(InvokePattern.Pattern);
        CheckFocus(window,token);
        invoke.Invoke();
    }
    internal static string Run(string text,IntPtr window,bool confirmed,CancellationToken token,BrowserPlan plan=null){
        token.ThrowIfCancellationRequested();
        string key=Normalize(text);
        var browser=plan==null?Browser(text):plan.StartInfo();
#if PREVIEW
        if(browser!=null && browser.Arguments=="about:blank" && Path.GetFileName(browser.FileName)=="brave.exe")
            return "Preview   •   New tab in Brave";
        if(browser!=null && browser.Arguments=="" && Path.GetFileName(browser.FileName)=="brave.exe")
            return "Preview   •   Open Brave";
        if(browser==null || browser.Arguments!="https://www.youtube.com/" || Path.GetFileName(browser.FileName)!="brave.exe")
            throw new InvalidOperationException("Unexpected preview command");
        return "Preview   •   Open https://www.youtube.com/ in Brave";
#else
        if(browser!=null){
            token.ThrowIfCancellationRequested();
            if(browser.Arguments==""){
                string exe=Path.GetFileNameWithoutExtension(browser.FileName);
                foreach(var existing in Process.GetProcessesByName(exe))using(existing){
                    try{
                        var hwnd=existing.MainWindowHandle;
                        if(hwnd==IntPtr.Zero || !String.Equals(existing.MainModule.FileName,browser.FileName,StringComparison.OrdinalIgnoreCase))continue;
                        token.ThrowIfCancellationRequested();
                        if(IsIconic(hwnd))ShowWindowAsync(hwnd,9);
                        if(hwnd==GetForegroundWindow()||SetForegroundWindow(hwnd))return "Switched to "+exe;
                    }catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}
                }
                browser.Arguments="--new-window about:blank";
            }
            token.ThrowIfCancellationRequested();
            using(var opened=Process.Start(browser)){}
            if(browser.Arguments=="about:blank")
                return "New tab requested in "+Path.GetFileNameWithoutExtension(browser.FileName).Replace("msedge","edge");
            return "Sent to "+Path.GetFileNameWithoutExtension(browser.FileName)+"  ·  "+(browser.Arguments.StartsWith("--")?"New window":new Uri(browser.Arguments).Host);
        }
        var launch=Regex.Match(key,@"^(open|launch|switch to|focus) (.+)$");
        if(launch.Success)return AppCommand(launch.Groups[2].Value,launch.Groups[1].Value=="switch to"||launch.Groups[1].Value=="focus",token);
        if(NeedsConfirmation(key)&&!confirmed)throw new InvalidOperationException("Confirmation required.");
        if(key=="switch window"){
            token.ThrowIfCancellationRequested();
            System.Windows.Forms.SendKeys.SendWait("%{TAB}");
            return "Switched window";
        }
        using(var process=Target(window)){
            string name=process.ProcessName;
            token.ThrowIfCancellationRequested();
            if(key=="minimize window"||key=="maximize window"||key=="restore window")
                ShowWindowAsync(window,key.StartsWith("minimize")?6:key.StartsWith("maximize")?3:9);
            else if(key.StartsWith("type ")||key.StartsWith("write ")||key.StartsWith("dictate "))
                Type(window,text.Substring(text.IndexOf(' ')+1).Trim(),token);
            else if(key.StartsWith("click ")) Click(window,text.Substring(6).Trim(),token);
            else if(key=="scroll down" || key=="scroll up"){
                CheckFocus(window,token);
                System.Windows.Forms.SendKeys.SendWait(key=="scroll down"?"{PGDN}":"{PGUP}");
            }else{
                string combo;
                if(!Keys.TryGetValue(key,out combo))return null;
                if(new[]{"new tab","next tab","previous tab","switch tab","close tab","reopen tab","address bar","refresh","reload","go back","go forward","full screen"}.Contains(key) &&
                    !new[]{"chrome","msedge","firefox","brave","opera","vivaldi","zen","arc"}.Contains(name.ToLowerInvariant()))
                    throw new InvalidOperationException("Bring your browser to the front first.");
                CheckFocus(window,token);
                System.Windows.Forms.SendKeys.SendWait(combo);
            }
            return "Sent "+(key.StartsWith("type ")?"text":key)+" to "+name;
        }
#endif
    }
}
