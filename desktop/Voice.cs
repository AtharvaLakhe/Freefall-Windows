using System;
using System.Linq;
using System.Speech.Recognition;
using System.Text.RegularExpressions;

internal static class Voice {
    internal const float Minimum = .64f;
    static readonly Regex Prefix=new Regex(@"^(?:hey[\s,]+)?(?:(?<jarvis>jarvis)|free\s*fall|fall\s*free)(?:[\s,.!?:]+|$)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static bool Addressed(string text){return Prefix.IsMatch(text.Trim());}
    internal static bool Jarvis(string text){return Prefix.Match(text.Trim()).Groups["jarvis"].Success;}
    internal static bool Question(string key){
        return Regex.IsMatch(key,@"^(?:what|what['’]s|who|why|how|when|where|explain|tell me about|define|calculate)\b");
    }
    internal static string Command(string text, float confidence, bool handsFree=false) {
        text=text.Trim();
        var match = Prefix.Match(text);
        if (!match.Success && !handsFree) return "";
        string command = text.Substring(match.Length).Trim().TrimEnd('.', '?', '!');
        if(handsFree){
            command=Regex.Replace(command,@"^(?:(?:please|can you|could you|would you)[,\s]+)+","",RegexOptions.IgnoreCase);
            var next=Regex.Replace(command,@"^(?:now|then|and then)[,\s]+","",RegexOptions.IgnoreCase);
            if(next!=command && (Local(next)||Desktop.Normalize(next)=="another one"))command=next;
            if(!Regex.IsMatch(command,@"^(?:write|dictate|type|search|ask) ",RegexOptions.IgnoreCase))
                command=Regex.Replace(command,@",?\s+please$","",RegexOptions.IgnoreCase);
        }
        if (command.Equals("new-line",StringComparison.OrdinalIgnoreCase)) command = "new line";
        if (command.Equals("stop listening", StringComparison.OrdinalIgnoreCase)) return "stop listening";
        return confidence >= Minimum ? command : "";
    }
    internal static bool Local(string msg){
        string key=Desktop.Normalize(msg);
        return Desktop.ParseBrowser(key)!=null || Desktop.Phrases().Any(p=>Desktop.Normalize(p)==key)
            || Regex.IsMatch(key,@"^(stop listening|cancel task|scroll down|scroll up|clear pad|(?:ask|type|dictate|write|click|switch to) .+)$");
    }
    internal static string Route(string raw,bool adaptive,bool addressed){
        string key=Desktop.Normalize(raw);
        if(key=="another one" || Local(raw) || (addressed && Question(key)))return raw;
        if(adaptive && addressed)return "ask "+raw;
        return Regex.IsMatch(key,@"^(open|launch|go to|visit|focus) .+$")?raw:"";
    }
    internal static SpeechRecognitionEngine Create(bool handsFree=false,bool adaptive=false) {
        var info = SpeechRecognitionEngine.InstalledRecognizers().FirstOrDefault(x=>x.Culture.TwoLetterISOLanguageName=="en");
        if(info==null) throw new InvalidOperationException("Install an English speech pack in Windows Language settings, then reopen Freefall.");
        var engine = new SpeechRecognitionEngine(info);
        try {
            var fixedCommands = new GrammarBuilder { Culture=info.Culture };
            var wake = new Choices("free fall","fall free","jarvis","hey jarvis");
            fixedCommands.Append(new GrammarBuilder(wake){Culture=info.Culture},handsFree?0:1,1);
            fixedCommands.Append(new Choices("stop listening","cancel task","type hello","type hello world","type good morning",
                "new line","clear pad","undo","scroll up","scroll down","zoom in","zoom out","press enter","press tab",
                "press space","press escape","press backspace","next tab","previous tab","page up","page down"));
            engine.LoadGrammar(new Grammar(fixedCommands){Name="shortcuts",Priority=5});
            if(handsFree){
                var desktop = new GrammarBuilder{Culture=info.Culture};
                desktop.Append(new GrammarBuilder(wake){Culture=info.Culture},0,1);
                desktop.Append(new Choices(Desktop.Phrases().Except(new[]{"undo","zoom in","zoom out","press enter","press tab","press space","press escape","press backspace","next tab","previous tab","page up","page down","new line"}).Distinct().ToArray()));
                engine.LoadGrammar(new Grammar(desktop){Name="desktop",Priority=6});
            }
            var open = new GrammarBuilder { Culture=info.Culture };
            open.Append(new GrammarBuilder(wake){Culture=info.Culture},handsFree?0:1,1);
            if(handsFree)open.Append(new Choices("open","launch","go to","visit","switch to","focus","search you tube for","search google for","search for","type","dictate","write","click","ask"));
            open.AppendDictation();
            try { engine.LoadGrammar(new Grammar(open){Name="tasks"}); }
            catch (Exception ex) {
                if (!(ex is InvalidOperationException || ex is System.Runtime.InteropServices.COMException || ex is ArgumentException)) throw;
                // Windows editions without dictation still support the shortcut grammar.
            }
            if(handsFree && adaptive){
                var goal=new GrammarBuilder{Culture=info.Culture};
                goal.Append(wake);
                goal.AppendDictation();
                try{engine.LoadGrammar(new Grammar(goal){Name="goal",Priority=-1});}
                catch(Exception ex){
                    if(!(ex is InvalidOperationException || ex is System.Runtime.InteropServices.COMException || ex is ArgumentException))throw;
                }
            }
            return engine;
        } catch { engine.Dispose(); throw; }
    }
}
