using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Speech.Synthesis;
using System.Speech.Recognition;
using System.Windows.Threading;

partial class Freefall {
    // A file recognizer otherwise dispatches stop while the UI is still rendering the first frame.
    sealed class PacedAudio:MemoryStream {
        public override int Read(byte[] buffer,int offset,int count){
            int n=base.Read(buffer,offset,count);
            if(n>80)System.Threading.Thread.Sleep(n/80);
            return n;
        }
    }
    public void Capture(string folder){
        var view=(FrameworkElement)w.Content;
        Action<string> save=delegate(string name){
            view.UpdateLayout();
            var bmp = new RenderTargetBitmap((int)view.ActualWidth*2,(int)view.ActualHeight*2,192,192,PixelFormats.Pbgra32);
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen()) {
                var area = new Rect(0,0,view.ActualWidth,view.ActualHeight);
                dc.DrawRectangle(Brushes.White,null,area);
                dc.DrawRectangle(new VisualBrush(view){Stretch=Stretch.None},null,area);
            }
            bmp.Render(visual);
            var png = new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create(Path.Combine(folder,name+".png")))png.Save(f);
        };
        w.ShowActivated=false;w.ShowInTaskbar=false;w.Left=-8000;w.Top=-8000;
        w.WindowStartupLocation=WindowStartupLocation.Manual;
        agentPreview=true;
        w.Show();
        save("home");
        CheckAgent(folder);
        action="Adaptive";service=Codex;model.Text="default";Refresh();
        save("adaptive");
        if(LiveSpeech.Available(SpeechFolder))CheckLive(folder);
        ChooseDesktop(true);
        using(var speaker=new SpeechSynthesizer())
        using(var sample=new PacedAudio()){
            speaker.SetOutputToWaveStream(sample);
            var request=new PromptBuilder();
            request.AppendBreak(TimeSpan.FromMilliseconds(900));
            request.AppendText("Fall free open YouTube tab in Brave");
            request.AppendBreak(TimeSpan.FromMilliseconds(2400));
            request.AppendText("stop listening");
            request.AppendBreak(TimeSpan.FromMilliseconds(1500));
            speaker.Speak(request);speaker.SetOutputToNull();sample.Position=0;
            StartVoice(sample);
            if(speech==null)throw new Exception(pad.Text);
            save("ready");
            var loop=new DispatcherFrame();
            int ticks=0;
            var timeout=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};
            bool match=false;
            timeout.Tick+=(s,a)=>{
                if(++ticks>500 || speech==null){loop.Continue=false;return;}
                if(!match && pad.Text.Contains("https://www.youtube.com/ in Brave")){
                    match=true;save("browser");
                }
            };
            timeout.Start();Dispatcher.PushFrame(loop);timeout.Stop();
            if(!match || speech!=null)throw new Exception("Desktop preview failed: "+pad.Text);
            Console.WriteLine("WPF recognized the Brave request and stopped. Browser launch suppressed.");
        }
        ChooseDesktop(false);
        using(var synth=new SpeechSynthesizer())
        using(var wav=new MemoryStream()){
            synth.SetOutputToWaveStream(wav);
            var prompt=new PromptBuilder();
            prompt.AppendText("Free fall type hello world");
            prompt.AppendBreak(TimeSpan.FromMilliseconds(2200));
            prompt.AppendText("Free fall stop listening");
            prompt.AppendBreak(TimeSpan.FromMilliseconds(1200));
            synth.Speak(prompt);
            synth.SetOutputToNull();
            wav.Position=0;
            StartVoice(wav);
            if(speech==null)throw new Exception(pad.Text);
            save("listening");
            bool captured=false;
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval=TimeSpan.FromSeconds(10) };
            timer.Tick+=(s,a)=>{frame.Continue=false;};
            timer.Start();
            pad.TextChanged+=(s,a)=>{
                if(pad.Text.ToLowerInvariant().Contains("hello")){
                    captured=true;
                    save("practice");
                }
            };
            Label("Status").LayoutUpdated+=(s,a)=>{if(speech==null)frame.Continue=false;};
            Dispatcher.PushFrame(frame);
            timer.Stop();
            if(!captured || speech!=null || !pad.Text.ToLowerInvariant().Contains("hello"))throw new Exception("Continuous voice test failed: "+pad.Text);
            save("off");
        }
        w.Close();
    }
    // Agent bar states with sample events. No agent process, screen access or model.
    void CheckAgent(string folder){
        Action<string> render=name=>{
            agentBar.UpdateLayout();
            var root=(FrameworkElement)agentBar.Content;
            var bmp=new RenderTargetBitmap((int)Math.Ceiling((root.ActualWidth*zoom/100+12)*2),(int)Math.Ceiling((root.ActualHeight*zoom/100+12)*2),192,192,PixelFormats.Pbgra32);
            bmp.Render(root);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create(Path.Combine(folder,name+".png")))png.Save(f);
        };
        OpenAgent();
        render("agent-allow");
        AgentSend("Too early");
        if(working)throw new Exception("A task started before the user allowed control.");
        Decide(true);
        render("agent-idle");
        expanded=true;ShowControls();render("agent-look");expanded=false;ShowControls();
        agentReady=true;
        expanded=true;Part<System.Windows.Controls.TextBox>("Box").Text="Book a table for four at 7:30 tonight, best rated Indian place";
        AgentSend(Part<System.Windows.Controls.TextBox>("Box").Text);
        foreach(var line in new[]{"Reading the page","Choosing Saffron Yard","Filling in guests and time"})AgentEvent("step",line);
        render("agent-steps");
        expanded=false;ShowControls();render("agent-working");
        solid=35;DressBar();render("agent-clear");solid=82;DressBar();
        AgentHeard("and that is the news tonight",.9f,true);
        if(step!="Filling in guests and time")throw new Exception("Background talk changed a running task.");
        AgentHeard("Make it five people",.9f,true);
        if(!step.Contains("five people"))throw new Exception("A spoken change was missed.");
        AgentEvent(new System.Collections.Generic.Dictionary<string,object>{{"e","approve"},{"text","Book Saffron Yard for 5 people tonight at 19:30 under Asha Rao, ₹650 per person."},{"detail","Click “Confirm booking” in Tablefind sample"}});
        AgentHeard("yes",.95f,true);
        if(asking!="approve")throw new Exception("A stray yes approved an action.");
        render("agent-approve");
        AgentHeard("Approve.",.95f,true);
        if(asking!="")throw new Exception("Spoken approval was missed.");
        AgentEvent(new System.Collections.Generic.Dictionary<string,object>{{"e","ask"},{"text","Please sign in to your account on this page."},{"handoff",true}});
        render("agent-handoff");
        Decide(true);
        AgentEvent("done","Booked Saffron Yard, rated 4.7, for 5 people tonight at 19:30 under Asha Rao. The reference is TF-4821.");
        render("agent-done");
        if(working || asking!="")throw new Exception("The agent bar did not finish cleanly.");
        AgentHeard("Find a hotel in Goa",.9f,true);AgentHeard("under four thousand rupees",.9f,true);
        if(working || spoken!="Find a hotel in Goa under four thousand rupees")throw new Exception("A pause split the request: "+spoken);
        AgentHeard("cancel",.9f,true);
        if(spoken!="" || working)throw new Exception("Cancel did not clear the words.");
        CloseAgent();
        Console.WriteLine("Agent bar states, consent and spoken approval passed.");
    }
    void CheckLive(string folder){
        Action<string> render=name=>{
            bar.UpdateLayout();
            var root=(FrameworkElement)bar.Content;
            var bmp=new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth*2),(int)Math.Ceiling(root.ActualHeight*2),192,192,PixelFormats.Pbgra32);
            bmp.Render(root);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create(Path.Combine(folder,name+".png")))png.Save(f);
        };
        using(var worker=new LiveSpeech(SpeechFolder))
        using(var speaker=new SpeechSynthesizer())
        using(var data=new PacedAudio()){
            speaker.SetOutputToAudioStream(data,Microphone.Pcm());
            var request=new PromptBuilder();
            foreach(var text in new[]{"Open Brave","Fall free open YouTube tab in Brave","Open a new tab in Brave","Freefall, open another one","Stop listening"}){
                request.AppendBreak(TimeSpan.FromMilliseconds(500));
                request.AppendText(text);
                request.AppendBreak(TimeSpan.FromMilliseconds(1350));
            }
            speaker.Speak(request);speaker.SetOutputToNull();data.Position=0;
            MicBar(true,true);
            testing=true;
            Transcript("Open Brave",1,true);
            if(directing || !pad.Text.Contains("Matched Open Brave"))throw new Exception("Test mic triggered an action or missed the command.");
            testing=false;
            Transcript("Freefall, what time is it?",.99f,true);
            if(busy || directing || !pad.Text.StartsWith("It's "))throw new Exception("Local clock question failed.");
            Transcript("It's a sunny afternoon.",.98f,true);
            if(directing || busy)throw new Exception("Unrelated speech launched a task");
            ShowCaption(new string('w',250),true);
            bar.UpdateLayout();
            if(bar.ActualHeight>110 || captionBox.ExtentHeight<=captionBox.ViewportHeight)throw new Exception("Long transcript did not scroll.");
            int finals=0,partials=0;
            var frame=new DispatcherFrame();
            Exception failure=null;
            var task=System.Threading.Tasks.Task.Run(()=>{
                try{
                    worker.Run(data,()=>{},(words,score,final)=>w.Dispatcher.Invoke(new Action(()=>{
                        Console.WriteLine((final?"Final ":"Partial ")+score+" "+words);
                        if(!final){
                            if(finals==3 && caption.Text=="Open a new tab in Brave." && pad.Text.Contains("New tab in Brave"))
                                render("new-tab");
                            partials++;
                            Transcript(words,score,false);
                            if(directing)throw new Exception("Partial words started a command");
                            if(finals==1 && words.Length>=14 && words.Length<31){Pulse(28);render("caption-partial");}
                            return;
                        }
                        if(finals==1 && pad.Text!="Preview   •   Open Brave")throw new Exception("Open Brave failed: "+pad.Text);
                        if(finals==2 && !pad.Text.Contains("youtube.com"))throw new Exception("Follow-up failed: "+pad.Text);
                        if(finals==3 || finals==4){
                            if(pad.Text!="Preview   •   New tab in Brave")throw new Exception("New tab failed: "+pad.Text);
                        }
                        Transcript(words,score,true);
                        if(finals==0){Pulse(26);render("brave-caption");}
                        if(finals==1){Pulse(26);render("caption");}
                        finals++;
                    })));
                }catch(Exception ex){failure=ex;}
                finally{w.Dispatcher.BeginInvoke(new Action(()=>frame.Continue=false));}
            });
            Dispatcher.PushFrame(frame);
            task.Wait();
            if(failure!=null)throw failure;
            if(finals!=5||partials==0||bar!=null)throw new Exception("Live session did not complete.");
            Console.WriteLine("Continuous local speech, captions, browser requests and stop passed.");
        }
    }
}
class Preview {
    [STAThread] public static int Main(string[] args){
        try{
            var ui=new Application();
            new Freefall().Capture(args[0]);
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
