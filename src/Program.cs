using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
namespace Antcol {
internal static class Program {
    // A launch from Start can transfer its foreground permission to the
    // existing copy. Never grant that permission to another executable.
    static void OpenExisting(EventWaitHandle show){
        using(var self=Process.GetCurrentProcess()){
            foreach(var other in Process.GetProcessesByName(self.ProcessName))using(other){
                try{
                    if(other.Id!=self.Id&&other.SessionId==self.SessionId&&
                       String.Equals(other.MainModule.FileName,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))
                        Shell.AllowSetForegroundWindow(other.Id);
                }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
            }
        }
        show.Set();
    }
    [STAThread] static int Main(string[] args){
        bool quit=Array.IndexOf(args,"--exit")>=0;
        bool open=Array.IndexOf(args,"--background")<0||Array.IndexOf(args,"--open")>=0;
        bool first;
        using(var mutex=new Mutex(true,@"Local\Antcol.Desktop.v1",out first))
        using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\Antcol.Open.v1"))
        using(var exit=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\Antcol.Exit.v1")){
            if(!first){if(quit)exit.Set();else if(open)OpenExisting(show);return 0;}
            if(quit)return 0;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Thread.CurrentThread.CurrentUICulture=System.Globalization.CultureInfo.GetCultureInfo("en-US");
            string directory=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Antcol");
            try{
                using(var app=new DesktopApp(new Storage(directory),show,exit)){
                    if(open)show.Set();
                    Application.Run(app);
                }
            }catch(Exception e){
                MessageBox.Show("Antcol could not run. "+e.GetType().Name,"Antcol",MessageBoxButtons.OK,MessageBoxIcon.Error);
                return 1;
            }
        }
        return 0;
    }
}

internal sealed class DesktopApp : ApplicationContext {
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    readonly Storage storage;
    readonly EventWaitHandle show,exit;
    readonly NotifyIcon tray=new NotifyIcon();
    readonly ContextMenuStrip menu=new ContextMenuStrip();
    readonly ToolStripMenuItem pause,wallpaper;
    internal Colony World {get;private set;}
    internal readonly Scene View=new Scene();
    internal readonly DesktopSurface Wall=new DesktopSurface();
    internal readonly WeatherService Weather;
    internal Overlay Game;
    double then,check,nextSave,retry,coveredSince,frameAt,checkShell,lastActive;
    bool covered,closing,released,awaitingFocus;
    IntPtr focus;
    // Loading a colony by itself has no shell, timer or tray side effects.
    internal DesktopApp(Storage store,WeatherService weather){
        storage=store;Weather=weather;World=storage.Load();
    }
    internal DesktopApp(Storage store,EventWaitHandle open,EventWaitHandle stop):this(store,new WeatherService()){
        show=open;exit=stop;
        Wall.Draw=g=>{Rectangle bounds=Wall.Area;View.Draw(g,World,bounds.Size);};
        EnsureHost();
        menu.ShowImageMargin=false;
        menu.Items.Add("Open Antcol",null,(s,e)=>Play(""));
        wallpaper=new ToolStripMenuItem("",null,(s,e)=>ToggleWallpaper());
        menu.Items.Add(wallpaper);
        menu.Items.Add("Habitat & weather",null,(s,e)=>Play("env"));
        menu.Items.Add("Colony journal",null,(s,e)=>Play("log"));
        pause=new ToolStripMenuItem("Pause",null,(s,e)=>{World.Paused=!World.Paused;Save();});
        menu.Items.Add(pause);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit Antcol",null,(s,e)=>Stop());
        menu.Opening+=(s,e)=>{
            pause.Text=World.Paused?"Resume":"Pause";
            wallpaper.Text=World.WallpaperDisabled?"Use as desktop wallpaper":"Turn off desktop wallpaper";
        };
        tray.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        tray.ContextMenuStrip=menu;
        tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)Play("");};
        tray.Text="Antcol · Click to open";tray.Visible=true;
        SystemEvents.SessionEnding+=Ending;
        then=Shell.AwakeSeconds;nextSave=then+50;
        timer.Interval=50;timer.Tick+=Tick;timer.Start();
    }
    void Ending(object sender,SessionEndingEventArgs e){Save();}
    internal void ToggleWallpaper(){
        World.WallpaperDisabled=!World.WallpaperDisabled;
        if(World.WallpaperDisabled)Wall.Dispose();
        else EnsureHost();
        Save();check=frameAt=0;
        UpdateDisplayStatus();
    }
    void UpdateDisplayStatus(){
        if(Game==null)return;
        Game.WallpaperReady=Wall.Attached;
        Game.Warning=storage.Status;
    }
    void EnsureHost(){
        if(World.WallpaperDisabled||Wall.Attached)return;
        try{Wall.Attach();}catch(System.ComponentModel.Win32Exception){Wall.Dispose();}
        UpdateDisplayStatus();
        retry=Wall.Attached?0:Shell.AwakeSeconds+5;
    }
    void TrackFocus(){
        IntPtr active=Shell.GetForegroundWindow();
        string name=Shell.Class(active);
        if(active!=IntPtr.Zero&&name!="Shell_TrayWnd"&&name!="NotifyIconOverflowWindow"&&name!="TopLevelWindowForOverflowXamlIsland"&&name!="Progman"&&name!="WorkerW"&&
           !name.StartsWith("WindowsForms10.")&&!menu.Visible)focus=active;
    }
    internal Overlay GetGame(){
        if(Game==null){
            Game=new Overlay(World,View,Weather);
            Game.ToggleWallpaper=ToggleWallpaper;
            Game.ExitAntcol=Stop;
            Game.ResetColony=ResetColony;
            Game.Changed=()=>{nextSave=Shell.AwakeSeconds+1;};
            Game.Hidden=()=>{Save();check=0;Wall.Refresh();};
        }
        UpdateDisplayStatus();
        return Game;
    }
    Colony ResetColony(){
        if(closing)return null;
        uint seed;
        do{seed=(uint)Guid.NewGuid().GetHashCode();}while(seed==0||seed==World.LayoutSeed);
        var fresh=Colony.Create(seed,World.Biome);
        fresh.WallpaperDisabled=World.WallpaperDisabled;
        fresh.Eco=World.Eco;
        // Swap only after saving, so a failed write leaves a playable colony.
        if(!storage.Save(fresh,reset:true)){UpdateDisplayStatus();return null;}
        Weather.Offline(World,World.Weather);
        World=fresh;
        View.Release();
        then=Shell.AwakeSeconds;nextSave=then+60;
        check=frameAt=0;released=false;
        UpdateDisplayStatus();Wall.Refresh();
        return fresh;
    }
    internal void Play(string tool){
        if(!Playing)TrackFocus();
        GetGame();
        if(!Game.Visible)Game.Open(tool,focus);
        else {
            Game.SetTool(tool);
            if(Game.WindowState==FormWindowState.Minimized)Game.WindowState=FormWindowState.Normal;
            Game.Activate();Shell.SetForegroundWindow(Game.Handle);
        }
        awaitingFocus=Shell.GetForegroundWindow()!=Game.Handle;
        lastActive=Shell.AwakeSeconds;timer.Interval=40;released=false;
    }
    internal bool Playing {get{return Game!=null&&Game.Visible;}}
    void Save(){storage.Save(World);nextSave=Shell.AwakeSeconds+60;}
    void Tick(object sender,EventArgs e){
        if(closing)return;
        if(exit.WaitOne(0)){Stop();return;}
        if(show.WaitOne(0))Play("");
        double now=Shell.AwakeSeconds;
        double dt=now-then;then=now;
        bool foreground=Playing&&Shell.GetForegroundWindow()==Game.Handle;
        if(Playing){
            // A form can still own its thread's focus behind another app.
            // Give an explicit launch a chance to be selected on the taskbar.
            if(foreground)awaitingFocus=false;
            if(foreground||Game.RequestPending||menu.Visible)lastActive=now;
            else if(now-lastActive>(awaitingFocus?12:2))Game.LeaveView();
        }
        if(!Playing&&Game!=null){
            Game.Dispose();Game=null;BufferedGraphicsManager.Current.Invalidate();
        }
        if(dt>0&&dt<15&&!(Playing&&Game.ResetPending))World.Step(dt);
        if(now>=nextSave)Save();
        if(now>=checkShell){
            if(!World.WallpaperDisabled&&!Wall.Attached&&now>=retry)EnsureHost();
            checkShell=now+3;
        }
        if(now>=check){
            Weather.Tick(World);
            UpdateDisplayStatus();
            if(!Playing){
                TrackFocus();
                bool hidden=!Wall.Attached||Shell.IsCovered(Screen.PrimaryScreen.WorkingArea);
                if(hidden&&!covered)coveredSince=now;
                if(!hidden&&covered)frameAt=0;
                covered=hidden;
            }
            tray.Text=World.WallpaperDisabled?"Antcol · Wallpaper off · Click to open":
               !Wall.Attached?"Antcol · Desktop unavailable, retrying":
               storage.Status!=""?"Antcol · Save failed":
               World.PendingRisk!=0?"Antcol · "+Colony.Risks[World.PendingRisk-1].Name+" soon":
               World.Emergency!=null?"Antcol · "+World.Emergency.Risk.Name:
               "Antcol · "+World.Workers.Count+" workers · "+(World.Paused?"Paused":"Click to open");
            check=now+1;
        }
        if(Playing){
            timer.Interval=foreground&&!World.Paused?40:180;
            Game.Invalidate();
        }else if(covered){
            timer.Interval=250;
            if(!released&&now-coveredSince>8){
                View.Release();
                released=true;
            }
        }else{
            timer.Interval=World.Paused?200:World.Eco?65:35;
            if(now>=frameAt){
                released=false;Wall.Refresh();
                frameAt=now+(World.Paused?2:.001);
            }
        }
    }
    internal void Stop(){
        if(closing)return;
        closing=true;timer.Stop();
        if(Game!=null)Game.CancelLookup();
        if(World.Local)Weather.Offline(World,World.Weather);
        Save();ExitThread();
    }
    protected override void Dispose(bool disposing){
        if(disposing){
            if(show!=null)SystemEvents.SessionEnding-=Ending;
            timer.Stop();timer.Dispose();
            tray.Visible=false;
            Icon icon=tray.Icon;tray.Dispose();if(icon!=null)icon.Dispose();
            menu.Dispose();
            if(Game!=null)Game.Dispose();
            Wall.Dispose();View.Dispose();
        }
        base.Dispose(disposing);
    }
}
}
