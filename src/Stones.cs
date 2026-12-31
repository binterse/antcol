using System;
using System.Collections.Generic;
using System.Drawing;

namespace Antcol {
internal sealed partial class Nest {
    // Measured in the same 1600 x 900 coordinates as Terrain.Get, after
    // cropping the soil textures. Reserve the union so changing the habitat
    // never moves the nest or invalidates a worker's route.
    internal struct Stone {
        internal readonly int X,Y,Rx,Ry;
        internal Stone(int x,int y,int rx,int ry){X=x;Y=y;Rx=rx;Ry=ry;}
        internal bool Touches(PointF p,int marginX,int marginY){
            float dx=Math.Abs(p.X-X)-marginX;
            if(dx>Rx)return false;
            float dy=Math.Abs(p.Y-Y)-marginY;
            if(dy>Ry)return false;
            if(dx<=0||dy<=0)return true;
            return dx*dx/(Rx*Rx)+dy*dy/(Ry*Ry)<=1;
        }
    }
    internal static readonly Stone[] Stones={
        // Meadow
        new Stone(148,449,31,20),new Stone(93,548,25,23),new Stone(167,661,54,38),
        new Stone(1470,421,64,41),new Stone(1408,560,32,21),new Stone(1450,712,24,25),
        // Woodland
        new Stone(281,579,44,32),new Stone(84,675,19,15),new Stone(1345,418,69,47),
        new Stone(1452,544,23,17),new Stone(1325,702,31,24),
        // Dunes
        new Stone(32,620,43,32),new Stone(1574,454,39,26),new Stone(1566,731,25,19),
        new Stone(1478,380,15,12),new Stone(368,716,11,9),new Stone(406,487,12,9)
    };
    readonly int[] parents=new int[Count];

    internal static bool ClearOfStone(PointF p,bool chamber){
        // Include the rough outer lip of each chamber and the full width of
        // a winding tube, not just its center line.
        if(p.X>480&&p.X<1215)return true;
        foreach(var rock in Stones)if(rock.Touches(p,chamber?56:15,chamber?28:15))return false;
        return true;
    }
    static bool OpenPassage(PointF[] path,int start){
        for(int i=start;i<path.Length;i++){
            PointF p=path[i];
            if(p.X<130||p.X>1470||p.Y<320||p.Y>814||!ClearOfStone(p,false))return false;
        }
        return true;
    }
    void FitToSoil(){
        // Leave the seed sequence and every unaffected branch intact. The
        // original seven central chambers are always in the stone-free core.
        var original=Paths.ToArray();
        for(int i=7;i<Count;i++){
            var p=Room(i);
            if(Paths[parents[i]]==original[parents[i]]&&Fits(i,p)&&OpenPassage(Paths[i],Fork[i]))continue;
            if(Connect(i,p))continue;
            // Seek the nearest free pocket around a blocked chamber. Check
            // dormant branches too, excluding the periodically recycled tip.
            bool found=false;
            for(int ring=1;ring<=264&&!found;ring++){
                for(int j=0;j<2*ring&&!found;j++){
                    int x=5*(j%2==0?j/2:-(j+1)/2),y=5*ring;
                    found=Connect(i,new PointF(p.X+x,p.Y-y))||Connect(i,new PointF(p.X+y,p.Y+x))||
                          Connect(i,new PointF(p.X-x,p.Y+y))||Connect(i,new PointF(p.X-y,p.Y-x));
                }
            }
            if(!found)throw new InvalidOperationException("No clear passage around the stones.");
        }
    }
    bool Fits(int room,PointF target){
        if(target.X<145||target.X>1455||target.Y<336||target.Y>800||!ClearOfStone(target,true))return false;
        for(int j=0;j<Count-1;j++){
            if(j==room)continue;
            PointF p=Room(j);
            double dx=target.X-p.X,dy=target.Y-p.Y;
            if(dx*dx+dy*dy*2.35<11025)return false;
        }
        return true;
    }
    bool Connect(int room,PointF target){
        if(!Fits(room,target))return false;
        // A fork can itself have been inside a rock. Reconnect to an actual
        // point on the already routed tree so all shared prefixes stay exact.
        int parent=0,index=0;
        double best=double.MaxValue;
        for(int j=0;j<room;j++){
            var path=Paths[j];
            for(int k=path.Length-1;k>=Fork[j];k-=4){
                double dx=target.X-path[k].X,dy=target.Y-path[k].Y,d=dx*dx+dy*dy;
                if(d<best){best=d;index=k;parent=j;}
            }
        }
        if(best<68*68)return false;
        var trunk=Paths[parent];
        if(trunk.Length-1-index<32)index=trunk.Length-1;
        var start=trunk[index];
        double ux=target.X-start.X,uy=target.Y-start.Y,length=Math.Sqrt(ux*ux+uy*uy);
        // Try a gentle bend before a straight route, then wider arcs on
        // both sides. Check the control points before sampling a whole road.
        for(int attempt=0;attempt<=20;attempt++){
            int bend=6*(attempt<=2?2-attempt:attempt);
            for(int side=-1;side<=1;side+=2){
                if(bend==0&&side==1)continue;
                double k=bend*side*(room%2==0?1:-1)/length;
                int x1=(int)(start.X+.32*ux-k*uy),y1=(int)(start.Y+.32*uy+k*ux);
                int x2=(int)(start.X+.68*ux-k*uy),y2=(int)(start.Y+.68*uy+k*ux);
                if(!ClearOfStone(new PointF(x1,y1),false)||!ClearOfStone(new PointF(x2,y2),false)||
                   x1<130||x1>1470||x2<130||x2>1470||y1<320||y1>814||y2<320||y2>814)continue;
                var road=Route(new List<PointF>{start},x1,y1,x2,y2,(int)target.X,(int)target.Y);
                if(index+road.Length>=3000||!OpenPassage(road,0))continue;
                var path=new PointF[index+road.Length];
                Array.Copy(trunk,path,index);
                Array.Copy(road,0,path,index,road.Length);
                Fork[room]=index;Paths[room]=path;
                return true;
            }
        }
        return false;
    }
}
}
