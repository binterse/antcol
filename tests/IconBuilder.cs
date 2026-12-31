using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Collections.Generic;

namespace Antcol {
static class IconBuilder {
    static void Main(){
        int[] sizes={16,24,32,48,64,128,256};
        var images=new List<byte[]>();
        using(var writer=new BinaryWriter(File.Create("assets/ant.ico"))){
            writer.Write((ushort)0);writer.Write((ushort)1);writer.Write((ushort)sizes.Length);
            int offset=6+sizes.Length*16;
            foreach(int n in sizes){
                using(var b=new Bitmap(n,n))using(var g=Graphics.FromImage(b))using(var data=new MemoryStream())
                using(var fill=new SolidBrush(Color.FromArgb(218,244,142))){
                    g.SmoothingMode=SmoothingMode.AntiAlias;g.FillEllipse(fill,0,0,n-.5f,n-.5f);
                    Mark.Draw(g,n*.5f,n*.5f,n*.99f,Color.FromArgb(13,38,27));
                    b.Save(data,ImageFormat.Png);images.Add(data.ToArray());
                    writer.Write((byte)n);writer.Write((byte)n);writer.Write((short)0);
                    writer.Write((ushort)1);writer.Write((ushort)32);writer.Write((int)data.Length);
                    writer.Write(offset);offset+=(int)data.Length;
                }
            }
            foreach(byte[] bytes in images)writer.Write(bytes);
        }
    }
}
}
