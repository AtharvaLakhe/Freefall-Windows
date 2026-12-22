using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

// One-file installer for the current user. The app is inside, the large free parts are downloaded:
// Ollama from ollama.com, the agent model through Ollama and the voice model from Hugging Face.
// "Setup.exe /uninstall" removes Freefall. "Setup.exe /update FOLDER" replaces the app files and opens it again. "Setup.exe /check FOLDER" unpacks the app and exits, for the build.
class Setup {
    const string Model="qwen3.5:4b-mtp-q4_K_M", OllamaUrl="https://ollama.com/download/OllamaSetup.exe", Api="http://127.0.0.1:11434";
    const string UninstallKey=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Freefall", RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    static readonly string Local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static readonly string Home=Path.Combine(Local,"Programs","Freefall");
    static readonly string StartLink=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Freefall.lnk");
    static readonly string DesktopLink=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"Freefall.lnk");
    static Stream Resource(string name){return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);}

    sealed class Step { internal string Title,Size; internal TextBlock Note; internal ProgressBar Bar; internal System.Windows.Shapes.Ellipse Dot; }
    readonly Window w;
    readonly List<Step> steps=new List<Step>();
    bool working,done;
    CancellationTokenSource stop=new CancellationTokenSource();
    T Find<T>(string n) where T:class {return (T)w.FindName(n);}
    static Brush Paint(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}

    [STAThread] static int Main(string[] args){
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        try{
            if(args.Length==2 && args[0]=="/check"){
                try{Unpack(Path.GetFullPath(args[1]),p=>{});return 0;}
                catch(Exception ex){Console.Error.WriteLine(ex.Message);return 2;}
            }
            if(args.Length>0 && args[0]=="/uninstall")return Remove();
            var app=new Application();
            if(args.Length==2 && args[0]=="/update"){app.Run(new Setup(Path.GetFullPath(args[1])).w);return 0;}
            app.Run(new Setup().w);
            return 0;
        }catch(Exception ex){
            MessageBox.Show(ex.GetBaseException().Message,"Freefall setup");return 1;
        }
    }
    Setup(){
        using(var s=Resource("Setup.xaml"))w=(Window)XamlReader.Load(s);
        using(var s=Resource("logo.png")){
            var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=s;image.EndInit();
            Find<Image>("Logo").Source=image;w.Icon=image;
        }
        Add("Freefall","The app","56 MB, included");
        Add("Ollama","Runs the model on this PC",FindOllama()==null?"2.1 GB download":"Already installed");
        Add("Agent model","Sees the screen and decides each step","4.1 GB download");
        Add("Voice model","Turns speech into text, offline","0.7 GB download");
        Find<TextBlock>("Place").Text="Installs to "+Home;
        Find<Button>("Go").Click+=(o,e)=>{if(done)Launch();else Install();};
        Find<Button>("Leave").Click+=(o,e)=>w.Close();
        w.Closing+=(o,e)=>{
            if(working && MessageBox.Show(w,"Stop the installation? Finished downloads are kept, so you can carry on later.","Freefall setup",MessageBoxButton.YesNo)!=MessageBoxResult.Yes){e.Cancel=true;return;}
            stop.Cancel();
        };
    }
    // Update: same window, one step. Settings and models stay where they are.
    Setup(string folder):this(){
        while(steps.Count>1){steps.RemoveAt(1);Find<StackPanel>("Steps").Children.RemoveAt(1);}
        Find<StackPanel>("Choices").Visibility=Visibility.Collapsed;
        Find<Button>("Go").Visibility=Find<Button>("Leave").Visibility=Visibility.Hidden;
        Find<TextBlock>("Headline").Text="Updating Freefall";
        Find<TextBlock>("Line").Text="This takes a few seconds. Your settings and models are kept.";
        Find<TextBlock>("Place").Text="Updating "+folder;
        w.ContentRendered+=async(o,e)=>{
            try{
                await Task.Run(()=>{
                    // Only a folder that already holds Freefall is ever written to.
                    if(!File.Exists(Path.Combine(folder,"Freefall.exe")) || !File.Exists(Path.Combine(folder,"runtime","agent.py")))throw new IOException("Freefall was not found in "+folder+".");
                    Show(0,0,"Waiting for Freefall to close");
                    for(int i=0;Running(folder);i++){if(i>60)throw new IOException("Close Freefall, then update again.");Thread.Sleep(500);}
                    Unpack(folder,p=>Show(0,p,"Replacing files"));
                    if(String.Equals(folder.TrimEnd('\\'),Home,StringComparison.OrdinalIgnoreCase))Register(File.Exists(DesktopLink),StartsAtLogin());
                    Show(0,100,"Done");
                });
                Process.Start(new ProcessStartInfo(Path.Combine(folder,"Freefall.exe")){WorkingDirectory=folder});
                w.Close();
            }catch(Exception ex){
                Show(0,-1,"Not finished");
                Find<TextBlock>("Headline").Text="Freefall was not updated";
                Find<TextBlock>("Line").Text=ex.GetBaseException().Message;
                Find<Button>("Leave").Content="Close";Find<Button>("Leave").Visibility=Visibility.Visible;
            }
        };
    }
    static bool StartsAtLogin(){using(var run=Registry.CurrentUser.OpenSubKey(RunKey))return run!=null && run.GetValue("Freefall")!=null;}
    static bool Running(string folder){
        string root=folder.TrimEnd('\\')+"\\";
        foreach(var name in new[]{"Freefall","python","freefall-windows"})foreach(var p in Process.GetProcessesByName(name))using(p){
            try{if(p.MainModule.FileName.StartsWith(root,StringComparison.OrdinalIgnoreCase))return true;}
            catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}
        }
        return false;
    }
    void Add(string title,string what,string size){
        var row=new Grid{Margin=new Thickness(0,0,0,15)};
        row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(24)});
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        var dot=new System.Windows.Shapes.Ellipse{Width=8,Height=8,Fill=Paint("#557DBBF5"),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(1,7,0,0)};
        var text=new TextBlock{Foreground=Paint("#93A7C1")};
        text.Inlines.Add(new System.Windows.Documents.Run(title){Foreground=Paint("#EEF4FB"),FontWeight=FontWeights.SemiBold});
        text.Inlines.Add(new System.Windows.Documents.Run("   "+what));
        var note=new TextBlock{Text=size,Foreground=Paint("#93A7C1")};
        var bar=new ProgressBar{Height=3,Margin=new Thickness(0,7,0,0),Maximum=100,Background=Paint("#1FFFFFFF"),Foreground=Paint("#7DBBF5"),BorderThickness=new Thickness(0),Visibility=Visibility.Hidden};
        var middle=new StackPanel();middle.Children.Add(text);middle.Children.Add(bar);
        Grid.SetColumn(middle,1);Grid.SetColumn(note,2);
        row.Children.Add(dot);row.Children.Add(middle);row.Children.Add(note);
        Find<StackPanel>("Steps").Children.Add(row);
        steps.Add(new Step{Title=title,Size=size,Note=note,Bar=bar,Dot=dot});
    }
    void Show(int i,double percent,string note){
        w.Dispatcher.BeginInvoke(new Action(()=>{
            var s=steps[i];
            s.Bar.Visibility=percent>=0&&percent<100?Visibility.Visible:Visibility.Hidden;
            if(percent>=0)s.Bar.Value=percent;
            s.Dot.Fill=Paint(percent>=100?"#EEF4FB":"#7DBBF5");
            s.Note.Text=note;
        }));
    }
    async void Install(){
        var go=Find<Button>("Go");
        go.IsEnabled=false;working=true;stop=new CancellationTokenSource();
        bool desktop=Find<CheckBox>("Desktop").IsChecked==true,login=Find<CheckBox>("Login").IsChecked==true;
        Find<StackPanel>("Choices").Visibility=Visibility.Hidden;
        Find<TextBlock>("Headline").Text="Installing Freefall";
        Find<TextBlock>("Line").Text="You can keep using your PC. Large downloads can take a while.";
        int at=0;
        try{
            await Task.Run(()=>{
                Show(0,0,"Copying");
                Unpack(Home,p=>Show(0,p,"Copying"));
                Register(desktop,login);
                Show(0,100,"Done");
                at=1;stop.Token.ThrowIfCancellationRequested();
                GetOllama();
                Show(1,100,"Done");
                at=2;GetModel();
                Show(2,100,"Done");
                at=3;GetVoice();
                Show(3,100,"Done");
            });
            done=true;
            Find<TextBlock>("Headline").Text="Freefall is ready";
            Find<TextBlock>("Line").Text="Press Ctrl + Alt + Space in any app to call it.";
            go.Content="Open Freefall";Find<Button>("Leave").Content="Close";
        }catch(OperationCanceledException){
        }catch(Exception ex){
            Show(at,-1,"Not finished");
            Find<TextBlock>("Headline").Text=at==0?"Freefall was not installed":"Almost there";
            Find<TextBlock>("Line").Text=ex.GetBaseException().Message;
            go.Content="Try again";
        }finally{working=false;go.IsEnabled=true;}
    }
    void Launch(){Process.Start(new ProcessStartInfo(Path.Combine(Home,"Freefall.exe")){WorkingDirectory=Home});w.Close();}

    // ---- the app
    static void Unpack(string target,Action<double> progress){
        if(Running(target))throw new InvalidOperationException("Close Freefall, then try again.");
        Directory.CreateDirectory(target);
        string root=Path.GetFullPath(target).TrimEnd('\\')+"\\";
        using(var zip=new ZipArchive(Resource("app.zip"))){
            int n=0;
            foreach(var entry in zip.Entries){
                n++;
                if(entry.Name=="")continue;
                string path=Path.GetFullPath(Path.Combine(root,entry.FullName));
                if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new IOException("The installer is damaged. Download it again.");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using(var from=entry.Open())using(var to=File.Create(path))from.CopyTo(to);
                if(n%50==0)progress(100.0*n/zip.Entries.Count);
            }
        }
    }
    static void Register(bool desktop,bool login){
        string exe=Path.Combine(Home,"Freefall.exe"),self=Path.Combine(Home,"Uninstall Freefall.exe");
        string me=Assembly.GetExecutingAssembly().Location;
        if(!String.Equals(me,self,StringComparison.OrdinalIgnoreCase))File.Copy(me,self,true);
        Link(StartLink,exe);
        if(desktop)Link(DesktopLink,exe);
        using(var run=Registry.CurrentUser.CreateSubKey(RunKey)){
            if(login)run.SetValue("Freefall","\""+exe+"\"");else run.DeleteValue("Freefall",false);
        }
        using(var key=Registry.CurrentUser.CreateSubKey(UninstallKey)){
            key.SetValue("DisplayName","Freefall");
            key.SetValue("DisplayVersion",Assembly.GetExecutingAssembly().GetName().Version.ToString(3));
            key.SetValue("Publisher","Freefall contributors");
            key.SetValue("DisplayIcon",exe);
            key.SetValue("InstallLocation",Home);
            key.SetValue("URLInfoAbout","https://github.com/AtharvaLakhe/Freefall-Windows");
            key.SetValue("UninstallString","\""+self+"\" /uninstall");
            key.SetValue("EstimatedSize",900000,RegistryValueKind.DWord);
            key.SetValue("NoModify",1,RegistryValueKind.DWord);key.SetValue("NoRepair",1,RegistryValueKind.DWord);
        }
    }
    static void Link(string path,string target){
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=shell.CreateShortcut(path);
        link.TargetPath=target;link.WorkingDirectory=Home;link.Description="A free, private agent that uses your PC for you";
        link.Save();
    }
    static int Remove(){
        // Only the fixed install folder is ever removed, and only if it really holds Freefall.
        if(!File.Exists(Path.Combine(Home,"Freefall.exe")) || !File.Exists(Path.Combine(Home,"runtime","agent.py"))){
            MessageBox.Show("Freefall is not installed in "+Home+".","Freefall");return 1;
        }
        if(MessageBox.Show("Remove Freefall from this PC?\n\nOllama and its model stay installed. Remove them in Windows Settings if you no longer need them.","Remove Freefall",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return 1;
        if(Process.GetProcessesByName("Freefall").Any()){MessageBox.Show("Close Freefall first, then try again.","Freefall");return 1;}
        foreach(var link in new[]{StartLink,DesktopLink})if(File.Exists(link))File.Delete(link);
        using(var run=Registry.CurrentUser.CreateSubKey(RunKey))run.DeleteValue("Freefall",false);
        Registry.CurrentUser.DeleteSubKeyTree(UninstallKey,false);
        Directory.Delete(Path.Combine(Home,"runtime"),true);
        string self=Assembly.GetExecutingAssembly().Location;
        foreach(var file in Directory.GetFiles(Home))if(!String.Equals(file,self,StringComparison.OrdinalIgnoreCase))File.Delete(file);
        MessageBox.Show("Freefall was removed.","Freefall");
        // This program cannot delete itself while it runs, so a helper finishes a moment later.
        Process.Start(new ProcessStartInfo("cmd.exe","/c timeout /t 2 /nobreak >nul & del \""+Path.Combine(Home,"Uninstall Freefall.exe")+"\" & rmdir \""+Home+"\""){CreateNoWindow=true,UseShellExecute=false,WorkingDirectory=Path.GetTempPath()});
        return 0;
    }

    // ---- Ollama
    static string FindOllama(){
        return new[]{Path.Combine(Local,"Programs","Ollama","ollama.exe"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Ollama","ollama.exe")}.FirstOrDefault(File.Exists);
    }
    void GetOllama(){
        if(FindOllama()==null){
            string file=Path.Combine(Path.GetTempPath(),"Freefall-OllamaSetup.exe");
            Download(OllamaUrl,file,1);
            Show(1,99,"Checking");
            // Run it only if Windows trusts the signature and it is Ollama's.
            if(!Signed(file)){File.Delete(file);throw new IOException("The Ollama download could not be verified. Install it from ollama.com, then try again.");}
            Show(1,99,"Installing");
            using(var p=Process.Start(new ProcessStartInfo(file,"/VERYSILENT /NORESTART /SUPPRESSMSGBOXES"){UseShellExecute=false})){
                while(!p.WaitForExit(500))stop.Token.ThrowIfCancellationRequested();
            }
            File.Delete(file);
        }
        string exe=FindOllama();
        if(exe==null)throw new IOException("Ollama did not install. Get it from ollama.com, then try again.");
        for(int i=0;i<60;i++){
            if(Alive())return;
            if(i==4)Process.Start(new ProcessStartInfo(exe,"serve"){UseShellExecute=false,CreateNoWindow=true});
            stop.Token.WaitHandle.WaitOne(500);stop.Token.ThrowIfCancellationRequested();
        }
        throw new IOException("Ollama did not start. Open it from the Start menu, then try again.");
    }
    static bool Signed(string file){
        var ask=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
            "-NoProfile -NonInteractive -Command \"$s=Get-AuthenticodeSignature -LiteralPath $env:FREEFALL_FILE; if($s.Status -eq 'Valid'){$s.SignerCertificate.Subject}\""){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true};
        ask.EnvironmentVariables["FREEFALL_FILE"]=file;
        using(var p=Process.Start(ask)){
            string who=p.StandardOutput.ReadToEnd();p.WaitForExit();
            return who.IndexOf("O=Ollama",StringComparison.OrdinalIgnoreCase)>=0 || who.IndexOf("CN=Ollama",StringComparison.OrdinalIgnoreCase)>=0;
        }
    }
    static bool Alive(){
        try{using(var r=(HttpWebResponse)Local1("/api/version").GetResponse())return r.StatusCode==HttpStatusCode.OK;}catch(WebException){return false;}
    }
    static HttpWebRequest Local1(string path){var r=(HttpWebRequest)WebRequest.Create(Api+path);r.Proxy=null;r.Timeout=4000;return r;}
    void GetModel(){
        Show(2,0,"Starting");
        for(int attempt=0;;attempt++){
            try{
                var ask=Local1("/api/pull");ask.Method="POST";ask.ContentType="application/json";ask.Timeout=60000;ask.ReadWriteTimeout=Timeout.Infinite;
                var body=Encoding.UTF8.GetBytes("{\"model\":\""+Model+"\"}");
                using(var s=ask.GetRequestStream())s.Write(body,0,body.Length);
                using(stop.Token.Register(ask.Abort))
                using(var reader=new StreamReader(ask.GetResponse().GetResponseStream())){
                    var json=new JavaScriptSerializer();
                    string line;bool ok=false;
                    while((line=reader.ReadLine())!=null){
                        var d=json.Deserialize<Dictionary<string,object>>(line);
                        if(d.ContainsKey("error"))throw new IOException("Model download failed. "+d["error"]);
                        if(d.ContainsKey("total")&&d.ContainsKey("completed"))Progress(2,Convert.ToDouble(d["completed"]),Convert.ToDouble(d["total"]));
                        if(d.ContainsKey("status")&&d["status"].ToString()=="success")ok=true;
                    }
                    if(ok)return;
                    throw new IOException("The model download stopped early.");
                }
            }catch(Exception ex){
                stop.Token.ThrowIfCancellationRequested();
                if(attempt>=5 || !(ex is IOException||ex is WebException))throw;
                stop.Token.WaitHandle.WaitOne(2000*(attempt+1));   // Ollama carries on where it left off
            }
        }
    }
    void GetVoice(){
        Show(3,0,"Starting");
        string runtime=Path.Combine(Home,"runtime");
        var info=new ProcessStartInfo(Path.Combine(runtime,"python.exe"),"-I -X utf8 speech.py --download"){WorkingDirectory=runtime,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,StandardOutputEncoding=Encoding.UTF8};
        using(var p=Process.Start(info))
        using(stop.Token.Register(()=>{try{p.Kill();}catch(InvalidOperationException){}})){
            var json=new JavaScriptSerializer();
            string line,error="The voice model did not download. Check your connection and try again.";bool ok=false;
            while((line=p.StandardOutput.ReadLine())!=null){
                var d=json.Deserialize<Dictionary<string,object>>(line);
                if(d.ContainsKey("loading"))Progress(3,Convert.ToDouble(d["loading"])*Convert.ToDouble(d["size"])/100,Convert.ToDouble(d["size"]));
                if(d.ContainsKey("error"))error=d["error"].ToString();
                if(d.ContainsKey("ready"))ok=true;
            }
            stop.Token.ThrowIfCancellationRequested();
            if(!ok)throw new IOException(error);
        }
    }
    double shown=-1;
    void Progress(int i,double have,double total){
        double percent=total>0?Math.Min(99,100*have/total):0;
        if(Math.Abs(percent-shown)<.2)return;
        shown=percent;
        Show(i,percent,(have/1e9).ToString("0.0")+" of "+(total/1e9).ToString("0.0")+" GB");
    }
    void Download(string url,string file,int step){
        string part=file+".part";
        for(int attempt=0;;attempt++){
            try{
                long have=File.Exists(part)?new FileInfo(part).Length:0;
                var ask=(HttpWebRequest)WebRequest.Create(url);ask.UserAgent="Freefall-Setup";ask.Timeout=30000;ask.ReadWriteTimeout=60000;
                if(have>0)ask.AddRange(have);
                using(stop.Token.Register(ask.Abort))
                using(var r=(HttpWebResponse)ask.GetResponse()){
                    bool resume=r.StatusCode==HttpStatusCode.PartialContent;
                    if(!resume)have=0;
                    long total=have+r.ContentLength;
                    using(var from=r.GetResponseStream())using(var to=new FileStream(part,resume?FileMode.Append:FileMode.Create)){
                        var block=new byte[1<<17];int n;
                        while((n=from.Read(block,0,block.Length))>0){to.Write(block,0,n);have+=n;Progress(step,have,total);}
                    }
                    if(r.ContentLength>0 && have<total)throw new IOException("The connection dropped.");
                }
                if(File.Exists(file))File.Delete(file);
                File.Move(part,file);
                return;
            }catch(Exception ex){
                stop.Token.ThrowIfCancellationRequested();
                if(attempt>=5 || !(ex is IOException||ex is WebException))throw;
                stop.Token.WaitHandle.WaitOne(2000*(attempt+1));
            }
        }
    }
}
