using System;
using System.IO;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Globalization;
using System.Windows.Threading;

// Run one offline decoder over private pipes. Never write captured audio to files.
sealed class LiveSpeech : IDisposable {
    readonly string folder;
    readonly object gate=new object();
    Process decoder;
    volatile bool closed;
    internal LiveSpeech(string path){folder=path;}
    internal static bool Available(string path){
        return File.Exists(Path.Combine(path,"freefall-speech.exe")) && File.Exists(Path.Combine(path,"base.en.bin"));
    }
    public void Dispose(){
        lock(gate){
            closed=true;
            if(decoder!=null){
                try{if(!decoder.HasExited)decoder.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
            }
        }
    }
    internal void Run(Stream source,Action ready,Action<string,float,bool> result){
        var info=new ProcessStartInfo(Path.Combine(folder,"freefall-speech.exe")){
            WorkingDirectory=folder,CreateNoWindow=true,UseShellExecute=false,
            RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=Encoding.UTF8
        };
        lock(gate){if(closed)return;decoder=Process.Start(info);}
        using(var p=decoder){
            try{
                p.BeginErrorReadLine();
                if(Response(p)!="ready")throw new IOException("Could not load the local speech model.");
                if(closed)return;
                ready();
                var writer=new BinaryWriter(p.StandardInput.BaseStream);
                Segment(source,(audio,length,final)=>{
                    if(closed)return;
                    if(length==0){result("",0,true);return;}
                    writer.Write(length/2);writer.Write(audio,0,length);writer.Flush();
                    var line=Response(p);
                    if(closed)return;
                    var parts=line.Split(new[]{' '},3);
                    if(parts.Length!=3)throw new IOException("Invalid speech response.");
                    float confidence=Single.Parse(parts[0],CultureInfo.InvariantCulture);
                    float quiet=Single.Parse(parts[1],CultureInfo.InvariantCulture);
                    string words=Regex.Replace(parts[2].Trim(),@"\s+"," ");
                    if(quiet>.65f || words.StartsWith("[") || words.StartsWith("("))words="";
                    if(final || words!="")result(words,confidence,final);
                });
            }finally{
                lock(gate){
                    decoder=null;
                    if(!p.HasExited){p.StandardInput.Close();if(!p.WaitForExit(250))p.Kill();}
                }
            }
        }
    }
    static string Response(Process p){
        var answer=p.StandardOutput.ReadLineAsync();
        if(!answer.Wait(12000) || answer.Result==null)throw new IOException("Offline speech stopped. Restart listening.");
        return answer.Result;
    }
    // 50 ms blocks with 300 ms of lead-in. Silence ends one command.
    internal void Segment(Stream stream,Action<byte[],int,bool> decode){
        const int block=1600,lead=6*block;
        var audio=new byte[block*500];
        int used=0,voiced=0,gap=0,lastPreview=0;
        double floor=12;
        bool overflow=false;
        while(!closed){
            if(stream.Read(audio,used,block)!=block)break;
            double sum=0,energy=0;
            for(int i=used;i<used+block;i+=2){
                int sample=BitConverter.ToInt16(audio,i);
                sum+=sample;energy+=sample*sample;
            }
            double rms=Math.Sqrt(Math.Max(0,energy/800-Math.Pow(sum/800,2)));
            used+=block;
            bool sound=rms>Math.Max(38,2.8*floor);
            if(sound){voiced++;gap=0;}
            else{
                gap++;
                if(voiced==0)floor=.93*floor+.07*Math.Min(rms,360);
            }
            if(voiced>0 && gap>=13){
                if(overflow || voiced<3){if(overflow)decode(audio,0,true);}
                else decode(audio,used,true);
                used=voiced=gap=lastPreview=0;overflow=false;
            }else if(used==audio.Length){
                // Never execute a cut-off phrase.
                overflow=true;used=0;
            }else if(voiced==0 && used>lead){
                Buffer.BlockCopy(audio,used-lead,audio,0,lead);used=lead;
            }else if(!overflow && voiced>=4 && gap<4 && used-lastPreview>=14*block){
                decode(audio,used,false);lastPreview=used;
            }
        }
        Array.Clear(audio,0,audio.Length);
    }
}

partial class Freefall {
    LiveSpeech live;
    bool testing;
    void TestMicrophone(){
        if(testing){Stop();return;}
        if(busy||directing||ListeningNow)return;
        if(!LiveSpeech.Available(SpeechFolder)){pad.Text="Extract the full ZIP including runtime/speech to test a microphone.";return;}
        try{
            testing=true;
            run.IsEnabled=command.IsEnabled=false;
            foreach(var k in new[]{"First","Second","Third"})Btn(k).IsEnabled=false;
            StartLocalSpeech();
            Label("Headline").Text="Testing your mic";
            Label("MicText").Text="END MIC TEST";
            Label("Status").Text="Testing";
            Report("Say “Open Brave” and pause. This test only shows words.");
        }catch(Exception ex){Stop();pad.Text=ex.GetBaseException().Message;}
    }
    bool ListeningNow { get{return speech!=null || live!=null;} }
    static readonly string SpeechFolder=Path.Combine(Base,"runtime","speech");
    void StartLocalSpeech(){
        var mic=new Microphone(microphone);
        input=mic;
        var worker=new LiveSpeech(SpeechFolder);
        live=worker;
        Listening(true);StartMeter();MicBar(true);
        barText.Text="Starting local speech…";
        Action<Action> post=action=>w.Dispatcher.BeginInvoke(new Action(()=>{
            if(!closing && live==worker)action();
        }));
        Task.Run(()=>{
            string error="Audio stopped. Reconnect your microphone.";
            try{
                worker.Run(mic,()=>post(()=>{barText.Text=barStatus;Label("Hint").Text="Speak now. Try “Open Brave”.";}),(words,score,final)=>
                    post(()=>Transcript(words,score,final)));
            }catch(Exception ex){error=ex.GetBaseException().Message;}
            post(()=>{Stop();Cancel();pad.Text=mic.Error??error;});
        });
    }
    void Transcript(string words,float score,bool final){
        if(!final){ShowCaption(words,true);return;}
        if(words.Length==0){RepeatPrompt();if(testing)pad.Text="No clear words. Check mute or try another microphone.";return;}
        ShowCaption(words,false);
        string raw=Voice.Command(words,1,true);
        if(Regex.IsMatch(raw,@"^(?:please[,\s]+)?(?:open(?: up)?|launch|start)\s+(?:the\s+)?brave(?:\s+browser)?(?:,?\s+please)?$",RegexOptions.IgnoreCase))
            raw="open brave";
        string key=Desktop.Normalize(raw);
        if(testing){
            if(key=="stop listening"||key=="end test"){Stop();return;}
            Report("Heard “"+words+"”   •   "+(key=="open brave"&&score>=.48f?"Matched Open Brave. End test to use it.":"Mic test only. No actions run."));
            barText.Text="No actions run during a mic test";
            return;
        }
        if(key=="stop listening" || key=="cancel task" || key=="pause listening"){Heard(key);return;}
        if(playing!=null)return;
        if(paused && key!="resume listening")return;
        if(busy || directing)return;
        bool launch=Regex.IsMatch(key,@"^open (brave|chrome|edge|firefox|notepad|calculator)( browser)?$");
        if(score<(launch ? .48f : key=="resume listening" ? .55f : .64f)){
            if(pending=="")Report("Unsure. Please repeat your command.");
            return;
        }
        bool replyAloud=Voice.Addressed(words);
        if(raw.Length==0){
            if(replyAloud && pending==""){Report("I’m listening. Say “Freefall” with your request.");Reply("I'm listening.");}
            return;
        }
        string route=Voice.Route(raw,Adaptive,replyAloud);
        if(route==""){
            if(pending=="")Report(Adaptive?"Say “Freefall” before a goal.":"Try “Open Brave” or choose Adaptive for a goal.");
            if(replyAloud)Reply("This request needs Adaptive mode.");
            return;
        }
        Heard(route,replyAloud);
    }
}
