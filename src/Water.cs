using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Antcol {
internal sealed partial class Scene {
    PointF[] lastDrain,channel;
    const int Spacing=4;

    // Reverse the exit to follow gravity, then follow the excavated shaft.
    // Reuse the same small polyline until workers open a lower route.
    static PointF Downstream(PointF[] path,double d){
        double at=d-(Nest.Exit.Length-1);
        PointF p=at<=0?Nest.At(Nest.Exit,-at):Nest.At(path,at);
        p.X+=1.35f;
        p.Y+=1.6f;
        return p;
    }
    void Runnel(Graphics g,Colony c){
        var path=c.Map.Paths[c.Map.Drain(c.Rooms)];
        if(path!=lastDrain){
            channel=new PointF[1+(path.Length+Nest.Exit.Length-2)/Spacing];
            for(int j=0;j<channel.Length;j++)channel[j]=Downstream(path,j*Spacing);
            lastDrain=path;
        }
        int end=Math.Min(channel.Length-1,(int)(c.Front/Spacing));
        if(end<1)return;
        float flow=(float)c.Inflow;
        using(var wet=new Pen(Color.FromArgb(56+(int)(flow*85),26,44,43),4+flow*3))
        using(var water=new Pen(Color.FromArgb(58+(int)(flow*93),93,150,161),1.1f+flow*2.6f))
        using(var gleam=new Pen(Color.FromArgb(139+(int)(flow*77),213,244,251),.9f+flow*.6f)){
            wet.LineJoin=water.LineJoin=LineJoin.Round;
            g.DrawCurve(wet,channel,0,end,.3f);
            g.DrawCurve(water,channel,0,end,.3f);
            gleam.StartCap=gleam.EndCap=LineCap.Round;
            double gap=46-19*flow;
            for(double d=(c.Time*102)%gap;d<=c.Front;d+=gap){
                var p=Downstream(path,d);
                var q=Downstream(path,Math.Max(0,d-3-4*flow));
                float wiggle=(float)Math.Sin(d*.17+c.Time*3);
                g.DrawLine(gleam,p.X+wiggle,p.Y,q.X+wiggle,q.Y);
                g.DrawEllipse(gleam,p.X+wiggle-.85f,p.Y-.7f,1.7f,1.7f);
            }
            if(end==channel.Length-1){
                // Water falls free where the tunnel opens into a chamber.
                var p=channel[end];
                var room=path[path.Length-1];
                float phase=(float)((c.Time*(2+3*flow))%1);
                float y=p.Y+phase*phase*Math.Max(1,room.Y+12-p.Y);
                g.DrawLine(gleam,p.X,y,p.X,y+2);
            }
        }
    }
    void Runoff(Graphics g,Colony c){
        if(c.Inflow>.01)Runnel(g,c);
        if(c.Puddle<.001&&c.Water<=0&&c.Saturation<=.43)return;
        using(var pool=new SolidBrush(Color.FromArgb(177,51,106,120)))
        using(var highlight=new Pen(Color.FromArgb(199,180,224,233),1.1f)){
            for(int i=0;i<c.Rooms;i++){
                double level=c.Pool(i);
                if(level<.016)continue;
                PointF p=c.Map.Room(i);
                float rx=i==3?42:30+(int)p.Y%12,ry=i==3?20:13+(int)p.X%6;
                float floor=p.Y+ry+1;
                float h=1.5f+(float)level*(ry*1.95f-2);
                float y=floor-h,span=rx*(float)Math.Sqrt(1-Math.Pow(1-h/ry,2));
                g.SetClip(new RectangleF(p.X-rx,y,rx*2,h+1));
                g.FillEllipse(pool,p.X-rx,floor-2*ry,rx*2,ry*2);
                g.ResetClip();
                g.DrawLine(highlight,p.X-span,y,p.X+span,y);
                float phase=(float)((c.Time*1.45+i*.31)%1);
                float radius=span*phase*.62f;
                if(radius>.4f)g.DrawArc(highlight,p.X-radius,y+phase*2,radius*2,1.6f,12,156);
            }
        }
    }
}
}
