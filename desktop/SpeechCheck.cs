using System;
using System.IO;
using System.Speech.Synthesis;
using System.Speech.Recognition;

class SpeechCheck {
    sealed class SimulatedMic:LivePcm {
        readonly Stream data;
        internal SimulatedMic(Stream audio){data=audio;}
        public override long Position{get{return data.Position;}set{throw new NotSupportedException();}}
        public override int Read(byte[] dst,int offset,int count){return data.Read(dst,offset,count);}
    }
    [STAThread] static void Main() {
        foreach(var name in Microphone.Devices().Keys){
            using(var probe=new Microphone(name,true))Console.WriteLine("PCM format supported: "+name);
        }
        using(var adaptive=Voice.Create(true,true))
        using(var audio=new MemoryStream())
        using(var synth=new SpeechSynthesizer()){
            if(adaptive.Grammars.Count<4)throw new Exception("Adaptive speech grammar unavailable");
            synth.SetOutputToAudioStream(audio,Microphone.Pcm());
            var sentence=new PromptBuilder();
            sentence.AppendBreak(TimeSpan.FromMilliseconds(1100));
            sentence.AppendText("Free fall make this picture warmer on a new layer");
            sentence.AppendBreak(TimeSpan.FromMilliseconds(1200));
            synth.Speak(sentence);synth.SetOutputToNull();audio.Position=0;
            adaptive.SetInputToAudioStream(new SimulatedMic(audio),Microphone.Pcm());
            var result=adaptive.Recognize(TimeSpan.FromSeconds(8));
            if(result==null || result.Grammar.Name!="goal" ||
                Voice.Command(result.Text,result.Confidence,true).ToLowerInvariant()!="make this picture warmer on a new layer")
                throw new Exception("Could not recognize an open-ended task from the simulated microphone.");
            Console.WriteLine("Synthetic live PCM input: "+result.Text);
        }
        var area=new System.Windows.Rect(-300,20,900,600);
        if(Freefall.Cell(area,4)!=new System.Windows.Rect(0,220,300,200) ||
            Freefall.Cell(area,8)!=new System.Windows.Rect(300,420,300,200) ||
            !Desktop.NeedsConfirmation("click here"))throw new Exception("Grid check failed");
        try{
            Desktop.Run("open youtube tab in brave",IntPtr.Zero,false,new System.Threading.CancellationToken(true));
            throw new Exception("Cancellation ignored");
        }catch(OperationCanceledException){}
        if(Voice.Command("type hello",1)!="" || Voice.Command("Freefall type hello",.1f)!="" ||
           Voice.Command("free fall stop listening",.1f)!="stop listening") throw new Exception("Wake phrase or confidence check failed");
        using(var engine=Voice.Create(true))
        using(var speaker=new SpeechSynthesizer())
        using(var stream=new MemoryStream()){
            Console.WriteLine(engine.RecognizerInfo.Culture+" grammars "+engine.Grammars.Count);
            speaker.SetOutputToWaveStream(stream);
            var prompt=new PromptBuilder();
            foreach(var text in new[]{"Fall free open YouTube tab in Brave","open notepad","type hello","new line","show grid","grid five","click here","confirm action","pause listening","resume listening","stop listening"}){
                prompt.AppendBreak(TimeSpan.FromMilliseconds(900));
                prompt.AppendText(text);
                prompt.AppendBreak(TimeSpan.FromMilliseconds(1100));
            }
            speaker.Speak(prompt);
            speaker.SetOutputToNull();
            stream.Position=0;
            engine.SetInputToWaveStream(stream);
            var messages=new System.Collections.Generic.List<string>();
            engine.SpeechRecognized+=(sender,e)=>{
                string cmd=Voice.Command(e.Result.Text,e.Result.Confidence,true);
                Console.WriteLine(e.Result.Text+" "+e.Result.Confidence+" => "+cmd);
                messages.Add(Desktop.Normalize(cmd));
            };
            engine.SpeechRecognitionRejected+=(s,e)=>Console.WriteLine("Rejected "+e.Result.Text);
            var finished=new System.Threading.ManualResetEvent(false);
            engine.RecognizeCompleted+=(s,e)=>{if(e.Error!=null)Console.WriteLine(e.Error);finished.Set();};
            engine.RecognizeAsync(RecognizeMode.Multiple);
            if(!finished.WaitOne(20000) || !String.Equals(String.Join("|",messages),"open youtube tab in brave|open notepad|type hello|new line|show grid|grid five|click here|confirm action|pause listening|resume listening|stop listening",StringComparison.OrdinalIgnoreCase))
                throw new Exception("Voice sequence failed");
            var request=Desktop.Browser(messages[0]);
            if(Path.GetFileName(request.FileName)!="brave.exe"||request.Arguments!="https://www.youtube.com/"||request.UseShellExecute)
                throw new Exception("Wrong target or URL");
        }
    }
}
