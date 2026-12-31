using System.Drawing;
using System.Drawing.Drawing2D;

namespace Antcol {
internal static class Mark {
    internal static void Draw(Graphics g,float x,float y,float size,Color color){
        var state=g.Save();
        g.TranslateTransform(x,y);g.ScaleTransform(size/32,size/32);g.RotateTransform(35);
        using(var fill=new SolidBrush(color))using(var p=new Pen(color,1.9f)){
            p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
            for(int j=-1;j<2;j+=2){
                g.DrawLines(p,new[]{new PointF(0,-2),new PointF(j*7,-5),new PointF(j*9,-9)});
                g.DrawLines(p,new[]{new PointF(0,-1),new PointF(j*8,-1),new PointF(j*11,2)});
                g.DrawLines(p,new[]{new PointF(0,0),new PointF(j*7,4),new PointF(j*8,9)});
                g.DrawLine(p,j*1.6f,-9,j*5,-13);
            }
            g.DrawLine(p,0,-8,0,9);
            g.FillEllipse(fill,-4,-11,8,7);
            g.FillEllipse(fill,-3.3f,-3.2f,6.6f,6);
            g.FillEllipse(fill,-4.7f,4,9.4f,10);
        }
        g.Restore(state);
    }
}
}
