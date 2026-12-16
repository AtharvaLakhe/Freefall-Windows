using System;
using System.Linq;
using System.Speech.Recognition;
using System.Text.RegularExpressions;

internal static class Voice {
    internal const float Minimum = .64f;
    internal static string Command(string text, float confidence) {
        var match = Regex.Match(text.Trim(), @"^free\s*fall[\s,]+(.+)$",RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (!match.Success) return "";
        string command = match.Groups[1].Value.Trim().TrimEnd('.', '?', '!');
        if (command.Equals("new-line",StringComparison.OrdinalIgnoreCase)) command = "new line";
        if (command.Equals("stop listening", StringComparison.OrdinalIgnoreCase)) return "stop listening";
        return confidence >= Minimum ? command : "";
    }
    internal static SpeechRecognitionEngine Create() {
        var info = SpeechRecognitionEngine.InstalledRecognizers().FirstOrDefault(x=>x.Culture.TwoLetterISOLanguageName=="en");
        if(info==null) throw new InvalidOperationException("Install an English speech pack in Windows Language settings, then reopen Freefall.");
        var engine = new SpeechRecognitionEngine(info);
        try {
            var fixedCommands = new GrammarBuilder { Culture=info.Culture };
            fixedCommands.Append("free fall");
            fixedCommands.Append(new Choices("stop listening","cancel task","type hello","type hello world","type good morning",
                "new line","clear pad","undo","scroll up","scroll down","zoom in","zoom out","press enter","press tab",
                "press space","press escape","press backspace","next tab","previous tab","page up","page down"));
            engine.LoadGrammar(new Grammar(fixedCommands){Name="shortcuts",Priority=5});
            var open = new GrammarBuilder { Culture=info.Culture };
            open.Append("free fall");
            open.AppendDictation();
            try { engine.LoadGrammar(new Grammar(open){Name="tasks"}); }
            catch (Exception ex) {
                if (!(ex is InvalidOperationException || ex is System.Runtime.InteropServices.COMException || ex is ArgumentException)) throw;
                // Windows editions without dictation still support the shortcut grammar.
            }
            return engine;
        } catch { engine.Dispose(); throw; }
    }
}
