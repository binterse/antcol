using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Antcol {
internal static partial class Checks {
    static void LayoutChecks(){
        var tips=new HashSet<PointF>();
        var parents=new HashSet<int>();
        for(uint seed=1;seed<=96;seed++){
            var map=new Nest(seed,0);
            tips.Add(map.Room(7));
            for(int i=0;i<Nest.Count;i++){
                var path=map.Paths[i];
                if(path.Length>=3000||path[0]!=new PointF(Nest.Door,Nest.HubY)||
                   path.Any(p=>p.X<130||p.X>1470||p.Y<320||p.Y>814))
                    throw new Exception("Path escaped the nest");
                if(!Nest.ClearOfStone(map.Room(i),true)||path.Skip(map.Fork[i]).Any(p=>!Nest.ClearOfStone(p,false)))
                    throw new Exception("Rock obstructs a room or branch");
                bool connected=map.Fork[i]==0;
                for(int j=0;j<i;j++){
                    PointF a=map.Room(i),b=map.Room(j);
                    double dx=a.X-b.X,dy=a.Y-b.Y;
                    if(dx*dx+4*dy*dy<88*88)throw new Exception("Chambers overlap");
                    int fork=map.Common(i,j);
                    if(fork==map.Fork[i]){
                        connected=true;
                        if(i==7)parents.Add(j);
                    }
                    if(fork!=map.Common(j,i)||path[fork]!=map.Paths[j][fork])
                        throw new Exception("Mismatched junction");
                }
                if(!connected)throw new Exception("Disconnected gallery");
            }
            if(map.Bypass.Any(p=>!Nest.ClearOfStone(p,false)))throw new Exception("Blocked reinforcement");
        }
        Check(tips.Count>90&&parents.Count>=4,"96 nests have connected, distinct routes clear of stones and overlapping rooms");
        var c=Example();
        c.Rooms=Nest.Count;c.Recycle=172800;
        var before=c.Map;
        c.Step(.1);
        Check(c.Rebuilt==1&&c.Rooms==Nest.Count-1&&before.Room(31)!=c.Map.Room(31)&&
            Enumerable.Range(0,31).All(i=>before.Paths[i].SequenceEqual(c.Map.Paths[i])),
            "A reclaimed passage grows somewhere new without moving occupied chambers");
        var store=new Storage("artifacts/layout-"+Guid.NewGuid().ToString("N"));
        c.WallpaperDisabled=true;c.Rand();
        Check(store.Save(c),"Store geometry seed and wallpaper preference");
        var copy=store.Load();
        Check(copy.WallpaperDisabled&&copy.Seed==c.Seed&&copy.LayoutSeed==c.LayoutSeed&&
            Enumerable.Range(0,Nest.Count).All(i=>copy.Map.Paths[i].SequenceEqual(c.Map.Paths[i])),
            "Loading preserves the layout and leaves the simulation random sequence alone");
        var legacy=Example();legacy.LayoutSeed=0;legacy.Rooms=Nest.Count;
        var carrier=legacy.Workers[0];carrier.Route=30;carrier.Goal=0;carrier.Load=1;
        carrier.D=(new Nest(0,0).Paths[30].Length-1)*.65;
        if(!store.Save(legacy))throw new Exception("Legacy save failed");
        var migrated=store.Load();var w=migrated.Workers[0];
        Check(migrated.LayoutSeed!=0&&!migrated.WallpaperDisabled&&w.Route==30&&w.Load==1&&
            Math.Abs(w.D/w.End-.65)<.0001,"Existing saves keep wallpaper, route, load and travel progress");
        TerrainChecks();
    }
    static double Travel(Sky sky,bool surface){
        var c=Example();c.SetSky(sky);
        var w=c.Workers[0];
        w.Route=w.Goal=surface?-1:4;
        w.TargetX=1300;w.Wait=0;w.D=surface?200:w.End-50;
        double start=w.D;c.Step(1);
        return w.D-start;
    }
    static void GroundChecks(){
        MotionChecks();
        double normal=Travel(Sky.Sun,true),rain=Travel(Sky.Rain,true),storm=Travel(Sky.Storm,true);
        Console.WriteLine("Surface travel per second: sun {0:F2}, rain {1:F2}, downpour {2:F2}",normal,rain,storm);
        Check(storm<rain*.7&&rain<normal*.7&&Travel(Sky.Snow,true)<storm&&
            Travel(Sky.Wind,true)<normal*.7&&Travel(Sky.Heat,true)<normal*.7,
            "Weather changes actual walking distance immediately");
        Check(Travel(Sky.Storm,false)>storm*1.6&&Travel(Sky.Storm,false)<Travel(Sky.Sun,false),
            "Deep passages shelter ants from the worst of a storm");
        var c=Example();c.Quiet=86400;c.Rooms=Nest.Count;
        c.SetWeather(Sky.Rain,15,2,.1);
        double light=c.SurfacePace;c.SetWeather(Sky.Rain,15,2,2);
        Check(light>c.SurfacePace,"Live rain intensity changes footing within the same weather category");
        c.SetSky(Sky.Rain);
        c.Step(.35);
        Check(c.Front>0&&c.Front<Nest.Exit.Length&&c.Puddle==0&&!c.Start(13),"A shower starts at the entrance without triggering groundwater flooding");
        using(var view=new Scene())using(var dry=new Bitmap(1600,900))using(var wet=new Bitmap(1600,900))
        using(var a=Graphics.FromImage(dry))using(var b=Graphics.FromImage(wet)){
            view.Draw(a,c,dry.Size);
            Run(c,60,.05);
            view.Draw(b,c,wet.Size);
            var path=c.Map.Paths[c.Map.Drain(c.Rooms)];
            int changed=0;
            double flow=c.Inflow;c.Inflow=0;
            view.Draw(a,c,dry.Size);c.Inflow=flow;
            foreach(var p in path){
                int x=(int)p.X+1,y=(int)p.Y+2;
                if(dry.GetPixel(x,y)!=wet.GetPixel(x,y))changed++;
            }
            Check(changed>path.Length*.7&&c.Puddle>.3&&c.Water==0,"Rain visibly travels through open tunnels and pools without a disaster");
        }
        var storage=new Storage("artifacts/ground-"+Guid.NewGuid().ToString("N"));
        c.Paused=true;double front=c.Front,sat=c.Saturation,pool=c.Puddle;
        c.Step(600);
        if(!storage.Save(c))throw new Exception("Water save failed");
        c=storage.Load();
        Check(c.Front==front&&c.Saturation==sat&&c.Puddle==pool,"Pause and reload preserve incoming water and puddles");
        c.Paused=false;
        Run(c,3600,5);
        Check(!c.Start(13),"One moderate shower stays below the groundwater threshold");
        c.SetSky(Sky.Sun);Run(c,360,1);
        Check(c.Front==0&&c.Puddle<pool*.2&&c.Saturation>.25,"Surface flow clears first while the soil retains moisture");
        c.SetSky(Sky.Rain);Run(c,4200,5);
        c.Stale=true;
        Check(!c.Start(13),"Expired local observations cannot start a groundwater emergency");
        c.Stale=false;
        Check(c.Saturation>.6&&c.Start(13)&&c.Emergency.Room==c.Map.Deepest(c.Rooms)&&c.Water>.1&&c.Brood==1,
            "Repeated showers can flood the lowest chamber and move the nursery uphill");
        Run(c,1800,2);
        Check(c.Emergency==null&&!c.Start(13),"Sustained saturation cannot trigger the same seepage emergency twice");
        c.SetSky(Sky.Sun);Run(c,16800,5);
        Check(c.Water==0&&c.Puddle==0&&c.Saturation<.22&&!c.SeepUsed,"Drainage resets flood susceptibility");
        var open=Example();var banked=Example();
        banked.WestBank=banked.EastBank=16;banked.Protection[(int)Zone.Flood]=1;
        foreach(var nest in new[]{open,banked}){nest.SetSky(Sky.Storm);Run(nest,120,.5);}
        Check(banked.Puddle<open.Puddle*.3&&banked.Saturation<open.Saturation*.6,"Banks and flood barriers reduce actual inflow and soil saturation");
        var sheltered=Example();sheltered.SetSky(Sky.Rain);
        sheltered.Protection[(int)Zone.Flood]=1;
        Run(sheltered,25,.03);
        Check(sheltered.Inflow>.1&&sheltered.Puddle>.02,"A protected entrance still admits a trickle at high frame rates");
    }
}
}
