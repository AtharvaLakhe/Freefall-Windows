using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Speech.Synthesis;
using System.Speech.Recognition;
using System.Windows.Threading;

partial class Freefall {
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
    [STAThread] public static void Main(string[] args){
        var ui=new Application();
        new Freefall().Capture(args[0]);
    }
}
