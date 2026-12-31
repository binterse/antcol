using System;
using System.Collections.Generic;
using System.Drawing;

namespace Antcol {
// Each route starts at the same underground junction. Every point is about
// one scene unit apart. Rendering and movement share the exact same paths.
internal static class Nest {
    internal const int Ground=288, Door=800, HubY=342;
    internal static readonly List<PointF[]> Paths=new List<PointF[]>();
    internal static readonly List<int> Fork=new List<int>();
    internal static readonly PointF[] Exit, Spare, Bypass;
    static int[,] junction;
    internal static int Count { get {return Paths.Count;} }
    static Nest(){
        Exit=Route(new List<PointF>{new PointF(Door,HubY)},793,319,802,302,Door,Ground-7);
        Spare=Route(new List<PointF>{new PointF(Door,HubY)},850,325,881,Ground);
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
        Bypass=Route(new List<PointF>{new PointF(800,HubY)},843,354,863,390,841,427,811,446,805,487);
        junction=new int[Count,Count];
        for(int i=0;i<Count;i++)for(int j=0;j<Count;j++)junction[i,j]=FindFork(i,j);
    }
    static void Add(int parent,params int[] targets){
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
    internal static int Common(int a,int b){
        return a<0||b<0?0:junction[a,b];
    }
    static int FindFork(int a,int b){
        var p=Paths[a];var q=Paths[b];int i=0;
        while(i+1<p.Length&&i+1<q.Length&&p[i+1]==q[i+1])i++;
        return i;
    }
    internal static PointF Room(int i){var path=Paths[i];return path[path.Length-1];}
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
