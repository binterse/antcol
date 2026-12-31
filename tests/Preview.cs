using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
namespace Antcol {
internal static class Preview {
 internal static void Export(){
    Directory.CreateDirectory("artifacts");
    var c=Colony.Create(131);c.Step(1);
    using(var scene=new Scene())using(var b=new Bitmap(1600,900))using(var g=Graphics.FromImage(b)){
        using(var ui=new Overlay(c,scene,new WeatherService())){
            foreach(var tool in new[]{"","env","log","food"}){
                ui.SetTool(tool);ui.Render(g,b.Size);b.Save("artifacts/overlay-"+tool+".png",ImageFormat.Png);
                if(tool=="")b.Save("artifacts/preview.jpg",ImageFormat.Jpeg);
            }
            ui.SetTool("env");ui.Choose("live",0,0);ui.Choose("position",0,0);ui.Render(g,b.Size);
            b.Save("artifacts/consent.png",ImageFormat.Png);
        }
        for(int i=0;i<4;i++){
            c.Biome=i%3;
            if(i==1){c.Rooms=15;c.SetSky(Sky.Rain);}
            if(i==2){c.Rooms=24;c.SetSky(Sky.Sun);}
            if(i==3){c.SetSky(Sky.Snow);c.Snow=1;}
            scene.Draw(g,c,b.Size);
            b.Save("artifacts/scene-"+i+".png",ImageFormat.Png);
        }
    }
 }
}
}
