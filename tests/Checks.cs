using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using System.Drawing;
using System.Collections.Generic;

namespace Antcol {
internal static partial class Checks {
    static int checks;
    static void Check(bool test,string label){
        if(!test)throw new Exception("Failed: "+label);
        Console.WriteLine("OK  "+label);checks++;
    }
    static void Run(Colony c,double seconds,double step){
        while(seconds>0){double d=Math.Min(seconds,step);c.Step(d);seconds-=d;}
    }
    static Colony Example(){
        var c=Colony.Create(71);c.Meals.Clear();c.NextFood=1e8;
        return c;
    }
    static void Excavation(){
        var empty=Example();
        empty.Workers.Clear();
        double initial=empty.Dig;
        Run(empty,300,.5);
        Check(empty.Dig==initial && empty.Pellets==0,"No digging without workers");
        var c=Colony.Create(71);
        c.Paused=true;
        using(var scene=new Scene())using(var bmp=new Bitmap(1600,900))using(var g=Graphics.FromImage(bmp))
        using(var ui=new Overlay(c,scene,new WeatherService())){
            ui.ClientSize=bmp.Size;ui.Render(g,bmp.Size);
            var click=typeof(Overlay).GetMethod("OnMouseDown",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            var sw=Stopwatch.StartNew();
            click.Invoke(ui,new object[]{new MouseEventArgs(MouseButtons.Left,1,653,59,0)});
            sw.Stop();
            Console.WriteLine("Hour button: {0} ms, {1} loads, {2} rooms, {3:P0} dug, {4} food delivered",
                sw.ElapsedMilliseconds,c.Pellets,c.Rooms,c.Dig,c.Delivered);
            Check(c.Time==3600 && c.Paused,"Hour button advances exactly 3600 seconds and restores pause");
            Check(c.Pellets>0 && c.Surface(772)<Nest.SoilY(772) && c.Surface(828)<Nest.SoilY(828)
                  && (c.Rooms>5 || c.Dig>initial),"Excavation enlarges the nest and raises both banks");
            ui.Render(g,bmp.Size);bmp.Save("artifacts/hour.png",System.Drawing.Imaging.ImageFormat.Png);
            ui.Render(g,bmp.Size);
            Check(c.Time==3600,"Redraw does not repeat the hour");
            click.Invoke(ui,new object[]{new MouseEventArgs(MouseButtons.Left,1,653,59,0)});
            Check(c.Time==7200,"A second click adds only one more hour");
        }
        var storage=new Storage("artifacts/hour-"+Guid.NewGuid().ToString("N"));
        Check(storage.Save(c),"Save excavated soil");
        var clone=storage.Load();
        Check(clone.Pellets==c.Pellets && clone.EastBank==c.EastBank && clone.Dig==c.Dig,"Excavation persists");
        clone.Paused=false;clone.Workers.Clear();clone.SetSky(Sky.Storm);
        clone.Step(30);
        Check(clone.EastBank<c.EastBank,"Storm erodes exposed earth");
    }
    static void FoodAndSave(){
        var c=Example();
        c.Drop(848,true);
        int i=0;
        while(!c.Workers.Exists(w=>w.Load==1)&&i++<1000)c.Step(.05);
        Check(c.Workers.Exists(w=>w.Load==1)&&c.Delivered==0&&c.NurseryHours==0,"Pickup does not credit the pantry or nursery");
        Check(c.Meals[0].Trail>0,"A successful scout marks the food source");
        var dir="artifacts/run-"+Guid.NewGuid().ToString("N");
        var storage=new Storage(dir);
        Check(storage.Save(c),"Write active carry");
        var clone=storage.Load();
        Check(clone.Time==c.Time&&clone.Workers.Exists(w=>w.Load==1),"No offline progress and same carry");
        Run(clone,180,.1);
        Check(clone.NurseryHours>11.9&&clone.NurseryHours<=12,"Only delivered gifts support the nursery");
        Check(clone.Meals.Count==0&&clone.Delivered==5&&clone.Food>34&&clone.Food<35,"All five portions delivered exactly once");
        clone.Paused=true;double t=clone.Time;clone.Step(4200);
        Check(clone.Time==t,"Pause stops simulation");
        Check(storage.Save(clone),"Atomic replacement");
        File.WriteAllText(Path.Combine(dir,"colony.json"),"broken");
        var recovered=storage.Load();
        Check(recovered.Time==c.Time&&storage.Save(recovered)&&Storage.Read(Path.Combine(dir,"colony.json.bak")).Time==c.Time,"Backup survives recovery");
        var queen=Example();queen.Food=0;queen.Hungry=15000;
        foreach(var w in queen.Workers)w.Lifetime=.1;
        queen.Step(2);
        Check(queen.Workers.Count==0,"Workers can be lost");
        Run(queen,4000,5);
        Check(queen.Workers.Count>0&&queen.Food>0,"Queen restarts a colony without foragers");
        var warm=Colony.Create(4);var winter=Colony.Create(4);
        winter.SetSky(Sky.Snow);
        Run(warm,28800,2);Run(winter,28800,2);
        Check(warm.Rooms>=8&&winter.Rooms<warm.Rooms&&winter.Cold>.95&&winter.Snow>.99,"Several chambers per active day and slower winter");
        Console.WriteLine("8 hours: warm {0} rooms / {1} workers, cold {2} rooms / {3} workers",warm.Rooms,warm.Workers.Count,winter.Rooms,winter.Workers.Count);
        winter.SetSky(Sky.Sun);winter.Step(1);
        Check(winter.Snow>.9&&winter.Snow<1,"Gradual thaw");
    }
    static void Accidents(){
        int tested=0;
        for(int i=0;i<Colony.Risks.Length;i++){
            var c=Colony.Create((uint)(i+39));c.Rooms=16;c.Food=45;c.Wet=.95;c.Wind=12;c.Biome=1;
            if(i==1)c.Weather=Sky.Storm;
            if(i==4)c.Temperature=35;
            if(i==7)c.Snow=.45;
            if(i==10)c.Wet=.05;
            if(i==13||i==21)c.Weather=Sky.Rain;
            if(i==13)c.Saturation=.9;
            if(i==14)c.Cold=.98;
            if(i==15||i==25)c.Workers.AddRange(Colony.Create(88).Workers);
            if(i==24)while(c.Workers.Count<100)c.Workers.AddRange(Colony.Create(88).Workers);
            if(i==16)c.Biome=2;
            if(!c.Start(i))throw new Exception("Unreachable event "+i);
            if(i==2){c.SetSky(Sky.Sun);c.Biome=2;Check(c.Blocked,"Changing conditions does not remove a blockage");}
            if(i%2==0&&!c.Emergency.Fighting && (!c.ClearObstacle()||c.ClearObstacle()))throw new Exception("Repeated help "+i);
            Run(c,1800,5);
            if(c.Emergency!=null)throw new Exception("Unresolved event "+i);
            tested++;
        }
        Check(tested==26,"All 26 event definitions reachable and recoverable");
        var storm=Colony.Create(3);storm.SetSky(Sky.Storm);
        storm.Stale=true;Check(!storm.Start(1),"Stale rain cannot cause a flood");
        storm.Stale=false;storm.Start(1);double depth=storm.Water;
        storm.SetSky(Sky.Sun);storm.Step(10);
        Check(storm.Water>0&&storm.Water<depth,"Existing water drains after weather change");
        storm.SetSky(Sky.Storm);Run(storm,1600,5);
        Check(!storm.Start(1),"No duplicate flood in the same storm");
        storm.SetSky(Sky.Sun);Run(storm,8500,5);storm.SetSky(Sky.Storm);
        Check(storm.Start(1)&&storm.Water<depth*.35,"New storm does less damage after a barrier");
        var empty=Colony.Create(7);empty.Rooms=8;
        foreach(var a in empty.Workers){a.Route=0;a.D=10;}
        empty.Start(0);Check(!empty.Workers.Exists(w=>w.Stranded),"Empty collapse spares workers elsewhere");
        var crowded=Colony.Create(7);crowded.Rooms=8;
        foreach(var a in crowded.Workers){a.Route=a.Goal=6;a.D=a.End;}
        crowded.Start(0);
        int exposed=crowded.Workers.FindAll(w=>w.Stranded).Count;
        Run(crowded,2000,3);
        Check(exposed>=2&&crowded.Remember==0&&crowded.Building==0,"Survivors remember a fatal collapse and reinforce first");
        Run(crowded,12000,10);
        Check(crowded.Protected(Zone.Roof)&&crowded.Danger(Colony.Risks[0],6)<crowded.Danger(Colony.Risks[0],7),"Local reinforcement");
    }
    static void SkippedEvents(){
        // Find a genuine first-tick roll and replay the identical seed via +1 hour.
        var c=Example();c.Rooms=12;c.Quiet=0;c.CheckIn=0;
        var store=new Storage("artifacts/incident-"+Guid.NewGuid().ToString("N"));
        c.RiskExposure=12;
        Check(store.Save(c),"Store high exposure");
        var live=store.Load();
        live.Step(.5);
        c.Paused=true;c.AdvanceHour();
        Check(live.Emergency!=null&&c.Emergency==null&&c.PendingRisk==live.LastKind+1&&c.Incidents==0,
            "The same natural roll is deferred without damage during skip");
        c.Step(20);
        Check(c.Time==3600&&c.WarningSeconds==3,"Pause preserves warning");
        Check(store.Save(c),"Store pending warning");
        var jumping=store.Load();
        jumping.AdvanceHour();
        Check(jumping.Time==7200&&jumping.Paused&&jumping.Emergency==null&&jumping.PendingRisk==0&&
            jumping.Incidents==1,"Jump while warning resolves incident without blocking");
        c.Paused=false;c.Step(2);
        Check(store.Save(c),"Save countdown");
        c=store.Load();c.Step(1);
        Check(c.Incidents==1&&c.Emergency!=null&&c.PendingRisk==0&&c.Emergency.Duration==c.Emergency.Remaining,
            "One full rescue window after reload");
        c.AdvanceHour();
        Check(c.Time==7203&&c.Emergency==null,"Jump during emergency runs autonomous response");
        c.AdvanceHour();
        Check(c.Time==10803&&c.Incidents==1&&c.Emergency==null,"Consecutive jumps respect cooldown");
    }
    // Optional read-only compatibility run against a supplied save snapshot.
    static void ButtonWeek(string file){
        var c=Storage.Read(file);
        int incidents=c.Incidents,warnings=0,workers=c.Workers.Count;
        c.Paused=false;
        using(var scene=new Scene())using(var ui=new Overlay(c,scene,new WeatherService())){
            for(int i=0;i<168;i++){
                double start=c.Time;
                ui.Choose("hour",0,0);
                if(c.Time!=start+3600)throw new Exception("Hour was not applied exactly once");
                if(c.PendingRisk==0)continue;
                int kind=c.PendingRisk-1;
                c.Step(2.5);
                if(c.Emergency!=null)throw new Exception("Rescue started early");
                c.Step(.5);
                if(c.Emergency==null||c.Emergency.Kind!=kind)throw new Exception("Missing rescue");
                warnings++;
            }
        }
        Console.WriteLine("168 jumps, {0} warnings, {1} incidents, workers {2} to {3}",
            warnings,c.Incidents-incidents,workers,c.Workers.Count);
        Check(c.Incidents-incidents==warnings,"Every incident was announced");
    }
    static void Weeks(){
        const int trials=24;
        foreach(bool fed in new[]{false,true}){
            int total=0,low=999,high=0,peak=0;double population=0;
            for(int seed=1;seed<=trials;seed++){
                var c=Colony.Create((uint)(500+seed));
                for(int h=0;h<168;h++){
                    if(fed && h%8==0)c.Drop(870,true);
                    Run(c,3600,30);
                    peak=Math.Max(peak,c.Workers.Count);
                    population+=c.Workers.Count;
                }
                total+=c.Incidents;low=Math.Min(low,c.Incidents);high=Math.Max(high,c.Incidents);
            }
            double mean=total/(double)trials;
            Console.WriteLine("Fed {0}, {1} weeks: {2:F2} incidents/week ({3}-{4}), mean workers {5:F1}, peak {6}",
                fed,trials,mean,low,high,population/(trials*168),peak);
            Check(mean>=(fed?10:8)&&mean<=(fed?17:12)&&low<high,"Variable weekly incident rate");
            if(fed)Check(peak>=300&&peak<=Colony.Limit,"Feeding supports hundreds of ants");
        }
    }
    static void Years(){
        var c=Colony.Create(406);int peak=0,lows=0,last=0,crashes=0,postCrash=999;
        double previous=0,minGap=double.MaxValue;
        var seen=new HashSet<int>();
        var sw=Stopwatch.StartNew();
        for(int day=0;day<730;day++){
            int season=day%365;
            c.Biome=day/35%3;
            c.SetSky(season>300?Sky.Snow:day%13==0?Sky.Heat:day%7==3?Sky.Rain:day%5==1?Sky.Wind:Sky.Sun);
            for(int q=0;q<288;q++){
                if(season<=300&&day%9==4&&q==75)c.SetSky(Sky.Storm);
                if(c.Weather==Sky.Storm&&q==101)c.SetSky(Sky.Cloud);
                c.Step(300);
                peak=Math.Max(peak,c.Workers.Count);
                if(c.LastKind==24&&c.Emergency==null&&c.Building>=0)postCrash=Math.Min(postCrash,c.Workers.Count);
                if(c.Workers.Count==0)lows++;
                if(c.Incidents!=last){
                    if(last>0)minGap=Math.Min(minGap,c.Time-previous);
                    previous=c.Time;last=c.Incidents;seen.Add(c.LastKind);
                    if(c.LastKind==24)crashes++;
                }
                if(c.Workers.Count>Colony.Limit||c.History.Count>48||c.Food>120||c.Food<0||c.Meals.Count>13)
                    throw new Exception("Unbounded state");
            }
        }
        Console.WriteLine("730 active days (5-minute steps) in {0:F1}s: {1} incidents, {2} types, mean {3:F1}h, minimum {4:F1}h, peak {5}, empty steps {6}, reused tunnels {7}",
           sw.Elapsed.TotalSeconds,c.Incidents,seen.Count,c.Time/c.Incidents/3600,minGap/3600,peak,lows,c.Rebuilt);
        Check(minGap>=Colony.Cooldown&&c.Incidents>500&&c.Incidents<1700&&seen.Count>=15,"Shared incident budget over two active years");
        Check(peak<=Colony.Limit&&c.Rebuilt>0&&c.Workers.Count>0,"Bounded population and tunnel reuse");
        Console.WriteLine("Extreme cave-ins: {0}, smallest surviving colony after a cave-in: {1}",crashes,postCrash);
        Check(crashes>0&&postCrash>=1&&postCrash<=10,"Rare disasters can reduce the nest to a handful of survivors");
    }
    static void Weather(){
        var weather=new WeatherService();
        var places=weather.Search("Stockholm",CancellationToken.None).GetAwaiter().GetResult();
        Check(places.Length>0&&places[0].name=="Stockholm","Geocoding with English labels");
        var data=weather.Current(59.33,18.07,CancellationToken.None).GetAwaiter().GetResult();
        Check(data.temperature_2m> -60&&data.temperature_2m<60,"Live Stockholm forecast");
        Console.WriteLine("Stockholm: {0}, {1} C",data.SkyType(),data.temperature_2m);
    }
    static void Pump(int ms){
        var watch=Stopwatch.StartNew();
        while(watch.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(10);}
    }
    static void Memory(string name){
        using(var p=Process.GetCurrentProcess())Console.WriteLine("{0}: working set {1:F1} MiB, private {2:F1} MiB, managed {3:F1} MiB",name,p.WorkingSet64/1048576d,p.PrivateMemorySize64/1048576d,GC.GetTotalMemory(false)/1048576d);
    }
    static void Desktop(){
        var focus=Shell.GetForegroundWindow();
        var storage=new Storage("artifacts/desktop-"+Guid.NewGuid().ToString("N"));
        using(var open=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var exit=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var app=new DesktopApp(storage,open,exit)){
            Pump(1250);
            Console.WriteLine("Attach {0}, paints {1}, focus {2} -> {3}, {4}",app.Wall.Attached,app.Wall.Paints,Shell.Class(focus),Shell.Class(Shell.GetForegroundWindow()),app.Wall.Status);
            Check(app.Wall.Attached&&app.Wall.Paints>0&&focus!=app.Wall.Handle&&Shell.GetForegroundWindow()!=app.Wall.Handle,"Attached behind icons without taking focus");
            Check(!app.Wall.Raised||Shell.GetWindow(app.Wall.Handle,3)==app.Wall.Icons&&
                Shell.FindWindowEx(app.Wall.Host,app.Wall.Handle,"WorkerW",null)==app.Wall.Backdrop&&
                Shell.IsWindowVisible(app.Wall.Backdrop),"Wallpaper is between Explorer icons and the separate backdrop");
            int count=app.Wall.Paints;Memory("Wallpaper");
            for(int k=0;k<8;k++){app.Wall.Refresh();Pump(65);}
            Check(app.Wall.Paints>count&&app.Wall.Attached,"Native desktop repaint");
            app.World.Meals.Clear();app.World.NextFood=9000;
            app.Play("");
            Pump(350);
            Check(app.Playing&&app.Game.Bounds==Screen.PrimaryScreen.Bounds,"Full-screen interactive colony");
            var old=app.Wall.Handle;
            Mouse(app.Game,"Down",new PointF(254,831));
            Check(app.World.WallpaperDisabled&&!app.Wall.Attached&&!Shell.IsWindow(old)&&storage.Load().WallpaperDisabled,
                "Wallpaper switch removes only our surface and saves the choice");
            Mouse(app.Game,"Down",new PointF(254,831));Pump(150);
            Check(app.Game.WallpaperReady&&app.Wall.Attached&&!storage.Load().WallpaperDisabled,
                "Wallpaper can be re-enabled while playing");
            app.Game.Choose("food",0,0);app.Game.Choose("",816,205);
            var sw=Stopwatch.StartNew();
            while(!app.World.Workers.Exists(a=>a.Load==1)&&sw.ElapsedMilliseconds<2500)app.World.Step(.1);
            Check(app.World.Workers.Exists(a=>a.Load==1),"Food pickup from overlay");
            Memory("Overlay");
            var method=typeof(Overlay).GetMethod("OnKeyDown",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            bool hadFocus=Shell.GetForegroundWindow()==app.Game.Handle;
            method.Invoke(app.Game,new object[]{new KeyEventArgs(Keys.Escape)});Pump(300);
            Console.WriteLine("Overlay had focus: {0}, previous focus restored: {1}",hadFocus,Shell.GetForegroundWindow()==focus);
            Check(!app.Playing&&app.World.Workers.Exists(a=>a.Load==1),"Escape during transport");
            Run(app.World,170,.1);
            Check(app.World.Delivered==5,"Transport completed in background");
            app.Wall.Dispose();Pump(5500);
            Check(app.Wall.Attached,"Wallpaper reconnects after surface destruction");
            app.ToggleWallpaper();
            app.Stop();
        }
        using(var open=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var exit=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var app=new DesktopApp(storage,open,exit)){
            double before=app.World.Time;Pump(3800);
            Check(app.World.WallpaperDisabled&&app.Wall.Handle==IntPtr.Zero&&app.World.Time>before,
                "Disabled wallpaper remains off after restart while the colony keeps running");
            app.ToggleWallpaper();Pump(200);
            Check(app.Wall.Attached&&app.Wall.Paints>0,"Tray action restores a working wallpaper");
            app.Stop();
        }
    }
    [STAThread] static int Main(string[] args){
        try{
            if(Array.IndexOf(args,"weather=True")>=0)Weather();
            Application.EnableVisualStyles();
            if(Array.IndexOf(args,"privacy")>=0||Array.IndexOf(args,"test=True")>=0)WeatherPrivacy();
            if(Array.IndexOf(args,"reset")>=0||Array.IndexOf(args,"test=True")>=0)ResetChecks();
            if(Array.IndexOf(args,"patrol")>=0||Array.IndexOf(args,"test=True")>=0)ColonyLife();
            foreach(var arg in args)if(arg.StartsWith("week="))ButtonWeek(arg.Substring(5));
            if(Array.IndexOf(args,"preview=True")>=0)Preview.Export();
            if(Array.IndexOf(args,"test=True")>=0||Array.IndexOf(args,"ground")>=0){LayoutChecks();GroundChecks();}
            if(Array.IndexOf(args,"test=True")>=0){Excavation();FoodAndSave();Accidents();SkippedEvents();Weeks();Years();}
            if(Array.IndexOf(args,"desktop=True")>=0)Desktop();
            Console.WriteLine("{0} checks passed",checks);return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
}
