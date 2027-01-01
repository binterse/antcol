using System;
using System.Collections.Generic;
using System.Drawing;

namespace Antcol {
public enum Sky { Sun, Cloud, Rain, Storm, Wind, Heat, Snow }

public class Crumb {
    public int Id, X, Units,Source;
    // Zero for surface finds, otherwise the one-based room of a carcass.
    public int Chamber;
    internal int Route {get{return Chamber-1;}}
    internal int Claims;
    public bool Gift;
    public double Age,Trail;
}
public class Worker {
    internal Nest Map;
    // Transient gait and presentation state. No extra fields in colony saves.
    internal double Effort=1, Following=1, Heading, FacingAt=-1;
    public int Id, Route, Goal, Seek, Load;
    public double D, Wait, Lifetime, Gait;
    public int TargetX, Exit, Direction=1;
    public bool Stranded,CarryingGift;
    public bool Soldier;
    public int Post;
    internal bool Nurse {get{return !Soldier && Id%5==2;}}
    internal PointF At(double dist) {
        if(Route>=0)return Nest.At(Map.Paths[Route],dist);
        PointF[] road=Exit==0?Nest.Exit:Nest.Spare;
        if(dist<road.Length-1)return Nest.At(road,dist);
        int start=Exit==0?800:881;
        float x=start+Math.Sign(TargetX-start)*(float)(dist-road.Length+1);
        return new PointF(x,Map.LandY(x));
    }
    internal double End {
        get { return Route>=0?Map.Paths[Route].Length-1:
          (Exit==0?Nest.Exit.Length:Nest.Spare.Length)-1+Math.Abs(TargetX-(Exit==0?800:881)); }
    }
}

public partial class Colony {
    public const int Limit=384;
    public double NurseryHours;
    internal static readonly string[] Biomes={"Meadow","Woodland","Dunes"};
    internal static readonly string[] Weathers={"Sun","Overcast","Rain","Downpour","Wind","Heat","Snow"};
    public int Version=1,Biome,Rooms=5,Serial,Rebuilt,Delivered;
    public double Time,Food=30,Wet=.38,Cold,Snow,Dig=.14,NextFood=640,Hungry,Incubation=.34,QueenRest,Recycle;
    public Sky Weather;
    public int Temperature=21;
    public double Wind=2;
    public bool Paused,Eco=true;
    public bool WallpaperDisabled;
    // The implicit JSON contract only includes public members. A save (or a
    // legacy backup) must never be able to grant permission to go online.
    internal bool Night,Local,Stale;
    internal string Place="";
    internal double Lat,Lon;
    internal long Updated;
    public uint Seed=234087;
    public uint LayoutSeed;
    public int LayoutVersion;
    internal Nest Map;
    internal void PrepareMap(){
        bool legacy=LayoutSeed==0;
        Nest old=legacy||LayoutVersion==0?new Nest(LayoutSeed,Rebuilt,false):null;
        if(legacy)LayoutSeed=Seed;
        Map=new Nest(LayoutSeed,Rebuilt);
        LayoutVersion=1;
        foreach(var w in Workers){
            w.Map=Map;
            if(old!=null&&w.Route>=0){
                // Preserve both in-flight loads and fractional progress, even
                // when the destination is a partially excavated passage.
                double f=Unit(w.D/(old.Paths[w.Route].Length-1));
                w.D=Math.Min(f*w.End,w.Route==Rooms?Cut:w.End);
            }
        }
    }
    public List<Crumb> Meals=new List<Crumb>();
    public List<Worker> Workers=new List<Worker>();
    public List<string> History=new List<string>();
    internal double Rand(){
        uint x=Seed;x^=x<<13;x^=x>>17;x^=x<<5;Seed=x;return x/4294967296.0;
    }
    internal int Roll(int n){return (int)(Rand()*n);}
    internal static double Unit(double v){return Math.Max(0,Math.Min(1,v));}
    internal static Colony Create(uint seed,int biome=0){
        var c=new Colony{Seed=seed==0?1:seed,Biome=biome};
        c.LayoutSeed=c.Seed;c.LayoutVersion=1;
        c.PrepareMap();
        c.PrepareNursery();
        c.Log("The queen has settled beneath the "+Biomes[c.Biome].ToLowerInvariant()+".");
        for(int i=0;i<24;i++){
            var w=c.Hatch();
            w.Route=w.Goal=i%5;w.D=w.End*(.06+.94*c.Rand());
            w.Lifetime*=(.15+.85*c.Rand());
            if(i%3==0)w.Goal=(i+2)%5;
            if(i<4){w.Route=w.Goal=-1;w.TargetX=new int[]{430,1040,1370,640}[i];w.D=w.End*(.18+i*.22);}
        }
        c.Drop(1050,false);
        c.Drop(527,false);
        return c;
    }
    Worker Hatch(){
        Worker a=new Worker{Map=Map,Id=++Serial,Route=1,Goal=1,Lifetime=86400*(7+Rand()*13),Gait=Rand()*10};
        a.Soldier=Soldiers<(Workers.Count+1)/10;
        a.Route=a.Goal=Brood;
        a.D=a.End-4;Workers.Add(a);return a;
    }
    internal int Day {get{return 1+(int)((Time+21600)/86400);}}
    internal int Hour {get{return ((int)(Time/3600)+6)%24;}}
    internal void Log(string s){
        History.Insert(0,String.Format("Day {0}  ·  {1:00}:{2:00}|{3}",Day,Hour,(int)Time/60%60,s));
        if(History.Count>48)History.RemoveAt(History.Count-1);
    }
    internal void SetSky(Sky sky){
        Local=false;Stale=false;Night=false;Updated=0;Lat=Lon=0;Place="";
        SetWeather(sky,new int[]{21,16,13,16,12,34,-5}[(int)sky],new int[]{2,3,4,11,15,2,3}[(int)sky]);
    }
    internal void SetWeather(Sky sky,int temp,double wind,double precipitation=-1){
        if(Weather!=sky && sky==Sky.Storm && DryPeriod>=1800)StormUsed=false;
        if(sky==Sky.Storm)DryPeriod=0;
        Weather=sky;Temperature=temp;Wind=wind;
        RainPower=sky==Sky.Storm?1:sky!=Sky.Rain?0:precipitation<0?.46:.24+.46*Unit(precipitation/2.5);
    }
    internal bool Rain {get{return Weather==Sky.Storm||Weather==Sky.Rain;}}
    internal bool Mild {get{return Temperature>=16&&Temperature<=27&&!Rain&&Wind<7;}}
    internal bool Dark {get{return Local?Night:Hour>=20||Hour<5;}}
    internal int Brood {get{return Water>.08||Saturation>.72||Issue(Zone.Flood)?1:(Cold>.5||Issue(Zone.Heat)||Protected(Zone.Heat)?Math.Min(6,Rooms-1):2);}}
    internal int Capacity {get{return Math.Min(Limit,8+Rooms*8+(int)Math.Ceiling(4*Rooms*Unit(NurseryHours/24)));}}
    internal int Tip {get{return Math.Min(Rooms,Nest.Count-1);}}
    internal double Cut {get{return Map.Fork[Tip]+(Map.Paths[Tip].Length-1-Map.Fork[Tip])*Unit(Dig/.82);}}
    internal bool Drop(int x,bool gift,int source=0){
        if(Meals.Count>=12)return false;
        Crumb m=new Crumb{Id=++Serial,X=Math.Max(20,Math.Min(x,1580)),Units=gift?5:3,Gift=gift};
        m.Source=source;
        if(source==1)m.Units=6;
        if(source==2)m.Units=8;
        Meals.Add(m);
        if(gift)for(int j=0;j<3;j++){
            Worker best=null;double cost=double.MaxValue;
            foreach(Worker w in Workers){
                if(w.Load!=0||w.Stranded||w.Soldier||w.Seek==m.Id||w.Seek!=0&&IsGift(w.Seek))continue;
                double d=w.D;
                if(w.Route<0&&Math.Sign(m.X-800)==Math.Sign(w.TargetX-800))d=-w.D;
                if(d<cost){best=w;cost=d;}
            }
            if(best==null)break;
            Dispatch(best,m);
        }
        return true;
    }
    bool IsGift(int id){foreach(var m in Meals)if(m.Id==id)return m.Gift;return false;}
    void Dispatch(Worker a,Crumb m){
        if(a.Seek!=m.Id){
            ReleaseClaim(a);
            m.Claims++;
        }
        a.Seek=m.Id;a.Wait=0;
        if(m.Route>=0){a.Goal=m.Route;return;}
        if(a.Route<0){
            int start=a.Exit==0?800:881;
            if(Math.Sign(a.TargetX-start)!=Math.Sign(m.X-start) || a.D>Math.Abs(m.X-start)+Nest.Exit.Length-1){
                a.Goal=0;return;
            }
        }
        a.Goal=-1;a.TargetX=m.X;
    }
    void ReleaseClaim(Worker a){
        if(a.Seek!=0)foreach(var m in Meals)if(m.Id==a.Seek)m.Claims--;
        a.Seek=0;
    }
    void Assign(Worker a){
        if(a.Seek>0){
            foreach(var m in Meals)if(m.Id==a.Seek){Dispatch(a,m);return;}
            a.Seek=0;
        }
        if(a.Soldier&&(Workers.Count>10||a.Post!=0)){Guard(a);return;}
        if(Emergency!=null && !Emergency.Fighting && a.Id%3!=0){
            a.Goal=Emergency.Room;
            if(a.Goal<0 && a.Route<0 && a.TargetX!=Emergency.X){
                // Return to the junction before taking the alarm trail.
                a.Goal=2;return;
            }
            if(a.Goal<0)a.TargetX=Emergency.X;
            if(a.Route==a.Goal){
                RescueVisit(a);
                if(MoveEgg(a))return;
                a.Load=2;
                a.Goal=a.Route<0?2:-1;
                if(a.Goal<0)a.TargetX=806+Roll(23);
            }
            return;
        }
        if((a.Nurse||Workers.Count<=10||BroodStock[Brood]==0) && Food>1 && NurseTask(a))return;
        if(Meals.Count>0){
            bool scout=a.Id%3==0||Workers.Count<5||Food<10||Rand()<.1;
            Crumb found=null;
            foreach(var m in Meals){
                if(m.Claims>=m.Units || (Blocked&&m.Route<0))continue;
                if(!scout && (m.Trail<=0 || Rand()>m.Trail))continue;
                if(found==null||m.Gift&&!found.Gift||m.Gift==found.Gift&&m.Trail>found.Trail)found=m;
            }
            if(found!=null){Dispatch(a,found);return;}
        }
        if(CanDig && (a.Id%6==1 || Rand()<.035)){a.Goal=Rooms;return;}
        if(a.Id%7==0 && a.Route>=0 && Cold<.55&&!Blocked&&(!Dark||Rand()<.22)){
            a.Goal=-1;a.TargetX=155+Roll(1290);
            if(surfaceSpeed<.7)a.TargetX=Nest.Door+(int)((a.TargetX-Nest.Door)*surfaceSpeed);
            if(Protected(Zone.Trail))a.TargetX=480+Roll(258);
            return;
        }
        a.Goal=Roll(OpenRooms);
        if(Cold>.6)a.Goal=Math.Max(3,a.Goal);
        if(a.Goal==a.Route)a.Goal=(a.Goal+1)%OpenRooms;
    }
    void Arrive(Worker a){
        a.Wait=.5+Rand()*3;
        if(a.Route==Rooms && a.Load==0 && a.Seek==0 && CanDig){Excavate(a);return;}
        if(a.Load!=0){
            if(a.Load==4 && a.Route<0)Deposit(a);
            if(a.Load==3 && a.Route>=0){BroodStock[a.Route]++;EggsMoved++;}
            if(a.Load==1){
                Food=Math.Min(120,Food+1);Delivered++;
                if(a.CarryingGift){
                    if(NurseryHours<=0)Log("Workers brought your food to the nursery. More brood can grow.");
                    NurseryHours=Math.Min(36,NurseryHours+2.4);
                }
            }
            a.CarryingGift=false;
            a.Load=0;
        }else if(a.Seek>0){
            for(int j=0;j<Meals.Count;j++){
                var m=Meals[j];
                if(m.Id!=a.Seek)continue;
                if(a.Route!=m.Route || (m.Route<0&&a.TargetX!=m.X)){Dispatch(a,m);return;}
                m.Claims--;
                m.Trail=Unit(m.Trail+.65);
                a.CarryingGift=m.Gift;
                a.Load=1;if(--m.Units==0)Meals.RemoveAt(j);break;
            }
            a.Seek=0;
            if(a.Load==1){a.Goal=Protected(Zone.Store)&&a.Id%2==0?2:0;a.Wait=.28;return;}
        }
        Assign(a);
    }
    void Move(Worker a,double dt){
        if(a.Stranded || OnPost(a))return;
        double baseSpeed=15+a.Id%9*1.35;
        bool detailed=dt<=1;
        // A split step always stops at a junction or delivery before it can continue.
        for(int turns=0;turns<32&&dt>.000001;turns++){
            double rest=Math.Min(a.Wait,dt);a.Wait-=rest;dt-=rest;
            if(rest>0)a.Effort=0;
            if(dt<=0)break;
            bool outbound=a.Route==a.Goal;
            double speed=baseSpeed*Pace(a)*(a.Load==0?1:.82);
            if(a.Seek>0)speed*=1.32;
            if(a.Post>0)speed*=1.38;
            double target=outbound?(a.Route==Rooms?Cut:a.End):Map.Common(a.Route,a.Goal);
            if(!outbound&&target>a.D)target=a.D;
            double length=Math.Abs(a.D-target);
            a.Direction=a.D<=target?1:-1;
            // Long catch-up steps use the average pace instead of sampling one
            // momentary hesitation for the duration of a whole trip.
            if(detailed&&length>0)speed*=WalkingEffort(a,dt,length,outbound);
            double delta=Math.Min(dt*speed,length);
            a.D+=a.Direction*delta;a.Gait=(a.Gait+delta*(.88+.035*(a.Id%5)))%6.283185;dt-=delta/speed;
            if(delta<length)break;
            if(outbound){
                if(OnPost(a)){a.Wait=0;break;}
                Arrive(a);
            }
            else{
                a.Route=a.Goal;
                if(a.Route<0)a.Exit=Protected(Zone.Entry)&&(Blocked||a.Id%3==0)?1:0;
            }
        }
    }
    internal void Step(double dt){
        if(dt<=0||Paused)return;
        if(Emergency!=null&&dt>5){
            while(dt>0){double part=Math.Min(5,dt);Step(part);dt-=part;}
            return;
        }
        Time+=dt;
        NurseryHours=Math.Max(0,NurseryHours-dt/3600);
        WeatherBanks(dt);
        if(Weather!=Sky.Storm)DryPeriod+=dt;
        Cold+=((Temperature<=1?1:Temperature>=9?0:(9-Temperature)/8.0)-Cold)*(1-Math.Exp(-dt/240));
        Snow+=((Weather==Sky.Snow||Temperature<0?1:0)-Snow)*(1-Math.Exp(-dt/(Temperature>2?100:38)));
        Wet+=((Rain?1:Weather==Sky.Heat?.04:Biome==1?.55:Biome==2?.20:.36)-Wet)*(1-Math.Exp(-dt/900));
        UpdateGround(dt);
        double activity=1-.78*Cold;
        NextFood-=dt;
        if(NextFood<=0){
            NextFood=(720+Rand()*670)*(Biome==2?1.18:1)*(Dark?1.55:1)/
                (activity*(1+1.15*Unit((Workers.Count-65)/175.0)));
            if((Weather!=Sky.Heat&&Weather!=Sky.Storm||Rand()<.22)&&Meals.Count<6&&Food<95){
                double draw=Rand();
                int source=Mild&&!Dark&&Biome!=2&&draw<.22?1:draw>.89&&Cold<.4?2:0;
                int x=150+Roll(1300);
                Drop(x,false,source);
                if(source!=0)Log((source==1?"Aphids are dropping honeydew":"Scouts found a fallen beetle")+
                    (x<800?" west of the nest.":" east of the nest."));
            }
        }
        for(int i=Meals.Count-1;i>=0;i--){
            Meals[i].Age+=dt;
            Meals[i].Trail=Math.Max(0,Meals[i].Trail-dt/(Rain?35:210));
            if(Meals[i].Age>7200)Meals.RemoveAt(i);
        }
        int count=Workers.Count;
        if(dt<=1)SpaceOnTrails();
        Food=Math.Max(0,Food-(count+.8)*dt*activity/49200*(Weather==Sky.Heat?1.65:1));
        Hungry=Food>0?Math.Max(0,Hungry-dt*3):Hungry+dt*activity;
        for(int i=count-1;i>=0;i--){
            var a=Workers[i];a.Map=Map;a.Lifetime-=dt*activity;
            if(a.Lifetime<=0||Hungry>14400&&Rand()<dt/26000){
                ReleaseClaim(a);
                Workers.RemoveAt(i);
                if(Workers.Count==0)Log("The queen is alone and living on her reserves.");
            }else Move(a,dt);
        }
        Hazards(dt);
        count=Workers.Count;
        if(count==0){
            QueenRest+=dt*activity;
            if(QueenRest>=3600&&Temperature<32&&!Blocked){
                Hatch();Food=Math.Max(4,Food);Hungry=QueenRest=0;
                Log("The queen raised a new worker from her reserves.");
            }
            return;
        }
        if(Emergency!=null||Building>=0||Food<.75)return;
        double effort=dt*activity*(Weather==Sky.Heat||Weather==Sky.Storm?.18:1)*Math.Min(1,Food/6);
        RaiseBrood(effort);
        if(Rooms==Nest.Count){
            Recycle+=effort;
            if(Recycle>=172800){
                // Stop dispatching traffic first. Let active deliveries finish.
                foreach(var a in Workers)if(a.Route==Rooms-1||a.Goal==Rooms-1)return;
                foreach(var m in Meals)if(m.Route==Rooms-1)return;
                Recycle=0;Rooms--;Dig=0;Rebuilt++;
                PrepareMap();
                Log("An old tunnel has filled in. The workers are digging again.");
            }
        }
    }
}
}
