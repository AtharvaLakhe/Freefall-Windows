using System;
using System.Linq;
using System.Speech.Recognition;
using System.Text.RegularExpressions;

internal static class Voice {
    internal const float Minimum = .64f;
    internal static string Command(string text, float confidence, bool handsFree=false) {
        var match = Regex.Match(text.Trim(), @"^(?:free\s*fall|fall\s*free)[\s,]+(.+)$",RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (!match.Success && !handsFree) return "";
        string command = (match.Success ? match.Groups[1].Value : text).Trim().TrimEnd('.', '?', '!');
        if (command.Equals("new-line",StringComparison.OrdinalIgnoreCase)) command = "new line";
        if (command.Equals("stop listening", StringComparison.OrdinalIgnoreCase)) return "stop listening";
        return confidence >= Minimum ? command : "";
    }
    internal static bool Local(string msg){
        string key=Desktop.Normalize(msg);
        return Desktop.Phrases().Any(p=>Desktop.Normalize(p)==key)
            || Regex.IsMatch(key,@"^(stop listening|cancel task|scroll down|scroll up|clear pad|(?:ask|type|dictate|write|click|search|switch to) .+)$");
    }
    internal static SpeechRecognitionEngine Create(bool handsFree=false,bool adaptive=false) {
        var info = SpeechRecognitionEngine.InstalledRecognizers().FirstOrDefault(x=>x.Culture.TwoLetterISOLanguageName=="en");
        if(info==null) throw new InvalidOperationException("Install an English speech pack in Windows Language settings, then reopen Freefall.");
        var engine = new SpeechRecognitionEngine(info);
        try {
            var fixedCommands = new GrammarBuilder { Culture=info.Culture };
            var wake = new Choices("free fall","fall free");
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
                goal.Append(new Choices("free fall","fall free"));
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
