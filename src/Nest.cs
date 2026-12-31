using System;
using System.Collections.Generic;
using System.Drawing;

namespace Antcol {
// Each route starts at the same underground junction. Every point is about
// one scene unit apart. Rendering and movement share the exact same paths.
internal sealed partial class Nest {
    internal const int Ground=288, Door=800, HubY=342, Count=32;
    internal readonly List<PointF[]> Paths=new List<PointF[]>();
    internal readonly List<int> Fork=new List<int>();
    internal static readonly PointF[] Exit, Spare;
    internal readonly PointF[] Bypass;
    readonly int[,] junction=new int[Count,Count];
    readonly int[] previousRoom=new int[Count];
    readonly int[] lowest=new int[Count];
    readonly int[] drain=new int[Count];
    internal int Deepest(int rooms){return lowest[rooms-1];}
    internal int Drain(int rooms){return drain[rooms-1];}
    static Nest(){
        Exit=Route(new List<PointF>{new PointF(Door,HubY)},793,319,802,302,Door,Ground-7);
        Spare=Route(new List<PointF>{new PointF(Door,HubY)},850,325,881,Ground);
    }
    internal Nest(uint seed,int rebuilt,bool avoidStones=true){
        ShapeGround(seed);
        if(seed==0)Legacy();
        else {
            Generate(seed,rebuilt);
            if(avoidStones)FitToSoil();
        }
        var refuge=Room(3);
        int side=refuge.X<Door?-1:1;
        Bypass=Route(new List<PointF>{new PointF(Door,HubY)},Door+side*42,365,
            Door+side*68,410,(int)refuge.X-26*side,(int)refuge.Y-48,(int)refuge.X,(int)refuge.Y);
        for(int i=0;i<Count;i++){
            lowest[i]=i==0||Room(i).Y>Room(lowest[i-1]).Y?i:lowest[i-1];
            // A trickle can cross a small lip, but never climbs back up a shaft.
            float floor=HubY;
            bool downhill=true;
            foreach(var p in Paths[i]){
                if(p.Y<floor-12){downhill=false;break;}
                floor=Math.Max(floor,p.Y);
            }
            drain[i]=i==0||downhill&&Room(i).Y>Room(drain[i-1]).Y?i:drain[i-1];
            previousRoom[i]=-1;
            for(int j=0;j<=i;j++){
                int fork=FindFork(i,j);
                junction[i,j]=junction[j,i]=fork;
                if(j<i&&fork==Paths[j].Length-1)previousRoom[i]=j;
            }
        }
    }
    // The original routes are used once to measure progress through an old save.
    void Legacy(){
        Add(-1,770,358,722,365);                    // 0 food
        Add(-1,823,379,864,402,903,398);            // 1 nursery
        Add(-1,809,379,795,419,774,447,734,456);    // 2 workers
        Add(2,788,439,807,488,854,506);             // 3 queen
        Add(3,809,493,786,537,727,555);             // 4
        Add(4,783,545,810,589,850,606);
        Add(5,819,595,789,636,739,655);
        Add(6,791,647,820,685,879,698);
        Add(2,724,456,685,435,642,418,603,421);
        Add(3,894,506,933,485,973,489);
        Add(7,804,685,792,736,759,774);
        Add(4,686,555,649,539,604,554);
        Add(5,893,606,945,576,983,581);
        Add(1,939,398,990,365,1032,373);
        Add(7,916,698,976,672,1022,684);
        Add(6,695,655,647,682,601,668);
        Add(10,766,774,831,792,904,779);
        Add(11,561,554,512,519,466,529);
        Add(9,1012,489,1053,463,1111,473);
        Add(15,562,668,517,641,462,655);
        Add(12,1021,581,1084,605,1133,588);
        Add(10,724,774,647,753,572,776);
        Add(14,1064,684,1103,741,1157,730);
        Add(8,562,421,510,393,463,402);
        // Satellite galleries. Keep original indices intact for saved routes.
        Add(17,422,529,377,492,319,506);
        Add(18,1150,473,1204,437,1262,451);
        Add(19,423,655,372,624,306,647);
        Add(20,1172,588,1229,546,1292,569);
        Add(23,422,402,360,374,286,391);
        Add(22,1197,730,1253,688,1329,704);
        Add(26,268,647,207,699,155,688);
        Add(25,1302,451,1370,413,1442,432);
    }
    void Generate(uint seed,int rebuilt){
        // Geometry uses its own stream so loading a nest never rolls an event.
        var rng=new Random((int)seed);
        int side=rng.Next(2)==0?1:-1;
        int drift=rng.Next(-24,25);
        int x=Door, y=HubY;
        // Keep the nursery and queen near a winding central shaft. Junctions
        // are shared prefixes, including where a gallery leaves a bend.
        Add(-1,Door-side*32,360,Door-side*rng.Next(80,137),rng.Next(354,389));
        Add(-1,Door+side*35,379,Door+side*75,392,Door+side*rng.Next(107,163),rng.Next(398,419));
        for(int i=2;i<=6;i++){
            int prev=x;
            x+=drift+rng.Next(-16,17);
            y+=i==2?rng.Next(88,119):rng.Next(42,64);
            int dx=side*(i%2==0?-1:1);
            Add(i==2?-1:i-1,prev,y-(i==2?63:48),x-dx*rng.Next(5,24),y-23,
                x,y,x+dx*rng.Next(65,105),y+rng.Next(2,18));
        }
        while(Paths.Count<Count){
            // Reclaiming the last gallery never moves another room.
            if(Paths.Count==Count-1)rng=new Random(unchecked((int)seed*397+rebuilt));
            Grow(rng);
        }
    }
    void Grow(Random rng){
        // Sample unoccupied pockets of earth. Attach to the closest exposed
        // passage, including mid-tunnel forks. Relax the reach on crowded maps.
        // A bounded grid search covers open pockets even on unlucky draws.
        for(int attempt=0;attempt<512+66*23;attempt++){
            int grid=attempt-512;
            int x=grid<0?rng.Next(145,1456):145+20*(grid%66);
            int y=grid<0?rng.Next(348,801):348+20*(grid/66);
            int parent=-1,index=0;
            double best=double.MaxValue;
            for(int i=0;i<Paths.Count;i++){
                PointF p=Room(i);
                double dx=x-p.X,dy=y-p.Y;
                if(dx*dx+dy*dy*2.35<11025){parent=-1;break;}
                PointF[] path=Paths[i];
                for(int j=path.Length-1;j>=Fork[i];j-=5){
                    dx=x-path[j].X;dy=y-path[j].Y;
                    double d=dx*dx+dy*dy;
                    if(d<best){best=d;index=j;parent=i;}
                }
            }
            if(parent<0||best<80*80||best>205*205&&attempt<150)continue;
            PointF[] trunk=Paths[parent];
            if(trunk.Length-1-index<38)index=trunk.Length-1;
            var pts=new List<PointF>(index+190);
            for(int j=0;j<=index;j++)pts.Add(trunk[j]);
            PointF a=trunk[index];
            double ux=x-a.X,uy=y-a.Y,len=Math.Sqrt(ux*ux+uy*uy);
            double b1=rng.Next(-21,22)/len,b2=rng.Next(-19,20)/len;
            var road=Route(pts,(int)(a.X+.31*ux-b1*uy),(int)(a.Y+.31*uy+b1*ux),
                (int)(a.X+.68*ux-b2*uy),(int)(a.Y+.68*uy+b2*ux),x,y);
            bool clear=true;
            for(int j=index+12;j<road.Length;j+=4){
                if(road[j].Y<325||road[j].Y>811){clear=false;break;}
            }
            if(!clear)continue;
            parents[Paths.Count]=parent;
            Fork.Add(index);Paths.Add(road);
            return;
        }
        throw new InvalidOperationException("No space for another chamber.");
    }
    void Add(int parent,params int[] targets){
        var pts=new List<PointF>{new PointF(Door,HubY)};
        if(parent>=0){
            var route=Paths[parent];
            int best=0;double d=double.MaxValue;
            for(int i=0;i<route.Length;i++){
                double dx=route[i].X-targets[0],dy=route[i].Y-targets[1];
                if(dx*dx+dy*dy<d){best=i;d=dx*dx+dy*dy;}
            }
            pts.Clear();for(int i=0;i<=best;i++)pts.Add(route[i]);
        }
        Fork.Add(pts.Count-1);Paths.Add(Route(pts,targets));
    }
    static PointF[] Route(List<PointF> pts,params int[] t){
        for(int p=0;p<t.Length;p+=2){
            PointF s=pts[pts.Count-1];double dx=t[p]-s.X,dy=t[p+1]-s.Y;
            int n=Math.Max(1,(int)Math.Sqrt(dx*dx+dy*dy));
            for(int i=1;i<=n;i++){
                double f=(double)i/n,k=Math.Sin(Math.PI*f)*Math.Sin(f*5+s.X*.25)*Math.Min(.19,3.8/n);
                pts.Add(new PointF((float)(s.X+f*dx-dy*k),(float)(s.Y+f*dy+dx*k)));
            }
        }
        return pts.ToArray();
    }
    internal int Common(int a,int b){
        return a<0||b<0?0:junction[a,b];
    }
    // A longer route can run through the centre of one or more earlier
    // chambers. Use the same offset whichever route the worker has selected.
    internal double RoomSpread(int route,double distance,int rooms,double dig){
        for(int i=route;i>=0;i=previousRoom[i]){
            double delta=distance-(Paths[i].Length-1);
            if(delta>=26)break;
            if(delta<=-26)continue;
            double u=1-Math.Abs(delta)/26;
            double size=i<rooms?1:Colony.Unit((dig-.82)/.18);
            return size*u*u*(3-2*u);
        }
        return 0;
    }
    int FindFork(int a,int b){
        var p=Paths[a];var q=Paths[b];int i=0;
        while(i+1<p.Length&&i+1<q.Length&&p[i+1]==q[i+1])i++;
        return i;
    }
    internal PointF Room(int i){var path=Paths[i];return path[path.Length-1];}
    internal static PointF At(PointF[] path,double d){
        if(d<=0)return path[0];
        if(d>=path.Length-1)return path[path.Length-1];
        int i=(int)d;float f=(float)(d-i);PointF a=path[i],b=path[i+1];
        return new PointF(a.X+f*(b.X-a.X),a.Y+f*(b.Y-a.Y));
    }
    internal static float SoilY(float x){
        return Ground-3-(float)(7*Math.Exp(-Math.Pow((x-Door)/20,2)) + 1.1*Math.Sin(x*.07)+.6*Math.Cos(x*.23));
    }
}
}
