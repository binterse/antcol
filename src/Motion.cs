using System;
using System.Drawing;

namespace Antcol {
public partial class Colony {
    // Shared sections of a route have identical distances from the hub.
    // Bucket workers by distance and compare close neighbours before anyone
    // advances. A diverging branch or an oncoming ant never forms a queue.
    readonly int[] trailBins=new int[252],nextWorker=new int[Limit];
    bool SameTrail(Worker a,Worker b){
        if(a.Route>=0||b.Route>=0)return a.Route==b.Route||Math.Max(a.D,b.D)<=Map.Common(a.Route,b.Route);
        if(a.Exit!=b.Exit)return false;
        int mouth=a.Exit==0?Nest.Door:881;
        return Math.Min(a.D,b.D)<(a.Exit==0?Nest.Exit.Length:Nest.Spare.Length)-1||
            Math.Sign(a.TargetX-mouth)==Math.Sign(b.TargetX-mouth);
    }
    void SpaceOnTrails(){
        Array.Clear(trailBins,0,trailBins.Length);
        for(int i=0;i<Workers.Count;i++){
            Worker a=Workers[i];
            a.Following=1;
            if(a.Wait>0||a.Stranded||a.Post!=0)continue;
            if(a.Route>=0&&a.Route<Rooms&&a.D>=Map.Paths[a.Route].Length-24)continue;
            int bin=1+Math.Min(trailBins.Length-3,(int)(a.D/12));
            bool outward=a.Route==a.Goal;
            for(int j=bin-1;j<=bin+1;j++)for(int k=trailBins[j];k>0;k=nextWorker[k-1]){
                Worker b=Workers[k-1];
                double gap=Math.Abs(a.D-b.D);
                if(gap>=12||outward!=(b.Route==b.Goal)||!SameTrail(a,b))continue;
                Worker back=(a.D<b.D)==outward?a:b;
                back.Following=Math.Min(back.Following,.37+.63*Unit((gap-4)/8));
            }
            nextWorker[i]=trailBins[bin];trailBins[bin]=i+1;
        }
    }

    // Each ant has its own rhythm. Use the colony clock, never the stream
    // of random numbers that controls food, incidents and reproduction.
    double WalkingEffort(Worker a,double dt,double remaining,bool outbound){
        double t=Time-dt*.5,phase=a.Id*2.39996;
        double rhythm=.15*Math.Sin(t*(2.6+a.Id%7*.19)+phase)+.095*Math.Sin(t*6.37-phase);
        double effort=1.04+rhythm*(a.Load==0?1:.52);
        if(a.Load==0&&a.Post==0){
            // Scouting workers occasionally stop to sample a trail. Taper
            // in and out of the pause, with a different period for each ant.
            double period=7.6+a.Id%13*.47;
            double beat=(t+a.Id*3.71)%period;
            double look=Unit((Math.Min(beat,period-beat)-.095)/.18);
            effort*=.015+.985*look*look*(3-2*look);
        }
        if(a.Route<0&&a.D>=(a.Exit==0?Nest.Exit.Length:Nest.Spare.Length)-1){
            float x=a.At(a.D).X;
            double slope=(Surface(x+2)-Surface(x-2))*.25;
            // Surface distance in the route is horizontal. Correct the stride
            // on a grade, with a little extra work for a loaded climb.
            int dir=a.Direction*Math.Sign(a.TargetX-(a.Exit==0?Nest.Door:881));
            effort/=Math.Sqrt(1+slope*slope)+Math.Max(0,-dir*slope)*(a.Load==0?.14:.29);
        }
        if(outbound&&remaining<7)effort*=.36+.64*remaining/7;
        a.Effort+=(effort*a.Following-a.Effort)*Math.Min(1,dt*11);
        return Math.Max(.008,a.Effort);
    }
}

internal sealed partial class Scene {
    // Spread out at destinations. Sample this curve for the heading as well
    // as the position, so workers walk to their spot instead of sliding there.
    internal static PointF Footing(Colony c,Worker a,double d){
        PointF p=c.Position(a,d);
        if(a.Route<0){
            double shaft=(a.Exit==0?Nest.Exit.Length:Nest.Spare.Length)-1;
            p.Y-=(float)Colony.Unit((d-shaft+6)/6)*2.1f;
        }else if(!a.Stranded){
            float f=(float)c.Map.RoomSpread(a.Route,d,c.Rooms,c.Dig);
            p.X+=f*((a.Id*11%41-20)*.69f);
            p.Y+=f*((a.Id*17%19-9)*.81f);
        }
        return p;
    }

    // Follow the shorter arc around corners and when reversing a delivery.
    // Repainting a paused frame cannot advance the turn.
    internal static double Face(Worker a,double time,double target){
        double dt=time-a.FacingAt;
        if(a.FacingAt<0||dt<0||dt>.6)a.Heading=target;
        else if(dt>0){
            double change=target-a.Heading;
            if(change>Math.PI)change-=2*Math.PI;
            if(change< -Math.PI)change+=2*Math.PI;
            double limit=dt*(a.Load==0?13.5:10.8);
            a.Heading+=Math.Max(-limit,Math.Min(limit,change));
            if(a.Heading>Math.PI)a.Heading-=2*Math.PI;
            if(a.Heading< -Math.PI)a.Heading+=2*Math.PI;
        }
        a.FacingAt=time;
        return a.Heading;
    }
}
}
