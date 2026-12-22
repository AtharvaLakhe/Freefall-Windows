using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

// Looks for a newer release on GitHub, once per start. Nothing is downloaded or installed until the user clicks.
partial class Freefall {
    const string LatestRelease="https://api.github.com/repos/AtharvaLakhe/Freefall-Windows/releases/latest";
    static readonly string NoUpdates=Path.Combine(Base,"no-updates.txt");
    static readonly Version Mine=Assembly.GetExecutingAssembly().GetName().Version;
    string updateVersion="",updateUrl="",updateHash="";
    bool updating;
    void InitUpdate(){
        Label("Version").Text="Version "+Mine.ToString(3);
        var auto=Find<CheckBox>("AutoUpdate");
        auto.IsChecked=!File.Exists(NoUpdates);
        auto.Click+=(o,e)=>{
            try{if(auto.IsChecked==true)File.Delete(NoUpdates);else File.WriteAllText(NoUpdates,"");}catch(IOException){}catch(UnauthorizedAccessException){}
        };
        Btn("CheckUpdate").Click+=(o,e)=>LookForUpdate(true);
        Btn("Update").Click+=(o,e)=>InstallUpdate();
        w.ContentRendered+=(o,e)=>{if(!agentPreview && auto.IsChecked==true)LookForUpdate(false);};
    }
    // The newer version, its installer and its checksum, or null when this is the newest.
    static string[] FindUpdate(string json,Version mine){
        var release=new JavaScriptSerializer{MaxJsonLength=8000000}.Deserialize<Dictionary<string,object>>(json);
        Version latest;
        if(!Version.TryParse(release["tag_name"].ToString().TrimStart('v','V'),out latest) || latest<=new Version(mine.Major,mine.Minor,Math.Max(0,mine.Build)))return null;
        foreach(var item in (System.Collections.IEnumerable)release["assets"]){
            var asset=(Dictionary<string,object>)item;
            string url=asset["browser_download_url"].ToString(),digest=asset.ContainsKey("digest")&&asset["digest"]!=null?asset["digest"].ToString():"";
            // Only this project's own installer, and only with the checksum GitHub recorded at upload.
            if(asset["name"].ToString()=="Freefall-Setup.exe" && url.StartsWith("https://github.com/AtharvaLakhe/Freefall-Windows/releases/download/",StringComparison.Ordinal) && digest.StartsWith("sha256:"))
                return new[]{latest.ToString(),url,digest.Substring(7).ToLowerInvariant()};
        }
        return null;
    }
    async void LookForUpdate(bool asked){
        if(updating)return;
        if(asked)Label("Version").Text="Checking…";
        string note="Version "+Mine.ToString(3);
        try{
            var found=await Task.Run(()=>{
                ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
                using(var web=new WebClient()){web.Headers["User-Agent"]="Freefall";web.Headers["Accept"]="application/vnd.github+json";return FindUpdate(web.DownloadString(LatestRelease),Mine);}
            });
            if(closing)return;
            if(found!=null){
                updateVersion=found[0];updateUrl=found[1];updateHash=found[2];
                Btn("Update").Content="Update to "+updateVersion;Btn("Update").Visibility=Visibility.Visible;
                note+=". "+updateVersion+" is available.";
            }else if(asked)note+=". You have the newest version.";
        }catch(WebException ex){
            var answer=ex.Response as HttpWebResponse;
            if(asked)note+=answer!=null&&answer.StatusCode==HttpStatusCode.NotFound?". You have the newest version.":". Could not reach GitHub. Try again later.";
        }catch(Exception){if(asked)note+=". The update check failed. Try again later.";}
        if(!closing)Label("Version").Text=note;
    }
    async void InstallUpdate(){
        if(updating || updateUrl=="")return;
        if(working || busy){pad.Text="Finish or stop the current task, then update.";return;}
        updating=true;
        var button=Btn("Update");button.IsEnabled=false;
        string file=Path.Combine(Path.GetTempPath(),"Freefall-Setup-"+updateVersion+".exe");
        try{
            using(var web=new WebClient()){
                web.Headers["User-Agent"]="Freefall";
                web.DownloadProgressChanged+=(o,e)=>button.Content="Downloading "+e.ProgressPercentage+"%";
                await web.DownloadFileTaskAsync(new Uri(updateUrl),file);
            }
            button.Content="Checking";
            string hash=await Task.Run(()=>{using(var s=File.OpenRead(file))using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(s)).Replace("-","").ToLowerInvariant();});
            if(hash!=updateHash){File.Delete(file);throw new IOException("The download did not match the release. Nothing was changed.");}
            // The installer waits for this window to close, replaces the app files and opens it again.
            Process.Start(new ProcessStartInfo(file,"/update \""+Base.TrimEnd('\\')+"\""){UseShellExecute=false});
            w.Close();
        }catch(Exception ex){
            updating=false;button.IsEnabled=true;button.Content="Update to "+updateVersion;
            pad.Text="The update did not finish. "+ex.GetBaseException().Message;
        }
    }
}
