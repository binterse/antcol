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
        using(var ui=new Overlay(c,scene,new WeatherService()){WallpaperReady=true}){
            foreach(var tool in new[]{"","env","log","food"}){
                ui.SetTool(tool);ui.Render(g,b.Size);b.Save("artifacts/overlay-"+tool+".png",ImageFormat.Png);
                if(tool=="")b.Save("artifacts/preview.jpg",ImageFormat.Jpeg);
            }
            ui.Choose("reset",0,0);ui.Render(g,b.Size);
            b.Save("artifacts/reset.png",ImageFormat.Png);
            ui.Choose("cancelReset",0,0);
            ui.SetTool("env");ui.Choose("live",0,0);ui.Render(g,b.Size);
            b.Save("artifacts/local-weather.png",ImageFormat.Png);
            ui.Choose("position",0,0);ui.Render(g,b.Size);
            b.Save("artifacts/consent.png",ImageFormat.Png);
        }
        var night=Colony.Create(71);night.Time=16*3600;night.Rooms=12;
        night.Drop(650,false,1);night.Drop(970,false,2);night.Start(3);
        using(var ui=new Overlay(night,scene,new WeatherService()){WallpaperReady=true}){
            ui.Render(g,b.Size);
            b.Save("artifacts/rescue.png",ImageFormat.Png);
            foreach(int kind in new[]{3,8,9,12,15,17,20,22,23}){
                night.Emergency.Kind=kind;
                night.Emergency.Room=kind==12?4:kind==20?2:kind==17||kind==23?0:-1;
                ui.Render(g,b.Size);
            }
        }
        var patrol=Colony.Create(724);
        patrol.Rooms=Nest.Count;
        patrol.Quiet=86400;
        for(int i=0;i<5;i++){
            foreach(var ant in Colony.Create((uint)(i+240)).Workers){
                ant.Id=++patrol.Serial;
                patrol.Workers.Add(ant);
            }
        }
        for(int i=0;i<300;i++)patrol.Step(.5);
        patrol.Start(25);
        for(int i=0;i<36;i++)patrol.Step(.5);
        using(var ui=new Overlay(patrol,scene,new WeatherService()){WallpaperReady=true}){
            ui.Render(g,b.Size);
            b.Save("artifacts/defence.png",ImageFormat.Png);
            ui.SetTool("log");ui.Render(g,b.Size);
            b.Save("artifacts/defence-log.png",ImageFormat.Png);
        }
        for(int i=0;i<4;i++){
            c.Biome=i%3;
            if(i==1){c.Rooms=15;c.SetSky(Sky.Rain);c.Step(20);c.Step(70);}
            if(i==2){c.Rooms=24;c.SetSky(Sky.Sun);c.Step(90);}
            if(i==3){c.SetSky(Sky.Snow);c.Snow=1;}
            scene.Draw(g,c,b.Size);
            b.Save("artifacts/scene-"+i+".png",ImageFormat.Png);
        }
        var flood=Colony.Create(907);flood.Rooms=Nest.Count;flood.Biome=1;
        flood.SetSky(Sky.Storm);flood.Saturation=.86;
        for(int i=0;i<240;i++)flood.Step(.5);
        flood.Start(1);scene.Draw(g,flood,b.Size);
        b.Save("artifacts/flood.png",ImageFormat.Png);
        var dusk=Colony.Create(907);dusk.Rooms=Nest.Count;dusk.Biome=1;dusk.Time=16*3600;
        dusk.WestBank=13;dusk.EastBank=9;
        dusk.Protection[(int)Zone.Roof]=1;dusk.ProtectedRoom[(int)Zone.Roof]=4;
        scene.Draw(g,dusk,b.Size);
        b.Save("artifacts/woodland-night.png",ImageFormat.Png);
    }
 }
}
}
