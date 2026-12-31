using System;
using System.Drawing;

namespace Antcol {
public partial class Incident {
    public double Strength,Health,NextStrike,Flinch;
    public bool DrivenOff;
    public int Contacts;
    internal bool Fighting {get{return Health>0 && !DrivenOff;}}
    internal bool Movable {get{return Fighting||Kind==2||Kind==8||Kind==22||Kind==6||Kind==24;}}
    internal PointF Site(Colony c){
        if(Room>=0)return Nest.Room(Room);
        return new PointF(X,c.Surface(X)-2);
    }
}

public partial class Colony {
    // Keep a narrow front. More soldiers provide reserves, not unlimited damage.
    internal const int FrontSize=8;
    public int PreyTaken;

    void Guard(Worker a){
        if(a.Post!=0 && Emergency!=null && Emergency.Fighting){
            var e=Emergency;
            if(e.Room>=0){a.Goal=e.Room;return;}
            int reach=e.Kind==25?33:e.Kind==9?28:15;
            int x=Math.Max(8,Math.Min(1592,e.X+(a.Post%2==0?1:-1)*(reach+6*((a.Post-1)/2))));
            int door=a.Exit==0?Nest.Door:881;
            if(a.Route<0 && Math.Sign(x-door)!=Math.Sign(a.TargetX-door)){
                a.Goal=0;return;
            }
            a.Goal=-1;a.TargetX=x;
            return;
        }
        a.Post=0;
        if(a.Route>=0 && Cold<.6 && !Blocked && Rand()<(Dark?.2:.54)){
            a.Goal=-1;
            a.TargetX=Nest.Door+(Roll(2)==0?1:-1)*(30+Roll(235));
        }else{
            a.Goal=Rand()<.65?Roll(4):Roll(Rooms);
            if(a.Goal==a.Route)a.Goal=(a.Goal+1)%Rooms;
        }
        a.Wait+=1+Rand()*5;
    }
    internal bool OnPost(Worker a){
        return a.Post!=0 && a.Soldier && !a.Stranded && Emergency!=null &&
            a.Route==Emergency.Room && a.Route==a.Goal && Math.Abs(a.D-a.End)<.01;
    }
    void SoundAlarm(Incident e){
        e.Strength=e.Health=e.Risk.Strength*(.65+Rand()*.85);
        e.NextStrike=3;
        Mobilize(e);
    }
    void Mobilize(Incident e){
        int occupied=0;
        foreach(var w in Workers)if(w.Post>0)occupied|=1<<(w.Post-1);
        for(int slot=1;slot<=FrontSize;slot++){
            if((occupied&(1<<(slot-1)))!=0)continue;
            Worker closest=null;double best=double.MaxValue;
            foreach(var w in Workers){
                if(!w.Soldier||w.Stranded||w.Post!=0||w.Load!=0||w.Seek!=0)continue;
                double d=w.D;
                if(e.Room>=0)d-=2*Math.Min(w.D,Nest.Common(w.Route,e.Room));
                else if(w.Route<0)d=Math.Abs(Position(w,w.D).X-e.X)-Nest.Exit.Length;
                if(d<best){best=d;closest=w;}
            }
            if(closest==null)break;
            closest.Post=slot;closest.Wait=0;Guard(closest);
        }
    }
    void Fight(Incident e,double dt){
        e.Flinch=Math.Max(0,e.Flinch-dt);
        e.NextStrike-=dt;
        if(e.NextStrike>0)return;
        e.NextStrike+=2+Rand()*2;
        int fighters=0,exposed=-1;
        for(int i=0;i<Workers.Count;i++){
            if(!OnPost(Workers[i]))continue;
            if(Roll(++fighters)==0)exposed=i;
        }
        e.Contacts=fighters;
        if(fighters==0){Mobilize(e);return;}
        double damage=fighters*(.75+Rand()*.55)*(1+.055*(fighters-1));
        e.Health=Math.Max(0,e.Health-damage);
        if(e.Health==0){e.Remaining=0;return;}
        // A lone attacker is more vulnerable than one supported on both flanks.
        if(Rand()<e.Risk.Impact*(.37-.022*fighters)*(1-.4*Protection[(int)e.Risk.Area])){
            Workers.RemoveAt(exposed);e.Lost++;e.Contacts--;
            Mobilize(e);
        }
    }
    void EndFight(Incident e){
        foreach(var w in Workers)w.Post=0;
        if(e.DrivenOff){Log("You moved the intruder away from the nest.");return;}
        if(e.Health>0){
            if(e.Risk.Area==Zone.Store||e.Kind==15||e.Kind==25){
                Food*=1-e.Risk.Impact*.65;
                Log("The raiders broke through and took part of the stores.");
            }else Log("The intruder escaped before the patrol could stop it.");
            return;
        }
        if(e.Risk.Meat==0){Log("The patrol drove the intruder away.");return;}
        // A kill is a physical food source. It only credits the pantry after
        // a worker collects it and returns. Keep one slot beyond the drop cap.
        var m=new Crumb{Id=++Serial,Source=3,X=e.X,Chamber=e.Room+1,Units=e.Risk.Meat,Trail=1};
        Meals.Add(m);
        PreyTaken++;
        Log("Prey down. Foragers can collect "+m.Units+" portions.");
    }
    void BuryNest(){
        // The small group nearest the queen escapes into her refuge. Others
        // remain alive under rubble and may still be freed before it settles.
        var shelter=new Worker[5+Roll(5)];
        // A partial cave-in can leave other branches connected to the
        // refuge. A complete failure leaves only the queen's guard.
        double connected=Rand()<.37?0:.1+Rand()*(.42+.23*Protection[(int)Zone.Roof]);
        foreach(var a in Workers){
            a.Stranded=connected==0||Rand()>connected;
            double distance=ToQueen(a);
            for(int j=0;j<shelter.Length;j++){
                if(shelter[j]!=null && ToQueen(shelter[j])<=distance)continue;
                for(int k=shelter.Length-1;k>j;k--)shelter[k]=shelter[k-1];
                shelter[j]=a;break;
            }
        }
        foreach(var w in shelter)if(w!=null)w.Stranded=false;
        Food*=.13+connected*.65;NurseryHours*=connected;
        Log("A refuge near the queen held. Workers are trapped throughout the nest.");
    }
    static double ToQueen(Worker a){
        return a.D+Nest.Paths[3].Length-1-2*Math.Min(a.D,Nest.Common(a.Route,3));
    }
}
}
