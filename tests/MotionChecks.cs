using System;
using System.Drawing;
using System.Linq;

namespace Antcol {
internal static partial class Checks {
    static Worker Scout(Colony c,int id,double d){
        Worker w=new Worker{Map=c.Map,Id=id,Lifetime=86400,Route=-1,Goal=-1,TargetX=1560,D=d};
        c.Workers.Add(w);return w;
    }
    static void MotionChecks(){
        var c=Example();
        c.Workers.Clear();
        var a=Scout(c,11,205);
        var b=Scout(c,19,205);
        b.TargetX=30;
        uint seed=c.Seed;
        double slow=100,fast=0;
        bool independent=false;
        for(int i=0;i<320;i++){
            double d=a.D;
            c.Step(.05);
            double distance=a.D-d;
            if(distance<0||distance>2)throw new Exception("A step reversed or jumped");
            slow=Math.Min(slow,distance);
            fast=Math.Max(fast,distance);
            if(a.Effort<.2&&b.Effort>.65)independent=true;
        }
        Check(independent&&slow<fast*.15&&a.D>420&&c.Seed==seed,
            "Workers vary their pace and inspect trails independently without rolling game events");

        a.D=202;b.D=208;b.TargetX=a.TargetX;
        c.Step(.05);
        Check(a.Following<.6&&b.Following==1,"A worker follows a slower nestmate without slowing the leader");
        b.Goal=0;c.Step(.05);
        Check(a.Following==1&&b.Following==1,"Ants travelling in opposite directions pass each other");
        b.Goal=-1;b.TargetX=40;c.Step(.05);
        Check(a.Following==1&&b.Following==1,"Food trails on opposite sides of the entrance are independent");
        a.Route=a.Goal=0;b.Route=b.Goal=1;
        a.D=c.Map.Common(0,1)+5;b.D=a.D+2;c.Step(.05);
        Check(a.Following==1&&b.Following==1,"Separate underground branches do not slow each other");

        double first=Scene.Face(a,0,Math.PI-.03);
        double next=Scene.Face(a,.04,-Math.PI+.03);
        double reverse=Scene.Face(a,.08,0);
        Check(Math.Abs(next-first+2*Math.PI-.06)<.00001&&reverse>next&&reverse<next+.6&&
            Scene.Face(a,.08,1.5)==reverse&&Scene.Face(a,.38,0)==0,
            "Turns take the shorter arc, take time and stop while paused");

        var other=new Nest(c.LayoutSeed,c.Rebuilt+1);
        var land=Enumerable.Range(0,1601).Select(i=>c.Map.LandY(i)).ToArray();
        Check(land.Max()-land.Min()>15&&land.Min()>240&&land.Max()<Nest.Ground&&
            land.SequenceEqual(Enumerable.Range(0,1601).Select(i=>other.LandY(i))),
            "The surface has hills and hollows that stay fixed through excavation");

        c.WestBank=17;c.EastBank=11;c.Protection[(int)Zone.Flood]=1;
        a.Route=a.Goal=-1;
        double largestStep=0;
        for(int exit=0;exit<=1;exit++)foreach(int target in new[]{10,1590}){
            a.Exit=exit;a.TargetX=target;
            int start=(exit==0?Nest.Exit.Length:Nest.Spare.Length)-1;
            var at=c.Position(a,start);
            if(Math.Abs(c.Position(a,start-.01).Y-at.Y)>.05)throw new Exception("Disconnected exit");
            for(double d=start;d<a.End;d+=.25){
                PointF p=c.Position(a,d),feet=Scene.Footing(c,a,d);
                if(p.Y!=c.Surface(p.X)||Math.Abs(p.Y-feet.Y-2.1)>.001)
                    throw new Exception("Worker lost contact with the ground");
                largestStep=Math.Max(largestStep,Math.Abs(p.Y-at.Y));
                at=p;
            }
        }
        Check(largestStep<1,"Workers follow both raised banks and both entrances at subpixel distances");

        var view=Example();
        view.Rooms=Nest.Count;
        var walker=view.Workers[0];
        int shared=0;
        for(int i=1;i<view.Rooms;i++)for(int j=0;j<i;j++){
            int fork=view.Map.Common(i,j);
            if(fork!=view.Map.Paths[j].Length-1)continue;
            for(double d=fork-25;d<=fork;d+=.5){
                walker.Route=i;
                var p=Scene.Footing(view,walker,d);
                walker.Route=j;
                if(Scene.Footing(view,walker,d)!=p)throw new Exception("Jump at a shared chamber");
            }
            shared++;
        }
        Check(shared>0,"A route change inside a chamber keeps the same footing");
        view.Protection[(int)Zone.Roof]=1;
        view.ProtectedRoom[(int)Zone.Roof]=4;
        using(var terrain=new Terrain()){
            var old=terrain.Get(view);
            var centre=view.Map.Room(4);
            var area=new Rectangle((int)centre.X-39,(int)centre.Y-20,78,40);
            using(var sample=old.Clone(area,old.PixelFormat)){
                view.ProtectedRoom[(int)Zone.Roof]=6;
                var moved=terrain.Get(view);
                int changes=0;
                for(int y=0;y<area.Height;y++)for(int x=0;x<area.Width;x++)
                    if(sample.GetPixel(x,y)!=moved.GetPixel(area.X+x,area.Y+y))changes++;
                Check(changes>55&&changes<600,"The cached root follows the protected chamber without recarving its walls");
            }
        }
    }
}
}
