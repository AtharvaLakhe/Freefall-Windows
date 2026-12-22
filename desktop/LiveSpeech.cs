using System;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.IO;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Globalization;
using System.Windows.Controls;
using System.Windows.Threading;

// One offline speech process per session. speech.py finds speech in the raw microphone stream and returns captions.
sealed class LiveSpeech : IDisposable {
    readonly string folder;
    readonly object gate=new object();
    Process engine;
    volatile bool closed,finished;
    // Stop listening but still deliver what was just said. Used when the talk key is released.
    internal void Finish(){finished=true;}
    internal bool Finished{get{return finished;}}
    // Loading the model takes about three seconds, so the bar starts it before anyone speaks.
    internal LiveSpeech(string path){
        folder=path;
        engine=Process.Start(new ProcessStartInfo(Path.Combine(folder,"python.exe"),"-I -X utf8 speech.py"){
            WorkingDirectory=folder,CreateNoWindow=true,UseShellExecute=false,
            RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=Encoding.UTF8
        });
        engine.BeginErrorReadLine();
    }
    internal static bool Available(string path){
        return File.Exists(Path.Combine(path,"speech.py")) && File.Exists(Path.Combine(path,"python.exe"));
    }
    public void Dispose(){
        lock(gate){
            closed=true;
            if(engine!=null){
                try{if(!engine.HasExited)engine.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
            }
        }
    }
    internal void Run(Stream source,Action ready,Action<string,float,bool> result,Action<string> note=null){
        lock(gate)if(closed)return;
        using(var p=engine){
            try{
                var json=new JavaScriptSerializer();
                string line;
                while((line=p.StandardOutput.ReadLine())!=null && !closed){
                    var data=json.Deserialize<Dictionary<string,object>>(line);
                    if(data.ContainsKey("error"))throw new IOException(data["error"].ToString());
                    if(data.ContainsKey("loading")){
                        if(note!=null)note("Getting the voice model, "+data["loading"]+"% of "+Convert.ToInt64(data["size"])/1000000+" MB. This happens once.");
                    }else if(data.ContainsKey("ready")){
                        ready();
                        Task.Run(()=>Feed(source,p));
                    }else result(data["text"].ToString(),1f,(bool)data["final"]);
                }
            }finally{
                lock(gate){
                    engine=null;
                    try{if(!p.HasExited)p.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
                }
            }
        }
    }
    void Feed(Stream source,Process p){
        var block=new byte[1024];
        try{
            var pipe=p.StandardInput.BaseStream;
            while(!closed && !finished && source.Read(block,0,block.Length)==block.Length){pipe.Write(block,0,block.Length);pipe.Flush();}
            p.StandardInput.Close();
        }catch(IOException){}catch(InvalidOperationException){}
        Array.Clear(block,0,block.Length);
    }
}

partial class Freefall {
    LiveSpeech live,spare;
    void WarmSpeech(){
        if(spare!=null || agentPreview || closing || agentBar==null || !LiveSpeech.Available(SpeechFolder))return;
        try{spare=new LiveSpeech(SpeechFolder);}catch(System.ComponentModel.Win32Exception){}
    }
    void CoolSpeech(){if(spare!=null){spare.Dispose();spare=null;}}
    bool testing;
    void TestMicrophone(){
        if(testing){Stop();return;}
        if(busy||directing||ListeningNow)return;
        if(!LiveSpeech.Available(SpeechFolder)){pad.Text="The runtime folder is incomplete. Install Freefall again to use voice.";return;}
        try{
            testing=true;
            run.IsEnabled=command.IsEnabled=false;
            foreach(var k in new[]{"First","Second","Third"})Btn(k).IsEnabled=false;
            StartLocalSpeech();
            Label("Headline").Text="Say something";
            Label("MicText").Text="End test";
            Label("Status").Text="Testing";
            Report("Say “Open Brave” and pause. This test only shows words.");
        }catch(Exception ex){Stop();pad.Text=ex.GetBaseException().Message;}
    }
    bool ListeningNow { get{return speech!=null || live!=null;} }
    static readonly string SpeechFolder=Path.Combine(Base,"runtime");
    void StartLocalSpeech(){
        var mic=new Microphone(microphone);
        input=mic;
        var worker=spare??new LiveSpeech(SpeechFolder);
        spare=null;
        live=worker;
        Listening(true);StartMeter();
        if(AgentVoice)Part<TextBlock>("Prompt").Text="Starting the microphone";
        else{MicBar(true);barText.Text="Starting local speech…";}
        Action<Action> post=action=>w.Dispatcher.BeginInvoke(new Action(()=>{
            if(!closing && live==worker)action();
        }));
        Task.Run(()=>{
            string error="Audio stopped. Reconnect your microphone.";
            try{
                worker.Run(mic,()=>post(()=>{if(AgentVoice){AgentMic(true);return;}barText.Text=barStatus;Label("Hint").Text="Speak now.";}),(words,score,final)=>
                    post(()=>Transcript(words,score,final)),
                    text=>post(()=>{if(AgentVoice)Part<TextBlock>("Prompt").Text=text;else if(barText!=null)barText.Text=text;pad.Text=text;}));
            }catch(Exception ex){error=ex.GetBaseException().Message;}
            if(worker.Finished){post(()=>{Stop();SpokenSoon(0);});return;}
            post(()=>{Stop();Cancel();pad.Text=mic.Error??error;if(AgentVoice)Part<TextBlock>("Prompt").Text=pad.Text;});
        });
    }
    void Transcript(string words,float score,bool final){
        if(AgentVoice){AgentHeard(words,score,final);return;}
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
        if(paused && key!="resume listening")return;
        if(busy || directing)return;
        bool launch=Regex.IsMatch(key,@"^open (brave|chrome|edge|firefox|notepad|calculator)( browser)?$");
        if(score<(launch ? .48f : key=="resume listening" ? .55f : .64f)){
            if(pending=="")Report("Unsure. Please repeat your command.");
            return;
        }
        bool replyAloud=Voice.Addressed(words);
        if(raw.Length==0){
            if(replyAloud && pending==""){Report("I’m listening. Say “Freefall” with your request.");}
            return;
        }
        string route=Voice.Route(raw,Adaptive,replyAloud);
        if(route==""){
            if(pending=="")Report(Adaptive?"Say “Freefall” before a goal.":"Try “Open Brave” or choose Adaptive for a goal.");
            return;
        }
        Heard(route,replyAloud);
    }
}
