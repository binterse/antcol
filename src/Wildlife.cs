using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Antcol {
internal sealed partial class Scene {
    void Twilight(Graphics g,Colony c){
        // The simulated day starts at sunrise. Live weather supplies its own night flag.
        double h=c.Time%86400/3600;
        double night=c.Local?(c.Night?1:0):Colony.Unit(Math.Min(h-13,24-h));
        if(night<=0)return;
        ShadeSky(g,c,Color.FromArgb((int)(225*night),7,18,48),Color.FromArgb((int)(155*night),9,16,25));
        if(!c.Mild||c.Biome==2)return;
        for(int i=1;i<=19;i++){
            double t=c.Time*(.4+i*.017);
            float x=i*751%1550+25+(float)Math.Sin(t)*27;
            float y=c.Surface(x)-38-i*37%105+(float)Math.Cos(t*1.7)*14;
            double glow=night*Colony.Unit(.3+Math.Sin(t*2.7+i));
            if(glow<.04)continue;
            using(var light=new SolidBrush(Color.FromArgb((int)(12*glow),213,255,94))){
                for(int r=10;r>=3;r-=2){
                    light.Color=Color.FromArgb((int)((12-r)*6*glow),213,255,94);
                    g.FillEllipse(light,x-r,y-r,2*r,2*r);
                }
                light.Color=Color.FromArgb((int)(250*glow),250,255,144);
                g.FillEllipse(light,x-1.15f,y-1.15f,2.3f,2.3f);
            }
        }
    }
    void Honeydew(Graphics g,Colony c,Crumb m,float y){
        float x=m.X,tip=x+4*(float)Math.Sin(c.Time*1.6+x);
        using(var stem=new Pen(Color.FromArgb(62,95,34),2.3f)){
            g.DrawBezier(stem,x-14,y+3,x-19,y-27,tip-8,y-48,tip+17,y-47);
            g.FillEllipse(Brushes.OliveDrab,tip-15,y-49,34,11);
            g.DrawLine(stem,tip-14,y-42,tip+16,y-46);
        }
        for(int i=0;i<4;i++){
            float u=tip-8+i*6,v=y-40-i*.7f;
            g.FillEllipse(body,u-1,v,6,5);
            g.FillEllipse(Brushes.YellowGreen,u,v,4,4);
            g.DrawLine(legs,u,v+2,u-2,v+5);
        }
        float fall=(float)((c.Time*.7+m.Id)%1);
        g.FillEllipse(crumb,tip,y-36+32*fall*fall,3,4);
        for(int i=0;i<m.Units;i++){
            float u=x-8+6*(i%3),v=y-3-4*(i/3);
            g.FillEllipse(crumb,u,v,6,5);g.FillEllipse(eggs,u+1,v,2,2);
        }
    }
    void Beetle(Graphics g,float x,float y,float scale){
        var state=g.Save();
        g.TranslateTransform(x,y);g.ScaleTransform(scale,scale);
        for(int k=-1;k<=1;k++)g.DrawLine(legs,k*6-2,-8,k*6+2,7);
        g.FillEllipse(body,-13,-4,9,8);
        g.FillEllipse(body,-9,-7,20,14);
        g.FillEllipse(Brushes.Teal,-8,-6,18,12);
        g.DrawLine(legs,-8,0,10,0);g.FillEllipse(shine,-5,-5,9,2);
        g.Restore(state);
    }
    bool Visitor(Graphics g,Colony c,Incident e,PointF p,float remaining){
        float x=p.X,y=p.Y,t=(float)(c.Time%3600),wave=(float)Math.Sin(3*t);
        switch(e.Kind){
            case 2:
                // A wind-blown leaf with a visible stem for dragging.
                if(e.Helped)return true;
                var leaf=g.Save();
                g.TranslateTransform(x,y-5);g.RotateTransform(-13+wave*3);
                PointF[] blade={new PointF(-26,0),new PointF(-9,-12),new PointF(10,-10),
                    new PointF(27,0),new PointF(11,7),new PointF(-9,9)};
                g.FillClosedCurve(Brushes.DarkOliveGreen,blade);
                g.DrawClosedCurve(Pens.OliveDrab,blade);
                g.DrawLine(Pens.Khaki,-34,1,25,0);
                for(int i=-18;i<16;i+=8){
                    g.DrawLine(Pens.YellowGreen,i,0,i+8,-7);
                    g.DrawLine(Pens.OliveDrab,i,0,i+7,6);
                }
                g.Restore(leaf);return true;
            case 6: case 24:
                for(int i=0;i<(e.Kind==24?17:5);i++){
                    float u=x+(float)Math.Cos(i*2.4)*18,v=y+(float)Math.Sin(i*2.4)*8;
                    g.FillEllipse(Brushes.SaddleBrown,u-7,v-5,16,12);
                    g.FillEllipse(Brushes.Peru,u-5,v-5,12,8);
                }
                g.FillEllipse(Brushes.DarkSlateGray,x-12,y-11,24,21);
                g.FillEllipse(Brushes.SlateGray,x-10,y-11,18,16);
                g.FillEllipse(Brushes.LightSlateGray,x-7,y-9,11,6);
                return true;
            case 8:
                if(!e.Helped)Wood.Needles(g,x,y,remaining);
                return true;
            case 12:
                Wood.Root(g,x-18,y,17,1,true);
                return true;
            case 3: // Spider patrols the intercepted trail.
                x+=wave*12;
                for(int s=-1;s<=1;s+=2)for(int i=0;i<4;i++){
                    float foot=x+s*(11+i*3)+2*(float)Math.Sin(t*12+i);
                    g.DrawLine(legs,x,y-6,foot,y-16+i*3);
                    g.DrawLine(legs,foot,y-16+i*3,foot+s*4,y+1);
                }
                g.FillEllipse(body,x-9,y-18,18,14);g.FillEllipse(dirt,x-4,y-15,8,4);
                g.FillEllipse(body,x-6,y-9,12,9);
                for(int i=-1;i<=1;i+=2)g.FillEllipse(eggs,x+i*2-1,y-6,2,2);
                return true;
            case 9:
                g.FillEllipse(Brushes.DarkOliveGreen,x-30,y-18,55,22);
                g.FillEllipse(Brushes.OliveDrab,x-21,y-28+wave,41,26);
                for(int i=-1;i<=1;i+=2){
                    g.FillEllipse(Brushes.Goldenrod,x+i*12-6,y-32+wave,12,12);
                    g.FillEllipse(body,x+i*12-5,y-28+wave,10,4);
                }
                g.DrawArc(legs,x-13,y-17+wave,26,6,0,180);return true;
            case 11: case 15:
                for(int i=0;i<8;i++){
                    float u=x+((t*18+i*17)%136-68)*(e.Room>=0?.39f:1)*(x<800?1:-1);
                    float v=y+(i%3-1)*3;
                    Ant(g,u,v,x<800?0:180,1.14f,Math.Sin(t*18+i),0,false);
                    g.FillEllipse(Brushes.Firebrick,u-2,v-2,5,4);
                }
                return true;
            case 20: Beetle(g,x+wave*14,y+4,1);return true;
            case 22:
                Wood.Twig(g,x,y,(float)(180/Math.PI*Math.Atan2(c.Surface(x+32)-c.Surface(x-32),64)),remaining);
                return true;
            case 17: case 23:
                for(int i=0;i<12*remaining;i++){
                    float u=x+20*(float)Math.Sin(t*2+i*19),v=y+8*(float)Math.Cos(t+i*7);
                    if(e.Kind==17)g.FillEllipse(Brushes.IndianRed,u,v,3,3);
                    else Beetle(g,u,v,.36f);
                }
                return true;
            case 25:
                float facing=x<800?1:-1;
                for(int i=11;i>=0;i--){
                    float u=x+facing*(21-i*5);
                    float v=y-7+(float)Math.Sin(4*t-i*.62)*3;
                    float leg=(float)Math.Cos(9*t-i*.9)*3;
                    g.DrawLine(legs,u,v,u+leg-4,v-8);
                    g.DrawLine(legs,u,v,u-leg-4,v+8);
                    g.FillEllipse(body,u-4,v-4,9,9);
                    g.FillEllipse(i==0?Brushes.OrangeRed:Brushes.SaddleBrown,u-3,v-4,7,7);
                    g.FillEllipse(Brushes.Goldenrod,u-2,v-3,4,1.6f);
                    if(i==0){
                        g.DrawLine(legs,u,v,u+facing*12,v-7);
                        g.DrawLine(legs,u,v,u+facing*12,v+6);
                    }
                }
                return true;
            default:return false;
        }
    }
}
}
