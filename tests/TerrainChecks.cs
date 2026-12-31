using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;

namespace Antcol {
internal static partial class Checks {
    static void TerrainChecks(){
        // Start on a formerly obstructed gallery in an existing seeded save.
        var old=Colony.Create(2);
        old.Rebuilt=1;old.Rooms=Nest.Count;old.LayoutVersion=0;
        var previous=new Nest(old.LayoutSeed,old.Rebuilt,false);
        int route=Enumerable.Range(7,Nest.Count-7).First(i=>!Nest.ClearOfStone(previous.Room(i),true));
        var carrier=old.Workers[0];carrier.Map=previous;carrier.Load=1;
        carrier.Route=route;carrier.Goal=0;carrier.D=carrier.End*.4;
        var store=new Storage("artifacts/rocks-"+Guid.NewGuid().ToString("N"));
        if(!store.Save(old))throw new Exception("Test save failed");
        var c=store.Load();
        var w=c.Workers[0];
        Check(c.LayoutVersion==1&&c.LayoutSeed==old.LayoutSeed&&c.Rooms==old.Rooms&&
            w.Route==route&&w.Load==1&&Math.Abs(w.D/w.End-.4)<.00001&&
            w.Map==c.Map&&c.Map.Room(route)!=previous.Room(route)&&Nest.ClearOfStone(c.Map.Room(route),true),
            "An old blocked route moves around the stone and preserves a delivery in progress");
        if(!store.Save(c))throw new Exception("Migration save failed");
        var again=store.Load();
        Check(again.Workers[0].D==w.D&&again.Map.Paths[route].SequenceEqual(c.Map.Paths[route]),
            "Saved detours keep their geometry and worker distances on subsequent loads");

        var plain=Colony.Create(2);plain.Rooms=0;plain.Dig=0;
        c.WestBank=12;c.EastBank=17;c.Local=true;
        using(var before=new Terrain())using(var after=new Terrain())
        using(var scene=new Scene())using(var day=new Bitmap(1600,900))using(var night=new Bitmap(1600,900)){
            for(int biome=0;biome<3;biome++){
                plain.Biome=c.Biome=biome;
                Bitmap soil=before.Get(plain),nest=after.Get(c);
                foreach(var rock in Nest.Stones){
                    for(int y=rock.Y-rock.Ry;y<=rock.Y+rock.Ry;y+=2)
                    for(int x=Math.Max(rock.X-rock.Rx,0);x<1600&&x<=rock.X+rock.Rx;x+=2){
                        if(rock.Touches(new PointF(x,y),0,0)&&soil.GetPixel(x,y)!=nest.GetPixel(x,y))
                            throw new Exception("Excavation damaged a rock at "+x+", "+y);
                    }
                }
                c.Night=false;
                using(var g=Graphics.FromImage(day))scene.Draw(g,c,day.Size);
                c.Night=true;
                using(var g=Graphics.FromImage(night))scene.Draw(g,c,night.Size);
                Check(night.GetPixel(300,90).GetBrightness()<day.GetPixel(300,90).GetBrightness()&&
                    SameSoil(day,night,c),Colony.Biomes[biome]+" keeps its stone surfaces and night shading stays above ground");
                Check(SmoothTwilight(day,night),Colony.Biomes[biome]+" has no horizontal stripe at the lighting transition");
            }
        }
    }
    static bool SmoothTwilight(Bitmap day,Bitmap night){
        // Compare whole scan lines relative to daylight so texture in the
        // landscape cannot mask a row shaded twice along the boundary.
        double previous=0;
        for(int y=225;y<=248;y++){
            double light=0,dark=0;
            for(int x=0;x<day.Width;x+=4){
                light+=day.GetPixel(x,y).G;
                dark+=night.GetPixel(x,y).G;
            }
            double ratio=dark/light;
            if(y>225&&Math.Abs(ratio-previous)>.042)return false;
            previous=ratio;
        }
        return true;
    }
    static unsafe bool SameSoil(Bitmap a,Bitmap b,Colony c){
        for(int x=0;x<a.Width;x++)
            for(int y=(int)c.Surface(x)+3;y<Nest.Ground;y++)
                if(a.GetPixel(x,y)!=b.GetPixel(x,y))return false;
        var area=new Rectangle(0,Nest.Ground,a.Width,a.Height-Nest.Ground);
        var first=a.LockBits(area,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        var second=b.LockBits(area,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try{
            for(int y=0;y<area.Height;y++){
                int* p=(int*)((byte*)first.Scan0+first.Stride*y);
                int* q=(int*)((byte*)second.Scan0+second.Stride*y);
                for(int x=0;x<area.Width;x++)if(p[x]!=q[x])return false;
            }
            return true;
        }finally{a.UnlockBits(first);b.UnlockBits(second);}
    }
}
}
