using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Antcol {
internal static partial class Checks {
    // No sockets, Windows location, desktop attachment or named app events.
    sealed class FakeWeather : HttpMessageHandler {
        internal int Locations,Searches,Forecasts;
        internal CancellationToken GPS,HTTP;
        internal TaskCompletionSource<Place> WaitingForLocation;
        internal TaskCompletionSource<HttpResponseMessage> WaitingForHttp;
        internal string LastQuery;
        internal static Place Site(){return new Place{name="Fixture-Only",latitude=0.1264,longitude=-0.4562};}
        internal Task<Place> Locate(CancellationToken cancel){
            Locations++;GPS=cancel;
            return WaitingForLocation!=null?WaitingForLocation.Task:Task.FromResult(Site());
        }
        internal static HttpResponseMessage Reply(string json){
            return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(json)};
        }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage message,CancellationToken cancel){
            HTTP=cancel;LastQuery=message.RequestUri.Query;
            bool search=message.RequestUri.AbsolutePath=="/v1/search";
            if(search)Searches++;else Forecasts++;
            if(WaitingForHttp!=null)return WaitingForHttp.Task;
            return Task.FromResult(Reply(search?
                "{\"results\":[{\"name\":\"Fixture-Only\",\"latitude\":0.1264,\"longitude\":-0.4562}]}":
                "{\"current\":{\"temperature_2m\":18,\"is_day\":1,\"weather_code\":2,\"wind_speed_10m\":4}}"));
        }
    }
    static bool Offline(Colony c){
        return !c.Local&&!c.Night&&!c.Stale&&String.IsNullOrEmpty(c.Place)&&c.Lat==0&&c.Lon==0&&c.Updated==0;
    }
    static bool NoPlaceSaved(string path){
        string json=File.ReadAllText(path);
        foreach(string key in new[]{"Local","Night","Stale","Place","Lat","Lon","Updated"})
            if(json.Contains("\""+key+"\":"))return false;
        return !json.Contains("Fixture-Only");
    }
    static void WeatherPrivacy(){
        string dir=Path.Combine("artifacts","privacy-"+Guid.NewGuid().ToString("N"));
        string file=Path.Combine(dir,"colony.json");
        var store=new Storage(dir);
        var fake=new FakeWeather();
        using(var client=new HttpClient(fake)){
            var weather=new WeatherService(client,fake.Locate);
            var first=store.Load();
            weather.Tick(first);
            Check(Offline(first)&&fake.Forecasts+fake.Searches+fake.Locations==0,"Clean profile starts simulated without requests");
            first.Time=1234;first.WallpaperDisabled=true;
            Check(store.Save(first)&&NoPlaceSaved(file),"Clean save omits location fields");
            string legacy="{\"Local\":true,\"Place\":\"Fixture-Only\",\"Lat\":0.13,\"Lon\":-0.46,"+
                "\"Updated\":999,\"Stale\":true,\"Night\":true,"+File.ReadAllText(file).Substring(1);
            File.WriteAllText(file,legacy);
            var migrated=store.Load();weather.Tick(migrated);
            Check(Offline(migrated)&&migrated.Time==1234&&migrated.WallpaperDisabled&&fake.Forecasts==0,
                "Upgrade retains progress and wallpaper choice but ignores saved consent");
            migrated.Local=true;weather.Tick(migrated);
            Check(fake.Forecasts==0,"A flag alone cannot authorize an update");
            weather.Offline(migrated,Sky.Cloud);
            Check(store.Save(migrated)&&File.ReadAllText(file+".bak")==legacy,"Opt-out with an older location-enabled backup");
            File.WriteAllText(file,"broken");
            var restored=store.Load();weather.Tick(restored);
            Check(Offline(restored)&&restored.Time==1234&&restored.History[0].Contains("restored")&&
                fake.Forecasts+fake.Searches+fake.Locations==0,"Corrupt primary restores colony from old backup offline");
            Check(store.Save(restored)&&NoPlaceSaved(file),"Recovered primary omits old coordinates");
            using(var app=new DesktopApp(store,weather)){
                var c=app.World;var ui=app.GetGame();ui.ClientSize=new Size(1600,900);
                Action<string> choose=id=>ui.Choose(id,0,0);
                ui.SetTool("env");choose("live");choose("position");choose("cancel");choose("locate");
                Check(Offline(c)&&fake.Locations+fake.Searches+fake.Forecasts==0,"Opening and cancelling the prompt never reads location");
                fake.WaitingForLocation=new TaskCompletionSource<Place>();
                choose("position");choose("locate");
                Check(fake.Locations==1&&ui.RequestPending&&fake.Forecasts==0,"Only explicit confirmation requests Windows location");
                choose("sim");
                Check(fake.GPS.IsCancellationRequested&&!ui.RequestPending,"Simulated cancels pending location immediately");
                fake.WaitingForLocation.SetResult(FakeWeather.Site());Pump(50);fake.WaitingForLocation=null;
                Check(Offline(c)&&fake.Forecasts==0,"Late location result cannot restart weather");
                choose("live");choose("position");
                fake.WaitingForLocation=new TaskCompletionSource<Place>();choose("locate");
                fake.WaitingForLocation.SetException(new UnauthorizedAccessException());Pump(50);fake.WaitingForLocation=null;
                Check(Offline(c)&&fake.Locations==2&&!ui.RequestPending&&fake.Forecasts==0,"Location denied leaves simulation offline");
                ui.Controls[0].Text="Fixture-Only";
                fake.WaitingForHttp=new TaskCompletionSource<HttpResponseMessage>();
                choose("search");choose("sim");
                Check(fake.HTTP.IsCancellationRequested&&ui.Controls[0].Text==""&&!ui.RequestPending,"Simulated cancels and clears town search");
                fake.WaitingForHttp.SetResult(FakeWeather.Reply("{\"results\":[{\"name\":\"Late\"}]}"));
                Pump(50);fake.WaitingForHttp=null;choose("live");choose("pick0");
                Check(Offline(c)&&fake.Forecasts==0,"Cancelled search cannot leave a selectable result");
                ui.Controls[0].Text="Fixture-Only";choose("search");Pump(50);
                Check(fake.Searches==2&&fake.Locations==2&&fake.Forecasts==0,"Town search alone does not start updates");
                choose("pick0");Pump(50);weather.Tick(c);
                Check(c.Local&&c.Place=="Fixture-Only"&&c.Updated>0&&!c.Stale&&c.Temperature==18&&
                    fake.Forecasts==1&&fake.LastQuery.Contains("latitude=0.13&longitude=-0.46&"),
                    "Selecting a town sends rounded coordinates once, then throttles updates");
                Check(store.Save(c)&&NoPlaceSaved(file)&&c.Local,"Autosave during live weather excludes location without interrupting play");
                var restarted=new Storage(dir).Load();weather.Tick(restarted);
                Check(Offline(restarted)&&fake.Forecasts==1&&restarted.Time==1234,"Restart requires fresh consent");
                choose("sim");weather.Tick(c);
                Check(Offline(c)&&!weather.Busy&&fake.Forecasts==1,"One click on Simulated stops updates without choosing a preset");
                choose("live");choose("position");
                fake.WaitingForHttp=new TaskCompletionSource<HttpResponseMessage>();
                choose("locate");
                Check(c.Local&&weather.Busy&&fake.Locations==3&&fake.Forecasts==2,"Fresh opt-in enables the requested forecast");
                choose("sim");choose("sky6");
                Check(fake.HTTP.IsCancellationRequested&&!weather.Busy&&Offline(c),"Opt-out cancels in-flight forecast");
                fake.WaitingForHttp.SetResult(FakeWeather.Reply("{\"current\":{\"temperature_2m\":42}}"));
                Pump(50);fake.WaitingForHttp=null;weather.Tick(c);
                Check(Offline(c)&&c.Weather==Sky.Snow&&c.Temperature==-5&&weather.Notice==""&&fake.Forecasts==2,
                    "Late forecast cannot change simulation or schedule retries");
                Check(store.Save(c)&&NoPlaceSaved(file)&&NoPlaceSaved(file+".bak"),"New primary and rotated backup omit location fields");
                choose("live");choose("position");choose("locate");Pump(50);
                c.Stale=true;fake.WaitingForHttp=new TaskCompletionSource<HttpResponseMessage>();
                weather.Tick(c);
                Check(weather.Busy&&fake.Forecasts==4,"Stale reading refreshes with valid session consent");
                var older=fake.HTTP;var pending=fake.WaitingForHttp;fake.WaitingForHttp=null;
                choose("position");choose("locate");Pump(50);
                pending.SetResult(FakeWeather.Reply("{\"current\":{\"temperature_2m\":44}}"));Pump(50);
                Check(older.IsCancellationRequested&&c.Local&&c.Temperature==18&&!weather.Busy&&fake.Forecasts==5,
                    "Changing place cancels the previous refresh and ignores its late result");
                fake.WaitingForHttp=new TaskCompletionSource<HttpResponseMessage>();
                ui.Controls[0].Text="Fixture-Only";choose("search");
                int exits=0;app.ThreadExit+=(s,e)=>exits++;
                c.Time=2468;
                using(var bitmap=new Bitmap(1600,900))using(var g=Graphics.FromImage(bitmap)){
                    ui.Render(g,bitmap.Size);
                    var click=typeof(Overlay).GetMethod("OnMouseDown",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                    click.Invoke(ui,new object[]{new MouseEventArgs(MouseButtons.Left,1,1450,831,0)});
                }
                Check(exits==1&&Offline(c)&&!ui.RequestPending&&fake.HTTP.IsCancellationRequested&&
                    store.Load().Time==2468&&NoPlaceSaved(file),"Rendered Exit Antcol stops lookups, saves and signals thread exit");
                fake.WaitingForHttp.SetResult(FakeWeather.Reply("{}"));Pump(50);app.Stop();weather.Tick(c);
                Check(exits==1&&fake.Forecasts==5&&app.Wall.Handle==IntPtr.Zero&&!ui.Visible,"Stop is idempotent in the isolated app context");
            }
            File.WriteAllText(file,"broken");File.WriteAllText(file+".bak","broken");
            var fresh=new Storage(dir).Load();weather.Tick(fresh);
            Check(Offline(fresh)&&fresh.Time==0&&fake.Forecasts==5&&Directory.GetFiles(dir,"*.recovery-*").Length==2,
                "Two damaged saves yield an offline colony while preserving recovery files");
        }
    }
}
}
