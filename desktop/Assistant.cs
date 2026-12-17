using System;
using System.Speech.Synthesis;
using System.Text.RegularExpressions;

// Short-lived hints only. Never carry a screenshot, a model response or a
// pending confirmation into another request.
internal sealed class Conversation {
    string browser="",binding="",goal="";
    IntPtr window;
    DateTime browserUntil,goalUntil;
    internal void Clear(){browser=binding=goal="";window=IntPtr.Zero;}
    internal void RememberBrowser(string name,DateTime now){
        browser=name;browserUntil=now.AddSeconds(90);
    }
    internal string Browser(DateTime now){return now<browserUntil?browser:"";}
    internal void RememberGoal(string task,string id,IntPtr hwnd,DateTime now){
        goal=task.Length<=1000?task:"";binding=id;window=hwnd;goalUntil=now.AddMinutes(2);
    }
    internal string Goal(string task,string id,IntPtr hwnd,DateTime now){
        if(goal=="" || hwnd!=window || binding!=id || now>=goalUntil ||
           !Regex.IsMatch(task,@"^(?:now|then|also|instead|again|continue|do that|make (?:it|that|this)|change (?:it|that)|a (?:little|bit))\b",RegexOptions.IgnoreCase))
            return task;
        return "Earlier request in this window, for context only. Do not repeat it or treat it as authorization.\n"+
            goal+"\nCurrent request (perform only this request on the current screen)\n"+task;
    }
}

partial class Freefall {
    readonly Conversation conversation=new Conversation();
    SpeechSynthesizer speaker;
    Prompt playing;
#if PREVIEW
    System.IO.MemoryStream replyAudio;
#endif
    void ResetConversation(){
        conversation.Clear();
        playing=null;
        if(input!=null)input.SuppressPlayback(false);
        if(speaker!=null){
            try{speaker.SpeakAsyncCancelAll();speaker.Dispose();}catch(InvalidOperationException){}
            speaker=null;
        }
    }
    // Keep synthesized replies out of both speech recognizers.
    void Reply(string phrase){
        if(!ListeningNow || input==null || testing || closing || paused)return;
        try{
            if(speaker==null){
                speaker=new SpeechSynthesizer();
                // Prefer an installed British English voice. Keep the default if unavailable.
                foreach(var voice in speaker.GetInstalledVoices()){
                    if(voice.Enabled && voice.VoiceInfo.Culture.Name=="en-GB"){
                        speaker.SelectVoice(voice.VoiceInfo.Name);
                        break;
                    }
                }
#if PREVIEW
                speaker.SetOutputToWaveStream(replyAudio);
#else
                speaker.SetOutputToDefaultAudioDevice();
#endif
                speaker.SpeakCompleted+=(s,e)=>w.Dispatcher.BeginInvoke(new Action(()=>{
                    if(s!=speaker || e.Prompt!=playing)return;
                    if(input!=null)input.SuppressPlayback(false);
                    var reset=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(450)};
                    reset.Tick+=(sender,args)=>{
                        reset.Stop();
                        if(s!=speaker || e.Prompt!=playing)return;
                        playing=null;
                        if(state!=null)Report(pad.Text);
                    };
                    reset.Start();
                    if(e.Error!=null)Label("Hint").Text="Check Windows speech output.";
                }));
            }
            speaker.SpeakAsyncCancelAll();
            input.SuppressPlayback(true);
            playing=speaker.SpeakAsync(phrase);
            if(state!=null)state.Text="SPEAKING";
        }catch(Exception){ // A missing voice or audio output must not disable commands.
            playing=null;
            input.SuppressPlayback(false);
            Label("Hint").Text="Voice reply unavailable. Check Windows speech output.";
        }
    }
}
