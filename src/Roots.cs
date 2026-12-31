using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Antcol {
// A stem tapers from the first point to the last. Shadow, bark and a
// broken light edge give it volume even at the scale of a single ant.
internal static class Wood {
    static void Stem(Graphics g,float width,params float[] xy){
        using(var shadow=new Pen(Color.FromArgb(100,22,10,5)))
        using(var bark=new Pen(Color.FromArgb(81,48,25)))
        using(var edge=new Pen(Color.FromArgb(182,185,131,76))){
            shadow.StartCap=shadow.EndCap=bark.StartCap=bark.EndCap=LineCap.Round;
            for(int layer=0;layer<3;layer++){
                for(int i=2;i<xy.Length;i+=2){
                    float t=(float)(i-2)/(xy.Length-2),w=width*(1-.79f*t);
                    var pen=layer==0?shadow:layer==1?bark:edge;
                    pen.Width=layer==0?w+1.4f:layer==1?w:Math.Max(.48f,w*.25f);
                    float dx=layer==0?.7f:layer==1?0:-w*.18f;
                    float dy=layer==0?1.1f:layer==1?0:-w*.29f;
                    g.DrawLine(pen,xy[i-2]+dx,xy[i-1]+dy,xy[i]+dx,xy[i+1]+dy);
                }
            }
        }
    }

    internal static void Root(Graphics g,float x,float y,float height,int side,bool broken){
        var state=g.Save();
        g.TranslateTransform(x,y);g.ScaleTransform(side,height/17f);
        // Trace the chamber shoulder, with buried ends and fine rootlets.
        using(var contact=new SolidBrush(Color.FromArgb(80,29,12,4))){
            g.FillEllipse(contact,10,-18,24,8);
            if(!broken)g.FillEllipse(contact,18,10,16,6);
        }
        Stem(g,3.8f,12,-18,15,-14,21,-12,24,-8,26,-3,25,2,27,6);
        Stem(g,2.1f,18,-13,15,-11,11,-11,8,-9,4,-10);
        Stem(g,1.35f,24,-8,28,-10,33,-11,36,-14);
        Stem(g,1.2f,25,-2,22,1,21,6,18,8);
        if(!broken){
            Stem(g,2.45f,26,4,26,8,24,11,22,13,18,16,16,18);
            Stem(g,1.5f,25,9,29,10,31,13,35,14);
            Stem(g,1.1f,22,13,17,13,14,15,9,15);
        }
        g.Restore(state);
    }
    internal static void Twig(Graphics g,float x,float y,float tilt,float remaining){
        var state=g.Save();
        g.TranslateTransform(x,y-2);g.RotateTransform(tilt-5*remaining);
        using(var cast=new SolidBrush(Color.FromArgb(88,30,17,5)))g.FillEllipse(cast,-31,0,66,5);
        Stem(g,6.8f,-33,-2,-23,-1,-17,-3,-5,-3,2,-5,9,-4,18,-5,27,-4,35,-7);
        Stem(g,3.5f,-3,-4,4,-9,6,-13,13,-17,17,-23);
        Stem(g,1.7f,6,-13,5,-18,2,-22);
        Stem(g,1.6f,19,-5,24,-8,25,-12);
        Stem(g,1.35f,-17,-3,-14,-8,-16,-11);
        using(var end=new SolidBrush(Color.FromArgb(187,139,86)))g.FillEllipse(end,-35,-5,4,6);
        using(var grain=new Pen(Color.FromArgb(120,51,28,12),.8f)){
            g.DrawEllipse(grain,-34,-4,2,4);
            g.DrawBezier(grain,-30,-1,-21,1,-17,-4,-9,-3);
            g.DrawBezier(grain,-31,-3,-22,0,-13,-5,-7,-4);
            g.DrawEllipse(grain,-18,-5,3,2);
        }
        g.Restore(state);
    }
    internal static void Needles(Graphics g,float x,float y,float remaining){
        var state=g.Save();
        g.TranslateTransform(x,y);g.RotateTransform(12-remaining*29);
        Stem(g,2.6f,-21,1,-14,0,-7,-2,-2,-1,6,-3,12,-3,21,-6);
        using(var needle=new Pen(Color.FromArgb(99,78,32),1.2f))
        using(var tip=new Pen(Color.FromArgb(203,174,90),.65f)){
            for(int j=0;j<7;j++){
                int u=-17+j*4,v=-1-j%3;
                float h=4+(j*13%9);
                g.DrawBezier(needle,u,v,u+4,v-2,u+9,v-h,u+15,v-h-1);
                g.DrawLine(tip,u+10,v-h,u+15,v-h-1);
            }
        }
        g.Restore(state);
    }
}

internal sealed partial class Terrain {
    static void RootSupport(Bitmap image,Nest map,int room){
        var p=map.Room(room);
        var road=map.Paths[room];
        var entry=road[Math.Max(0,road.Length-28)];
        int side=entry.X<p.X?1:-1;
        using(var g=Graphics.FromImage(image)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            Wood.Root(g,p.X,p.Y,room==3?21:14+(int)p.X%6,side,false);
        }
    }
}
}
