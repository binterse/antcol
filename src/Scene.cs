using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Antcol {
internal sealed class Scene : IDisposable {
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
    internal void Draw(Graphics g,Colony c,Size size){
        if(frame==null)frame=new Bitmap(1600,900,PixelFormat.Format32bppPArgb);
        using(Graphics layer=Graphics.FromImage(frame)){
            layer.DrawImageUnscaled(earth.Get(c),0,0);
            layer.SmoothingMode=SmoothingMode.AntiAlias;
            Atmosphere(layer,c);
            Stock(layer,c);
            if(c.Emergency!=null)Damage(layer,c);
            foreach(var a in c.Workers)Worker(layer,c,a);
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
        if(c.Night){
            using(var b=new LinearGradientBrush(new Rectangle(0,0,1600,380),Color.FromArgb(220,7,18,48),Color.FromArgb(110,9,16,25),90f))
                g.FillRectangle(b,0,0,1600,379);
            Tint(g,Color.FromArgb(37,6,9,20),900);
        }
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
    void Stock(Graphics g,Colony c){
        int qty=Math.Min(38,(int)(c.Food*.55));
        bool split=c.Protected(Zone.Store);
        Pile(g,Nest.Room(0),split?qty/2:qty,false);
        if(split)Pile(g,Nest.Room(2),qty/2,false);
        Pile(g,Nest.Room(c.Brood),(int)(c.Incubation*9)+7,true);
        PointF queen=Nest.Room(3);
        Ant(g,queen.X-6,queen.Y+7,2,1.64f,Math.Sin(c.Time*1.25),0,true);
        foreach(var m in c.Meals){
            float y=Nest.SoilY(m.X);
            g.FillEllipse(shadow,m.X-10,y+1,19,4);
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
    void Damage(Graphics g,Colony c){
        var e=c.Emergency;
        PointF p=e.Room<0?new PointF(e.X,282):Nest.Room(e.Room);
        float amount=(float)(e.Remaining/e.Duration);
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
        PointF p=a.At(a.D),l=a.At(a.D-3),r=a.At(a.D+3);
        double turn=Math.Atan2((r.Y-l.Y)*a.Direction,(r.X-l.X)*a.Direction);
        float lane=(a.Id%3-1)*1.36f;
        p.X-=(float)Math.Sin(turn)*lane;p.Y+=(float)Math.Cos(turn)*lane;
        if(a.Route>=0&&a.Route<c.Rooms){
            float factor=(float)Colony.Unit((a.D-a.End+24)/24);
            p.Y+=factor*(a.Id%3*3+1);
            if(a.Wait>0)p.X+=factor*(a.Id%6-3)*1.85f;
        }
        Ant(g,p.X,p.Y,(float)(turn*180/Math.PI),.90f+.034f*(a.Id%4),
          a.Stranded?0:Math.Sin(a.Gait),a.Load,false);
    }
    void Ant(Graphics g,float x,float y,float angle,float scale,double stride,int load,bool queen){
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
        if(load!=0){
            g.FillEllipse(load==1?crumb:load==3?eggs:dirt,4.4f,-3.3f,4.1f,3.5f);
            g.FillEllipse(shine,5,-2.8f,1.4f,.9f);
        }
        g.ResetTransform();
    }
}
}
