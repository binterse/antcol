using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using System.Drawing;
using System.Collections.Generic;

namespace Antcol {
internal static class Checks {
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
    static void FoodAndSave(){
        var c=Example();
        c.Drop(848,true);
        int i=0;
        while(!c.Workers.Exists(w=>w.Load==1)&&i++<1000)c.Step(.05);
        Check(c.Workers.Exists(w=>w.Load==1)&&c.Delivered==0,"Pickup does not credit the pantry");
        var dir="artifacts/run-"+Guid.NewGuid().ToString("N");
        var storage=new Storage(dir);
        Check(storage.Save(c),"Write active carry");
        var clone=storage.Load();
        Check(clone.Time==c.Time&&clone.Workers.Exists(w=>w.Load==1),"No offline progress and same carry");
        Run(clone,180,.1);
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
            if(i==14)c.Cold=.98;
            if(i==15)c.Workers.AddRange(Colony.Create(88).Workers);
            if(i==16)c.Biome=2;
            if(!c.Start(i))throw new Exception("Unreachable event "+i);
            if(i==2){c.SetSky(Sky.Sun);c.Biome=2;Check(c.Blocked,"Changing conditions does not remove a blockage");}
            if(i%2==0&&(!c.Help()||c.Help()))throw new Exception("Repeated help "+i);
            Run(c,1800,5);
            if(c.Emergency!=null)throw new Exception("Unresolved event "+i);
            tested++;
        }
        Check(tested==24,"All 24 event definitions reachable and recoverable");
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
    static void Years(){
        var c=Colony.Create(406);int peak=0,lows=0,last=0;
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
                if(c.Workers.Count==0)lows++;
                if(c.Incidents!=last){
                    if(last>0)minGap=Math.Min(minGap,c.Time-previous);
                    previous=c.Time;last=c.Incidents;seen.Add(c.LastKind);
                }
                if(c.Workers.Count>Colony.Limit||c.History.Count>48||c.Food>120||c.Food<0||c.Meals.Count>12)
                    throw new Exception("Unbounded state");
            }
        }
        Console.WriteLine("730 active days (5-minute steps) in {0:F1}s: {1} incidents, {2} types, mean {3:F1}h, minimum {4:F1}h, peak {5}, empty steps {6}, reused tunnels {7}",
           sw.Elapsed.TotalSeconds,c.Incidents,seen.Count,c.Time/c.Incidents/3600,minGap/3600,peak,lows,c.Rebuilt);
        Check(minGap>=Colony.Cooldown&&c.Incidents>5&&c.Incidents<150&&seen.Count>=6,"Shared incident budget over two active years");
        Check(peak<=Colony.Limit&&c.Rebuilt>0&&c.Workers.Count>0,"Bounded population and tunnel reuse");
    }
    static void Weather(){
        var places=WeatherService.Search("Stockholm").GetAwaiter().GetResult();
        Check(places.Length>0&&places[0].name=="Stockholm","Geocoding with English labels");
        var data=WeatherService.Current(59.33,18.07).GetAwaiter().GetResult();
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
        using(var open=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var exit=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var app=new DesktopApp(new Storage("artifacts/desktop-"+Guid.NewGuid().ToString("N")),open,exit)){
            Pump(1250);
            Console.WriteLine("Attach {0}, paints {1}, focus {2} -> {3}, {4}",app.Wall.Attached,app.Wall.Paints,Shell.Class(focus),Shell.Class(Shell.GetForegroundWindow()),app.Wall.Status);
            Check(app.Wall.Attached&&app.Wall.Paints>0&&focus!=app.Wall.Handle&&Shell.GetForegroundWindow()!=app.Wall.Handle,"Attached behind icons without taking focus");
            int count=app.Wall.Paints;Memory("Wallpaper");
            for(int k=0;k<8;k++){app.Wall.Refresh();Pump(65);}
            Check(app.Wall.Paints>count&&app.Wall.Attached,"Native desktop repaint");
            app.World.Meals.Clear();app.World.NextFood=9000;
            app.Play("");
            Pump(350);
            Check(app.Playing&&app.Game.Bounds==Screen.PrimaryScreen.Bounds,"Full-screen interactive colony");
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
            app.Stop();
        }
    }
    [STAThread] static int Main(string[] args){
        try{
            if(Array.IndexOf(args,"weather=True")>=0)Weather();
            Application.EnableVisualStyles();
            if(Array.IndexOf(args,"preview=True")>=0)Preview.Export();
            if(Array.IndexOf(args,"test=True")>=0){FoodAndSave();Accidents();Years();}
            if(Array.IndexOf(args,"desktop=True")>=0)Desktop();
            Console.WriteLine("{0} checks passed",checks);return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
}
