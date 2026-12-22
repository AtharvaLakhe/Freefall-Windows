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
    const string Codex="ChatGPT (Codex)",Free="Free on this PC";
    bool Adaptive {get{return handsFree && action=="Adaptive";}}
    bool handsFree=true, paused, directing;
    System.Threading.CancellationTokenSource directStop;
    void CancelDirect(){
        pending="";
        HideGrid();
        if(directStop!=null)directStop.Cancel();
    }
    Window bar;
    TextBlock barText,caption,state;
    ScrollViewer captionBox;
    StackPanel wave;
    string barStatus="";
    string lastCaption="";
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
    void MicBar(bool on,bool preview=false){
        if(!on){
            if(source!=null){
                UnregisterHotKey(source.Handle,StopHotkey);
                source.RemoveHook(StopMessage);
                source=null;
            }
            if(bar!=null){var old=bar;bar=null;old.Close();barText=caption=state=null;captionBox=null;wave=null;barStatus="";}
            paused=false;pending="";lastCaption="";
            return;
        }
        var hwnd=new WindowInteropHelper(w).Handle;
        var candidate=HwndSource.FromHwnd(hwnd);
        bool registered=!preview && RegisterHotKey(hwnd,StopHotkey,0x4003,0x77);
        if(registered){source=candidate;source.AddHook(StopMessage);}
        using(var stream=typeof(Freefall).Assembly.GetManifestResourceStream("ListeningBar.xaml"))
            bar=(Window)System.Windows.Markup.XamlReader.Load(stream);
        bar.FontFamily=w.FontFamily;
        bar.Width=Math.Min(bar.Width,SystemParameters.WorkArea.Width-16);
        bar.Top=preview?-8000:SystemParameters.WorkArea.Top+8;
        bar.Left=preview?-8000:SystemParameters.WorkArea.Left+(SystemParameters.WorkArea.Width-bar.Width)/2;
        barText=(TextBlock)bar.FindName("Activity");
        caption=(TextBlock)bar.FindName("Caption");
        caption.MouseLeftButtonUp+=(o,e)=>{
            if(busy || directing || paused || testing || lastCaption=="")return;
            string text=lastCaption;
            Stop();
            w.WindowState=WindowState.Normal;w.Activate();
            if(command.Text.Length==0)command.Text=text;
            command.Focus();command.SelectAll();
            pad.Text="Listening stopped. Edit the command and press Run when ready.";
        };
        state=(TextBlock)bar.FindName("State");
        wave=(StackPanel)bar.FindName("Wave");
        captionBox=(ScrollViewer)bar.FindName("CaptionBox");
        captionBox.ScrollChanged+=(o,e)=>{if(e.ExtentHeightChange!=0)((ScrollViewer)o).ScrollToEnd();};
        ((Button)bar.FindName("StopButton")).Click+=(o,e)=>{Stop();Cancel();};
        bar.Closed+=(o,e)=>{if(o==bar){bar=null;Stop();Cancel();}};
        bar.Show();
        Report((Adaptive?"Adaptive": "Hands-free")+(registered?"   •   Ctrl + Alt + F8 to stop":"   •   Say “stop listening” to finish"));
    }
    void ShowCaption(string words,bool partial){
        if(paused || busy || directing || String.IsNullOrWhiteSpace(words))return;
        words=System.Text.RegularExpressions.Regex.Replace(words.Trim(),@"\s+"," ");
        if(caption!=null){
            caption.Text=words;
            lastCaption=partial?"":words;
            caption.Cursor=partial||testing?System.Windows.Input.Cursors.Arrow:System.Windows.Input.Cursors.Hand;
            caption.ToolTip=partial||testing?words:words+"\nClick to stop listening and edit in Freefall.";
            captionBox.ScrollToEnd();
            state.Text=testing?"Mic test":partial?"Live":"Heard";
            if(pending=="")barText.Text=testing?"No actions run":partial?"Recognizing speech…":barStatus;
        }
        Label("Hint").Text=words.Length>50?"…"+words.Substring(words.Length-49):words;
    }
    void Pulse(int value){
        Find<System.Windows.Shapes.Ellipse>("Glow").Opacity=.55+.45*Math.Min(1,value/35.0);
        if(AgentVoice)AgentPulse(value);
        if(wave==null)return;
        var heights=new[]{.36,.72,1,.6,.32};
        double scaled=paused?0:Math.Min(1,value/35.0);
        for(int i=0;i<5;i++)((FrameworkElement)wave.Children[i]).Height=4+(int)(heights[i]*22*scaled);
    }
    void Report(string message){
        pad.Text=message;
        if(barText==null)return;
        barStatus=message.Replace("\r"," ").Replace("\n"," ");
        barText.Text=barStatus;
        barText.ToolTip=barStatus;
        state.Text=testing?"Mic test":paused?"Paused":playing!=null?"Speaking":busy||directing?"Working":pending!=""?"Confirm":"Listening";
        if(paused){lastCaption="";caption.Text="Say “resume listening”";caption.ToolTip=null;}
    }
    void ChooseDesktop(bool active){
        handsFree=active;app=binding="";action="Preview";service="Offline commands";model.Clear();Refresh();
    }
    void DesktopFields(){
        target.Content="My desktop";target.ToolTip="Control the foreground app";
        engine.IsEnabled=true;engine.Content=(service=="Offline commands"?"Offline":service)+"";
        mode.IsEnabled=true;
        mode.Content=(Adaptive?"Adaptive":"Hands-free")+"";
        Find<Border>("ModelRow").Visibility=service=="Offline commands"||service==Codex||service==Free?Visibility.Collapsed:Visibility.Visible;
        Btn("First").Content="Open YouTube in Brave";Btn("Second").Content="Open Brave";Btn("Third").Content="Show commands";
        Label("PadTitle").Text="Activity";
        Label("Hint").Text="Try “Freefall, open a new tab in Brave.”";
        Label("Footer").Text="No wake word needed. Say “pause listening” or “stop listening”.";
        Report("Start listening, then speak one command at a time. Choose Practice pad under Control for a dry run.");
        if(Adaptive){
            Label("Hint").Text="Say “Freefall” followed by your goal.";
            Label("Footer").Text=service+" can see the active app and control its cursor. Say “cancel task” to interrupt.";
            Report("Try “Freefall, open a new tab in Brave.” Then say “Open another one.” For a longer task, bring the app forward and say “Freefall, make this photo warmer on a new layer.”");
        }else{
            Label("Footer").Text="For open-ended goals, choose Agent under Mode. Say “stop listening” to finish.";
        }
        Label("MicText").Text="Talk";
        Label("Headline").Text="Ready for a command";
        if(AgentMode)AgentFields();
    }
    void AgentFields(){
        mode.Content="Agent";
        Label("MicText").Text="Talk";
        Label("Headline").Text="What would you like done?";
        Label("Hint").Text="Freefall uses your apps and the web to finish it, and asks before anything final.";
        Btn("First").Content="Find a table for two tonight";Btn("Second").Content="Compare flights to Goa";Btn("Third").Content="Draft a leave request";
        Label("Footer").Text=service==Free?"Free and private. The model runs on this PC, so your screen never leaves it.":service+" sees your screen while a task runs.";
        pad.Text="Press Ctrl + Alt + Space in any app to open the bar. Esc twice stops a task.";
    }
    const string HelpText="Press Ctrl + Alt + Space in any app, then type or say what you want done, such as “Find a hotel in Goa under 4000 rupees”.\n\n"+
        "Freefall asks before it sends, books, pays or deletes. Say “approve” or “don’t do it”, or use the buttons.\n\n"+
        "Move the mouse and Freefall waits. Type or speak during a task to change it. Press Esc twice to stop.\n\n"+
        "The three dots on the bar change its transparency, size and width. Drag it by the dotted handle.\n\n"+
        "For quick commands without a model, choose Settings, Mode, Hands-free. Try “Open YouTube in Brave”, “Next tab”, “Scroll down” or “Show grid”. Clicks and Enter wait for “Confirm action”. Ctrl + Alt + F8 stops listening.";
    async void Direct(string task,bool spoken,bool replyAloud){
        string key=Desktop.Normalize(task);
        if(key=="stop listening"){Stop();Cancel();return;}
        if(key=="cancel task"){Cancel();return;}
        if(key=="pause listening" || key=="resume listening"){
            paused=key=="pause listening";pending="";if(paused){ResetConversation();Cancel();}
            else if(caption!=null)caption.Text="Speak a command…";
            Label("Status").Text=paused?"Paused":"Listening";
            Label("Headline").Text=paused?"Paused":"Listening";
            Report(paused?"Say “resume listening” or “stop listening”.":"Ready for your next command.");return;
        }
        if(paused||directing||busy)return;
        if(spoken && Voice.Question(key)){
            if(pending!=""){Report("Confirm or cancel the pending action first.");return;}
            string answer=null;
            if(System.Text.RegularExpressions.Regex.IsMatch(key,@"^(what is|what['’]s|what) (the )?time( is it)?( now)?$"))
                answer="It's "+DateTime.Now.ToString("h:mm tt",System.Globalization.CultureInfo.InvariantCulture)+".";
            if(key=="what day is it" || key=="what is the date" || key=="what day is it today")
                answer=DateTime.Now.ToString("dddd, MMMM d, yyyy",System.Globalization.CultureInfo.InvariantCulture)+".";
            if(answer!=null){Report(answer);if(replyAloud)Reply(answer);return;}
            if(Adaptive && service==Codex && ListeningNow){
                Submit(task,true,"",null,replyAloud,true);
                return;
            }
            Report("For spoken questions, choose Agent under Mode.");
            if(replyAloud)Reply("Switch to Agent mode for that.");
            return;
        }
        if(key=="show free fall"||key=="show commands"){
            CancelDirect();
            w.WindowState=WindowState.Normal;w.Activate();Report("Freefall, open a new tab in Brave   •   Open another one   •   Open YouTube in Brave   •   Next tab   •   Type hello   •   Scroll down   •   Show grid   •   Stop listening");return;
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
            Report("Say “confirm action” within 12s   •   "+key);
            if(replyAloud)Reply("Please confirm the action shown.");
            return;
        }
        try{
            if(Adaptive && !spoken && (key.StartsWith("ask ") || !Voice.Local(task) && !key.StartsWith("open "))){
                Report("For a typed goal, choose the running app under Control, then Adaptive under Mode.");return;
            }
            if(key.StartsWith("ask ")){
                if(service=="Offline commands" || String.IsNullOrWhiteSpace(model.Text)){Report("Choose an AI engine and vision model before starting an Ask session.");return;}
                using(var p=Desktop.Target(hwnd)){
                    var id=p.Id+":"+p.StartTime.ToUniversalTime().ToFileTimeUtc();
                    Submit(task.Substring(4),spoken,p.ProcessName+".exe",id,replyAloud);
                }
                return;
            }
            var plan=Desktop.ParseBrowser(task,spoken?conversation.Browser(DateTime.UtcNow):"");
            if(plan==null && (key=="open another one" || key=="another one")){
                Report("Which browser? Try “Open a new tab in Brave”.");
                if(replyAloud)Reply("Which browser would you like?");
                return;
            }
            directing=true;
            Report("Running desktop command…");
            directStop=new System.Threading.CancellationTokenSource();
            var token=directStop.Token;
            string result=await Task.Run(()=>Desktop.Run(task,hwnd,confirmed,token,plan));
            directing=false;
            if(!closing&&!token.IsCancellationRequested){
                if(spoken && result!=null){
                    conversation.RememberBrowser(plan==null?"":plan.Name,DateTime.UtcNow);
                }
                Report(result??(Adaptive?"Try “Freefall” followed by your goal.":"Choose Adaptive for tasks beyond local commands."));
                if(replyAloud)Reply(result==null?"I couldn't handle that request.":plan!=null&&plan.Url=="about:blank"?"I've asked the browser.":"Request sent.");
            }
        }catch(Exception ex){
            directing=false;
            if(!closing&&(directStop==null||!directStop.IsCancellationRequested)){
                Report(ex.GetBaseException().Message);
                if(replyAloud)Reply("I couldn't do that. Check the message on screen.");
            }
        }
        finally{
            if(directStop!=null){directStop.Dispose();directStop=null;}
            directing=false;
        }
    }
}
