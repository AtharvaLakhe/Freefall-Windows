using System;
using System.IO;
using System.Speech.Synthesis;
using System.Speech.Recognition;

class SpeechCheck {
    [STAThread] static void Main() {
        if(Voice.Command("type hello",1)!="" || Voice.Command("Freefall type hello",.1f)!="" ||
           Voice.Command("free fall stop listening",.1f)!="stop listening") throw new Exception("Wake phrase or confidence check failed");
        using(var engine=Voice.Create())
        using(var speaker=new SpeechSynthesizer())
        using(var stream=new MemoryStream()){
            Console.WriteLine(engine.RecognizerInfo.Culture+" grammars "+engine.Grammars.Count);
            speaker.SetOutputToWaveStream(stream);
            var prompt=new PromptBuilder();
            foreach(var text in new[]{"type hello","new line","stop listening"}){
                prompt.AppendBreak(TimeSpan.FromMilliseconds(900));
                prompt.AppendText("Free fall "+text);
                prompt.AppendBreak(TimeSpan.FromMilliseconds(1100));
            }
            speaker.Speak(prompt);
            speaker.SetOutputToNull();
            stream.Position=0;
            engine.SetInputToWaveStream(stream);
            var messages=new System.Collections.Generic.List<string>();
            engine.SpeechRecognized+=(sender,e)=>{
                string cmd=Voice.Command(e.Result.Text,e.Result.Confidence);
                Console.WriteLine(e.Result.Text+" "+e.Result.Confidence+" => "+cmd);
                messages.Add(cmd);
            };
            engine.SpeechRecognitionRejected+=(s,e)=>Console.WriteLine("Rejected "+e.Result.Text);
            var finished=new System.Threading.ManualResetEvent(false);
            engine.RecognizeCompleted+=(s,e)=>{if(e.Error!=null)Console.WriteLine(e.Error);finished.Set();};
            engine.RecognizeAsync(RecognizeMode.Multiple);
            if(!finished.WaitOne(15000) || !String.Equals(String.Join("|",messages),"type hello|new line|stop listening",StringComparison.OrdinalIgnoreCase))
                throw new Exception("Voice sequence failed");
        }
    }
}
