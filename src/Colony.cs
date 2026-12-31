using System;
using System.Collections.Generic;
using System.Drawing;

namespace Antcol {
public enum Sky { Sun, Cloud, Rain, Storm, Wind, Heat, Snow }

public class Crumb {
    public int Id, X, Units;
    public bool Gift;
    public double Age,Trail;
}
public class Worker {
    public int Id, Route, Goal, Seek, Load;
    public double D, Wait, Lifetime, Gait;
    public int TargetX, Exit, Direction=1;
    public bool Stranded;
    internal PointF At(double dist) {
        if(Route>=0)return Nest.At(Nest.Paths[Route],dist);
        PointF[] road=Exit==0?Nest.Exit:Nest.Spare;
        if(dist<road.Length-1)return Nest.At(road,dist);
        int start=Exit==0?800:881;
        float x=start+Math.Sign(TargetX-start)*(float)(dist-road.Length+1);
        return new PointF(x,Nest.SoilY(x));
    }
    internal double End {
        get { return Route>=0?Nest.Paths[Route].Length-1:
          (Exit==0?Nest.Exit.Length:Nest.Spare.Length)-1+Math.Abs(TargetX-(Exit==0?800:881)); }
    }
}

public partial class Colony {
    public const int Limit=88;
    internal static readonly string[] Biomes={"Meadow","Woodland","Dunes"};
    internal static readonly string[] Weathers={"Sun","Overcast","Rain","Downpour","Wind","Heat","Snow"};
    public int Version=1,Biome,Rooms=5,Serial,Rebuilt,Delivered;
    public double Time,Food=30,Wet=.38,Cold,Snow,Dig=.14,NextFood=640,Hungry,Incubation=.34,QueenRest,Recycle;
    public Sky Weather;
    public int Temperature=21;
    public double Wind=2;
    public bool Night,Local,Paused,Eco=true,Stale;
    public string Place="";
    public double Lat,Lon;
    public long Updated;
    public uint Seed=234087;
    public List<Crumb> Meals=new List<Crumb>();
    public List<Worker> Workers=new List<Worker>();
    public List<string> History=new List<string>();
    internal double Rand(){
        uint x=Seed;x^=x<<13;x^=x>>17;x^=x<<5;Seed=x;return x/4294967296.0;
    }
    internal int Roll(int n){return (int)(Rand()*n);}
    internal static double Unit(double v){return Math.Max(0,Math.Min(1,v));}
    internal static Colony Create(uint seed){
        var c=new Colony{Seed=seed==0?1:seed};
        c.Log("The queen has settled beneath the meadow.");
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
        Worker a=new Worker{Id=++Serial,Route=1,Goal=1,Lifetime=86400*(7+Rand()*13),Gait=Rand()*10};
        a.D=a.End-4;Workers.Add(a);return a;
    }
    internal void Log(string s){
        History.Insert(0,String.Format("Day {0}  ·  {1:00}:{2:00}|{3}",1+(int)Time/86400,(int)Time/3600%24,(int)Time/60%60,s));
        if(History.Count>48)History.RemoveAt(History.Count-1);
    }
    internal void SetSky(Sky sky){
        Local=false;Stale=false;Night=false;Updated=0;Lat=Lon=0;Place="";
        SetWeather(sky,new int[]{21,16,13,16,12,34,-5}[(int)sky],new int[]{2,3,4,11,15,2,3}[(int)sky]);
    }
    internal void SetWeather(Sky sky,int temp,double wind){
        if(Weather!=sky && sky==Sky.Storm && DryPeriod>=1800)StormUsed=false;
        if(sky==Sky.Storm)DryPeriod=0;
        Weather=sky;Temperature=temp;Wind=wind;
    }
    internal bool Rain {get{return Weather==Sky.Storm||Weather==Sky.Rain;}}
    internal int Brood {get{return Water>.08||Issue(Zone.Flood)?1:(Cold>.5||Issue(Zone.Heat)||Protected(Zone.Heat)?Math.Min(6,Rooms-1):2);}}
    internal int Capacity {get{return Math.Min(Limit,12+Rooms*4);}}
    internal int Tip {get{return Math.Min(Rooms,Nest.Count-1);}}
    internal double Cut {get{return Nest.Fork[Tip]+(Nest.Paths[Tip].Length-1-Nest.Fork[Tip])*Unit(Dig/.82);}}
    internal bool Drop(int x,bool gift){
        if(Meals.Count>=12)return false;
        Crumb m=new Crumb{Id=++Serial,X=Math.Max(20,Math.Min(x,1580)),Units=gift?5:3,Gift=gift};
        Meals.Add(m);
        if(gift)for(int j=0;j<3;j++){
            Worker best=null;double cost=double.MaxValue;
            foreach(Worker w in Workers){
                if(w.Load!=0||w.Stranded||w.Seek==m.Id||w.Seek!=0&&IsGift(w.Seek))continue;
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
        a.Seek=m.Id;a.Wait=0;
        if(a.Route<0){
            int start=a.Exit==0?800:881;
            if(Math.Sign(a.TargetX-start)!=Math.Sign(m.X-start) || a.D>Math.Abs(m.X-start)+Nest.Exit.Length-1){
                a.Goal=0;return;
            }
        }
        a.Goal=-1;a.TargetX=m.X;
    }
    void Assign(Worker a){
        if(a.Seek>0){
            foreach(var m in Meals)if(m.Id==a.Seek){Dispatch(a,m);return;}
            a.Seek=0;
        }
        if(Emergency!=null && a.Id%3!=0){
            a.Goal=Emergency.Room;
            if(a.Goal<0)a.TargetX=Emergency.X;
            if(a.Route==a.Goal){
                a.Load=Issue(Zone.Flood)||Issue(Zone.Heat)?3:2;
                a.Goal=a.Load==3?Brood:(a.Route<0?2:-1);
                if(a.Goal<0)a.TargetX=806+Roll(23);
            }
            return;
        }
        if(!Blocked && Meals.Count>0){
            bool scout=a.Id%3==0||Workers.Count<5||Food<10||Rand()<.1;
            Crumb found=null;
            foreach(var m in Meals){
                if(!scout && (m.Trail<=0 || Rand()>m.Trail))continue;
                int claims=0;foreach(var w in Workers)if(w.Seek==m.Id)claims++;
                if(claims>=m.Units)continue;
                if(found==null||m.Gift&&!found.Gift||m.Gift==found.Gift&&m.Trail>found.Trail)found=m;
            }
            if(found!=null){Dispatch(a,found);return;}
        }
        if(CanDig && (a.Id%6==1 || Rand()<.035)){a.Goal=Rooms;return;}
        if(a.Id%7==0 && a.Route>=0 && Cold<.55&&!Blocked){
            a.Goal=-1;a.TargetX=155+Roll(1290);
            if(Protected(Zone.Trail))a.TargetX=480+Roll(258);
            return;
        }
        if(a.Id%5==2 && a.Route==3){a.Load=3;a.Goal=Brood;return;}
        a.Goal=Roll(Rooms);
        if(Cold>.6)a.Goal=Math.Max(3,a.Goal);
        if(a.Goal==a.Route)a.Goal=(a.Goal+1)%Rooms;
    }
    void Arrive(Worker a){
        a.Wait=.5+Rand()*3;
        if(a.Route==Rooms && a.Load==0 && a.Seek==0 && CanDig){Excavate(a);return;}
        if(a.Load!=0){
            if(a.Load==4 && a.Route<0)Deposit(a);
            if(a.Load==1){Food=Math.Min(120,Food+1);Delivered++;}
            a.Load=0;
        }else if(a.Seek>0&&a.Route<0){
            for(int j=0;j<Meals.Count;j++){
                var m=Meals[j];
                if(m.Id!=a.Seek)continue;
                m.Trail=Unit(m.Trail+.65);
                a.Load=1;if(--m.Units==0)Meals.RemoveAt(j);break;
            }
            a.Seek=0;
            if(a.Load==1){a.Goal=Protected(Zone.Store)&&a.Id%2==0?2:0;a.Wait=.28;return;}
        }
        Assign(a);
    }
    void Move(Worker a,double dt){
        if(a.Stranded)return;
        double speed=(15+a.Id%9*1.35)*(1-Cold*.66)*(a.Load==0?1:.82);
        if(Weather==Sky.Heat && a.Route<0)speed*=.75;
        if(WaitingForHelp(a))speed*=.48;
        if(a.Seek>0)speed*=1.32;
        // A split step always stops at a junction or delivery before it can continue.
        for(int turns=0;turns<32&&dt>.000001;turns++){
            double rest=Math.Min(a.Wait,dt);a.Wait-=rest;dt-=rest;
            if(dt<=0)break;
            bool outbound=a.Route==a.Goal;
            double target=outbound?(a.Route==Rooms?Cut:a.End):Nest.Common(a.Route,a.Goal);
            if(!outbound&&target>a.D)target=a.D;
            double length=Math.Abs(a.D-target),delta=Math.Min(dt*speed,length);
            a.Direction=a.D<=target?1:-1;
            a.D+=a.Direction*delta;a.Gait=(a.Gait+delta*.99)%6.283185;dt-=delta/speed;
            if(delta<length)break;
            if(outbound)Arrive(a);
            else{
                a.Route=a.Goal;
                if(a.Route<0)a.Exit=Protected(Zone.Entry)&&(Blocked||a.Id%3==0)?1:0;
            }
        }
    }
    internal void Step(double dt){
        if(dt<=0||Paused)return;
        Time+=dt;
        WeatherBanks(dt);
        if(Weather!=Sky.Storm)DryPeriod+=dt;
        Cold+=((Temperature<=1?1:Temperature>=9?0:(9-Temperature)/8.0)-Cold)*(1-Math.Exp(-dt/240));
        Snow+=((Weather==Sky.Snow||Temperature<0?1:0)-Snow)*(1-Math.Exp(-dt/(Temperature>2?100:38)));
        Wet+=((Rain?1:Weather==Sky.Heat?.04:Biome==1?.55:Biome==2?.20:.36)-Wet)*(1-Math.Exp(-dt/900));
        double activity=1-.78*Cold;
        NextFood-=dt;
        if(NextFood<=0){
            NextFood=(840+Rand()*540)*(Biome==2?1.18:1)/activity;
            if((Weather!=Sky.Heat&&Weather!=Sky.Storm||Rand()<.22)&&Meals.Count<6&&Food<95)
                Drop(150+Roll(1300),false);
        }
        for(int i=Meals.Count-1;i>=0;i--){
            Meals[i].Age+=dt;
            Meals[i].Trail=Math.Max(0,Meals[i].Trail-dt/(Rain?35:210));
            if(Meals[i].Age>7200)Meals.RemoveAt(i);
        }
        int count=Workers.Count;
        Food=Math.Max(0,Food-(count+.8)*dt*activity/34800*(Weather==Sky.Heat?1.65:1));
        Hungry=Food>0?Math.Max(0,Hungry-dt*3):Hungry+dt*activity;
        for(int i=count-1;i>=0;i--){
            var a=Workers[i];a.Lifetime-=dt*activity;
            if(a.Lifetime<=0||Hungry>14400&&Rand()<dt/26000){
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
        if(count<Capacity){
            Incubation+=effort/7950*Math.Min(1,4.0*(1-(double)count/Capacity));
            if(Incubation>=1){Hatch();Food-=.4;Incubation=0;}
        }
        if(Rooms==Nest.Count){
            Recycle+=effort;
            if(Recycle>=172800){
                // Only reclaim an unoccupied terminal branch.
                foreach(var a in Workers)if(a.Route==Rooms-1||a.Goal==Rooms-1)return;
                Recycle=0;Rooms--;Dig=0;Rebuilt++;
                Log("An old tunnel has filled in. The workers are digging again.");
            }
        }
    }
}
}
