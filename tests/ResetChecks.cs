using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Antcol {
internal static partial class Checks {
    static void ResetChecks(){
        string dir=Path.Combine("artifacts","reset-"+Guid.NewGuid().ToString("N"));
        string file=Path.Combine(dir,"colony.json");
        var store=new Storage(dir);
        var mature=Colony.Create(2,1);
        mature.Time=8*86400;mature.Paused=true;mature.Eco=false;
        mature.WallpaperDisabled=true;mature.Rooms=Nest.Count;mature.Log("Old journal marker");
        if(!store.Save(mature)||!store.Save(mature))throw new Exception("Test fixture failed");
        string saved=File.ReadAllText(file);
        var fake=new FakeWeather();
        using(var client=new HttpClient(fake))
        using(var app=new DesktopApp(store,new WeatherService(client,fake.Locate)))
        using(var b=new Bitmap(1280,720))using(var g=Graphics.FromImage(b)){
            var old=app.World;var ui=app.GetGame();ui.ClientSize=b.Size;
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var down=typeof(Overlay).GetMethod("OnMouseDown",flags);
            Action draw=()=>ui.Render(g,b.Size);
            Action<int,int> press=(x,y)=>down.Invoke(ui,new object[]{
                new MouseEventArgs(MouseButtons.Left,1,x*4/5,y*4/5,0)});
            Action open=()=>{draw();press(1230,833);draw();};
            Action confirm=()=>press(957,536);
            ui.Choose("confirmReset",0,0);
            Check(app.World==old,"A stale confirm event alone cannot reset");
            open();
            Check(ui.ResetPending&&app.World==old&&saved==File.ReadAllText(file),
                "Scaled Reset colony button opens confirmation without touching saves");
            press(780,536);
            Check(!ui.ResetPending&&app.World==old&&old.Paused,"Cancel preserves the original colony");
            open();
            typeof(Overlay).GetMethod("OnKeyDown",flags).Invoke(ui,new object[]{new KeyEventArgs(Keys.Escape)});
            Check(!ui.ResetPending&&app.World==old,"Escape dismisses confirmation");
            open();press(643,54);
            Check(!ui.ResetPending&&old.Time==8*86400&&saved==File.ReadAllText(file),
                "Outside click never activates the underlying hour button");
            open();ui.LeaveView();confirm();
            Check(!ui.ResetPending&&app.World==old,"Closing the view disarms confirmation");
            open();
            using(var locked=new FileStream(file+".tmp",FileMode.Create,FileAccess.Write,FileShare.None))confirm();
            Check(app.World==old&&saved==File.ReadAllText(file)&&store.Load().LayoutSeed==2,
                "A failed reset write leaves the active colony and primary save intact");
            fake.WaitingForHttp=new TaskCompletionSource<HttpResponseMessage>();
            app.Weather.Use(old,FakeWeather.Site());
            Check(old.Local&&app.Weather.Busy,"Simulated location update active before reset");
            open();confirm();
            var fresh=app.World;draw();
            Check(!ui.ResetPending&&fresh!=old&&fresh.Map!=old.Map&&fresh.LayoutSeed!=old.LayoutSeed&&
                fresh.Workers.Count==24&&fresh.Rooms==5&&fresh.Time==0&&fresh.Day==1&&
                fresh.History.Count==1&&!fresh.History[0].Contains("marker")&&fresh.History[0].Contains("woodland")&&
                fresh.Emergency==null&&!fresh.Paused,"Confirmed reset creates a new queen, map, workers and journal");
            Check(fresh.WallpaperDisabled&&!fresh.Eco&&fresh.Biome==1&&Offline(fresh)&&Offline(old)&&
                !app.Weather.Busy&&fake.HTTP.IsCancellationRequested,"Preferences survive reset but weather consent and requests do not");
            fake.WaitingForHttp.SetResult(FakeWeather.Reply("{\"current\":{\"temperature_2m\":44}}"));Pump(50);
            Check(fresh.Temperature==21&&Offline(fresh)&&!ui.RequestPending,"Late weather cannot update the new colony");
            Check(!File.Exists(file+".bak")&&store.Load().LayoutSeed==fresh.LayoutSeed&&NoPlaceSaved(file),
                "New save is durable immediately and old recovery cannot resurrect discarded tunnels");
            confirm();
            Check(app.World==fresh,"Double click cannot start a second reset");
            int meals=fresh.Meals.Count;
            draw();press(670,830);draw();press(842,192);
            Check(fresh.Meals.Count==meals+1,"The same overlay now feeds the new colony");
            fresh.Rooms=Nest.Count;
            Check(fresh.Map.Paths.All(p=>p.All(q=>Nest.ClearOfStone(q,false)))&&
                Enumerable.Range(0,Nest.Count).All(i=>Nest.ClearOfStone(fresh.Map.Room(i),true)),
                "All new chambers and tunnels route around the stone masks");
            draw();open();confirm();draw();
            Check(app.World!=fresh&&app.World.Rooms==5&&app.World.LayoutSeed==store.Load().LayoutSeed,
                "A second confirmed reset redraws a fresh five-room nest");
            app.Stop();
            Check(store.Load().LayoutSeed==app.World.LayoutSeed&&Storage.Read(file+".bak").LayoutSeed==app.World.LayoutSeed,
                "Normal exit only rotates saves from the latest colony");
        }
    }
}
}
