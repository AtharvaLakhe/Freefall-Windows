using System;
using System.IO;
using System.Threading;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Speech.AudioFormat;
using System.Windows.Controls;
using System.Windows.Threading;

// Read one explicitly selected WinMM device as 16 kHz PCM. No recordings on disk.
abstract class LivePcm : Stream {
    public override bool CanRead{get{return true;}}
    public override bool CanWrite{get{return false;}}
    public override bool CanSeek{get{return false;}}
    public override long Length{get{return long.MaxValue;}}
    public override void Flush(){}
    public override long Seek(long pos,SeekOrigin from){
        // SAPI asks for the current position before reading a live stream.
        if(pos==0 && from==SeekOrigin.Current)return Position;
        throw new NotSupportedException();
    }
    public override void SetLength(long length){throw new NotSupportedException();}
    public override void Write(byte[] data,int offset,int length){throw new NotSupportedException();}
}

sealed class Microphone : LivePcm {
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Caps {
        public ushort manufacturer, product;
        public uint version;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string name;
        public uint formats;
        public ushort channels,reserved;
    }
    [StructLayout(LayoutKind.Sequential,Pack=2)]
    struct Format {
        public ushort tag,channels;
        public uint frequency,bytes;
        public ushort align,bits,extra;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Header {
        public IntPtr data;
        public uint length,recorded;
        public UIntPtr user;
        public uint flags,loops;
        public IntPtr next,reserved;
    }
    [DllImport("winmm.dll")] static extern uint waveInGetNumDevs();
    [DllImport("winmm.dll")] static extern uint waveInGetDevCapsW(UIntPtr id,out Caps caps,int size);
    [DllImport("winmm.dll")] static extern uint waveInOpen(out IntPtr device,uint id,ref Format format,IntPtr callback,IntPtr instance,uint flags);
    [DllImport("winmm.dll")] static extern uint waveInPrepareHeader(IntPtr device,IntPtr header,int size);
    [DllImport("winmm.dll")] static extern uint waveInAddBuffer(IntPtr device,IntPtr header,int size);
    [DllImport("winmm.dll")] static extern uint waveInStart(IntPtr device);
    [DllImport("winmm.dll")] static extern uint waveInReset(IntPtr device);
    [DllImport("winmm.dll")] static extern uint waveInUnprepareHeader(IntPtr device,IntPtr header,int size);
    [DllImport("winmm.dll")] static extern uint waveInClose(IntPtr device);
    [DllImport("winmm.dll",CharSet=CharSet.Unicode)] static extern uint waveInGetErrorTextW(uint error,StringBuilder message,int count);
    internal static Dictionary<string,uint> Devices(){
        var result=new Dictionary<string,uint>();
        for(uint i=0;i<waveInGetNumDevs();i++){
            Caps caps;
            if(waveInGetDevCapsW((UIntPtr)i,out caps,Marshal.SizeOf(typeof(Caps)))!=0)continue;
            var name=caps.name;
            if(result.ContainsKey(name))name+=" #"+(i+1);
            result.Add(name,i);
        }
        return result;
    }
    internal static SpeechAudioFormatInfo Pcm(){
        return new SpeechAudioFormatInfo(16000,AudioBitsPerSample.Sixteen,AudioChannel.Mono);
    }
    const int Chunk=1600;
    static readonly int Size=Marshal.SizeOf(typeof(Header));
    readonly object gate=new object();
    readonly AutoResetEvent ready=new AutoResetEvent(false);
    readonly List<IntPtr> headers=new List<IntPtr>();
    IntPtr handle;
    int disposed;
    bool done{get{return Volatile.Read(ref disposed)!=0;}}
    int slot,offset,peak;
    long position;
    long silentUntil;
    internal void SuppressPlayback(bool active){
        Interlocked.Exchange(ref silentUntil,active?Int64.MaxValue:DateTime.UtcNow.AddMilliseconds(450).Ticks);
    }
    internal volatile string Error;
    internal int TakePeak(){return Interlocked.Exchange(ref peak,0);}
    static void Check(uint code){
        if(code==0)return;
        var msg=new StringBuilder(256);
        waveInGetErrorTextW(code,msg,256);
        throw new IOException("Microphone "+code+" • "+msg.ToString());
    }
    internal Microphone(string name,bool probe=false){
        uint id;
        if(name=="Windows default")id=UInt32.MaxValue;
        else if(!Devices().TryGetValue(name,out id))throw new IOException("Reconnect the selected microphone or select another input.");
        var f=new Format{tag=1,channels=1,frequency=16000,bytes=32000,align=2,bits=16};
        if(probe){
            Check(waveInOpen(out handle,id,ref f,IntPtr.Zero,IntPtr.Zero,1));
            handle=IntPtr.Zero;return;
        }
        try{
            Check(waveInOpen(out handle,id,ref f,ready.SafeWaitHandle.DangerousGetHandle(),IntPtr.Zero,0x50000));
            for(int i=0;i<24;i++){
                var p=Marshal.AllocHGlobal(Size+Chunk);
                Marshal.StructureToPtr(new Header{data=IntPtr.Add(p,Size),length=Chunk},p,false);
                headers.Add(p);
                Check(waveInPrepareHeader(handle,p,Size));
                Check(waveInAddBuffer(handle,p,Size));
            }
            Check(waveInStart(handle));
        }catch{Dispose();throw;}
    }
    public override int Read(byte[] data,int start,int count){
        int total=0;
        lock(gate){
            while(!done && total<count){
                var p=headers[slot];
                var h=(Header)Marshal.PtrToStructure(p,typeof(Header));
                if((h.flags&1)==0){
                    if(!ready.WaitOne(6000)){Error="No audio packets. Reconnect the microphone and restart listening.";break;}
                    continue;
                }
                if(h.recorded==0 || h.recorded>Chunk){Error="Microphone disconnected. Select a working input.";break;}
                int n=Math.Min(count-total,(int)h.recorded-offset);
                if(DateTime.UtcNow.Ticks<Interlocked.Read(ref silentUntil))Array.Clear(data,start+total,n);
                else Marshal.Copy(IntPtr.Add(h.data,offset),data,start+total,n);
                int level=0;
                for(int i=start+total;i<start+total+n-1;i+=2)
                    level=Math.Max(level,Math.Abs((int)BitConverter.ToInt16(data,i)));
                if(level>peak)Interlocked.Exchange(ref peak,level);
                total+=n;offset+=n;Interlocked.Add(ref position,n);
                if(offset==h.recorded){
                    if(waveInAddBuffer(handle,p,Size)!=0){Error="Microphone stopped. Select another input.";break;}
                    slot=(slot+1)%headers.Count;offset=0;
                }
            }
        }
        return total;
    }
    protected override void Dispose(bool disposing){
        if(disposing && Interlocked.Exchange(ref disposed,1)==0){
            ready.Set();
            lock(gate){
                if(handle!=IntPtr.Zero){
                    waveInReset(handle);
                    foreach(var p in headers){
                        if(waveInUnprepareHeader(handle,p,Size)==0)Marshal.FreeHGlobal(p);
                    }
                    waveInClose(handle);handle=IntPtr.Zero;
                }
                ready.Dispose();
            }
        }
        base.Dispose(disposing);
    }
    public override bool CanRead{get{return !done;}}
    public override long Position{get{return Interlocked.Read(ref position);}set{throw new NotSupportedException();}}
}

partial class Freefall {
    Microphone input;
    string microphone;
    DispatcherTimer meter;
    static readonly string MicFile=Path.Combine(Base,"microphone.txt");
    const string DefaultMic="Windows default";
    void InitMic(){
        microphone=DefaultMic;
        try{if(File.Exists(MicFile))microphone=File.ReadAllText(MicFile).Trim();}catch(IOException){}catch(UnauthorizedAccessException){}
        var mic=Btn("Microphone");
        Action update=()=>{
            string shown=microphone;
            if(shown.Length==31&&shown.Contains("(")&&!shown.EndsWith(")"))shown=shown.Substring(0,28)+"…";
            mic.Content=shown;mic.ToolTip=microphone;
        };
        update();
        mic.Click+=(o,e)=>Menu(mic,new[]{DefaultMic}.Concat(Microphone.Devices().Keys),name=>{
            microphone=name;update();
            try{File.WriteAllText(MicFile,name);}catch(IOException){}catch(UnauthorizedAccessException){}
            Label("Signal").Text="Ready";
        });
    }
    void StartMeter(){
        var level=Find<ProgressBar>("Level");
        var signal=Label("Signal");
        var last=DateTime.UtcNow;
        meter=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
        meter.Tick+=(o,e)=>{
            if(!ListeningNow)return;
            if(input!=null&&input.Error!=null){string error=input.Error;Stop();Cancel();pad.Text=error;return;}
            int value=input!=null?(int)(100*Math.Sqrt(input.TakePeak()/32768.0)):speech.AudioLevel;
            level.Value=Math.Max(value,level.Value*.68);
            Pulse((int)level.Value);
            if(value>=4)last=DateTime.UtcNow;
            if(AgentVoice && !working && spoken=="" && !holding){
                double quiet=(DateTime.UtcNow-heardAt).TotalSeconds;
                if((DateTime.UtcNow-last).TotalSeconds>4)Part<System.Windows.Controls.TextBlock>("Prompt").Text="No sound. Check the microphone in Settings.";
                if(quiet>20){Stop();return;}
            }
            signal.Text=value>=4?"Audio in":(DateTime.UtcNow-last).TotalSeconds>5?"Check mic":"Quiet";
        };
        meter.Start();
    }
    void CloseMic(){
        if(meter!=null){meter.Stop();meter=null;}
        if(input!=null){input.Dispose();input=null;}
        Find<ProgressBar>("Level").Value=0;
        Label("Signal").Text="Mic off";
        Find<System.Windows.Shapes.Ellipse>("Glow").Opacity=.55;
    }
}
