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
        w.Show();
        save("home");
        action="Adaptive";service=Codex;model.Text="default";Refresh();
        save("adaptive");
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
