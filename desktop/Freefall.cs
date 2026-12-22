using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Speech.Recognition;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Globalization;
using System.Reflection;

partial class Freefall {
    static readonly string Base = AppDomain.CurrentDomain.BaseDirectory;
    readonly Window w;
    readonly TextBox command,model,pad;
    readonly Button target,engine,mode,listen,run;
    SpeechRecognitionEngine speech;
    string service=Free, action="Agent", app="", binding="", draft="";
    bool busy,closing,stopping;
    Process child;
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
    T Find<T>(string name) where T:class { return (T)w.FindName(name); }
    TextBlock Label(string n){ return Find<TextBlock>(n); }
    Button Btn(string n){ return Find<Button>(n); }
    [STAThread] public static int Main(string[] args) {
        try {
            var ui=new Application();
            var appWindow=new Freefall();
            ui.Run(appWindow.w);
            return 0;
        } catch(Exception ex) {
            MessageBox.Show(ex.GetBaseException().Message,"Freefall");
            return 1;
        }
    }
    internal Freefall() {
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))
            w=(Window)XamlReader.Load(stream);
        w.FontFamily=new FontFamily(new Uri(Base),"./runtime/fonts/#Hanken Grotesk");
        w.MaxHeight=SystemParameters.WorkArea.Height;
        w.Width=Math.Min(w.Width,SystemParameters.WorkArea.Width);
        command=Find<TextBox>("Command"); model=Find<TextBox>("Model"); pad=Find<TextBox>("Pad");
        target=Btn("Target"); engine=Btn("Engine"); mode=Btn("Mode"); listen=Btn("Listen"); run=Btn("Run");
        command.TextChanged+=(o,e)=>Label("Placeholder").Visibility=command.Text.Length==0 ? Visibility.Visible:Visibility.Collapsed;
        command.KeyDown+=(o,e)=>{if(e.Key==Key.Enter){e.Handled=true;Submit(command.Text,false);}};
        w.PreviewKeyDown+=(o,e)=>{
            if(e.Key==Key.Escape){Stop();Cancel();e.Handled=true;}
            if(e.Key==Key.F8 && !e.IsRepeat){Toggle();e.Handled=true;}
        };
        target.Click+=(o,e)=>Targets();
        w.SourceInitialized+=(o,e)=>{
            // Windows 11 paints the title bar to match. Older versions ignore it.
            int dark=1,caption=0x22130B;var hwnd=new System.Windows.Interop.WindowInteropHelper(w).Handle;
            DwmSetWindowAttribute(hwnd,20,ref dark,4);DwmSetWindowAttribute(hwnd,35,ref caption,4);
        };
        Btn("SettingsToggle").Click+=(o,e)=>{
            var panel=Find<Border>("SettingsPanel");
            panel.Visibility=panel.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
        };
        InitMic();InitAgent();model.Text="auto";
        Btn("TestMic").Click+=(o,e)=>TestMicrophone();
        engine.Click+=(o,e)=>Menu(engine,AgentMode?new[]{Free,"LM Studio","OpenRouter","OpenAI","Offline commands"}:new[]{"Offline commands",Free,"Ollama","LM Studio","OpenRouter","OpenAI",Codex},s=>{
            service=s;model.Clear();if(s==Codex||s==Free)model.Text=s==Free?"auto":"default";
            if(handsFree && (action!="Agent" || s=="Offline commands"))action=s=="Offline commands"?"Preview":"Adaptive";
            if(s=="Offline commands"&&action=="Adaptive")action="Preview";
            Refresh();
        });
        mode.Click+=(o,e)=>Menu(mode,handsFree?new[]{"Agent","Adaptive","Hands-free"}:new[]{"Preview","Guide","Background","Adaptive"},s=>{
            if(s=="Adaptive"&&service=="Offline commands" || s=="Agent"&&(service=="Offline commands"||service==Codex)){service=Free;model.Text="auto";}
            if(s=="Hands-free"){service="Offline commands";model.Clear();}
            action=s;Refresh();
        });
        listen.Click+=(o,e)=>Toggle();
        run.Click+=(o,e)=>{if(busy)Cancel();else Submit(command.Text,false);};
        foreach(string name in new[]{"First","Second","Third"}) {
            Button b=Btn(name);
            b.Click+=(o,e)=>Submit((string)b.Content,false);
        }
        Btn("Help").Click+=(o,e)=>{
            Stop();
            MessageBox.Show(w,HelpText,"Freefall help");
        };
        w.Closing+=(o,e)=>{closing=true;CloseAgent();Stop();Cancel();};
        // A local startup preference selects the mode, never starts a session.
        if(File.Exists(Path.Combine(Base,"start-adaptive.txt"))){action="Adaptive";service=Free;model.Text="auto";}
        Refresh();
    }
    void Menu(Button b,IEnumerable<string> labels,Action<string> choose) {
        var choices=labels.Select(title=>new KeyValuePair<string,Action>(title,()=>choose(title)));
        ShowMenu(b,choices);
    }
    void ShowMenu(Button button,IEnumerable<KeyValuePair<string,Action>> items) {
        var m=new ContextMenu{PlacementTarget=button,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,
            FontFamily=w.FontFamily,FontSize=15,Foreground=Ink,MinWidth=button.ActualWidth,MaxHeight=360};
        foreach(var pair in items) {
            var option=new MenuItem{Header=pair.Key,Padding=new Thickness(10)};
            Action choose=pair.Value;
            option.Click+=(o,e)=>choose();m.Items.Add(option);
        }
        m.IsOpen=true;
    }
    void Targets(){
        var items=new List<KeyValuePair<string,Action>>();
        items.Add(new KeyValuePair<string,Action>("My desktop",()=>{ChooseDesktop(true);action="Agent";service=Free;model.Text="auto";Refresh();}));
        items.Add(new KeyValuePair<string,Action>("Practice pad",()=>ChooseDesktop(false)));
        int myId=Process.GetCurrentProcess().Id;
        foreach(var process in Process.GetProcesses()) using(process) {
            try {
                if(process.Id==myId || process.MainWindowHandle==IntPtr.Zero || process.MainWindowTitle=="")continue;
                var name=process.ProcessName+".exe";
                var key=process.Id+":"+process.StartTime.ToUniversalTime().ToFileTimeUtc();
                items.Add(new KeyValuePair<string,Action>(name+"   ·   "+process.Id,()=>{
                    handsFree=false;app=name;binding=key;action="Preview";Refresh();
                }));
            } catch(System.ComponentModel.Win32Exception){} catch(InvalidOperationException){} catch(NotSupportedException){}
        }
        ShowMenu(target,items);
    }
    void Refresh(){
        bool practice=app=="";
        Btn("First").Content="Type hello";
        Label("Hint").Text="Try “Freefall, type hello” after starting.";
        target.Content=(practice?"Practice pad":app.Length>17?app.Substring(0,15)+"…":app)+"";
        target.ToolTip=practice?"Choose an app":app+"  "+binding.Split(':')[0];
        engine.Content=practice?"Built-in":(service=="Offline commands"?"Offline":service)+"";
        mode.Content=practice?"Practice":action+"";
        mode.IsEnabled=engine.IsEnabled=!practice;
        Find<Border>("ModelRow").Visibility=practice || service=="Offline commands" || service==Codex || service==Free?Visibility.Collapsed:Visibility.Visible;
        Btn("Second").Content=practice?"New line":"Scroll down";
        Btn("Third").Content=practice?"Clear pad":"Press tab";
        Label("PadTitle").Text=practice?"Practice pad":"Activity";
        Label("Footer").Text=practice?"Speech stays on this PC. Say “Freefall, stop listening” to switch off.":
            (service=="Offline commands"?"Offline commands use the selected app only.":service+" receives the task, app image and controls.")+
            (action=="Adaptive"?" Adaptive controls the mouse and keyboard in this app.":action=="Background"?" Background can click and type.":" This mode sends no input.");
        pad.Text=practice?(draft.Length==0?"Try a command above. Nothing leaves this pad.":draft):"Ready for "+app+".";
        if(handsFree)DesktopFields();
    }
    bool Confirm(bool continuous) {
        if(action=="Adaptive" && (service=="Offline commands" || String.IsNullOrWhiteSpace(model.Text))){
            pad.Text="Choose Free on this PC or enter a vision model ID first.";return false;
        }
        if(action=="Adaptive"){
            string scope=handsFree?"the app in front when you say “Freefall”, “Fallfree” or “Ask”":app;
            string note="Allow Freefall to use the mouse and keyboard in "+scope+" "+(continuous?"until you stop listening?":"for this task?")+
                "\n\n"+service+" may receive your request, that app’s visible windows, text and controls. Account usage limits or costs may apply. Ordinary steps run automatically and can change your work."+
                (continuous?"\n\nNearby speech can trigger actions. Follow-ups may include your last verified request in the same window for two minutes. Freefall replies aloud. Wait for Listening before speaking again or use STOP while it speaks.":"")+
                "\n\nStay with your PC. Press Esc twice during a task to interrupt. Keep a backup of important work.";
            return MessageBox.Show(w,note,"Allow Adaptive control",MessageBoxButton.OKCancel,MessageBoxImage.Information,MessageBoxResult.Cancel)==MessageBoxResult.OK;
        }
        if(handsFree){
            string note="While listening, nearby voices and speaker audio can open websites and apps, send shortcuts, click controls and type into the foreground app. Speak one command at a time. Say stop listening to finish.";
            if(service!="Offline commands")note+="\n\nEach Ask request may share the active app’s windows, text and controls with "+service+" and act in that app.";
            return MessageBox.Show(w,note,"Start hands-free control",MessageBoxButton.OKCancel,MessageBoxImage.Information,MessageBoxResult.Cancel)==MessageBoxResult.OK;
        }
        if(app=="")return true;
        if(service!="Offline commands" && String.IsNullOrWhiteSpace(model.Text)){pad.Text="Enter a vision model ID first.";return false;}
        if(service=="Offline commands" && action=="Guide"){pad.Text="Guide needs a vision model. Choose one under Engine or use Preview.";return false;}
        string info="Use the visible windows and controls of "+app+" (PID "+binding.Split(':')[0]+") "+
            (continuous?"for each spoken or typed task until you stop listening?":"for this task?")+
            "\n\n"+Label("Footer").Text;
        if(continuous && action=="Background")info+="\n\nNearby voices can trigger commands. Stay with your PC.";
        return MessageBox.Show(w,info,"Start "+action,MessageBoxButton.OKCancel,MessageBoxImage.Information,MessageBoxResult.Cancel)==MessageBoxResult.OK;
    }

    void Toggle(){
        if(ListeningNow){Stop();Cancel();return;}
        if(AgentMode){OpenAgent();if(allowed)AgentTalk();else talkNext=true;return;}
        if(busy || !Confirm(true))return;
        StartVoice(null);
    }
    void StartVoice(Stream recording){
        try {
            if(handsFree && recording==null && LiveSpeech.Available(SpeechFolder)){
                StartLocalSpeech();return;
            }
            var current=Voice.Create(handsFree,Adaptive);
            speech=current;
            current.SpeechHypothesized+=(s,e)=>{
                string words=e.Result.Text;
                w.Dispatcher.BeginInvoke(new Action(()=>{
                    if(current==speech && !closing)ShowCaption(words,true);
                }));
            };
            current.SpeechRecognized+=(s,e)=>{
                string words=e.Result.Text;
                string msg=Voice.Command(e.Result.Text,e.Result.Confidence,handsFree);
                if(handsFree && msg!="")msg=Voice.Route(msg,Adaptive,Voice.Addressed(words));
                w.Dispatcher.BeginInvoke(new Action(()=>{
                    if(current!=speech || closing)return;
                    ShowCaption(words,false);
                    if(msg==""){RepeatPrompt();return;}
                    Heard(msg,handsFree && Voice.Addressed(words));
                }));
            };
            current.SpeechRecognitionRejected+=(s,e)=>w.Dispatcher.BeginInvoke(new Action(()=>{
                if(current==speech && !closing)RepeatPrompt();
            }));
            current.RecognizeCompleted+=(s,e)=>w.Dispatcher.BeginInvoke(new Action(()=>{
                if(current!=speech || closing)return;
                var problem=input==null?null:input.Error;
                Stop();Cancel();
                pad.Text=problem??(e.Error==null?"Voice session ended. Check the microphone.":e.Error.Message);
            }));
            if(recording!=null)current.SetInputToWaveStream(recording);
            else if(microphone==DefaultMic && !handsFree)current.SetInputToDefaultAudioDevice();
            else {
                input=new Microphone(microphone);
                current.SetInputToAudioStream(input,Microphone.Pcm());
            }
            current.RecognizeAsync(RecognizeMode.Multiple);
            Listening(true);
            if(recording==null)StartMeter();
            else Label("Signal").Text="Simulated";
            if(handsFree&&recording==null)MicBar(true);
            if(Adaptive && !current.Grammars.Any(g=>g.Name=="goal"))Label("Hint").Text="Use “Ask” for goals. Check Windows English dictation.";
            if(handsFree && !current.Grammars.Any(g=>g.Name=="tasks"))Label("Hint").Text="Shortcuts only. Windows dictation is unavailable.";
            if(!handsFree && current.Grammars.Count<2)Label("Hint").Text="Short commands only. Try “Freefall, type hello”.";
        }catch(Exception ex){
            Stop();pad.Text="Could not start listening. Check your microphone and installed English speech pack. "+ex.GetBaseException().Message;
        }
    }
    void RepeatPrompt(){
        if(busy||paused||directing||pending!="")return;
        Label("Hint").Text="Sound detected. Please repeat your command.";
        if(barText!=null){
            state.Text="Retry";
            barText.Text="No action taken";
            lastCaption="";
            caption.Text="Please repeat. Try “Open Brave”.";
            caption.ToolTip=null;
        }
    }
    void Listening(bool on) {
        Btn("TestMic").Content=testing?"End test":"Test";
        Btn("TestMic").IsEnabled=testing||(!on&&!busy);
        Btn("Microphone").IsEnabled=!on;
        Find<Grid>("Settings").IsEnabled=!on&&!busy;
        model.IsEnabled=!on&&!busy;
        Label("Headline").Text=on?"Listening":AgentMode?"What would you like done?":"Ready when you are";
        Label("MicText").Text=on?"Stop":"Talk";
        Label("Hint").Text=on?"Say “Freefall” before each command.":"Try “Freefall, type hello” after starting.";
        if(handsFree)Label("Hint").Text=on?"No wake word needed. Say “stop listening” to finish.":"Try “Open YouTube in Brave”.";
        if(Adaptive)Label("Hint").Text="Say “Freefall” followed by your goal.";
        if(AgentMode && !on)AgentFields();
        AgentMic(on);
        Label("Status").Text=on?"Listening":"Mic off";
        listen.Background=on?Horizon:Paint("#14FFFFFF");
        listen.Foreground=on?Ink:Ice;
    }
    void Heard(string text,bool replyAloud=false){
        if(text.Equals("stop listening",StringComparison.OrdinalIgnoreCase)){Stop();Cancel();return;}
        if(text.Equals("cancel task",StringComparison.OrdinalIgnoreCase)){Cancel();return;}
        if(handsFree && (paused || busy) && Desktop.Normalize(text)!="resume listening" && Desktop.Normalize(text)!="pause listening")return;
        if(busy && !handsFree)return;
        if(!handsFree)Label("Hint").Text="Heard “"+(text.Length>38?text.Substring(0,36)+"…":text)+"”";
        Submit(text,true,null,null,replyAloud);
    }
    void Stop(){
        ResetConversation();
        if(testing){
            testing=false;
            run.IsEnabled=command.IsEnabled=true;
            foreach(var k in new[]{"First","Second","Third"})Btn(k).IsEnabled=true;
        }
        CancelDirect();
        var current=speech;speech=null;MicBar(false);
        var worker=live;live=null;
        if(worker!=null)worker.Dispose();
        CloseMic();
        if(current!=null){
            try{current.RecognizeAsyncCancel();}catch(InvalidOperationException){}
            current.Dispose();
        }
        Listening(false);
        WarmSpeech();
    }
    void Cancel(){
        CancelDirect();
        var p=child;
        if(!busy || p==null || stopping)return;
        stopping=true;Label("Status").Text="Stopping";
        try { p.StandardInput.Close(); } catch(IOException){} catch(InvalidOperationException){}
    }
    void Practice(string text) {
        string key=text.ToLowerInvariant();
        if(key.StartsWith("type ") && key.Length>5)draft+=text.Substring(5);
        else if(key=="new line"||key=="press enter")draft+=Environment.NewLine;
        else if(key=="clear pad")draft="";
        else {pad.Text="Try “type hello”, “new line” or “clear pad”. Choose a running app for other tasks.";return;}
        if(draft.Length>16000)draft=draft.Substring(draft.Length-16000);
        pad.Text=draft;pad.ScrollToEnd();
    }
    async void Submit(string task,bool spoken,string activeApp=null,string activeBinding=null,bool replyAloud=false,bool question=false){
        task=task.Trim();
        if(testing || busy || closing || task=="")return;
        if(AgentMode && activeApp==null){
            command.Clear();OpenAgent();
            if(allowed)AgentSend(task);else queued=task;
            return;
        }
        if(question && (!Adaptive || service!=Codex || !ListeningNow || !spoken))return;
        if(handsFree && activeApp==null){
            if(!spoken){command.Clear();task=Voice.Command(task,1,true);}
            Direct(task,spoken,replyAloud);return;
        }
        if(!handsFree && app==""){Practice(task);if(!spoken)command.Clear();return;}
        if(!ListeningNow && !Confirm(false))return;
        var goalWindow=Desktop.GetForegroundWindow();
        bool remember=spoken && activeBinding!=null && Adaptive && ListeningNow;
        string request=remember?conversation.Goal(task,activeBinding,goalWindow,DateTime.UtcNow):task;
        if(remember)conversation.Clear();
        busy=true;stopping=false;run.Content="Stop";
        if(replyAloud && !question)Reply("I'm working on it.");
        string spokenAnswer=null;
        bool passed=false;
        Btn("TestMic").IsEnabled=false;
        Find<Grid>("Settings").IsEnabled=model.IsEnabled=false;
        listen.IsEnabled=ListeningNow;
        foreach(var k in new[]{"First","Second","Third"})Btn(k).IsEnabled=false;
        Label("Status").Text="Working";Report("Working on "+task);
        if(!spoken)command.Clear();
        try {
            string runtime=Path.Combine(Base,"runtime");
            var info=new ProcessStartInfo(Path.Combine(runtime,"python.exe"),"-I -B -X utf8 bridge.py"){
                WorkingDirectory=runtime,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,
                RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
            };
            info.EnvironmentVariables["FREEFALL_VOICE_TARGET"]=activeBinding??binding;
            info.EnvironmentVariables.Remove("FREEFALL_DRIVE_TARGET");
            if(question){
                info.EnvironmentVariables.Remove("FREEFALL_VOICE_TARGET");
                Report("Thinking   •   Question only, no screen sharing");
            }else if(action=="Adaptive"){
                if(activeBinding==null)Desktop.FocusSelection(binding);
                info.EnvironmentVariables["FREEFALL_DRIVE_TARGET"]=activeBinding??binding;
                Report("Working in "+(activeApp??app)+"   •   Esc twice to interrupt");
            }
            var payload=new JavaScriptSerializer().Serialize(new[]{service,question?"default":model.Text,activeApp??app,question?"Question":activeApp==null||Adaptive?action:"Background",request})+"\n";
            using(var p=Process.Start(info)){
                child=p;
                var output=p.StandardOutput.ReadToEndAsync();
                bool verified=false;
                var errors=Task.Run(async ()=>{
                    string line;
                    while((line=await p.StandardError.ReadLineAsync())!=null){
                        if(!line.StartsWith("FREEFALL_STEP="))continue;
                        string step=line.Substring("FREEFALL_STEP=".Length);
                        if(step=="verified"){verified=true;continue;}
                        int n;
                        if(step!="review" && !Int32.TryParse(step,out n))continue;
                        string status=(step=="review"?"Checking the result":"Step "+step+"   •   "+(activeApp??app))+"   •   Esc twice to interrupt";
                        await w.Dispatcher.InvokeAsync(new Action(()=>{if(!closing&&!stopping&&child==p)Report(status);}));
                    }
                });
                var bytes=Encoding.UTF8.GetBytes(payload);
                p.StandardInput.BaseStream.Write(bytes,0,bytes.Length);
                p.StandardInput.BaseStream.Flush();
                await Task.Run(()=>p.WaitForExit());
                string answer=(await output).Trim();
                await errors;
                if(stopping)pad.Text="Stopped.";
                else if(service==Codex && answer.IndexOf("usage limit",StringComparison.OrdinalIgnoreCase)>=0){
                    spokenAnswer="Codex limit reached. Offline commands still work.";
                    pad.Text=spokenAnswer+"\n"+answer;
                }
                else if(p.ExitCode!=0)pad.Text=answer.Length==0?"The task could not start. Check the runtime folder.":answer;
                else {
                    passed=verified;
                    if(question && answer.Length>0 && answer.Length<=280)spokenAnswer=answer;
                    pad.Text=verified?"Visual check passed. "+answer:answer;
                    if(remember && verified && ListeningNow && !paused && Desktop.GetForegroundWindow()==goalWindow)
                        conversation.RememberGoal(task,activeBinding,goalWindow,DateTime.UtcNow);
                }
            }
        }catch(Exception ex){pad.Text=ex.GetBaseException().Message;}
        finally{
            if(replyAloud && !stopping)Reply(spokenAnswer??(passed?"I've checked the result.":"Please check the result on screen."));
            child=null;busy=false;stopping=false;
            Btn("TestMic").IsEnabled=!ListeningNow;
            run.Content="Start";
            listen.IsEnabled=true;
            Find<Grid>("Settings").IsEnabled=model.IsEnabled=!ListeningNow;
            foreach(var k in new[]{"First","Second","Third"})Btn(k).IsEnabled=true;
            Label("Status").Text=!ListeningNow?"Mic off":paused?"Paused":"Listening";
            if(handsFree && !paused)Report(pad.Text);
        }
    }
}
