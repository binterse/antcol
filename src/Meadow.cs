using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Antcol {
internal sealed partial class Scene {
    Bitmap banks;
    int bankShape=-1;
    // Keep the granular mound in a small separate tile: each returning
    // digger can deposit soil without rebuilding the entire landscape.
    void Banks(Graphics g,Colony c){
        const int left=732,top=222;
        int key=(int)(c.WestBank*2)+40*(int)(c.EastBank*2)+1600*c.Biome+
            (c.Protected(Zone.Flood)?4800:0);
        if(c.EastBank+c.WestBank<.1&&!c.Protected(Zone.Flood)){bankShape=-1;return;}
        if(banks==null||key!=bankShape||surfaceMap!=c.Map){
            if(banks==null)banks=new Bitmap(137,85,PixelFormat.Format32bppPArgb);
            using(var tile=Graphics.FromImage(banks))
            using(var grain=new SolidBrush(Color.Black)){
                tile.Clear(Color.Transparent);
                var random=new Random(462);
                for(int i=1;i<136;i++){
                    int x=i+left;
                    double surface=c.Surface(x),h=c.Map.LandY(x)-surface;
                    double slope=c.Surface(x+1)-c.Surface(x-1);
                    double fleck=random.NextDouble()-.5;
                    if(h<.2)continue;
                    for(int j=(int)h+5;j>=0;j--){
                        if(j==0&&fleck<-.28)continue;
                        double tone=1+.22*slope+.15*Math.Cos(x*.7+j*.83)+random.NextDouble()*.91-.5;
                        if(j<2)tone+=.32;
                        int shade=(int)(Math.Min(200,Math.Max(32,(c.Biome==2?132:c.Biome==1?92:111)*tone)));
                        int alpha=(int)(255*Colony.Unit((h+5-j)*.21)*Colony.Unit(h*.6));
                        grain.Color=Color.FromArgb(alpha,shade,(int)(shade*.71),(int)(shade*.46));
                        tile.FillRectangle(grain,i-1,(int)(surface-top+fleck*2)+j,1+random.Next(2),2);
                    }
                }
            }
            bankShape=key;
        }
        g.DrawImageUnscaled(banks,left,top);
    }

    void Sunlight(Graphics g,Colony c){
        if(c.Dark||c.Rain||c.Weather==Sky.Snow||c.Weather==Sky.Cloud)return;
        // A little warmth and side light near the ends of the simulated day.
        double hour=c.Time%86400/3600;
        double low=c.Local?0:Colony.Unit(1-Math.Min(hour,14-hour)/3);
        float centre=(float)(760+460*Math.Sin(.017*c.Time)+120*Math.Cos(.033*c.Time));
        using(var haze=new LinearGradientBrush(new RectangleF(centre-900,0,1800,1),
                  Color.Transparent,Color.White,0f)){
            var edge=Color.FromArgb(0,255,229,157);
            haze.InterpolationColors=new ColorBlend{
                Colors=new[]{edge,Color.FromArgb(11+(int)(20*low),255,216,128),edge},
                Positions=new[]{0f,.5f,1f}
            };
            g.FillPolygon(haze,skyline);
        }
    }

    void Vegetation(Graphics g,Colony c){
        if(c.Snow>=.95)return;
        // Small groups share a gust. Short stems bend less than long leaves.
        int biome=c.Biome;
        double t=c.Time,wind=Math.Min(c.Wind,18);
        int alpha=(int)(155*(1-c.Snow));
        var shade=Color.FromArgb(alpha,biome==0?62:biome==1?62:121,biome==0?93:biome==1?75:99,biome==2?52:24);
        var sun=Color.FromArgb(alpha,biome==0?160:biome==1?135:227,biome==0?182:biome==1?148:193,biome==2?122:63);
        using(var dark=new Pen(shade,1.35f))
        using(var edge=new Pen(sun,.82f)){
            for(int i=0;i<32;i++){
                int x=(i*461+i*i*17+31)%1590;
                if(Math.Abs(x-800)<67||Math.Abs(x-881)<10)continue;
                double gust=Math.Sin(t*(1.16+wind*.087)-x*.018)+.52*Math.Sin(t*2.7-x*.041);
                double force=.025*wind+(.048+.011*wind)*gust;
                for(int k=0;k<4;k++){
                    int n=(i*43+k*79+i*k*23)%101;
                    float h=(biome==1?7:13)+n*(biome==1?.17f:.31f);
                    float u=x+2*k,v=c.Surface(u)-2;
                    float lean=(float)(h*((k-1.6)*.24+force*h/32));
                    var pen=n<48?dark:edge;
                    g.DrawBezier(pen,u,v,u+lean*.12f,v-h*.32f,u+lean*.45f,v-h*.81f,u+lean,v-h);
                    if(n>88)g.DrawLine(edge,u+lean,v-h,u+lean+lean*.23f,v-h-3);
                }
            }
        }
        if(c.Protected(Zone.Trail)){
            // Fragments of windbreak litter lie on the soil.
            using(var straw=new Pen(Color.FromArgb(155,132,94,49),1.6f)){
                for(int x=485;x<624;x+=17){
                    float y=c.Surface(x);
                    g.DrawBezier(straw,x,y,x+8,y-6,x+14,y-3,x+21,c.Surface(x+21)-2);
                }
            }
        }
    }
}
}
