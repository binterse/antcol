using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Antcol {
internal sealed partial class Scene : IDisposable {
    readonly Terrain earth=new Terrain();
    Bitmap frame;
    readonly SolidBrush shadow=new SolidBrush(Color.FromArgb(95,18,8,2));
    readonly SolidBrush body=new SolidBrush(Color.FromArgb(17,11,9));
    readonly SolidBrush shine=new SolidBrush(Color.FromArgb(162,186,174,157));
    readonly SolidBrush eggs=new SolidBrush(Color.FromArgb(255,239,197));
    readonly SolidBrush crumb=new SolidBrush(Color.FromArgb(248,192,87));
    readonly SolidBrush dirt=new SolidBrush(Color.FromArgb(108,70,43));
    readonly Pen legs=new Pen(Color.FromArgb(38,23,14),.86f);
    readonly PointF[] limb=new PointF[3];
    internal void Release(){
        earth.Dispose();
        if(banks!=null){banks.Dispose();banks=null;}
        surfaceMap=null;
        if(frame!=null){frame.Dispose();frame=null;}
    }
    public void Dispose(){
        Release();shadow.Dispose();body.Dispose();shine.Dispose();eggs.Dispose();
        crumb.Dispose();dirt.Dispose();legs.Dispose();
    }
    [StructLayout(LayoutKind.Sequential)]
    struct BitmapInfo{
        internal int Size,Width,Height;
        internal ushort Planes,Bits;
        internal int Compression,Bytes,XDpi,YDpi,Used,Important;
    }
    [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr dc,int mode);
    [DllImport("gdi32.dll")] static extern int StretchDIBits(IntPtr dc,int x,int y,int w,int h,int sx,int sy,int sw,int sh,IntPtr data,ref BitmapInfo info,uint colors,uint op);
    // Scale the fully opaque frame through GDI, avoiding a second full-screen
    // managed bitmap when the display is larger than the logical scene.
    static void Present(Graphics g,Bitmap b,Size size){
        if(size==b.Size){g.DrawImageUnscaled(b,0,0);return;}
        var hdr=new BitmapInfo{Size=40,Width=b.Width,Height=-b.Height,Planes=1,Bits=32};
        var bits=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        try{
            IntPtr dc=g.GetHdc();
            try{
                int old=SetStretchBltMode(dc,3);
                StretchDIBits(dc,0,0,size.Width,size.Height,0,0,b.Width,b.Height,bits.Scan0,ref hdr,0,0x00CC0020);
                SetStretchBltMode(dc,old);
            }finally{g.ReleaseHdc(dc);}
        }finally{b.UnlockBits(bits);}
    }
    internal void Draw(Graphics g,Colony c,Size size,PointF offset=default(PointF)){
        if(frame==null)frame=new Bitmap(1600,900,PixelFormat.Format32bppPArgb);
        using(Graphics layer=Graphics.FromImage(frame)){
            layer.DrawImageUnscaled(earth.Get(c),0,0);
            layer.SmoothingMode=SmoothingMode.AntiAlias;
            Banks(layer,c);
            Atmosphere(layer,c);
            Stock(layer,c);
            foreach(var a in c.Workers)if(a.Post==0)Worker(layer,c,a);
            if(c.Emergency!=null)Damage(layer,c,offset);
            foreach(var a in c.Workers)if(a.Post!=0)Worker(layer,c,a);
        }
        Present(g,frame,size);
    }
    // Sample the same ground profile as the walkers. Only the soil banks
    // change shape from frame to frame. Keep the sky polygon between draws.
    Nest surfaceMap;
    readonly PointF[] skyline=new PointF[403];
    void SkyBoundary(Colony c){
        if(surfaceMap!=c.Map){
            skyline[0]=new PointF(1600,-1);
            for(int x=1600;x>=0;x-=4)skyline[1+(1600-x)/4]=new PointF(x,c.Map.LandY(x));
            skyline[402]=new PointF(0,-1);
            surfaceMap=c.Map;
        }
        for(int x=732;x<=868;x+=4)skyline[1+(1600-x)/4].Y=c.Surface(x);
    }
    unsafe void ShadeSky(Graphics g,Colony c,Color top,Color horizon){
        // The last 10 pixels fade along the moving contour. A horizontal
        // gradient alone would leave a sharp line across the higher tufts.
        const int edge=239;
        // Use whole pixels where the two fills meet. Antialiasing that
        // rectangle would shade the first row of the feather twice.
        var smoothing=g.SmoothingMode;
        g.SmoothingMode=SmoothingMode.None;
        using(var light=new LinearGradientBrush(new Rectangle(0,-1,1600,edge+2),top,horizon,90f))
            g.FillRectangle(light,0,0,1600,edge);
        g.SmoothingMode=smoothing;
        var bits=frame.LockBits(new Rectangle(0,edge,1600,Nest.Ground-edge),ImageLockMode.ReadWrite,PixelFormat.Format32bppPArgb);
        try{
            for(int x=0;x<1600;x++){
                float end=Math.Min(Nest.Ground,c.Surface(x));
                byte* p=(byte*)bits.Scan0+4*x;
                for(int y=edge;y<end;y++,p+=bits.Stride){
                    int alpha=end-y>=10?horizon.A:(int)(horizon.A*(end-y)*.1f);
                    p[0]=(byte)(p[0]+(((horizon.B-p[0])*alpha+128)>>8));
                    p[1]=(byte)(p[1]+(((horizon.G-p[1])*alpha+128)>>8));
                    p[2]=(byte)(p[2]+(((horizon.R-p[2])*alpha+128)>>8));
                }
            }
        }finally{frame.UnlockBits(bits);}
    }
    void Atmosphere(Graphics g,Colony c){
        double t=c.Time;
        SkyBoundary(c);
        Vegetation(g,c);
        Sunlight(g,c);
        if(c.Rain||c.Weather==Sky.Cloud){
            int alpha=c.Weather==Sky.Storm?172:c.Rain?110:72;
            ShadeSky(g,c,Color.FromArgb(alpha,25,48,68),Color.FromArgb(alpha/3,23,51,61));
        }
        if(c.Weather==Sky.Heat)ShadeSky(g,c,Color.FromArgb(48,252,159,30),Color.FromArgb(48,252,159,30));
        Twilight(g,c);
        if(c.Rain){
            using(var rain=new Pen(Color.FromArgb(115,212,234,245),.85f)){
                int drops=(int)(70+450*c.RainRate*c.RainRate);
                for(int i=0;i<drops;i++){
                    float y=(float)((i*97+t*(325+69*(i%4)))%315);
                    float x=(float)((i*351.9+y*c.Wind*.019+t*5)%1600);
                    float floor=c.Surface(x);
                    if(y<floor)g.DrawLine(rain,x,y,x-(float)c.Wind*.19f,y-9-i%10);
                    else if(y-floor<8)g.DrawArc(rain,x-3,floor-3,6,3,0,180);
                }
            }
        }
        if(c.Weather==Sky.Snow){
            using(var snow=new SolidBrush(Color.FromArgb(196,250,251,255)))
            for(int i=0;i<226;i++){
                float x=(float)((i*376+t*13+Math.Sin(t+i)*11)%1630)-15;
                float y=(float)((i*67+t*(18+7*(i%5)))%Nest.Ground);
                if(y<c.Surface(x))g.FillEllipse(snow,x,y,1+i%3,1+i%3);
            }
        }
        if(!c.Dark&&(c.Weather==Sky.Sun||c.Weather==Sky.Wind||c.Weather==Sky.Heat)){
            using(var pollen=new SolidBrush(Color.FromArgb(146,255,247,189)))
            for(int i=0;i<26;i++){
                float x=(float)((i*81.3+t*(4+c.Wind)*(1+i%4*.27)+Math.Sin(t*.7+i)*6)%1600);
                float y=225-i*17%139+(float)Math.Sin(t*(.4+i%5*.08)+i)*13;
                g.FillEllipse(pollen,x,y,c.Wind>6?4:1.55f,1.35f);
            }
        }
        Runoff(g,c);
    }
    void Pile(Graphics g,PointF p,int amount,bool larvae){
        for(int i=0;i<amount;i++){
            int row=i/8;
            float spread=1-.1f*row;
            float x=p.X+(i%8-3.5f)*4.9f*spread+(float)Math.Sin(i*2.48+p.X)*1.48f;
            float y=p.Y+10-row*3.1f+(float)Math.Cos(i*3.84+p.Y)*1.1f;
            float width=3.6f+(i*29%11)*.13f;
            g.FillEllipse(shadow,x-2.3f,y-1,width+1,3.7f);
            g.FillEllipse(larvae?eggs:crumb,x-2,y-2,width,larvae?3.27f:2.9f);
            g.FillEllipse(shine,x-1.3f,y-1.9f,1.9f,.93f);
        }
    }
    void Stock(Graphics g,Colony c){
        int qty=Math.Min(38,(int)(c.Food*.55));
        bool split=c.Protected(Zone.Store);
        Pile(g,c.Map.Room(0),split?qty/2:qty,false);
        if(split)Pile(g,c.Map.Room(2),qty/2,false);
        for(int i=1;i<=6;i++)if(c.BroodStock[i]>0)Pile(g,c.Map.Room(i),c.BroodStock[i],true);
        PointF queen=c.Map.Room(3);
        Ant(g,queen.X-6,queen.Y+7,2,1.64f,.22*Math.Sin(c.Time*1.25),0,true,false,c.Time*2.7);
        foreach(var m in c.Meals){
            if(m.Source==3){
                PointF p=m.Route>=0?c.Map.Room(m.Route):new PointF(m.X,c.Surface(m.X)-3);
                float span=Math.Min(18,3+m.Units*.75f);
                g.FillEllipse(shadow,p.X-span,p.Y-2,span*2,7);
                for(int i=0;i<m.Units;i++){
                    float u=p.X+(float)Math.Cos(i*2.4)*span*.8f,v=p.Y-i%3*2;
                    g.FillEllipse(Brushes.Sienna,u-3,v-2,6,5);
                    g.FillEllipse(Brushes.Bisque,u-2,v-2,3,2);
                }
                continue;
            }
            float y=c.Surface(m.X);
            g.FillEllipse(shadow,m.X-10,y+1,19,4);
            if(m.Source==1){Honeydew(g,c,m,y);continue;}
            if(m.Source==2){Beetle(g,m.X,y-4,.55f+.06f*m.Units);continue;}
            for(int i=0;i<m.Units*2;i++){
                float x=m.X+(i*7%13)-6,u=y-i/4*3;
                g.FillEllipse(dirt,x-2,u-1,6,5);g.FillEllipse(crumb,x-2,u-2,5,4);
                g.FillEllipse(eggs,x-1,u-2,3,1.5f);
            }
        }
    }
    void Damage(Graphics g,Colony c,PointF offset){
        var e=c.Emergency;
        PointF p=e.Site(c);
        p.X+=offset.X;p.Y+=offset.Y;
        if(e.Flinch>0)p.Y-=(float)Math.Sin(e.Flinch*9)*5;
        float amount=(float)(e.Remaining/e.Duration);
        if(Visitor(g,c,e,p,amount))return;
        switch(e.Risk.Area){
            case Zone.Entry:
                using(var leaf=new SolidBrush(e.Kind==14?Color.LightBlue:Color.FromArgb(124,87,28))){
                    g.FillEllipse(leaf,p.X-22,p.Y-8,43*amount+5,11);
                    g.DrawLine(legs,p.X-23,p.Y-3,p.X+44*amount-23,p.Y-2);
                }
                break;
            case Zone.Trail:
                for(int i=-2;i<2;i++)g.DrawLine(legs,p.X+i,p.Y-3,p.X+5*i,p.Y+2);
                g.FillEllipse(body,p.X-7,p.Y-8,13,9);break;
            case Zone.Store:
            case Zone.Roof:
                for(int i=0;i<70*amount;i++)
                    g.FillEllipse(e.Room==0?shadow:dirt,p.X+i*97%39-19,p.Y+9-i*.42f,5+(i%5),5);
                break;
            case Zone.Heat:
                using(var hot=new SolidBrush(Color.FromArgb(60,251,104,29)))g.FillEllipse(hot,p.X-31,p.Y-12,65,23);
                break;
        }
    }
    void Worker(Graphics g,Colony c,Worker a){
        PointF p=Footing(c,a,a.D);
        double feel=c.Time*(4.4+a.Id%5*.39)+a.Id*2.4;
        if(c.OnPost(a)){
            var e=c.Emergency;
            PointF site=e.Site(c);
            float thrust=(float)Math.Sin(c.Time*6+a.Post)*2;
            if(e.Room>=0){
                double angle=(a.Post-1)*Math.PI*.25;
                p.X=site.X+(float)Math.Cos(angle)*(19-thrust);
                p.Y=site.Y+(float)Math.Sin(angle)*(12-thrust);
            }else{
                p.X+=Math.Sign(site.X-p.X)*thrust;
                p.Y-=((a.Post-1)/2)%2*6;
            }
            Ant(g,p.X,p.Y,(float)(180/Math.PI*Math.Atan2(site.Y-p.Y,site.X-p.X)),1.18f,thrust*.5,0,false,true,feel);
            return;
        }
        if(a.Stranded){
            float radius=7+(float)Math.Sin(c.Time*4+a.Id);
            using(var alarm=new Pen(Color.FromArgb(199,255,162,71),1.2f))
                g.DrawEllipse(alarm,p.X-radius,p.Y-radius,2*radius,2*radius);
        }
        var l=Footing(c,a,Math.Max(0,a.D-4));
        var r=Footing(c,a,Math.Min(Math.Max(a.D,a.End),a.D+4));
        int dir=a.Wait>0&&a.Wait<.27&&a.Route!=a.Goal?-1:a.Direction;
        double turn=Face(a,c.Time,Math.Atan2((r.Y-l.Y)*dir,(r.X-l.X)*dir));
        // Keep to one side when passing. The projected heading shifts the
        // body gradually into the return lane during a U-turn.
        double dx=r.X-l.X,dy=r.Y-l.Y;
        double norm=Math.Max(1,Math.Sqrt(dx*dx+dy*dy));
        double along=(Math.Cos(turn)*dx+Math.Sin(turn)*dy)/norm;
        double lane=(1.61*along+(a.Id%5-2)*.23+.46*Math.Sin(a.D*.078+a.Id*1.71))/norm;
        if(a.Route<0)lane*=.38;
        p.X-=(float)(dy*lane);p.Y+=(float)(dx*lane);
        if(a.Load==4 && a.Wait>0 && a.Route>=0){
            double push=Math.Sin(12*c.Time+a.Id);
            p.X+=(float)(push*Math.Cos(turn));p.Y+=(float)(push*Math.Sin(turn));
            turn+=.15*push;
        }
        bool resting=a.Stranded||a.Wait>0;
        double activity=resting?0:Math.Min(1,a.Effort*2.2);
        double stride=Math.Sin(a.Gait)*activity;
        turn+=.043*stride+(resting&&!a.Stranded?.095*Math.Sin(feel*.53):0);
        Ant(g,p.X,p.Y,(float)(turn*180/Math.PI),a.Soldier?1.18f:.90f+.034f*(a.Id%4),
          stride,a.Load,false,a.Soldier,feel,Math.Cos(a.Gait)*activity);
    }
    void Ant(Graphics g,float x,float y,float angle,float scale,double stride,int load,bool queen,bool soldier=false,double feel=0,double lift=0){
        g.TranslateTransform(x,y);g.RotateTransform(angle);
        g.ScaleTransform(scale,scale);
        float sx=(float)Math.Sin(angle*Math.PI/180),sy=(float)Math.Cos(angle*Math.PI/180);
        g.FillEllipse(shadow,-5+sx*1.5f,-1.45f+sy*1.5f,10,3.2f);
        // Alternating tripods. The planted legs reach back while the
        // opposite tripod folds its joints forward for the next step.
        for(int side=-1;side<=1;side+=2)for(int leg=-1;leg<=1;leg++){
            int tripod=leg==0?-side:side;
            float s=(float)(tripod*stride),up=(float)Math.Max(0,tripod*lift);
            limb[0]=new PointF(leg*.8f,0);
            limb[1]=new PointF(leg*2.03f+.53f+s*.43f,side*(1.9f+.24f*up));
            limb[2]=new PointF(leg*3.57f-.47f+s*1.32f,side*(3.28f-.72f*up));
            g.DrawLines(legs,limb);
        }
        g.DrawLine(legs,-2,0,3,0);
        float bob=(float)stride*.24f;
        g.FillEllipse(body,queen?-7:-5,(queen?-2.45f:-1.67f)+bob,queen?6.6f:4.05f,queen?4.8f:3.34f);
        g.FillEllipse(body,-.88f,-1.34f,2.7f,2.6f);
        g.FillEllipse(body,2.1f,-1.6f,2.85f,3);
        g.FillEllipse(shine,-4.1f-.76f*sx,bob-.38f-.76f*sy,1.7f,.76f);
        g.FillEllipse(shine,2.9f-.72f*sx,-.4f-.72f*sy,1.1f,.75f);
        for(int side=-1;side<=1;side+=2){
            float sweep=(float)Math.Sin(feel*(side<0?1:1.13)+side);
            float tip=soldier?8:6.4f;
            limb[0]=new PointF(4,side*.7f);
            limb[1]=new PointF(tip-1,side*(2.1f+.4f*sweep));
            limb[2]=new PointF(tip+.68f-.36f*sweep,side*(1.87f+1.23f*sweep));
            g.DrawLines(legs,limb);
        }
        if(soldier){
            g.FillEllipse(body,1.55f,-2.55f,5.24f,5.1f);
            g.FillEllipse(Brushes.SaddleBrown,2.05f,-2.1f,4.2f,4);
            g.FillEllipse(shine,3.16f-sx,-.55f-sy,1.92f,1.1f);
            float gape=1.5f+(float)stride*.5f;
            g.DrawLine(legs,6,-1,8,-gape);g.DrawLine(legs,6,1,8,gape);
            g.DrawLine(legs,8,-gape,8.6f,-.5f);g.DrawLine(legs,8,gape,8.6f,.5f);
        }
        if(load!=0){
            g.FillEllipse(load==1?crumb:load==3?eggs:dirt,4.4f,-3.3f,load==3?5.8f:4.1f,3.5f);
            g.FillEllipse(shine,5,-2.8f,1.4f,.9f);
        }
        g.ResetTransform();
    }
}
}
