using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Antcol {
internal static class Shell {
    [StructLayout(LayoutKind.Sequential)] internal struct Rect { public int Left,Top,Right,Bottom; }
    [StructLayout(LayoutKind.Sequential)] internal struct Paint {
        public IntPtr dc; public int erase; public Rect clip; public int restore,incUpdate;
        [MarshalAs(UnmanagedType.ByValArray,SizeConst=32)] public byte[] reserved;
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern IntPtr FindWindowEx(IntPtr parent,IntPtr last,string cn,string title);
    [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] internal static extern bool SetLayeredWindowAttributes(IntPtr h,uint key,byte alpha,uint flags);
    [DllImport("user32.dll")] internal static extern IntPtr SendMessageTimeout(IntPtr h,int m,IntPtr wp,IntPtr lp,uint flags,uint ms,out IntPtr res);
    [DllImport("user32.dll")] internal static extern bool ScreenToClient(IntPtr h, ref Point p);
    [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr h, out Rect r);
    [DllImport("user32.dll")] internal static extern IntPtr GetWindow(IntPtr h,int cmd);
    [DllImport("user32.dll")] internal static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32.dll")] internal static extern int GetWindowLong(IntPtr h,int attr);
    [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] internal static extern IntPtr BeginPaint(IntPtr h,out Paint p);
    [DllImport("user32.dll")] internal static extern bool EndPaint(IntPtr h,ref Paint p);
    [DllImport("user32.dll")] internal static extern bool InvalidateRect(IntPtr h,IntPtr rc,bool erase);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool AllowSetForegroundWindow(int processId);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern int RegisterWindowMessage(string message);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,StringBuilder sb,int n);
    [DllImport("user32.dll")] internal static extern bool DestroyIcon(IntPtr h);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int value,int sz);
    [DllImport("kernel32.dll")] static extern bool QueryUnbiasedInterruptTime(out long ticks);
    internal static double AwakeSeconds { get {long ticks;return QueryUnbiasedInterruptTime(out ticks)?ticks/1e7:Environment.TickCount/1000.0;} }
    internal static string Class(IntPtr h) { var s=new StringBuilder(160);GetClassName(h,s,160);return s.ToString(); }
    internal static IntPtr Child(IntPtr h,string name) {return FindWindowEx(h,IntPtr.Zero,name,null);}
    internal static IntPtr Progman {get{return Child(IntPtr.Zero,"Progman");}}
    internal static bool IsCovered(Rectangle area) {
        // Measure the actual union of opaque windows, including tiled windows.
        using(var free=new Region(area)) using(var matrix=new System.Drawing.Drawing2D.Matrix()){
            IntPtr h=IntPtr.Zero;
            for(int n=0;n<2048;n++){
                h=FindWindowEx(IntPtr.Zero,h,null,null);
                if(h==IntPtr.Zero || Class(h)=="Progman")break;
                if(!IsWindowVisible(h)||IsIconic(h)||(GetWindowLong(h,-20)&0x80020)!=0)continue;
                string name=Class(h);
                if(name=="WorkerW"||name=="Shell_TrayWnd"||name=="Shell_SecondaryTrayWnd")continue;
                int cloaked; if(DwmGetWindowAttribute(h,14,out cloaked,4)==0 && cloaked!=0)continue;
                Rect r; if(!GetWindowRect(h,out r))continue;
                if(r.Right-r.Left>16&&r.Bottom-r.Top>16)free.Exclude(Rectangle.FromLTRB(r.Left+1,r.Top+1,r.Right-1,r.Bottom-1));
            }
            double a=0;
            foreach(RectangleF r in free.GetRegionScans(matrix))a+=r.Width*r.Height;
            return a<area.Width*area.Height*.015;
        }
    }
}

// Created directly in the desktop host. No writes to the wallpaper setting, no input hooks.
internal sealed class DesktopSurface : NativeWindow, IDisposable {
    internal IntPtr Host,Icons,Backdrop;
    internal Rectangle Area;
    internal bool Raised;
    internal int Paints;
    internal Action<Graphics> Draw;
    internal string Status;
    public void Dispose(){ if(Handle!=IntPtr.Zero)DestroyHandle(); }
    internal bool Attached {
        get {return Handle!=IntPtr.Zero && Shell.IsWindow(Handle) && Shell.GetParent(Handle)==Host
           && Shell.IsWindow(Icons) && Shell.IsWindowVisible(Handle) && Area==Screen.PrimaryScreen.Bounds
           && (!Raised || (Shell.GetWindow(Handle,3)==Icons && Shell.IsWindowVisible(Backdrop)
               && Shell.FindWindowEx(Host,Handle,"WorkerW",null)==Backdrop));}
    }
    internal bool Attach(){
        Dispose();
        IntPtr prog=Shell.Progman;
        if(prog==IntPtr.Zero){ Status="Desktop unavailable";return false; }
        Raised=(Shell.GetWindowLong(prog,-20)&0x00200000)!=0;
        // A layered DefView can still paint the static wallpaper itself. Ask
        // Explorer to split the backdrop out before inserting our surface.
        if(!Raised || !Shell.IsWindowVisible(Shell.Child(prog,"WorkerW"))){
            IntPtr unused;
            if(!Raised)Shell.SendMessageTimeout(prog,0x052C,(IntPtr)0xD,IntPtr.Zero,2,500,out unused);
            Shell.SendMessageTimeout(prog,0x052C,(IntPtr)0xD,(IntPtr)1,2,500,out unused);
        }
        Icons=Shell.Child(prog,"SHELLDLL_DefView"); Host=Backdrop=IntPtr.Zero;
        if(Raised && Icons!=IntPtr.Zero){
            Backdrop=Shell.Child(prog,"WorkerW");
            if(Shell.IsWindowVisible(Backdrop) && (Shell.GetWindowLong(Icons,-20)&0x80000)!=0)Host=prog;
        }else {
            // Older Explorer creates a separate top-level wallpaper host.
            IntPtr parent=IntPtr.Zero;
            for(int i=0;i<2048;i++){
                parent=Shell.FindWindowEx(IntPtr.Zero,parent,null,null);
                if(parent==IntPtr.Zero)break;
                var iconView=Shell.Child(parent,"SHELLDLL_DefView");
                if(iconView==IntPtr.Zero)continue;
                Icons=iconView;
                if(parent!=prog || !Raised){
                    Raised=false;
                    var worker=Shell.FindWindowEx(IntPtr.Zero,parent,"WorkerW",null);
                    Shell.Rect wr;
                    if(worker!=IntPtr.Zero && Shell.GetWindowRect(worker,out wr) && wr.Right-wr.Left>=Screen.PrimaryScreen.Bounds.Width &&
                       Shell.IsWindowVisible(worker) && Shell.Child(worker,"SHELLDLL_DefView")==IntPtr.Zero) Host=worker;
                }
                break;
            }
        }
        if(Host==IntPtr.Zero||Icons==IntPtr.Zero){ Status="No safe layer behind the icons";return false;}
        Area=Screen.PrimaryScreen.Bounds;
        Point origin=Area.Location; Shell.ScreenToClient(Host,ref origin);
        CreateParams cp=new CreateParams{
            Caption="Antcol · Wallpaper", Parent=Host, Style=0x46000000,
            ExStyle=0x08000000|0x80|0x04|(Raised?0x80020:0), X=origin.X,Y=origin.Y,
            Width=Area.Width,Height=Area.Height};
        CreateHandle(cp);
        if((Raised&&!Shell.SetLayeredWindowAttributes(Handle,0,255,2)) ||
            !Shell.SetWindowPos(Handle,Raised?Icons:IntPtr.Zero,origin.X,origin.Y,Area.Width,Area.Height,0x50)){
            Status="Could not attach wallpaper";Dispose();return false;
        }
        if(!Attached){Status="Wallpaper layer unavailable";Dispose();return false;}
        Status=String.Format("Windows {0} · {1}×{2} · {3}",Shell.Class(Host),Area.Width,Area.Height,Raised?"layered":"child");
        Refresh();return true;
    }
    internal void Refresh(){ if(Handle!=IntPtr.Zero) Shell.InvalidateRect(Handle,IntPtr.Zero,false); }
    protected override void WndProc(ref Message m){
        switch(m.Msg){
            case 0x14: m.Result=(IntPtr)1;return;
            case 0x84: m.Result=(IntPtr)(-1);return;
            case 0x21: m.Result=(IntPtr)3;return;
            case 15:
                Shell.Paint ps; IntPtr dc=Shell.BeginPaint(m.HWnd,out ps);
                try{if(dc!=IntPtr.Zero && Draw!=null)using(var g=Graphics.FromHdc(dc)){Draw(g);Paints++;}}
                finally{Shell.EndPaint(m.HWnd,ref ps);}return;
            case 0x318:
                if(m.WParam!=IntPtr.Zero && Draw!=null)using(var g=Graphics.FromHdc(m.WParam)) Draw(g);return;
        }
        base.WndProc(ref m);
    }
}
}
