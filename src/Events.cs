using System;
using System.Collections.Generic;
using System.Drawing;

namespace Antcol {
public enum Zone { Roof, Flood, Entry, Trail, Heat, Store }
internal class Risk {
    internal readonly string Name,Work;
    internal readonly Zone Area;
    internal readonly Func<Colony,bool> Possible;
    internal readonly double Impact;
    internal readonly int Strength,Meat;
    internal Risk(string name,Zone area,string work,Func<Colony,bool> possible,double impact,int strength=0,int meat=0){
        Name=name;Area=area;Work=work;Possible=possible;Impact=impact;
        Strength=strength;Meat=meat;
    }
}
public partial class Incident {
    public int Kind,Room,X,Lost;
    internal int Trapped(List<Worker> workers){
        int n=0;foreach(var w in workers)if(w.Stranded)n++;
        return n;
    }
    public int Visits,Freed;
    public double Remaining,Duration;
    public bool Helped;
    internal Risk Risk {get{return Colony.Risks[Kind];}}
}
public partial class Colony {
    // One shared hazard clock. Adding another type changes the mix, never the rate.
    internal static readonly Risk[] Risks={
        new Risk("Side tunnel collapse",Zone.Roof,"Digging from both sides",c=>c.Rooms>7,.72),
        new Risk("Flash flood",Zone.Flood,"Moving brood uphill and draining water",c=>c.Weather==Sky.Storm&&!c.StormUsed&&!c.Stale,.80),
        new Risk("Leaf across the entrance",Zone.Entry,"Lifting the leaf in stages",c=>c.Wind>=7,.24),
        new Risk("Hunting spider on the trail",Zone.Trail,"Surrounding the spider",c=>c.Cold<.4,.77,155,12),
        new Risk("Overheated nursery",Zone.Heat,"Carrying brood into cooler soil",c=>c.Temperature>=28,.58),
        new Risk("Damp food stores",Zone.Store,"Removing spoiled seeds",c=>c.Wet>.6&&c.Food>8,.26),
        new Risk("Shifting pebble",Zone.Roof,"Digging around the stone",c=>c.Rooms>=10,.65),
        new Risk("Snowmelt in the nest",Zone.Flood,"Digging a drain",c=>c.Snow>.08&&c.Temperature>1,.52),
        new Risk("Lodged pine needle",Zone.Entry,"Dragging away needles and twigs",c=>c.Biome==1,.15),
        new Risk("Toad by the trail",Zone.Trail,"Driving the toad back",c=>c.Wet>.43&&c.Temperature>6,.72,290),
        new Risk("Cracks in dry soil",Zone.Heat,"Sealing gaps with damp soil",c=>c.Wet<.24,.45),
        new Risk("Seed thieves",Zone.Store,"Guarding the pantry",c=>c.Food>28,.46,110,5),
        new Risk("Root breaking through the roof",Zone.Roof,"Digging along the root",c=>c.Biome!=2&&c.Rooms>9,.48),
        new Risk("Groundwater seepage",Zone.Flood,"Banking up the lower chambers",c=>c.Saturation>=.60&&c.Rain&&!c.Stale&&!c.SeepUsed&&c.Weather!=Sky.Storm,.59),
        new Risk("Frozen entrance",Zone.Entry,"Widening a crack in the ice",c=>c.Cold>.68,.33),
        new Risk("Rival colony",Zone.Trail,"Holding the foraging trail",c=>c.Workers.Count>40&&c.Cold<.6,.59,330,9),
        new Risk("Drifting sand",Zone.Entry,"Clearing sand",c=>c.Biome==2&&c.Wind>4,.28),
        new Risk("Mites among the seeds",Zone.Store,"Sorting and moving food",c=>c.Food>17&&c.Temperature>12,.31),
        new Risk("Weak wall failure",Zone.Roof,"Building earthen supports",c=>c.Rooms>13,.66),
        new Risk("Bird scratching up the soil",Zone.Entry,"Restoring the entrance",c=>c.Cold<.5,.51),
        new Risk("Beetle in a tunnel",Zone.Roof,"Breaking through the beetle's shell",c=>c.Cold<.45,.42,115,8),
        new Risk("Rainwater following a root",Zone.Flood,"Sealing the root channel",c=>c.Biome!=2&&c.Weather==Sky.Rain&&!c.Stale,.49),
        new Risk("Fallen branch on the trail",Zone.Trail,"Clearing a path around the branch",c=>c.Wind>5&&c.Biome!=2,.45),
        new Risk("Flea beetles in storage",Zone.Store,"Defending the stores",c=>c.Food>14&&c.Cold<.4,.29,75,4),
        new Risk("Deep nest collapse",Zone.Roof,"Digging out buried chambers",c=>c.Workers.Count>=85&&c.Rooms>=16,.97),
        new Risk("Centipede raid",Zone.Trail,"Defending the nest entrance",c=>c.Workers.Count>=45&&c.Cold<.55,.86,530,24)
    };
    internal static readonly string[] Fix={
        "Reinforced passage","Raised flood barrier","Second exit",
        "Sheltered trail","Deeper nursery","Split food cache"
    };
    public const double Cooldown=3*3600;
    public double Quiet=2*3600,CheckIn=600,Water,BuildProgress,DryPeriod=1800;
    public double RiskExposure;
    public int PreviousKind=-1;
    public int LastKind=-1,Remember=-1,Building=-1,Incidents,LastRoom;
    public double[] Protection=new double[6];
    public int[] ProtectedRoom=new int[6];
    public bool StormUsed;
    public Incident Emergency;
    // One-based so older saves have no pending incident. The selection is
    // made at the original hazard roll, before weather or food can change.
    public int PendingRisk;
    public double WarningSeconds;
    bool skipping;
    internal bool Protected(Zone z){return Protection[(int)z]>.1;}
    internal bool Issue(Zone z){return Emergency!=null&&Emergency.Risk.Area==z;}
    internal bool Blocked{get{return Issue(Zone.Entry)&&!Protected(Zone.Entry);}}
    internal double Danger(Risk r,int room){
        double shield=Protection[(int)r.Area];
        if(r.Area==Zone.Roof&&room!=ProtectedRoom[(int)r.Area])shield*=.15;
        return r.Impact*(1-.83*shield);
    }
    internal bool Start(int kind){
        if(Emergency!=null||PendingRisk!=0||!Risks[kind].Possible(this))return false;
        if(skipping){
            PendingRisk=kind+1;
            WarningSeconds=3;
            return true;
        }
        BeginIncident(kind);
        return true;
    }
    void BeginPending(){
        int kind=PendingRisk-1;
        PendingRisk=0;WarningSeconds=0;
        BeginIncident(kind);
    }
    void BeginIncident(int kind){
        var r=Risks[kind];
        int room=-1,x=800;
        if(r.Area==Zone.Roof){
            room=2+Roll(Rooms-2);
            // More heavily used chambers have a higher risk of subsidence.
            foreach(var a in Workers)if(a.Route>=2&&a.Route<Rooms&&Rand()<.3)room=a.Route;
        }
        if(r.Area==Zone.Trail){
            x=530+Roll(530);
            foreach(var a in Workers)if(a.Route<0&&a.D>Nest.Exit.Length){x=(int)a.At(a.D).X;break;}
        }
        if(kind==25)x=Nest.Door+(Roll(2)==0?-1:1)*(102+Roll(135));
        x=Math.Max(65,Math.Min(1535,x));
        if(r.Area==Zone.Flood)room=Map.Deepest(Rooms);
        if(r.Area==Zone.Heat)room=Brood;
        if(r.Area==Zone.Store)room=0;
        double severity=Danger(r,room),duration=(150+Rand()*450)*(.6+severity);
        if(kind==1)StormUsed=true;
        if(kind==13)SeepUsed=true;
        if(r.Area==Zone.Flood)Water=severity*(r.Name=="Flash flood"?1-.023*Math.Min(WestBank,EastBank):1);
        if(r.Area==Zone.Store&&r.Strength==0)Food*=1-severity;
        Emergency=new Incident{Kind=kind,X=x,Room=room,Remaining=duration,Duration=duration};
        PreviousKind=LastKind;LastKind=kind;Incidents++;Quiet=Cooldown;RiskExposure=0;
        if(kind==24)BuryNest();
        else foreach(var a in Workers){
            PointF p=Position(a,a.D);
            bool exposed=a.Route==room&&a.D>a.End-60;
            if(r.Area==Zone.Flood)exposed=p.Y>=Map.Room(room).Y-48&&p.Y>480;
            if(r.Area==Zone.Trail)exposed=p.Y<300&&Math.Abs(p.X-x)<160;
            if(r.Area==Zone.Entry)exposed=p.Y<344&&Math.Abs(p.X-800)<62;
            if(!exposed)continue;
            if(Rand()<severity && !(a.Soldier&&r.Strength>0))a.Stranded=true;
        }
        if(r.Strength>0)SoundAlarm(Emergency);
        Log(r.Name+". "+r.Work+".");
    }
    internal bool ClearObstacle(){
        if(Emergency==null||Emergency.Helped||Emergency.Strength>0)return false;
        Emergency.Helped=true;Emergency.Remaining*=.24;Water*=.45;
        foreach(var a in Workers)if(a.Stranded&&Rand()<.8)a.Stranded=false;
        Log("You opened a route for the rescue team.");return true;
    }
    void RescueVisit(Worker rescuer){
        // A group of workers can prise a nestmate loose at the incident site.
        var e=Emergency;
        if(++e.Visits%9!=0)return;
        PointF p=Position(rescuer,rescuer.D);
        foreach(var trapped in Workers){
            if(!trapped.Stranded)continue;
            PointF q=Position(trapped,trapped.D);
            if(Math.Abs(p.X-q.X)>65||Math.Abs(p.Y-q.Y)>45)continue;
            trapped.Stranded=false;
            trapped.Wait=2;
            rescuer.Wait=3;
            e.Freed++;
            break;
        }
    }
    void Hazards(double dt){
        for(int i=0;i<Protection.Length;i++)Protection[i]=Math.Max(0,Protection[i]-dt/(40*86400));
        Quiet=Math.Max(0,Quiet-dt);
        if(Water>0)Water=Math.Max(0,Water-dt/(Rain?1600:340));
        if(PendingRisk!=0){
            if(skipping)return;
            WarningSeconds=Math.Max(0,WarningSeconds-dt);
            if(WarningSeconds==0)BeginPending();
            return;
        }
        if(Emergency!=null){
            var e=Emergency;
            if(e.Fighting)Fight(e,dt);
            if(e.Strength>0&&!e.Fighting)foreach(var a in Workers)a.Stranded=false;
            double team=Math.Min(1,Workers.Count/30.0);
            e.Remaining-=dt*(.45+team);
            for(int i=Workers.Count-1;i>=0;i--){
                var a=Workers[i];if(!a.Stranded)continue;
                if(Rand()<dt/e.Duration*(e.Kind==24?.003:.22+.46*team))a.Stranded=false;
                else if(e.Remaining<=0||Rand()<dt/e.Duration*(e.Kind==24?2.1:.7)){
                    ReleaseClaim(a);
                    Workers.RemoveAt(i);e.Lost++;
                }
            }
            if(e.Remaining>0)return;
            if(e.Strength>0)EndFight(e);
            Log(e.Risk.Name+" ended. "+(e.Freed>0?e.Freed+" freed by nestmates. ":"")+
                (e.Lost==0?"Every worker survived.":e.Lost+" workers lost."));
            if(e.Lost>=2){Remember=e.Kind;LastRoom=e.Room;}
            // Return to the last lethal weakness first if its protection has worn away.
            bool restore=e.Lost<2&&Remember>=0&&Protection[(int)Risks[Remember].Area]<=.2;
            Building=(int)(restore?Risks[Remember].Area:e.Risk.Area);
            BuildProgress=0;ProtectedRoom[Building]=restore?LastRoom:e.Room;
            Log("New construction started. "+Fix[Building]+".");
            Emergency=null;Quiet=Cooldown;return;
        }
        if(Building>=0){
            BuildProgress+=dt/3900*Math.Min(1,Workers.Count/16.0)*(1-Cold*.6);
            Protection[Building]=Math.Max(Protection[Building],Math.Min(1,BuildProgress));
            if(BuildProgress>=1){Log(Fix[Building]+" is ready.");Building=-1;BuildProgress=0;}
            return;
        }
        if(Quiet>0||Workers.Count<14||Rooms<6)return;
        // Integrate exposure over actual elapsed simulation time, including
        // coarse background ticks. A busy trail attracts more predators.
        double activity=.60+.89*Unit(Workers.Count/280.0)+.16*Unit(NurseryHours/12);
        if(Weather==Sky.Storm||Weather==Sky.Heat)activity*=1.32;
        else if(Rain||Wind>6)activity*=1.12;
        else if(Mild&&!Dark)activity*=1.09;
        RiskExposure+=dt*activity*(1-.5*Cold)/(13.8*3600);
        CheckIn-=dt;
        if(CheckIn>0)return;
        CheckIn=300+Rand()*600;
        double chance=1-Math.Exp(-RiskExposure);
        RiskExposure=0;
        if(Rand()>=chance)return;
        int chosen=-1;
        double total=0;
        for(int i=0;i<Risks.Length;i++){
            Risk risk=Risks[i];
            if(i==LastKind||!risk.Possible(this))continue;
            double weight=i==PreviousKind?.18:1;
            if(risk.Area==Zone.Flood)weight*=Rain?(i==13?5+24*Saturation:3+5*Saturation):2;
            if(risk.Area==Zone.Entry&&Wind>6)weight*=2;
            if(risk.Area==Zone.Trail)weight*=Dark?.6:1+Meals.Count*.45;
            if(risk.Area==Zone.Store)weight*=.6+Food/100;
            if(risk.Area==Zone.Roof)weight*=.65+Wet;
            if(i==4||i==14)weight*=4;
            if(i==24)weight*=.28+.32*Wet;
            if(i==25)weight*=.75;
            total+=weight;
            if(Rand()*total<weight)chosen=i;
        }
        if(chosen>=0)Start(chosen);
    }
}
}
