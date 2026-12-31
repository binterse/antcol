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
    internal Risk(string name,Zone area,string work,Func<Colony,bool> possible,double impact){
        Name=name;Area=area;Work=work;Possible=possible;Impact=impact;
    }
}
public class Incident {
    public int Kind,Room,X,Lost;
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
        new Risk("Hunting spider on the trail",Zone.Trail,"Guiding foragers to safety",c=>c.Cold<.4,.77),
        new Risk("Overheated nursery",Zone.Heat,"Carrying brood into cooler soil",c=>c.Temperature>=28,.58),
        new Risk("Damp food stores",Zone.Store,"Removing spoiled seeds",c=>c.Wet>.6&&c.Food>8,.26),
        new Risk("Shifting pebble",Zone.Roof,"Digging around the stone",c=>c.Rooms>=10,.65),
        new Risk("Snowmelt in the nest",Zone.Flood,"Digging a drain",c=>c.Snow>.08&&c.Temperature>1,.52),
        new Risk("Lodged pine needle",Zone.Entry,"Dragging away needles and twigs",c=>c.Biome==1,.15),
        new Risk("Toad by the trail",Zone.Trail,"Sheltering under plants",c=>c.Wet>.43&&c.Temperature>6,.72),
        new Risk("Cracks in dry soil",Zone.Heat,"Sealing gaps with damp soil",c=>c.Wet<.24,.45),
        new Risk("Seed thieves",Zone.Store,"Moving seeds to a side chamber",c=>c.Food>28,.46),
        new Risk("Root breaking through the roof",Zone.Roof,"Digging along the root",c=>c.Biome!=2&&c.Rooms>9,.48),
        new Risk("Groundwater seepage",Zone.Flood,"Banking up the lower chambers",c=>c.Wet>.84&&c.Rain&&!c.Stale&&c.Weather!=Sky.Storm,.59),
        new Risk("Frozen entrance",Zone.Entry,"Widening a crack in the ice",c=>c.Cold>.68,.33),
        new Risk("Rival colony",Zone.Trail,"Avoiding a contested trail",c=>c.Workers.Count>40&&c.Cold<.6,.59),
        new Risk("Drifting sand",Zone.Entry,"Clearing sand",c=>c.Biome==2&&c.Wind>4,.28),
        new Risk("Mites among the seeds",Zone.Store,"Sorting and moving food",c=>c.Food>17&&c.Temperature>12,.31),
        new Risk("Weak wall failure",Zone.Roof,"Building earthen supports",c=>c.Rooms>13,.66),
        new Risk("Bird scratching up the soil",Zone.Entry,"Restoring the entrance",c=>c.Cold<.5,.51),
        new Risk("Beetle in a tunnel",Zone.Roof,"Driving out the intruder",c=>c.Cold<.45,.42),
        new Risk("Rainwater following a root",Zone.Flood,"Sealing the root channel",c=>c.Biome!=2&&c.Weather==Sky.Rain&&!c.Stale,.49),
        new Risk("Fallen branch on the trail",Zone.Trail,"Clearing a path around the branch",c=>c.Wind>5&&c.Biome!=2,.45),
        new Risk("Flea beetles in storage",Zone.Store,"Emptying the affected chamber",c=>c.Food>14&&c.Cold<.4,.29)
    };
    internal static readonly string[] Fix={
        "Reinforced passage","Raised flood barrier","Second exit",
        "Sheltered trail","Deeper nursery","Split food cache"
    };
    public const double Cooldown=72*3600;
    public double Quiet=18*3600,CheckIn=600,Water,BuildProgress,DryPeriod=1800;
    public int LastKind=-1,Remember=-1,Building=-1,Incidents,LastRoom;
    public double[] Protection=new double[6];
    public int[] ProtectedRoom=new int[6];
    public bool StormUsed;
    public Incident Emergency;
    internal bool Protected(Zone z){return Protection[(int)z]>.1;}
    internal bool Issue(Zone z){return Emergency!=null&&Emergency.Risk.Area==z;}
    internal bool Blocked{get{return Issue(Zone.Entry)&&!Protected(Zone.Entry);}}
    bool WaitingForHelp(Worker a){return (Blocked && a.Route<0)||Water>.35&&a.Route>=4;}
    internal double Danger(Risk r,int room){
        double shield=Protection[(int)r.Area];
        if(r.Area==Zone.Roof&&room!=ProtectedRoom[(int)r.Area])shield*=.15;
        return r.Impact*(1-.83*shield);
    }
    internal bool Start(int kind){
        var r=Risks[kind];
        if(Emergency!=null||!r.Possible(this))return false;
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
        if(r.Area==Zone.Flood)room=Rooms-1;
        if(r.Area==Zone.Heat)room=Brood;
        if(r.Area==Zone.Store)room=0;
        double severity=Danger(r,room),duration=(150+Rand()*450)*(.6+severity);
        if(kind==1)StormUsed=true;
        if(r.Area==Zone.Flood)Water=severity;
        if(r.Area==Zone.Store)Food*=1-severity;
        Emergency=new Incident{Kind=kind,X=x,Room=room,Remaining=duration,Duration=duration};
        LastKind=kind;Incidents++;Quiet=Cooldown;
        foreach(var a in Workers){
            PointF p=a.At(a.D);
            bool exposed=a.Route==room&&a.D>a.End-60;
            if(r.Area==Zone.Flood)exposed=p.Y>=Nest.Room(room).Y-48&&p.Y>480;
            if(r.Area==Zone.Trail)exposed=p.Y<300&&Math.Abs(p.X-x)<160;
            if(r.Area==Zone.Entry)exposed=p.Y<344&&Math.Abs(p.X-800)<62;
            if(!exposed)continue;
            if(Rand()<severity)a.Stranded=true;
        }
        Log(r.Name+". "+r.Work+".");
        return true;
    }
    internal bool Help(){
        if(Emergency==null||Emergency.Helped)return false;
        Emergency.Helped=true;Emergency.Remaining*=.24;Water*=.45;
        foreach(var a in Workers)if(a.Stranded&&Rand()<.8)a.Stranded=false;
        Log("You helped the rescue team. More workers can escape.");return true;
    }
    void Hazards(double dt){
        for(int i=0;i<Protection.Length;i++)Protection[i]=Math.Max(0,Protection[i]-dt/(40*86400));
        Quiet=Math.Max(0,Quiet-dt);
        if(Water>0)Water=Math.Max(0,Water-dt/(Rain?1600:340));
        if(Emergency!=null){
            var e=Emergency;
            double team=Math.Min(1,Workers.Count/30.0);
            e.Remaining-=dt*(.45+team);
            for(int i=Workers.Count-1;i>=0;i--){
                var a=Workers[i];if(!a.Stranded)continue;
                if(Rand()<dt/e.Duration*(.22+.46*team))a.Stranded=false;
                else if(e.Remaining<=0||Rand()<dt/e.Duration*.7){
                    Workers.RemoveAt(i);e.Lost++;
                }
            }
            if(e.Remaining>0)return;
            Log(e.Risk.Name+" has ended. "+(e.Lost==0?"Every worker survived.":e.Lost+" workers lost."));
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
        CheckIn-=dt;
        if(CheckIn>0)return;
        CheckIn=300+Rand()*600;
        double pressure=(double)Workers.Count/Capacity;
        double meanHours=230-126*pressure*pressure;
        if(Rand()>=1-Math.Exp(-600/(3600*meanHours)))return;
        int chosen=-1,n=0;
        for(int i=0;i<Risks.Length;i++)
            if(i!=LastKind&&Risks[i].Possible(this)&&Roll(++n)==0)chosen=i;
        if(chosen>=0)Start(chosen);
    }
}
}
