using System;
using System.Drawing;

namespace Antcol {
public partial class Colony {
    // Soil stored on each shoulder of the entrance, in scene units.
    public double WestBank,EastBank;
    public int Pellets;
    internal void AdvanceHour(){
        bool paused=Paused;
        double finish=Time+3600;
        try {
            Paused=false;skipping=true;
            // A second jump means the player chose to let the nest handle
            // the previous warning. Only newly rolled incidents are deferred.
            if(PendingRisk!=0)BeginPending();
            for(int i=0;i<7200;i++)Step(.5);
            Time=finish;
        } finally {Paused=paused;skipping=false;}
    }
    internal bool CanDig {get{return Rooms<Nest.Count && Emergency==null && Building<0 && !Blocked && Food>=.75;}}
    internal int OpenRooms {get{return Rooms==Nest.Count&&Recycle>=172800?Rooms-1:Rooms;}}
    internal float Surface(float x){
        double d=Math.Abs(x-Nest.Door);
        double bank=x<Nest.Door?WestBank:EastBank;
        double slope=Math.Max(0,1-Math.Abs(d-28)/21);
        return Nest.SoilY(x)-(float)(bank*slope*slope*(3-2*slope));
    }
    internal PointF Position(Worker a,double distance){
        PointF p=a.At(distance);
        if(a.Route<0 && distance>=(a.Exit==0?Nest.Exit.Length:Nest.Spare.Length)-1)
            p.Y=Surface(p.X);
        return p;
    }
    void Excavate(Worker a){
        // A bite first extends the gallery, then hollows out a chamber.
        double softness=(1-.55*Math.Abs(Wet-.4))*(1-.45*Saturation);
        Dig+=.0075*softness*(1-.5*Cold)*Math.Min(1,Food/6)*(Weather==Sky.Heat?.4:1);
        a.Wait=1.3+Rand()*2;
        a.Load=4;
        a.Goal=-1;
        int side=WestBank+Rand()*4<EastBank+Rand()*4?-1:1;
        a.TargetX=Nest.Door+side*(23+Roll(11));
        if(Dig>=1){
            Dig=0;Rooms++;
            Log("Workers finished chamber "+Rooms+" and opened it to the colony.");
        }
    }
    void Deposit(Worker a){
        Pellets++;
        if(a.TargetX<Nest.Door)WestBank=Math.Min(17,WestBank+.52);
        else EastBank=Math.Min(17,EastBank+.52);
        if(Pellets==1)Log("Diggers are banking soil around the entrance.");
    }
    void WeatherBanks(double dt){
        double loss=dt*(Weather==Sky.Storm?.009:Rain?.002:Weather==Sky.Wind?.00065:.00012);
        WestBank=Math.Max(0,WestBank-loss);
        EastBank=Math.Max(0,EastBank-loss);
    }
}
}
