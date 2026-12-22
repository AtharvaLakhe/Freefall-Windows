using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Glyph=System.Windows.Shapes.Path;
using Path=System.IO.Path;

// The floating agent bar. agent.py does the seeing and acting, this shows it and passes on the user's words.
partial class Freefall {
    // The logo: a cursor under a parachute. The canopy also floats above the real cursor during a task.
    const string CanopyShape="M6,82 A84,78 0 0 1 174,82 Q160,67 146,82 Q132,67 118,82 Q104,67 90,82 Q76,67 62,82 Q48,67 34,82 Q20,67 6,82 Z";
    const string LinesShape="M8,84 L89,124 M62,84 L90,122 M118,84 L90,122 M172,84 L91,124";
    static readonly Brush Ice=Paint("#EEF4FB"),Muted=Paint("#B4C4D8"),Ink=Paint("#0B1322"),Horizon=Paint("#7DBBF5"),Dim=Paint("#557DBBF5"),Glass=Paint("#1FFFFFFF"),Alert=Paint("#F4A79D");
    static Brush Paint(string hex){var b=(Brush)new BrushConverter().ConvertFromString(hex);b.Freeze();return b;}

    Window agentBar,canopy;
    Process agent;
    string agentEngine="",queued="";
    string asking="";                // "", "allow", "approve", "handoff" or "ask"
    bool agentReady,working,dodged,allowed,agentPreview,expanded;
    string step="";
    bool talkNext;
    IntPtr returnTo;
    const int AgentHotkey=0x4642;
    bool AgentMode {get{return handsFree && action=="Agent";}}
    bool AgentVoice {get{return agentBar!=null && !testing;}}
    T Part<T>(string name) where T:class {return (T)agentBar.FindName(name);}
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr hwnd,uint affinity);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);

    void InitAgent(){
        w.SourceInitialized+=(o,e)=>{
            var host=HwndSource.FromHwnd(new WindowInteropHelper(w).Handle);
            if(agentPreview || !RegisterHotKey(host.Handle,AgentHotkey,0x4003,0x20))return;
            host.AddHook(delegate(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
                if(msg==0x312 && wp.ToInt64()==AgentHotkey){handled=true;TalkKey();}
                return IntPtr.Zero;
            });
        };
    }
    // Keep Freefall's own windows out of the screenshots it works from.
    // An empty show-in-recordings.txt beside the app makes them visible to screen recorders.
    static void Conceal(Window window,int style){
        var hwnd=new WindowInteropHelper(window).Handle;
        SetWindowLong(hwnd,-20,GetWindowLong(hwnd,-20)|style);
        if(!File.Exists(Path.Combine(Base,"show-in-recordings.txt")))SetWindowDisplayAffinity(hwnd,0x11);
    }
    void OpenAgent(){
        if(testing || busy)return;
        if(!AgentMode){
            if(ListeningNow)Stop();
            handsFree=true;app=binding="";action="Agent";
            if(service=="Offline commands"||service==Codex){service=Free;model.Text="auto";}
            Refresh();
        }
        if(agentBar==null)BuildAgent();
        FocusAgent();
        if(!agentPreview){w.WindowState=WindowState.Minimized;StartAgent();}
        if(!allowed)AskToAllow();else WarmSpeech();
    }
    // How the user likes the bar. Kept in bar.txt beside the app.
    double solid=82,zoom=100,wide=400,left=Double.NaN,edge=Double.NaN;
    bool growsDown;
    static readonly string BarFile=Path.Combine(Base,"bar.txt");
    void LoadBar(){
        try{
            var p=File.Exists(BarFile)?File.ReadAllText(BarFile).Split(';'):new string[0];
            var n=new double[6];
            if(p.Length!=6)return;
            for(int i=0;i<6;i++)if(!Double.TryParse(p[i],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out n[i]))return;
            solid=Math.Max(15,Math.Min(100,n[0]));zoom=Math.Max(80,Math.Min(140,n[1]));wide=Math.Max(300,Math.Min(760,n[2]));
            left=n[3];edge=n[4];growsDown=n[5]>0;
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    void SaveBar(){
        if(agentPreview)return;
        try{
            var c=System.Globalization.CultureInfo.InvariantCulture;
            File.WriteAllText(BarFile,String.Join(";",new[]{solid.ToString("0",c),zoom.ToString("0",c),wide.ToString("0",c),left.ToString(c),edge.ToString(c),growsDown?"1":"0"}));
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    void DressBar(){
        // An approval must always be easy to read, whatever the transparency.
        double alpha=asking!=""?97:Part<Grid>("AnswerBox").Visibility==Visibility.Visible?Math.Max(90,solid):solid;
        Part<Border>("Shell").Background=new SolidColorBrush(Color.FromArgb((byte)(alpha*2.55),11,19,34));
        var shade=alpha<55?new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=5,ShadowDepth=0,Opacity=.95,Color=Color.FromRgb(5,10,20)}:null;
        foreach(var name in new[]{"Prompt","Answer","Goal"})Part<TextBlock>(name).Effect=shade;
        ((FrameworkElement)agentBar.Content).LayoutTransform=new ScaleTransform(zoom/100,zoom/100);
        agentBar.Width=(wide+12)*zoom/100;
        Part<TextBlock>("SolidText").Text=solid.ToString("0")+"%";
        Part<TextBlock>("ZoomText").Text=zoom.ToString("0")+"%";
    }
    void BuildAgent(){
        using(var stream=typeof(Freefall).Assembly.GetManifestResourceStream("AgentBar.xaml"))
            agentBar=(Window)System.Windows.Markup.XamlReader.Load(stream);
        agentBar.FontFamily=w.FontFamily;
        dodged=expanded=false;
        LoadBar();
        agentBar.SizeChanged+=(o,e)=>PlaceAgent();
        agentBar.SourceInitialized+=(o,e)=>Conceal((Window)o,0x80|0x08000000);
        var box=Part<TextBox>("Box");
        box.TextChanged+=(o,e)=>Part<TextBlock>("Prompt").Visibility=box.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        box.PreviewMouseDown+=(o,e)=>{
            // Click the words to correct them before they run.
            if(spoken!=""){string words=spoken;ForgetSpoken();if(ListeningNow)Stop();box.Text=words;box.CaretIndex=words.Length;}
            FocusAgent();
        };
        box.PreviewTextInput+=(o,e)=>{if(ListeningNow && !working && spoken=="")Stop();};
        box.PreviewKeyDown+=(o,e)=>{
            if(e.Key==Key.Enter && (Keyboard.Modifiers&ModifierKeys.Shift)==0){e.Handled=true;AgentSend(box.Text);}
        };
        agentBar.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Escape && !working){e.Handled=true;CloseAgent();}};
        agentBar.Closed+=(o,e)=>{if(o==agentBar)CloseAgent();};
        MouseButtonEventHandler drag=(o,e)=>{
            if(e.ButtonState!=MouseButtonState.Pressed)return;
            agentBar.DragMove();
            var area=SystemParameters.WorkArea;
            dodged=false;left=agentBar.Left;
            growsDown=agentBar.Top+agentBar.ActualHeight/2<area.Top+area.Height/2;
            edge=growsDown?agentBar.Top:agentBar.Top+agentBar.ActualHeight;
            SaveBar();
        };
        Part<Border>("Grip").MouseLeftButtonDown+=drag;
        Part<StackPanel>("Log").MouseLeftButtonDown+=drag;
        Slider dim=Part<Slider>("Solid"),size=Part<Slider>("Zoom"),width=Part<Slider>("Wide");
        Action show=()=>{dim.Value=solid;size.Value=zoom;width.Value=wide;};
        show();
        dim.ValueChanged+=(o,e)=>{solid=e.NewValue;DressBar();SaveBar();};
        width.ValueChanged+=(o,e)=>{wide=e.NewValue;DressBar();SaveBar();};
        // Scale once the slider is let go, or it would move under the pointer.
        size.LostMouseCapture+=(o,e)=>{zoom=size.Value;DressBar();SaveBar();};
        size.ValueChanged+=(o,e)=>{Part<TextBlock>("ZoomText").Text=e.NewValue.ToString("0")+"%";if(!size.IsMouseCaptureWithin){zoom=e.NewValue;DressBar();SaveBar();}};
        Part<System.Windows.Controls.Primitives.Thumb>("Edge").DragDelta+=(o,e)=>{
            width.Value=Math.Max(300,Math.Min(760,wide+e.HorizontalChange*(Double.IsNaN(left)?2:1)));
        };
        Part<Button>("Reset").Click+=(o,e)=>{solid=82;zoom=100;wide=400;left=edge=Double.NaN;growsDown=dodged=false;show();DressBar();PlaceAgent();SaveBar();};
        Part<Button>("More").Click+=(o,e)=>{expanded=!expanded;ShowControls();};
        Part<Button>("Dismiss").Click+=(o,e)=>{Part<Grid>("AnswerBox").Visibility=Visibility.Collapsed;step="";ShowControls();};
        Part<Button>("Close").Click+=(o,e)=>CloseAgent();
        Part<Button>("Go").Click+=(o,e)=>{
            if(working && box.Text.Trim()=="")StopAgent();
            else AgentSend(box.Text);
        };
        Part<Button>("Yes").Click+=(o,e)=>Decide(true);
        Part<Button>("No").Click+=(o,e)=>Decide(false);
        Part<Button>("Mic").Click+=(o,e)=>AgentTalk();
        if(agentPreview){agentBar.ShowActivated=false;agentBar.Left=agentBar.Top=-8000;}
        DressBar();
        agentBar.Show();
        AgentMic(ListeningNow);
    }
    void PlaceAgent(){
        if(agentPreview || agentBar==null)return;
        var area=SystemParameters.WorkArea;
        double high=agentBar.ActualHeight,x=Double.IsNaN(left)?area.Left+(area.Width-agentBar.ActualWidth)/2:left;
        double y=Double.IsNaN(edge)?area.Bottom-high-8:growsDown?edge:edge-high;
        // Step aside when the task needs the spot under the bar.
        if(dodged)y=y+high/2<area.Top+area.Height/2?area.Bottom-high-8:area.Top+8;
        agentBar.Left=Math.Max(area.Left,Math.Min(area.Right-agentBar.ActualWidth,x));
        agentBar.Top=Math.Max(area.Top,Math.Min(area.Bottom-high,y));
    }
    // The bar takes the keyboard only while the user types in it, so tasks keep their own window in front.
    void FocusAgent(){
        if(agentPreview || agentBar==null)return;
        var hwnd=new WindowInteropHelper(agentBar).Handle;
        var front=Desktop.GetForegroundWindow();
        if(front!=hwnd && front!=new WindowInteropHelper(w).Handle)returnTo=front;
        SetWindowLong(hwnd,-20,GetWindowLong(hwnd,-20)&~0x08000000);
        agentBar.Activate();Part<TextBox>("Box").Focus();
    }
    void ReleaseFocus(){
        if(agentPreview || agentBar==null)return;
        var hwnd=new WindowInteropHelper(agentBar).Handle;
        SetWindowLong(hwnd,-20,GetWindowLong(hwnd,-20)|0x08000000);
        if(Desktop.GetForegroundWindow()==hwnd && returnTo!=IntPtr.Zero)SetForegroundWindow(returnTo);
    }
    void StartAgent(){
        string wanted=service+"\n"+model.Text;
        if(agentPreview || agent!=null && agentEngine==wanted)return;
        EndAgent();
        string runtime=Path.Combine(Base,"runtime");
        var info=new ProcessStartInfo(Path.Combine(runtime,"python.exe"),"-I -X utf8 agent.py"){
            WorkingDirectory=runtime,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,
            RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8
        };
        Process p;
        try{p=Process.Start(info);}
        catch(Exception){AgentEvent("error","The runtime folder is missing. Extract the whole ZIP and open Freefall again.");return;}
        agent=p;agentEngine=wanted;agentReady=false;
        p.BeginErrorReadLine();
        Tell("engine",service,"model",model.Text);
        Task.Run(async()=>{
            string line;
            var json=new JavaScriptSerializer();
            while((line=await p.StandardOutput.ReadLineAsync())!=null){
                Dictionary<string,object> data;
                try{data=json.Deserialize<Dictionary<string,object>>(line);}catch(ArgumentException){continue;}catch(InvalidOperationException){continue;}
                await w.Dispatcher.InvokeAsync(()=>{if(agent==p && agentBar!=null)AgentEvent(data);});
            }
            await w.Dispatcher.InvokeAsync(()=>{
                if(agent!=p)return;
                agent=null;agentReady=false;
                if(agentBar!=null && working)AgentEvent("error","Freefall lost its connection. Start the task again.");
            });
        });
    }
    void Tell(params object[] pairs){
        if(agent==null)return;
        var data=new Dictionary<string,object>();
        for(int i=0;i<pairs.Length;i+=2)data[(string)pairs[i]]=pairs[i+1];
        var bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(data)+"\n");
        try{agent.StandardInput.BaseStream.Write(bytes,0,bytes.Length);agent.StandardInput.BaseStream.Flush();}
        catch(IOException){}catch(InvalidOperationException){}
    }
    void EndAgent(){
        var p=agent;agent=null;agentReady=false;
        if(p==null)return;
        try{p.StandardInput.Close();}catch(IOException){}catch(InvalidOperationException){}
        Task.Run(()=>{try{if(!p.WaitForExit(6000))p.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}});
    }
    void CloseAgent(){
        var old=agentBar;
        if(old==null)return;
        ForgetSpoken();
        if(ListeningNow)Stop();
        agentBar=null;
        CoolSpeech();EndAgent();
        if(canopy!=null){canopy.Close();canopy=null;}
        old.Close();
        working=false;asking=queued="";
    }
    void StopAgent(){
        queued="";
        if(agentReady)Tell("stop",true);
        else AgentEvent("stopped","");
    }
    void AgentSend(string text){
        text=(text??"").Trim();
        if(agentBar==null || text=="" || asking=="allow" || asking=="approve")return;
        Part<TextBox>("Box").Clear();
        if(asking=="ask" || asking=="handoff"){
            ClearCard();AddStep("You said: "+text);ReleaseFocus();Tell("task",text);return;
        }
        if(working){
            AddStep("You added: "+text);ReleaseFocus();
            if(agentReady)Tell("task",text);else queued+="\n"+text;
            return;
        }
        working=true;
        Part<TextBlock>("Goal").Text=text;
        Part<Grid>("AnswerBox").Visibility=Visibility.Collapsed;
        Part<StackPanel>("Tracks").Children.Clear();
        AddStep(agentReady?"Looking at your screen":service==Free?"Starting the free model":"Connecting to "+service);
        ShowControls();ReleaseFocus();
        if(agentReady)Tell("task",text);
        else{queued=text;StartAgent();}
    }
    void ShowControls(){
        if(agentBar==null)return;
        // Nothing else competes with the first permission question.
        Part<Grid>("Entry").Visibility=asking=="allow"?Visibility.Collapsed:Visibility.Visible;
        Part<StackPanel>("Log").Visibility=expanded&&working?Visibility.Visible:Visibility.Collapsed;
        Part<Grid>("Look").Visibility=expanded&&asking==""?Visibility.Visible:Visibility.Collapsed;
        var icon=Part<Glyph>("GoIcon");
        icon.Data=Geometry.Parse(working?"M0,0 H10 V10 H0 Z":"M0,6 L12,6 M7,1 L12,6 L7,11");
        icon.Fill=working?Ink:null;
        System.Windows.Automation.AutomationProperties.SetName(Part<Button>("Go"),working?"Stop":"Start");
        Part<Button>("Go").ToolTip=working?"Stop":"Start";
        if(!ListeningNow || working)Part<TextBlock>("Prompt").Text=asking=="ask"?"Type your answer":asking=="handoff"?"Or type a reply":asking=="approve"?"Waiting for you":
            working?step:Part<Grid>("AnswerBox").Visibility==Visibility.Visible?"What next?":"What would you like done?";
        var shell=Part<Border>("Shell");
        if(working && asking=="" && SystemParameters.ClientAreaAnimation && !agentPreview){
            if(shell.Tag==null){
                shell.Tag="on";
                var line=new SolidColorBrush();shell.BorderBrush=line;
                line.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(Color.FromArgb(70,125,187,245),Color.FromArgb(255,125,187,245),TimeSpan.FromMilliseconds(900)){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever});
            }
        }else{shell.Tag=null;shell.BorderBrush=working?Horizon:Paint("#33FFFFFF");}
        DressBar();
    }
    // The bar shows the current step. Open the menu to see the last few on their way down.
    void AddStep(string text){
        step=text;
        var tracks=Part<StackPanel>("Tracks");
        foreach(Grid old in tracks.Children){
            ((System.Windows.Shapes.Ellipse)old.Children[1]).Fill=Dim;((TextBlock)old.Children[2]).Foreground=Muted;
            ((FrameworkElement)old.Children[0]).Visibility=Visibility.Visible;
        }
        while(tracks.Children.Count>4)tracks.Children.RemoveAt(0);
        var row=new Grid();
        row.Children.Add(new System.Windows.Shapes.Rectangle{Width=1,Fill=Dim,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(3,12,0,-8),Visibility=Visibility.Collapsed});
        row.Children.Add(new System.Windows.Shapes.Ellipse{Width=7,Height=7,Fill=Horizon,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,8,0,0)});
        row.Children.Add(new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,Foreground=Ice,Margin=new Thickness(18,2,0,3),FontSize=13,MaxHeight=38,TextTrimming=TextTrimming.CharacterEllipsis});
        tracks.Children.Add(row);
        if(asking=="")ShowControls();
    }
    void ShowCard(string kind,string text,string detail,string yes,string no){
        asking=kind;
        Part<TextBlock>("CardText").Text=text;
        Part<TextBlock>("CardDetail").Text=detail;
        Part<TextBlock>("CardDetail").Visibility=detail==""?Visibility.Collapsed:Visibility.Visible;
        Part<Button>("Yes").Content=yes;Part<Button>("No").Content=no;
        ((FrameworkElement)Part<Button>("Yes").Parent).Visibility=yes==""?Visibility.Collapsed:Visibility.Visible;
        Part<Border>("Card").Visibility=Visibility.Visible;
        ShowControls();
    }
    void ClearCard(){asking="";Part<Border>("Card").Visibility=Visibility.Collapsed;ShowControls();}
    void AskToAllow(){
        ShowCard("allow","Let Freefall use your mouse and keyboard?",
            (service==Free?"The model runs on this PC for free, so your screen never leaves it. ":"While a task runs, pictures of your screen and its text go to "+service+". ")+"Freefall asks before it sends, books, pays or deletes anything. "+
            "Move the mouse to take over. Press Esc twice to stop.","Allow","Not now");
    }
    void Decide(bool yes){
        string kind=asking;
        ClearCard();
        if(kind=="allow"){
            if(!yes){CloseAgent();return;}
            allowed=true;FocusAgent();WarmSpeech();
            if(queued==""&&talkNext){talkNext=false;AgentTalk();}
            if(queued!=""){string task=queued;queued="";AgentSend(task);}
        }else if(kind=="approve"){
            AddStep(yes?"You approved it":"You said no");ReleaseFocus();Tell("approve",yes);
        }else if(kind=="handoff"){
            AddStep(yes?"You finished your part":"You skipped that step");ReleaseFocus();
            Tell("task",yes?"I have done it. Continue.":"I can't do that step. Continue without it or finish.");
        }
    }
    void AgentEvent(string kind,string text){AgentEvent(new Dictionary<string,object>{{"e",kind},{"text",text}});}
    void AgentEvent(Dictionary<string,object> data){
        Func<string,string> get=k=>data.ContainsKey(k)&&data[k]!=null?data[k].ToString():"";
        string kind=get("e"),text=get("text");
        switch(kind){
            case "ready":
                agentReady=true;
                if(queued!="" && allowed){AddStep("Looking at your screen");Tell("task",queued);queued="";}
                break;
            case "step":AddStep(text);break;
            case "loading":
                // First run only. Update one line instead of leaving a track for every percent.
                step=text;
                if(working || !ListeningNow)Part<TextBlock>("Prompt").Text=text;
                break;
            case "yield":AddStep(get("on")=="True"?"You have the mouse. I’ll wait.":"Carrying on");break;
            case "point":PointAt(Convert.ToDouble(data["x"]),Convert.ToDouble(data["y"]),Convert.ToInt32(data["ms"]));break;
            case "dodge":dodged=!dodged;PlaceAgent();break;
            case "approve":
                ShowCard("approve",text,get("detail"),"Approve","Don’t do it");break;
            case "ask":
                bool hand=get("handoff")=="True";
                ShowCard(hand?"handoff":"ask",text,hand?"Freefall won’t touch anything while you do this.":"",hand?"I’ve done it":"","Skip this step");
                if(!hand)FocusAgent();
                break;
            case "done":case "error":case "stopped":
                working=false;queued="";dodged=false;
                if(canopy!=null)canopy.Hide();
                var answer=Part<TextBlock>("Answer");
                answer.Text=kind=="stopped"?"Stopped. Anything already done stays done.":text;
                answer.Foreground=kind=="error"?Alert:Ice;
                Part<Grid>("AnswerBox").Visibility=Visibility.Visible;
                ClearCard();PlaceAgent();
                pad.Text=answer.Text;
                // One task per talk. Voices in the room or a video must not start the next one.
                if(ListeningNow)Stop();
                
                break;
        }
    }
    // The canopy glides with the real cursor and dips on each click. Click-through, never in the way.
    void PointAt(double x,double y,int ms){
        if(canopy==null){
            var art=new Canvas{Width=180,Height=126};
            art.Children.Add(new Glyph{Data=Geometry.Parse(LinesShape),Stroke=Horizon,StrokeThickness=7,StrokeStartLineCap=PenLineCap.Round});
            art.Children.Add(new Glyph{Data=Geometry.Parse(CanopyShape),Fill=Ice,Stroke=Ink,StrokeThickness=7});
            var view=new Viewbox{Child=art,Width=46,Height=33,RenderTransformOrigin=new Point(.5,1),RenderTransform=new ScaleTransform(1,1)};
            canopy=new Window{Width=50,Height=36,WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,Topmost=true,
                ShowInTaskbar=false,ShowActivated=false,IsHitTestVisible=false,ResizeMode=ResizeMode.NoResize,Content=view,Left=-100,Top=-100};
            canopy.SourceInitialized+=(o,e)=>Conceal((Window)o,0x20|0x80|0x08000000);
        }
        canopy.Show();
        var to=PresentationSource.FromVisual(canopy).CompositionTarget.TransformFromDevice.Transform(new Point(x,y));
        var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
        var time=TimeSpan.FromMilliseconds(Math.Max(60,ms));
        canopy.BeginAnimation(Window.LeftProperty,new DoubleAnimation(to.X-25,time){EasingFunction=ease});
        canopy.BeginAnimation(Window.TopProperty,new DoubleAnimation(to.Y-37,time){EasingFunction=ease});
        var press=new DoubleAnimation(1,.7,TimeSpan.FromMilliseconds(100)){BeginTime=time,AutoReverse=true,FillBehavior=FillBehavior.Stop};
        ((FrameworkElement)canopy.Content).RenderTransform.BeginAnimation(ScaleTransform.ScaleYProperty,press);
    }

    void AgentTalk(){
        if(ListeningNow){if(live!=null && !working)live.Finish();else Stop();return;}
        if(asking=="allow")return;
        ForgetSpoken();heardAt=DateTime.UtcNow;
        if(!LiveSpeech.Available(SpeechFolder)){Part<TextBlock>("Prompt").Text="The voice engine is missing. Type instead.";return;}
        try{StartLocalSpeech();}
        catch(Exception ex){Stop();Part<TextBlock>("Prompt").Text=ex.GetBaseException().Message;}
    }
    void AgentMic(bool on){
        if(agentBar==null)return;
        var mic=Part<Button>("Mic");
        mic.Background=on?Horizon:Glass;
        mic.ToolTip=on?"Stop listening":"Talk";
        Part<Glyph>("MicIcon").Visibility=on?Visibility.Collapsed:Visibility.Visible;
        Part<StackPanel>("Levels").Visibility=on?Visibility.Visible:Visibility.Collapsed;
        ShowControls();
        if(on && !working)Part<TextBlock>("Prompt").Text=holding?"Listening. Let go when you’re done.":"Listening";
    }
    void AgentPulse(int value){
        var shape=new[]{.55,1,.75,.45};
        var bars=Part<StackPanel>("Levels").Children;
        for(int i=0;i<4;i++)((FrameworkElement)bars[i]).Height=3+shape[i]*14*Math.Min(1,value/35.0);
    }
    // Tap Ctrl + Alt + Space to open the bar and talk. Hold it to talk for exactly as long as it is held.
    [DllImport("user32.dll",EntryPoint="GetAsyncKeyState")] static extern short KeyDown(int key);
    System.Windows.Threading.DispatcherTimer talkKey,sendSoon;
    bool holding;
    string spoken="";
    DateTime heardAt;
    void TalkKey(){
        if(talkKey!=null)return;
        bool was=ListeningNow;
        OpenAgent();
        if(agentBar==null || !allowed)return;
        if(was && !working){AgentTalk();return;}
        var began=DateTime.UtcNow;
        if(!was)AgentTalk();
        talkKey=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(25)};
        talkKey.Tick+=(o,e)=>{
            bool down=KeyDown(0x20)<0;
            if(!holding && down && (DateTime.UtcNow-began).TotalMilliseconds>450 && agentBar!=null){
                holding=true;Part<TextBlock>("Prompt").Text="Listening. Let go when you’re done.";
            }
            if(down)return;
            talkKey.Stop();talkKey=null;
            if(holding){holding=false;if(live!=null)live.Finish();}
        };
        talkKey.Start();
    }
    void ForgetSpoken(){spoken="";if(sendSoon!=null){sendSoon.Stop();sendSoon=null;}}
    // Show the words for a moment first. Keep talking to add to them, say “cancel” to drop them.
    void SpokenSoon(int ms){
        if(sendSoon!=null)sendSoon.Stop();
        if(spoken=="" || agentBar==null)return;
        sendSoon=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(Math.Max(1,ms))};
        sendSoon.Tick+=(o,e)=>{string words=spoken;ForgetSpoken();if(words!="")AgentSend(words);};
        sendSoon.Start();
    }
    void AgentHeard(string words,float score,bool final){
        var prompt=Part<TextBlock>("Prompt");
        heardAt=DateTime.UtcNow;
        if(!final){
            if(words=="")return;
            if(!working || asking!="")prompt.Text=(spoken+" "+words).Trim();
            if(spoken!="")SpokenSoon(3500);
            return;
        }
        string said=Voice.Command(words,1,true),key=Desktop.Normalize(said);
        if(key=="stop listening"){ForgetSpoken();Stop();return;}
        if(working && Regex.IsMatch(key,@"^(please )?(stop|cancel|abort)( it| that| task| the task| now)?( please)?$")){prompt.Text="Stopping";StopAgent();return;}
        if(key.Length<2)return;
        if(asking=="approve"){
            // A stray yes in the room must not spend money, so only the word on the button counts.
            if(Regex.IsMatch(key,@"^(i )?approved?( it| that)?$"))Decide(true);
            else if(Regex.IsMatch(key,@"^(no|don['’]?t( do it)?|do not( do it)?|cancel|stop)$"))Decide(false);
            else prompt.Text="Say “approve” or “don’t do it”.";
            return;
        }
        if(asking=="handoff" && Regex.IsMatch(key,@"^(i['’]?ve done it|i have done it|done|continue|i['’]?m done)$")){Decide(true);return;}
        if(asking!=""){AgentSend(said);return;}
        if(working){
            // Other people and videos talk too. A change to a running task has to sound like one.
            if(Voice.Addressed(words) || Regex.IsMatch(key,@"^(actually|also|instead|change|make it|wait|and also|no|not)\b"))AgentSend(said);
            else prompt.Text="Say “Freefall” first to change the task";
            return;
        }
        if(Regex.IsMatch(key,@"^(cancel|cancel that|never mind|nevermind|forget it|clear)$")){ForgetSpoken();prompt.Text="Cleared. Say it again.";return;}
        spoken=(spoken+" "+said).Trim();
        prompt.Text=spoken;
        SpokenSoon(holding||(live!=null&&live.Finished)?0:650);
    }
}
