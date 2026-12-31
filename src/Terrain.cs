using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;

namespace Antcol {
internal sealed partial class Terrain : IDisposable {
    const int Width=1600,Height=900,Left=86,Top=269,W=1428,H=565;
    static readonly string[] Files={"meadow.png","moss.png","dune.png"};
    static readonly int[] Start={1,316,629}, End={283,588,900}, Soil={331,286,308};
    internal Bitmap Image;
    Nest map;
    int land=-1,season=-1,shape=-1,support=-1;
    public void Dispose(){
        if(Image!=null)Image.Dispose();
        Image=null;map=null;land=-1;
    }
    static void Source(Graphics g,string file,RectangleF dest,float y,float h){
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(file))
        using(var im=System.Drawing.Image.FromStream(stream,false,false)){
            float f=im.Height/941f;
            g.DrawImage(im,dest,new RectangleF(0,y*f,im.Width,h*f),GraphicsUnit.Pixel);
        }
    }
    internal static Bitmap Thumbnails(){
        Bitmap b=new Bitmap(348,60);
        using(Graphics g=Graphics.FromImage(b)){
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("landscape.png"))
            using(var im=System.Drawing.Image.FromStream(stream,false,false)){
                for(int i=0;i<3;i++)g.DrawImage(im,new Rectangle(116*i,0,116,60),
                    new Rectangle(350,Start[i]+42,480,End[i]-Start[i]-22),GraphicsUnit.Pixel);
            }
        }
        return b;
    }
    internal Bitmap Get(Colony c){
        int l=c.Biome,s=(int)Math.Round(c.Snow*4);
        int k=c.Rooms*1000+(int)(c.Dig*64)+(c.Protected(Zone.Entry)?100:0)+(c.Protected(Zone.Roof)?200:0)+(c.Protected(Zone.Flood)?400:0);
        int room=c.Protected(Zone.Roof)?c.ProtectedRoom[(int)Zone.Roof]:-1;
        if(land==l&&season==s&&shape==k&&map==c.Map&&support==room)return Image;
        if(Image==null)Image=new Bitmap(Width,Height,PixelFormat.Format32bppPArgb);
        using(Graphics g=Graphics.FromImage(Image)){
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            Source(g,Files[l],new RectangleF(-1,281,1602,621),Soil[l],940-Soil[l]);
            using(var gradient=new LinearGradientBrush(new Rectangle(0,280,1,622),
                  Color.FromArgb(l==2?76:50,31,16,6),Color.FromArgb(l==2?144:109,16,9,6),90f))
                g.FillRectangle(gradient,0,282,Width,620);
            using(var b=new Bitmap(Width,310,PixelFormat.Format32bppPArgb)){
                using(Graphics sky=Graphics.FromImage(b)){
                    sky.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    RectangleF dest=new RectangleF(-1,-1,1602,311);
                    if(s<4)Source(sky,"landscape.png",dest,Start[l],End[l]-Start[l]+21);
                    if(s>0){
                        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("winter.png"))
                        using(var im=System.Drawing.Image.FromStream(stream,false,false))
                        using(var fade=new ImageAttributes()){
                            var matrix=new ColorMatrix();matrix.Matrix33=s*.25f;fade.SetColorMatrix(matrix);
                            sky.DrawImage(im,Rectangle.Round(dest),0,Start[l],im.Width,End[l]-Start[l]+21,GraphicsUnit.Pixel,fade);
                        }
                    }
                    // Blend the root mat into the deeper soil with a softly uneven edge.
                    sky.CompositingMode=CompositingMode.SourceCopy;
                }
                Fade(b);
                g.DrawImageUnscaled(b,0,0);
            }
            ShapeSurface(Image,c.Map);
            Mound(g,800,9);
            if(c.Protected(Zone.Entry))Mound(g,881,5);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var d=new SolidBrush(Color.FromArgb(66,24,16,10))){
                for(int i=0;i<3;i++)g.FillEllipse(d,792+i,279+i,15-2*i,9-2*i);
            }
        }
        Carve(c,Image);
        if(room>=0&&room<c.Rooms)RootSupport(Image,c.Map,room);
        land=l;season=s;shape=k;map=c.Map;support=room;
        return Image;
    }
    static void Mound(Graphics g,int x,int height){
        var r=new Random(91);
        var b=new SolidBrush[10];
        for(int i=0;i<10;i++)b[i]=new SolidBrush(Color.FromArgb(70+16*i,42+12*i,23+9*i));
        for(int j=0;j<1250;j++){
            float u=(float)(r.NextDouble()*2-1);
            float y=290-(float)((1-u*u)*height*r.NextDouble()*1.23);
            float size=1+(float)r.NextDouble()*2;
            g.FillEllipse(b[r.Next(2,8)+(int)((286-y)*.15)],x+u*28,y,size,size*.84f);
        }
        foreach(var brush in b)brush.Dispose();
    }
    static unsafe void Fade(Bitmap b){
        var data=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadWrite,PixelFormat.Format32bppPArgb);
        for(int x=0;x<b.Width;x++)for(int y=291;y<b.Height;y++){
            byte* p=(byte*)data.Scan0+y*data.Stride+x*4;
            int k=Math.Min(256,Math.Max(0,(307-y)*16+(int)(19*Math.Sin(x*.07))));
            for(int j=0;j<4;j++)p[j]=(byte)(p[j]*k/256);
        }
        b.UnlockBits(data);
    }
    // A compact signed distance field restricted to the nest. The nearest wall
    // and floor shading are evaluated once per topology change, never per frame.
    struct Pixel { internal short Depth,Level; }
    static void Stamp(Pixel[] field,float x,float y,float rx,float ry){
        if(rx<=0||ry<=0)return;
        x-=Left;y-=Top;
        for(int j=Math.Max(0,(int)(y-ry-4));j<=Math.Min(H-1,y+ry+4);j++){
            double v=(j-y)/ry;
            for(int i=Math.Max(0,(int)(x-rx-5));i<=Math.Min(W-1,x+rx+5);i++){
                double u=(i-x)/rx;
                double d=ry*(1-Math.Sqrt(u*u+v*v))+3.5;
                int index=j*W+i;
                if(d*128>field[index].Depth){
                    field[index].Depth=(short)(d*128);field[index].Level=(short)(v*1000);
                }
            }
        }
    }
    static void Tube(Pixel[] field,PointF[] road,int first,int end,double r){
        for(int i=first;i<=end;i++){
            float rad=(float)(r+.52*Math.Sin(i*.146)+.37*Math.Sin(i*.31)+.87*Math.Cos(i*.07));
            Stamp(field,road[i].X,road[i].Y,rad,rad);
        }
    }
    static float Noise(int x,int y){
        int n=(x*73856093)^(y*19349663);n=(n^(n>>11))*1274126177;
        return ((n^(n>>16))&1023)/1023f-.5f;
    }
    // Broad, continuous patches of compacted soil break up the outlines of
    // the rooms without changing the route, or moving as a dig progresses.
    static double Clods(int x,int y,int size){
        int i=x/size,j=y/size;
        double u=(x%size)/(double)size,v=(y%size)/(double)size;
        u=u*u*(3-2*u);v=v*v*(3-2*v);
        double a=Noise(i,j)*(1-u)+Noise(i+1,j)*u;
        double b=Noise(i,j+1)*(1-u)+Noise(i+1,j+1)*u;
        return a*(1-v)+b*v;
    }
    static unsafe void Carve(Colony c,Bitmap b){
        var field=new Pixel[W*H];
        Tube(field,Nest.Exit,0,Nest.Exit.Length-1,6.7);
        if(c.Protected(Zone.Entry))Tube(field,Nest.Spare,0,Nest.Spare.Length-1,5.1);
        if(c.Protected(Zone.Roof))Tube(field,c.Map.Bypass,0,c.Map.Bypass.Length-1,5.5);
        for(int n=0;n<Nest.Count&&n<=c.Rooms;n++){
            PointF[] road=c.Map.Paths[n];int end=n==c.Rooms?(int)c.Cut:road.Length-1;
            Tube(field,road,c.Map.Fork[n],end,n<5?6.65:6.1);
            if(n>=c.Rooms&&c.Dig<.82)continue;
            PointF p=road[road.Length-1];
            float t=n==c.Rooms?(float)((c.Dig-.82)/.18):1;
            float w=(n==3?43:31+(int)p.Y%12)*t,h=(n==3?21:14+(int)p.X%6)*t;
            Stamp(field,p.X,p.Y,w,h);
            Stamp(field,p.X-w*.34f,p.Y+2,w*.78f,h*.90f);
            Stamp(field,p.X+w*.38f,p.Y+1,w*.69f,h*.93f);
            Stamp(field,p.X+2,p.Y+4*t,w*.95f,h*.87f);
        }
        var bits=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadWrite,PixelFormat.Format32bppPArgb);
        for(int j=0;j<H;j++)for(int i=0;i<W;i++){
            Pixel f=field[j*W+i];if(f.Depth==0)continue;
            int x=i+Left,y=j+Top;
            if(y<279||y<284&&Math.Abs(x-800)>10)continue;
            byte* px=(byte*)bits.Scan0+bits.Stride*y+x*4;
            double sand=Noise(x,y),gravel=Noise(x/2,y/2);
            double clod=Clods(x,y,5),bed=Clods(x,y,13);
            double distance=f.Depth/128.0-3.5+sand*.84+gravel*.76+clod*1.7+bed*2.35;
            double v=f.Level*.001;
            double mask=Colony.Unit((distance+.73)*.82);
            if(mask==0){
                double edge=1+(.08-v*.15+gravel*.22+clod*.19)*Colony.Unit((3.5+distance)/3.3);
                for(int k=0;k<3;k++)px[k]=(byte)Math.Min(255,px[k]*edge);
                continue;
            }
            // The lip casts a soft shadow. Retain the local colour and grain
            // of the surrounding earth, with a warmer pool of light below.
            double wall=Colony.Unit((distance+.35)/4.3);
            double a=Colony.Unit(.58+v*.59+bed*.12);
            double light=(.27+.73*wall*wall*(3-2*wall))*(.34+.66*a);
            light+=sand*.079+gravel*.064+clod*.094+bed*.12+(px[2]-84)*.0011;
            if(v>.55&&sand>.34)light+=.07;
            light=Math.Max(.05,Math.Min(1.2,light));
            px[0]=(byte)(px[0]*(1-mask)+mask*(7+(c.Biome==2?112:91)*light));
            px[1]=(byte)(px[1]*(1-mask)+mask*(10+(c.Biome==2?160:147)*light));
            px[2]=(byte)(px[2]*(1-mask)+mask*(16+195*light));
        }
        b.UnlockBits(bits);
    }
}
}
