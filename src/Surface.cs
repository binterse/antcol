using System;
using System.Drawing;
using System.Drawing.Imaging;

namespace Antcol {
internal sealed partial class Nest {
    // Bands of terrain at different scales. The seed belongs to this colony
    // and stays constant when a passage is reclaimed or the season changes.
    readonly float[] lift=new float[1601],landY=new float[1601],texture=new float[133];
    internal float Relief(int x){return lift[x];}
    internal float LandY(float x){
        if(x<=0)return landY[0];
        if(x>=1600)return landY[1600];
        int i=(int)x;
        return landY[i]+(x-i)*(landY[i+1]-landY[i]);
    }
    internal float BankTexture(float x){
        float u=x-Door+66;
        int i=Math.Min(texture.Length-2,(int)u);
        return texture[i]+(u-i)*(texture[i+1]-texture[i]);
    }
    static double Smooth(double t){t=Colony.Unit(t);return t*t*(3-2*t);}
    void ShapeGround(uint seed){
        var rng=new Random(unchecked((int)seed*431+67));
        int[] widths={173,76,32,14};
        double[] amplitude={14,8,4,1.8};
        for(int band=0;band<widths.Length;band++){
            int width=widths[band];
            double a=rng.NextDouble();
            for(int start=-rng.Next(width);start<=1600;start+=width){
                double b=rng.NextDouble();
                for(int x=Math.Max(0,start);x<=1600&&x<start+width;x++){
                    double f=Smooth((x-start)/(double)width);
                    lift[x]+=(float)((a+(b-a)*f)*amplitude[band]);
                }
                a=b;
            }
        }
        for(int x=0;x<=1600;x++){
            // Keep each tunnel mouth seated on the surface.
            double mouth=Smooth((Math.Abs(x-Door)-12)/65.0)*Smooth((Math.Abs(x-881)-6)/45.0);
            lift[x]=(float)(Math.Max(0,1.57*lift[x]-8.5)*mouth);
            landY[x]=SoilY(x)-lift[x];
        }
        for(int i=0;i<texture.Length;i++)
            texture[i]=(float)(.9+.105*Math.Cos(.22*i)+.055*Math.Sin(.49*i)+.036*Math.Sin(.83*i));
    }
}

internal sealed partial class Terrain {
    // Fit the turf and first roots to the height field once per cached scene.
    // The distant skyline, stone coordinates and deep soil stay fixed.
    static unsafe void ShapeSurface(Bitmap image,Nest nest){
        const int start=150,bottom=354;
        var bits=image.LockBits(new Rectangle(0,start,Width,bottom-start+1),ImageLockMode.ReadWrite,PixelFormat.Format32bppPArgb);
        try{
            for(int y=start;y<bottom;y++){
                double w=Math.Min(1,Math.Min((y-start)/98.0,(bottom-y)/64.0));
                w=w*w*(3-2*w);
                byte* row=(byte*)bits.Scan0+(y-start)*bits.Stride;
                for(int x=0;x<Width;x++){
                    // Heights are positive. Source rows still contain their
                    // original samples when the destination advances downward.
                    double sample=Math.Min(bottom-y-1,nest.Relief(x)*w);
                    int n=(int)sample,t=(int)((sample-n)*256);
                    byte* dst=row+4*x;
                    byte* src=dst+n*bits.Stride;
                    for(int k=0;k<3;k++)dst[k]=(byte)((src[k]*(256-t)+src[k+bits.Stride]*t)>>8);
                }
            }
        }finally{image.UnlockBits(bits);}
    }
}
}
