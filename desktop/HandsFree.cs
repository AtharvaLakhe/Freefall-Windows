using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Threading.Tasks;
using System.Runtime.InteropServices;

partial class Freefall {
    const string Codex="ChatGPT (Codex)";
    bool Adaptive {get{return handsFree && action=="Adaptive";}}
    bool handsFree=true, paused, directing;
    System.Threading.CancellationTokenSource directStop;
    void CancelDirect(){
        pending="";
        HideGrid();
        if(directStop!=null)directStop.Cancel();
    }
    Window bar;
    TextBlock barText;
    string pending="";
    DateTime expires;
    IntPtr pendingWindow;
    HwndSource source;
    const int StopHotkey=0x4641;
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    IntPtr StopMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
        if(msg==0x312 && wp.ToInt64()==StopHotkey){handled=true;Stop();Cancel();}
        return IntPtr.Zero;
    }
    void MicBar(bool on){
        if(!on){
            if(source!=null){
                UnregisterHotKey(source.Handle,StopHotkey);
                source.RemoveHook(StopMessage);
                source=null;
            }
            if(bar!=null){bar.Close();bar=null;barText=null;}
            paused=false;pending="";
            return;
        }
        var hwnd=new WindowInteropHelper(w).Handle;
        var candidate=HwndSource.FromHwnd(hwnd);
        bool registered=RegisterHotKey(hwnd,StopHotkey,0x4003,0x77);
        if(registered){source=candidate;source.AddHook(StopMessage);}
        var stopButton=new Button{Content="STOP",Cursor=System.Windows.Input.Cursors.Hand,Background=Brushes.Coral,Foreground=Brushes.Black,FontWeight=FontWeights.Bold,Width=66,BorderThickness=new Thickness(0),Margin=new Thickness(6)};
        stopButton.Click+=(o,e)=>{Stop();Cancel();};
        var host=new DockPanel();
        DockPanel.SetDock(stopButton,Dock.Right);host.Children.Add(stopButton);
        barText=new TextBlock{FontSize=15,FontFamily=w.FontFamily,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(15,0,0,0)};
        host.Children.Add(barText);
        bar=new Window{ShowActivated=false,ShowInTaskbar=false,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Topmost=true,
            Width=500,Height=46,Content=host,Background=new SolidColorBrush(Color.FromRgb(27,53,81)),
            Top=SystemParameters.WorkArea.Top+6,Left=SystemParameters.WorkArea.Left+(SystemParameters.WorkArea.Width-500)/2};
        bar.Show();
        Report((Adaptive?"Adaptive":"Listening")+(registered?"   •   Ctrl + Alt + F8 to stop":"   •   Say “stop listening” to finish"));
    }
    void Report(string message){
        pad.Text=message;
        if(barText!=null)barText.Text=(paused?"Paused   •   ":"Mic on   •   ")+message.Replace("\r"," ").Replace("\n"," ");
    }
    void ChooseDesktop(bool active){
        handsFree=active;app=binding="";action="Preview";service="Offline commands";model.Clear();Refresh();
    }
    void DesktopFields(){
        target.Content="My desktop   ▾";target.ToolTip="Control the foreground app";
        engine.IsEnabled=true;engine.Content=(service=="Offline commands"?"Offline":service)+"   ▾";
        mode.IsEnabled=true;
        mode.Content=(Adaptive?"Adaptive":"Hands-free")+"   ▾";
        Find<Border>("ModelRow").Visibility=service=="Offline commands"||service==Codex?Visibility.Collapsed:Visibility.Visible;
        Btn("First").Content="Open YouTube in Brave";Btn("Second").Content="Open Notepad";Btn("Third").Content="Show commands";
        Label("PadTitle").Text="Desktop activity";
        Label("Hint").Text="Try “Open YouTube in Brave”.";
        Label("Footer").Text="No wake word needed. Say “pause listening” or “stop listening”.";
        Report("Start listening, then speak one command at a time. Choose Practice pad under Control for a dry run.");
        if(Adaptive){
            Label("Hint").Text="Say “Freefall” followed by your goal.";
            Label("Footer").Text=service+" can see the active app and control its cursor. Say “cancel task” to interrupt.";
            Report("Start listening, bring your app forward, then say “Freefall, make the photo warmer on a new layer.” To type a goal, select its app under Control first.");
        }else{
            Label("Footer").Text="For open-ended goals, choose Adaptive under Mode. Say “stop listening” to finish.";
        }
    }
    const string HelpText="Start listening once, then speak naturally. “Freefall” and “Fallfree” are optional in My desktop.\n\n"+
        "Open YouTube tab in Brave  •  Search YouTube for jazz\nOpen Notepad  •  Switch to Brave  •  Switch window\nNew tab  •  Next tab  •  Go back  •  Refresh  •  Zoom in\nType hello  •  Press tab  •  Scroll down  •  Click Play\n\n"+
        "Say “show grid”, then “grid five” to zoom into the middle. Pick another number to narrow it down, then “click here” for the center. Say “hide grid” to dismiss.\n\n"+
        "Say “confirm action” within 12 seconds for a named click, Enter, paste or another sensitive shortcut. “Cancel action” dismisses it.\n\n"+
        "Select Adaptive under Mode for multi-step tasks. Start listening, bring your app forward, then say “Freefall” or “Ask” followed by your goal. Say “cancel task” to interrupt.\n\n"+
        "Pause listening  •  Resume listening  •  Stop listening\nCtrl + Alt + F8 is the global stop shortcut when available.\n\n"+
        "Choose your microphone before listening. If the meter stays flat, check mute or change the input. To type goals, select a running app and Adaptive mode.";
    async void Direct(string task,bool spoken){
        string key=Desktop.Normalize(task);
        if(key=="stop listening"){Stop();Cancel();return;}
        if(key=="cancel task"){Cancel();return;}
        if(key=="pause listening" || key=="resume listening"){
            paused=key=="pause listening";pending="";if(paused)Cancel();
            Label("Status").Text=paused?"Paused":"Listening";
            Label("Headline").Text=paused?"Listening paused":"I’m listening!";
            Report(paused?"Say “resume listening” or “stop listening”.":"Ready for your next command.");return;
        }
        if(paused||directing||busy)return;
        if(key=="show free fall"||key=="show commands"){
            CancelDirect();
            w.WindowState=WindowState.Normal;w.Activate();Report("Open Notepad   •   Open YouTube in Brave   •   Next tab   •   Type hello   •   Scroll down   •   Click Play   •   Show grid   •   Grid five   •   Click here   •   Stop listening");return;
        }
        var hwnd=Desktop.GetForegroundWindow();
        bool confirmed=key=="confirm action";
        if(confirmed){
            if(pending==""||pendingWindow!=hwnd||DateTime.UtcNow>expires){pending="";Report("No current action to confirm.");return;}
            key=pending;task=pending;
        }
        pending="";
        try{if(GridCommand(key,hwnd,confirmed))return;}
        catch(Exception ex){HideGrid();Report(ex.GetBaseException().Message);return;}
        if(Desktop.NeedsConfirmation(key)&&!confirmed){
            pending=key;pendingWindow=hwnd;expires=DateTime.UtcNow.AddSeconds(12);
            Report("Say “confirm action” within 12s   •   "+key);return;
        }
        try{
            if(Adaptive && !spoken && (key.StartsWith("ask ") || !Voice.Local(task) && !key.StartsWith("open "))){
                Report("For a typed goal, choose the running app under Control, then Adaptive under Mode.");return;
            }
            if(key.StartsWith("ask ")){
                if(service=="Offline commands" || String.IsNullOrWhiteSpace(model.Text)){Report("Choose an AI engine and vision model before starting an Ask session.");return;}
                using(var p=Desktop.Target(hwnd)){
                    var id=p.Id+":"+p.StartTime.ToUniversalTime().ToFileTimeUtc();
                    Submit(task.Substring(4),spoken,p.ProcessName+".exe",id);
                }
                return;
            }
            directing=true;
            Report("Working on “"+task+"”");
            directStop=new System.Threading.CancellationTokenSource();
            var token=directStop.Token;
            string result=await Task.Run(()=>Desktop.Run(task,hwnd,confirmed,token));
            if(!closing&&!token.IsCancellationRequested)Report(result??"Command not recognized. Try “show commands” or use “Ask” with a vision model.");
        }catch(Exception ex){if(!closing&&(directStop==null||!directStop.IsCancellationRequested))Report(ex.GetBaseException().Message);}
        finally{
            if(directStop!=null){directStop.Dispose();directStop=null;}
            directing=false;
        }
    }
}
