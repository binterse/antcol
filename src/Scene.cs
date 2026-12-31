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
    static void Tint(Graphics g,Color color,int bottom){
        using(var fill=new SolidBrush(color))g.FillRectangle(fill,0,0,1600,bottom);
    }
    void Atmosphere(Graphics g,Colony c){
        double t=c.Time;
        if(c.Rain||c.Weather==Sky.Cloud){
            int alpha=c.Weather==Sky.Storm?172:c.Rain?110:72;
            using(var b=new LinearGradientBrush(new Rectangle(0,0,1600,315),Color.FromArgb(alpha,25,48,68),Color.FromArgb(alpha/3,23,51,61),90f))
                g.FillRectangle(b,0,0,1600,314);
            if(c.Rain)Tint(g,Color.FromArgb(24,16,30,44),900);
        }
        if(c.Weather==Sky.Heat)Tint(g,Color.FromArgb(48,252,159,30),292);
        Twilight(g,c);
        if(c.Rain){
            using(var rain=new Pen(Color.FromArgb(115,212,234,245),.85f)){
                g.SetClip(new Rectangle(0,0,1600,Nest.Ground));
                for(int i=0;i<(c.Weather==Sky.Storm?520:160);i++){
                    float y=(float)((i*97+t*(325+69*(i%4)))%315);
                    float x=(float)((i*351.9+y*c.Wind*.019+t*5)%1600);
                    g.DrawLine(rain,x,y,x-(float)c.Wind*.19f,y-9-i%10);
                    if(y>281&&y<288)g.DrawArc(rain,x-4,282,7,4,0,180);
                }
                g.ResetClip();
            }
        }
        if(c.Weather==Sky.Snow){
            using(var snow=new SolidBrush(Color.FromArgb(196,250,251,255)))
            for(int i=0;i<226;i++){
                float y=(float)((i*67+t*(18+7*(i%5)))%286);
                float x=(float)((i*376+t*13+Math.Sin(t+i)*11)%1630)-15;
                g.FillEllipse(snow,x,y,1+i%3,1+i%3);
            }
        }
        if(c.Weather==Sky.Sun||c.Weather==Sky.Wind||c.Weather==Sky.Heat){
            using(var pollen=new SolidBrush(Color.FromArgb(146,255,247,189)))
            for(int i=0;i<47;i++){
                float x=(float)((i*81.3+t*(4+c.Wind)*1.5)%1600);
                float y=244-i*17%149+(float)Math.Sin(t*.85+i)*9;
                g.FillEllipse(pollen,x,y,c.Wind>6?4:1.55f,1.35f);
            }
        }
        if(c.Wind>5 && c.Snow<.5){
            using(var blade=new Pen(Color.FromArgb(126,122,124,53),1)){
                for(int i=0;i<87;i++){
                    int x=i*751%1600,h=i*57%30+11;
                    float sway=(float)((.45+.31*Math.Sin(x*.07+t*3))*c.Wind);
                    g.DrawBezier(blade,x,284,x+2,277,x+sway,280-h,x+sway*1.6f,282-h);
                }
            }
        }
        if(c.Water>0){
            using(var b=new SolidBrush(Color.FromArgb(155,57,104,121)))
            for(int i=0;i<c.Rooms;i++){
                PointF p=Nest.Room(i);if(p.Y<Nest.Room(c.Rooms-1).Y-48||p.Y<480)continue;
                int h=(int)(29*c.Water);
                if(h<1)continue;
                g.SetClip(new RectangleF(p.X-40,p.Y+14-h,80,h+3));
                g.FillEllipse(b,p.X-33,p.Y-14,66,30);g.DrawLine(Pens.LightSteelBlue,p.X-24,p.Y+14-h,p.X+24,p.Y+14-h);g.ResetClip();
            }
        }
    }
    void Pile(Graphics g,PointF p,int amount,bool larvae){
        for(int i=0;i<amount;i++){
            int row=i/8;
            float x=p.X-17+(i%8)*4.3f+row%2*1.9f,y=p.Y+10-row*3+(float)Math.Cos(i*311);
            g.FillEllipse(shadow,x-2,y-1,5,4);
            g.FillEllipse(larvae?eggs:crumb,x-2,y-2,4.4f,3.2f);
            g.FillEllipse(shine,x-1,y-2,2,1);
        }
    }
    void Banks(Graphics g,Colony c){
        if(c.EastBank+c.WestBank<.1)return;
        using(var clay=new SolidBrush(Color.FromArgb(153,99,57)))
        using(var sand=new SolidBrush(Color.FromArgb(201,147,90))){
            for(int x=751;x<=849;x+=2){
                float y=c.Surface(x),h=Nest.SoilY(x)-y;
                if(h<.1f)continue;
                g.FillRectangle(dirt,x-1,y,3,h+3);
                for(int j=0;j<h;j+=3){
                    int k=(x*73+j*37)%17;
                    g.FillEllipse(k<3?sand:k<11?clay:dirt,x-1+k%2,y+j+k%3-1,3,2.6f);
                }
            }
        }
    }
    void Stock(Graphics g,Colony c){
        int qty=Math.Min(38,(int)(c.Food*.55));
        bool split=c.Protected(Zone.Store);
        Pile(g,Nest.Room(0),split?qty/2:qty,false);
        if(split)Pile(g,Nest.Room(2),qty/2,false);
        for(int i=1;i<=6;i++)if(c.BroodStock[i]>0)Pile(g,Nest.Room(i),c.BroodStock[i],true);
        PointF queen=Nest.Room(3);
        Ant(g,queen.X-6,queen.Y+7,2,1.64f,Math.Sin(c.Time*1.25),0,true);
        foreach(var m in c.Meals){
            if(m.Source==3){
                PointF p=m.Route>=0?Nest.Room(m.Route):new PointF(m.X,c.Surface(m.X)-3);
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
        if(c.Protected(Zone.Roof)){
            int room=c.ProtectedRoom[0];
            PointF p=Nest.Room(room);
            for(int i=0;i<13;i++)g.FillEllipse(dirt,p.X+12+(float)Math.Sin(i),p.Y-17+i*2.35f,6,7);
        }
        if(c.Protected(Zone.Trail)){
            using(var pen=new Pen(Color.FromArgb(120,69,67,23),2))g.DrawArc(pen,485,274,147,15,0,180);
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
        PointF p=c.Position(a,a.D),l=c.Position(a,a.D-3),r=c.Position(a,a.D+3);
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
            Ant(g,p.X,p.Y,(float)(180/Math.PI*Math.Atan2(site.Y-p.Y,site.X-p.X)),1.18f,thrust*.5,0,false,true);
            return;
        }
        if(a.Stranded){
            float radius=7+(float)Math.Sin(c.Time*4+a.Id);
            using(var alarm=new Pen(Color.FromArgb(199,255,162,71),1.2f))
                g.DrawEllipse(alarm,p.X-radius,p.Y-radius,2*radius,2*radius);
        }
        double turn=Math.Atan2((r.Y-l.Y)*a.Direction,(r.X-l.X)*a.Direction);
        if(a.Load==4 && a.Wait>0 && a.Route>=0){
            double push=Math.Sin(12*c.Time+a.Id);
            p.X+=(float)(push*Math.Cos(turn));p.Y+=(float)(push*Math.Sin(turn));
            turn+=.15*push;
        }
        float lane=(a.Id%3-1)*1.36f;
        p.X-=(float)Math.Sin(turn)*lane;p.Y+=(float)Math.Cos(turn)*lane;
        if(a.Route>=0&&a.Route<c.Rooms&&!a.Stranded){
            float factor=(float)Colony.Unit((a.D-a.End+24)/24);
            p.Y+=factor*(a.Id*17%19-9);
            p.X+=factor*(a.Id*11%41-20);
        }
        Ant(g,p.X,p.Y,(float)(turn*180/Math.PI),a.Soldier?1.18f:.90f+.034f*(a.Id%4),
          a.Stranded||a.Wait>0?0:Math.Sin(a.Gait),a.Load,false,a.Soldier);
    }
    void Ant(Graphics g,float x,float y,float angle,float scale,double stride,int load,bool queen,bool soldier=false){
        g.TranslateTransform(x,y);g.RotateTransform(angle);
        g.ScaleTransform(scale,Math.Abs(angle)>90?-scale:scale);
        g.FillEllipse(shadow,-5,1,10,2.4f);
        for(int side=-1;side<=1;side+=2)for(int leg=-1;leg<=1;leg++){
            float s=(float)(side*stride)*(leg==0?-.92f:.92f);
            limb[0]=new PointF(leg*.8f,0);
            limb[1]=new PointF(leg*2+s*.33f,side*1.55f);
            limb[2]=new PointF(leg*3.4f+s,side*2.83f+.48f);
            g.DrawLines(legs,limb);
        }
        g.DrawLine(legs,-2,0,3,0);
        g.FillEllipse(body,queen?-7:-5,queen?-2.45f:-1.67f,queen?6.6f:4.05f,queen?4.8f:3.34f);
        g.FillEllipse(body,-.88f,-1.34f,2.7f,2.6f);
        g.FillEllipse(body,2.1f,-1.6f,2.85f,3);
        g.FillEllipse(shine,-4.2f,-1.1f,1.7f,.63f);g.FillEllipse(shine,2.8f,-1.2f,1.1f,.77f);
        g.DrawLine(legs,4,-.4f,5.6f,-2.16f);g.DrawLine(legs,4,.4f,6.1f,1.5f);
        if(soldier){
            g.FillEllipse(body,1.3f,-2.85f,5.9f,5.7f);
            g.FillEllipse(Brushes.Chocolate,1.8f,-2.35f,4.8f,4.7f);
            g.FillEllipse(Brushes.SandyBrown,2.4f,-1.7f,2.2f,1.15f);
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
