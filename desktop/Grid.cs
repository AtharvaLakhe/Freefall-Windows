using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Windows.Threading;

partial class Freefall {
    static readonly string[] numbers={"one","two","three","four","five","six","seven","eight","nine"};
    internal static Rect Cell(Rect box,int index){
        double width=box.Width/3,height=box.Height/3;
        return new Rect(box.X+(index%3)*width,box.Y+(index/3)*height,width,height);
    }
    Window gridWindow;
    Rect gridArea,initialBounds;
    IntPtr gridTarget;
    DispatcherTimer gridTimer;
    [StructLayout(LayoutKind.Sequential)] struct Bounds {public int Left,Top,Right,Bottom;}
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Bounds b);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd,int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hwnd,int index,int value);
    static Rect WindowBounds(IntPtr hwnd){
        Bounds b;
        if(!GetWindowRect(hwnd,out b))return Rect.Empty;
        var screen=System.Windows.Forms.SystemInformation.VirtualScreen;
        return Rect.Intersect(new Rect(new Point(b.Left,b.Top),new Point(b.Right,b.Bottom)),
            new Rect(screen.Left,screen.Top,screen.Width,screen.Height));
    }
    void HideGrid(){
        if(gridTimer!=null){gridTimer.Stop();gridTimer=null;}
        if(gridWindow!=null){gridWindow.Close();gridWindow=null;}
        if(pending=="click here")pending="";
    }
    void DrawGrid(){
        if(gridWindow==null){
            var canvas=new Grid{IsHitTestVisible=false};
            for(int n=0;n<3;n++){
                canvas.ColumnDefinitions.Add(new ColumnDefinition());
                canvas.RowDefinitions.Add(new RowDefinition());
            }
            for(int n=0;n<9;n++){
                var tag=new Border{Background=Brushes.MidnightBlue,CornerRadius=new CornerRadius(5),
                    Padding=new Thickness(3,0,3,0),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
                    Child=new TextBlock{Text=(n+1).ToString(),Foreground=Brushes.White,FontSize=14,FontWeight=FontWeights.Bold}};
                var box=new Border{BorderBrush=Brushes.DeepSkyBlue,BorderThickness=new Thickness(1),Child=tag,ClipToBounds=true};
                Grid.SetColumn(box,n%3);Grid.SetRow(box,n/3);canvas.Children.Add(box);
            }
            gridWindow=new Window{ShowActivated=false,ShowInTaskbar=false,WindowStyle=WindowStyle.None,
                AllowsTransparency=true,Topmost=true,Background=Brushes.Transparent,Content=canvas,
                ResizeMode=ResizeMode.NoResize,Width=1,Height=1};
            var handle=new WindowInteropHelper(gridWindow).EnsureHandle();
            SetWindowLong(handle,-20,GetWindowLong(handle,-20)|0x08000020);
            gridWindow.Show();
            gridTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};
            gridTimer.Tick+=(o,e)=>{
                if(Desktop.GetForegroundWindow()!=gridTarget||WindowBounds(gridTarget)!=initialBounds){
                    HideGrid();Report("Window changed. Say “show grid” again.");
                }
            };
            gridTimer.Start();
        }
        var panel=(Grid)gridWindow.Content;
        bool last=gridArea.Width<54||gridArea.Height<54;
        for(int i=0;i<9;i++){
            var tile=(Border)panel.Children[i];
            tile.BorderBrush=last?Brushes.Transparent:Brushes.DeepSkyBlue;
            tile.BorderThickness=new Thickness(last?0:1);
            tile.Child.Visibility=last?Visibility.Hidden:Visibility.Visible;
            tile.Background=last&&i==4?Brushes.DeepSkyBlue:Brushes.Transparent;
        }
        if(!SetWindowPos(new WindowInteropHelper(gridWindow).Handle,new IntPtr(-1),(int)Math.Round(gridArea.X),
            (int)Math.Round(gridArea.Y),(int)Math.Round(gridArea.Width),(int)Math.Round(gridArea.Height),0x10)){
            HideGrid();throw new InvalidOperationException("Could not display grid.");
        }
        Report(last?"Say “click here” for the blue spot or “hide grid”.":"Say “grid five” for the middle, “click here” or “hide grid”.");
    }
    bool GridCommand(string key,IntPtr hwnd,bool confirmed){
        if(key=="hide grid"||key=="cancel action"){HideGrid();Report("Canceled.");return true;}
        if(key=="show grid"){
            HideGrid();
            using(Desktop.Target(hwnd)){}
            gridTarget=hwnd;
            gridArea=initialBounds=WindowBounds(hwnd);
            if(gridArea.IsEmpty||gridArea.Width<30||gridArea.Height<30)throw new InvalidOperationException("No visible window.");
            DrawGrid();return true;
        }
        int cell=key.StartsWith("grid ")?Array.IndexOf(numbers,key.Substring(5)):-1;
        if(cell<0&&key!="click here"){HideGrid();return false;}
        if(gridWindow==null||hwnd!=gridTarget||WindowBounds(hwnd)!=initialBounds){
            HideGrid();Report("Say “show grid” first.");return true;
        }
        if(cell>=0){
            if(gridArea.Width<54||gridArea.Height<54){Report("Smallest grid. Say “click here” or “show grid” to restart.");return true;}
            gridArea=Cell(gridArea,cell);DrawGrid();return true;
        }
        if(!confirmed)return false;
        HideGrid();
        Desktop.ClickPoint(hwnd,(int)gridArea.X+(int)gridArea.Width/2,(int)gridArea.Y+(int)gridArea.Height/2);
        Report("Clicked the center of the grid.");return true;
    }
}
