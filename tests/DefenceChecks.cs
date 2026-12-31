using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace Antcol {
internal static partial class Checks {
    static void Mouse(Overlay ui,string action,PointF p){
        var m=typeof(Overlay).GetMethod("OnMouse"+action,BindingFlags.Instance|BindingFlags.NonPublic);
        m.Invoke(ui,new object[]{new MouseEventArgs(MouseButtons.Left,1,
            (int)(p.X*ui.ClientSize.Width/1600),(int)(p.Y*ui.ClientSize.Height/900),0)});
    }
    static void Gesture(Overlay ui,PointF p,float dx,float dy){
        Mouse(ui,"Down",p);
        p.X+=dx;p.Y+=dy;
        Mouse(ui,"Move",p);
        Mouse(ui,"Up",p);
    }
    static Colony Patrol(){
        var c=Example();
        c.Rooms=Nest.Count;
        c.Quiet=1e6;
        for(int i=1;i<5;i++){
            foreach(var w in Colony.Create((uint)(i+240)).Workers){
                w.Id=++c.Serial;
                c.Workers.Add(w);
            }
        }
        return c;
    }
    static void ColonyLife(){
        var c=Example();
        int i=0;
        while(!c.Workers.Exists(w=>w.Load==3)&&i++<1200)c.Step(.25);
        Check(c.Workers.Exists(w=>w.Load==3&&w.Nurse&&w.Goal==c.Brood)&&c.BroodStock[3]<5,
              "A nurse takes an egg from the queen");
        Run(c,120,.25);
        Check(c.EggsMoved>=5&&c.BroodStock[c.Brood]>=12,"Eggs delivered before hatching");
        c.SetSky(Sky.Snow);Run(c,700,1);
        Check(c.BroodStock[c.Brood]>0&&c.BroodStock[2]==0,"Nurses relocate brood in cold weather");

        c=Patrol();
        Check(c.Soldiers>0&&c.Soldiers<c.Workers.Count/6,"Small soldier caste");
        c.Start(20);
        var e=c.Emergency;
        Check(c.Workers.TrueForAll(w=>w.Post==0||w.Soldier)&&
              c.Workers.FindAll(w=>w.Post!=0).Count==Colony.FrontSize,"Only soldiers mobilize and the front is bounded");
        c.Step(.25);
        Check(e.Health==e.Strength,"No remote damage before contact");
        var s=new Storage("artifacts/defence-"+Guid.NewGuid().ToString("N"));
        Check(s.Save(c),"Patrol saved");
        c=s.Load();e=c.Emergency;
        bool engaged=false;
        for(int n=0;n<2400&&c.Emergency!=null;n++){
            c.Step(.25);
            if(e.Contacts>0)engaged=true;
        }
        Check(engaged&&c.PreyTaken==1&&c.Meals.Count==1&&c.Meals[0].Route==e.Room&&
              c.Delivered==0&&c.Workers.TrueForAll(w=>w.Post==0),"Autonomous kill leaves one cache at the fight");
        Run(c,320,.5);
        Check(c.Delivered==e.Risk.Meat&&c.Meals.Count==0&&c.NurseryHours==0,"Workers recover every portion without gift bonus");
        c=Example();
        foreach(var w in c.Workers)w.Soldier=false;
        c.Start(3);e=c.Emergency;Run(c,40,.25);
        Check(e.Health==e.Strength&&e.Contacts==0,"Ordinary workers cannot attack");
        using(var scene=new Scene())using(var bmp=new Bitmap(1280,720))using(var g=Graphics.FromImage(bmp))
        using(var ui=new Overlay(c,scene,new WeatherService())){
            ui.ClientSize=bmp.Size;ui.Render(g,bmp.Size);
            Gesture(ui,new PointF(80,110),0,0);
            Check(e.Health==e.Strength,"A miss does nothing");
            for(int j=0;j<4;j++){
                Gesture(ui,e.Site(c),0,0);
                if(j<3)c.Step(.4);
            }
            Check(c.Emergency==null&&c.PreyTaken==1&&!c.Intervene(e,false)&&c.Meals.Count==1,
                "Scaled taps defeat an insect exactly once");
            Run(c,320,.5);
            Check(c.Delivered==e.Risk.Meat,"Workers also harvest a player-assisted kill");
            c.SetSky(Sky.Wind);c.Start(2);e=c.Emergency;
            ui.Render(g,bmp.Size);
            Gesture(ui,e.Site(c),8,0);
            Check(c.Blocked&&!e.Helped,"Short accidental drag leaves a blockage intact");
            Gesture(ui,e.Site(c),70,-65);
            Check(!c.Blocked&&c.Emergency==null,"Drag a leaf away from the entrance");
            c.Start(3);ui.Render(g,bmp.Size);
            Gesture(ui,c.Emergency.Site(c),0,-55);
            Check(c.Emergency==null&&c.PreyTaken==1,"Dragging a live enemy away gives no food");
            c.Start(2);ui.Render(g,bmp.Size);
            double before=c.Time;
            Gesture(ui,new PointF(655,58),0,0);
            Check(c.Time==before+3600&&c.Emergency==null,"Hour button remains clickable over an active event");
        }
        c=Patrol();
        c.Start(24);
        Run(c,1200,2);
        int survivors=c.Workers.Count;
        c.Quiet=86400;c.NextFood=60;
        Run(c,16*3600,15);
        Console.WriteLine("Cave-in recovery with natural forage: 120 to {0} to {1}",survivors,c.Workers.Count);
        Check(survivors>0&&survivors<120&&c.Workers.Count>survivors,"Survivors recover without intervention");
    }
}
}
