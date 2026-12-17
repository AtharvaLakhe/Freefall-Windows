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
        CheckAssistant();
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
    static void CheckAssistant(){
        foreach(var words in new[]{"Open a new tab in Brave.","Freefall, open a new tab in Brave!",
            "Hey Freefall, could you please open a tab on the Brave browser?", "Brave, open a new tab",
            "Create a blank tab using Brave","Fallfree, new tab in Brave","Open Brave in a new tab",
            "Open Brave and then open a new tab", "Please open up a fresh tab in Brave, please."}){
            string task=Voice.Command(words,1,true);
            if(Voice.Route(task,true,Voice.Addressed(words))!=task || !Voice.Local(task))throw new Exception("Wrong route: "+words);
            var info=Desktop.Browser(task);
            if(info==null || info.Arguments!="about:blank" || info.UseShellExecute || Path.GetFileName(info.FileName)!="brave.exe")
                throw new Exception("Wrong tab request: "+words);
        }
        foreach(var name in new[]{"chrome","edge","firefox","brave"}){
            var plan=Desktop.ParseBrowser("open a new tab in "+name,"edge");
            if(plan==null || plan.Name!=name || plan.Url!="about:blank")throw new Exception("Wrong browser "+name);
        }
        foreach(var words in new[]{"Open Brave and go to YouTube", "Open a new tab in Brave and go to YouTube",
            "Open a new tab for YouTube in Brave", "Open YouTube in a new tab in Brave"}){
            var plan=Desktop.ParseBrowser(words);
            if(plan==null || plan.Name!="brave" || plan.Url!="https://www.youtube.com/")throw new Exception(words);
        }
        foreach(var words in new[]{"don't open a new tab in Brave","open a tab in Brave --flag","open a tab in Brave and delete history","another one","press tab","new tab","type open a new tab in Brave"})
            if(Desktop.ParseBrowser(words)!=null)throw new Exception("Unwanted browser launch: "+words);
        var context=new Conversation();
        var now=DateTime.UtcNow;var hwnd=new IntPtr(23);
        context.RememberBrowser("brave",now);
        if(Desktop.ParseBrowser("open another one",context.Browser(now)).Name!="brave" || context.Browser(now.AddSeconds(91))!="" ||
           Desktop.ParseBrowser("open a new tab in Brave and search YouTube for tea & coffee").Url!="https://www.youtube.com/results?search_query=tea%20%26%20coffee")
            throw new Exception("Browser context or query escaping failed");
        var next=Voice.Command("Hey Freefall, now soften the shadows.",1,true);
        if(!Voice.Addressed("Hey Freefall, hello") || Voice.Addressed("Freefalling") || !Voice.Addressed("Fallfree. Help") ||
            Voice.Addressed("Assistant, open Brave") || Voice.Addressed("open a new tab in Brave") ||
            Voice.Route(next,true,true)!="ask now soften the shadows" || Voice.Route(next,false,true)!="" || Voice.Route(next,true,false)!="" ||
            Voice.Route("open the color panel and adjust the highlights",true,true)!="ask open the color panel and adjust the highlights" ||
            Voice.Command("Freefall, type hello please",1,true)!="type hello please")throw new Exception("Wake word routing failed");
        context.RememberGoal("Warm the photo","1:2",hwnd,now);
        if(!context.Goal(next,"1:2",hwnd,now).Contains("Warm the photo") || context.Goal(next,"1:3",hwnd,now)!=next ||
            context.Goal(next,"1:2",IntPtr.Zero,now)!=next || context.Goal(next,"1:2",hwnd,now.AddMinutes(3))!=next ||
            context.Goal("Unrelated","1:2",hwnd,now)!="Unrelated")throw new Exception("Goal context leak");
        context.Clear();
        if(context.Goal(next,"1:2",hwnd,now)!=next || context.Browser(now)!="")throw new Exception("Session reset failed");
        Console.WriteLine("Browser tabs, compound requests, wake phrases and follow-up isolation passed.");
    }
}
