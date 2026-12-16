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
    string service="Offline commands", action="Preview", app="", binding="", draft="";
    bool busy,closing,stopping;
    Process child;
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
            MessageBox.Show(ex.GetBaseException().Message,"Freefall Voice");
            return 1;
        }
    }
    internal Freefall() {
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))
            w=(Window)XamlReader.Load(stream);
        w.FontFamily=new FontFamily(new Uri(Base),"./runtime/fonts/#Nunito");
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
        engine.Click+=(o,e)=>Menu(engine,new[]{"Offline commands","Ollama","LM Studio","OpenAI","OpenRouter"},s=>{
            service=s;model.Clear();Refresh();
        });
        mode.Click+=(o,e)=>Menu(mode,new[]{"Preview","Guide","Background"},s=>{action=s;Refresh();});
        listen.Click+=(o,e)=>Toggle();
        run.Click+=(o,e)=>{if(busy)Cancel();else Submit(command.Text,false);};
        foreach(string name in new[]{"First","Second","Third"}) {
            Button b=Btn(name);
            b.Click+=(o,e)=>Submit((string)b.Content,false);
        }
        Btn("Help").Click+=(o,e)=>{
            Stop();
            MessageBox.Show(w,"1. Choose Practice pad or an open app. Start listening with F8 or the green button.\n\n2. Begin each request with “Freefall” and pause between requests. Try “Freefall, type hello” and “Freefall, new line”. The practice pad understands type, new line and clear pad.\n\n3. For an app, Preview plans actions. Guide uses a model for advice. Background can change the app. Offline commands include scroll down, press tab and type hello. Shortcuts with modifier keys may be refused.\n\n4. Say “Freefall, cancel task” or “Freefall, stop listening”. Esc stops both while this window is active. F8 toggles listening here.\n\nSpeech uses Windows’ English recognizer. Model services can receive images and text from the selected app. Use a local vision model or configure OPENAI_API_KEY or OPENROUTER_API_KEY before launch.","Freefall Voice • Quick guide");
        };
        w.Closing+=(o,e)=>{closing=true;Stop();Cancel();};
        Refresh();
    }
    void Menu(Button b,IEnumerable<string> labels,Action<string> choose) {
        var choices=labels.Select(title=>new KeyValuePair<string,Action>(title,()=>choose(title)));
        ShowMenu(b,choices);
    }
    void ShowMenu(Button button,IEnumerable<KeyValuePair<string,Action>> items) {
        var m=new ContextMenu{PlacementTarget=button,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,
            FontFamily=w.FontFamily,FontWeight=FontWeights.Bold,FontSize=16,MinWidth=button.ActualWidth,MaxHeight=360};
        foreach(var pair in items) {
            var option=new MenuItem{Header=pair.Key,Padding=new Thickness(10)};
            Action choose=pair.Value;
            option.Click+=(o,e)=>choose();m.Items.Add(option);
        }
        m.IsOpen=true;
    }
    void Targets(){
        var items=new List<KeyValuePair<string,Action>>();
        items.Add(new KeyValuePair<string,Action>("Practice pad",()=>{app=binding="";Refresh();}));
        int myId=Process.GetCurrentProcess().Id;
        foreach(var process in Process.GetProcesses()) using(process) {
            try {
                if(process.Id==myId || process.MainWindowHandle==IntPtr.Zero || process.MainWindowTitle=="")continue;
                var name=process.ProcessName+".exe";
                var key=process.Id+":"+process.StartTime.ToUniversalTime().ToFileTimeUtc();
                items.Add(new KeyValuePair<string,Action>(name+"   ·   "+process.Id,()=>{
                    app=name;binding=key;action="Preview";Refresh();
                }));
            } catch(System.ComponentModel.Win32Exception){} catch(InvalidOperationException){} catch(NotSupportedException){}
        }
        ShowMenu(target,items);
    }
    void Refresh(){
        bool practice=app=="";
        target.Content=(practice?"Practice pad":app.Length>17?app.Substring(0,15)+"…":app)+"   ▾";
        target.ToolTip=practice?"Choose an app":app+"  "+binding.Split(':')[0];
        engine.Content=practice?"Built-in":(service=="Offline commands"?"Offline":service)+"   ▾";
        mode.Content=practice?"Practice":action+"   ▾";
        mode.IsEnabled=engine.IsEnabled=!practice;
        Find<Border>("ModelRow").Visibility=practice || service=="Offline commands"?Visibility.Collapsed:Visibility.Visible;
        Btn("Second").Content=practice?"New line":"Scroll down";
        Btn("Third").Content=practice?"Clear pad":"Press tab";
        Label("PadTitle").Text=practice?"Practice pad":"Activity";
        Label("Footer").Text=practice?"Speech stays on this PC. Say “Freefall, stop listening” to switch off.":
            (service=="Offline commands"?"Offline commands use the selected app only.":service+" receives the task, app image and controls.")+
            (action=="Background"?" Background can click and type.":" This mode sends no input.");
        pad.Text=practice?(draft.Length==0?"Try a command above. Nothing leaves this pad.":draft):"Ready for "+app+".";
    }
    bool Confirm(bool continuous) {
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
        if(speech!=null){Stop();Cancel();return;}
        if(busy || !Confirm(true))return;
        StartVoice(null);
    }
    void StartVoice(Stream recording){
        try {
            var current=Voice.Create();
            speech=current;
            current.SpeechRecognized+=(s,e)=>{
                string msg=Voice.Command(e.Result.Text,e.Result.Confidence);
                w.Dispatcher.BeginInvoke(new Action(()=>{
                    if(current!=speech || closing)return;
                    if(msg==""){if(!busy)Label("Hint").Text="Please repeat that after “Freefall”.";return;}
                    Heard(msg);
                }));
            };
            current.RecognizeCompleted+=(s,e)=>w.Dispatcher.BeginInvoke(new Action(()=>{
                if(current!=speech || closing)return;
                Stop();Cancel();
                pad.Text=e.Error==null?"Voice session ended. Check the microphone.":e.Error.Message;
            }));
            if(recording==null)current.SetInputToDefaultAudioDevice();
            else current.SetInputToWaveStream(recording);
            current.RecognizeAsync(RecognizeMode.Multiple);
            Listening(true);
            if(current.Grammars.Count<2)Label("Hint").Text="Short commands only. Try “Freefall, type hello”.";
        }catch(Exception ex){
            Stop();pad.Text="Could not start listening. Check your microphone and installed English speech pack. "+ex.GetBaseException().Message;
        }
    }
    void Listening(bool on) {
        Find<Grid>("Settings").IsEnabled=!on&&!busy;
        model.IsEnabled=!on&&!busy;
        Label("Headline").Text=on?"I’m listening!":"Ready when you are!";
        Label("MicText").Text=on?"STOP LISTENING":"START LISTENING";
        Label("Hint").Text=on?"Say “Freefall” before each command.":"Try “Freefall, type hello” after starting.";
        Label("Status").Text=on?"Listening":"Mic off";
        listen.Background=new SolidColorBrush(on?Color.FromRgb(255,177,151):Color.FromRgb(118,223,18));
        listen.BorderBrush=new SolidColorBrush(on?Color.FromRgb(238,113,89):Color.FromRgb(77,178,9));
    }
    void Heard(string text){
        if(text.Equals("stop listening",StringComparison.OrdinalIgnoreCase)){Stop();Cancel();return;}
        if(text.Equals("cancel task",StringComparison.OrdinalIgnoreCase)){Cancel();return;}
        if(busy)return;
        Label("Hint").Text="Heard “"+(text.Length>38?text.Substring(0,36)+"…":text)+"”";
        Submit(text,true);
    }
    void Stop(){
        var current=speech;speech=null;
        if(current!=null){
            try{current.RecognizeAsyncCancel();}catch(InvalidOperationException){}
            current.Dispose();
        }
        Listening(false);
    }
    void Cancel(){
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
    async void Submit(string task,bool spoken){
        task=task.Trim();
        if(busy || closing || task=="")return;
        if(app==""){Practice(task);if(!spoken)command.Clear();return;}
        if(speech==null && !Confirm(false))return;
        busy=true;stopping=false;run.Content="STOP";
        Find<Grid>("Settings").IsEnabled=model.IsEnabled=false;
        listen.IsEnabled=speech!=null;
        foreach(var k in new[]{"First","Second","Third"})Btn(k).IsEnabled=false;
        Label("Status").Text="Working";pad.Text=task;
        if(!spoken)command.Clear();
        try {
            string runtime=Path.Combine(Base,"runtime");
            var info=new ProcessStartInfo(Path.Combine(runtime,"python.exe"),"-I -B -X utf8 bridge.py"){
                WorkingDirectory=runtime,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,
                RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
            };
            info.EnvironmentVariables["FREEFALL_VOICE_TARGET"]=binding;
            var payload=new JavaScriptSerializer().Serialize(new[]{service,model.Text,app,action,task})+"\n";
            using(var p=Process.Start(info)){
                child=p;
                var output=p.StandardOutput.ReadToEndAsync();
                var errors=p.StandardError.ReadToEndAsync();
                var bytes=Encoding.UTF8.GetBytes(payload);
                p.StandardInput.BaseStream.Write(bytes,0,bytes.Length);
                p.StandardInput.BaseStream.Flush();
                await Task.Run(()=>p.WaitForExit());
                string answer=(await output).Trim();
                await errors;
                if(stopping)pad.Text="Stopped.";
                else if(p.ExitCode!=0)pad.Text=answer.Length==0?"The task could not start. Check the runtime folder.":answer;
                else pad.Text=answer;
            }
        }catch(Exception ex){pad.Text=ex.GetBaseException().Message;}
        finally{
            child=null;busy=false;stopping=false;
            run.Content="RUN";
            listen.IsEnabled=true;
            Find<Grid>("Settings").IsEnabled=model.IsEnabled=speech==null;
            foreach(var k in new[]{"First","Second","Third"})Btn(k).IsEnabled=true;
            Label("Status").Text=speech==null?"Mic off":"Listening";
        }
    }
}
