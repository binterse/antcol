using System;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Geolocation;

namespace Antcol {
public class Place {
    public double latitude,longitude;
    public string name,admin1,country;
    internal string Label{get{return name+(String.IsNullOrEmpty(admin1)?"":" · "+admin1)+(String.IsNullOrEmpty(country)?"":" · "+country);}}
}
public class Results {public Place[] results;}
public class Reading {
    public double temperature_2m,wind_speed_10m,precipitation;
    public int weather_code,is_day;
    internal Sky SkyType(){
        if(weather_code>=71&&weather_code<=77||weather_code==85||weather_code==86)return Sky.Snow;
        if(precipitation>=2.5||weather_code==65||weather_code==67||weather_code==82||weather_code>=95&&precipitation>0)return Sky.Storm;
        if(weather_code>=51||precipitation>.01)return Sky.Rain;
        if(wind_speed_10m>=9)return Sky.Wind;
        if(temperature_2m>=29)return Sky.Heat;
        return weather_code>=2?Sky.Cloud:Sky.Sun;
    }
}
public class Forecast {public Reading current;}
internal class WeatherService {
    static WeatherService(){System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.SystemDefault;}
    static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    static readonly Lazy<HttpClient> Http=new Lazy<HttpClient>(()=>new HttpClient{Timeout=TimeSpan.FromSeconds(12)});
    internal bool Busy;
    internal string Notice="";
    readonly HttpClient client;
    internal readonly Func<CancellationToken,Task<Place>> Locate;
    CancellationTokenSource updates;
    Colony active;
    double next;
    internal WeatherService():this(null,WindowsLocation){}
    internal WeatherService(HttpClient http,Func<CancellationToken,Task<Place>> locate){
        client=http;Locate=locate;
    }
    async Task<T> Read<T>(string url,CancellationToken cancel){
        cancel.ThrowIfCancellationRequested();
        using(var response=await (client??Http.Value).GetAsync(url,cancel)){
            response.EnsureSuccessStatusCode();
            cancel.ThrowIfCancellationRequested();
            using(var data=await response.Content.ReadAsStreamAsync())
                return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(data);
        }
    }
    internal async Task<Place[]> Search(string q,CancellationToken cancel){
        var r=await Read<Results>("https://geocoding-api.open-meteo.com/v1/search?count=3&language=en&format=json&name="+Uri.EscapeDataString(q.Trim()),cancel);
        return r.results??new Place[0];
    }
    static async Task<T> Wait<T>(Windows.Foundation.IAsyncOperation<T> operation,CancellationToken cancel){
        // WinRT cancellation is cooperative. Close only after the operation finishes.
        using(cancel.Register(()=>{
            try{operation.Cancel();}
            catch(System.Runtime.InteropServices.COMException){} // Still discard the result on cancellation.
        })){
            while(operation.Status==Windows.Foundation.AsyncStatus.Started)await Task.Delay(150);
            try{cancel.ThrowIfCancellationRequested();return operation.GetResults();}
            finally{operation.Close();}
        }
    }
    static async Task<Place> WindowsLocation(CancellationToken cancel){
        var status=await Wait(Geolocator.RequestAccessAsync(),cancel);
        if(status!=GeolocationAccessStatus.Allowed)throw new UnauthorizedAccessException();
        cancel.ThrowIfCancellationRequested();
        var loc=new Geolocator{DesiredAccuracy=PositionAccuracy.Default};
        var pos=await Wait(loc.GetGeopositionAsync(TimeSpan.FromMinutes(5),TimeSpan.FromSeconds(15)),cancel);
        var point=pos.Coordinate.Point.Position;
        return new Place{name="My location",latitude=point.Latitude,longitude=point.Longitude};
    }
    internal async Task<Reading> Current(double lat,double lon,CancellationToken cancel){
        string url="https://api.open-meteo.com/v1/forecast?latitude="+lat.ToString("F2",Inv)+"&longitude="+lon.ToString("F2",Inv)+
          "&current=temperature_2m,weather_code,wind_speed_10m,is_day,precipitation&wind_speed_unit=ms";
        var data=await Read<Forecast>(url,cancel);
        if(data.current==null)throw new InvalidDataException();
        return data.current;
    }
    void Disconnect(){
        active=null;Busy=false;Notice="";
        if(updates==null)return;
        var old=updates;updates=null;
        old.Cancel();old.Dispose();
    }
    internal void Use(Colony c,Place p){
        Disconnect();
        updates=new CancellationTokenSource();active=c;
        c.Lat=Math.Round(p.latitude,2);c.Lon=Math.Round(p.longitude,2);
        c.Local=true;c.Place=p.name;c.Stale=true;c.Updated=0;next=0;
        Tick(c);
    }
    internal void Offline(Colony c,Sky sky){Disconnect();c.SetSky(sky);}
    internal async void Tick(Colony c){
        if(active!=c||updates==null||!c.Local||Busy)return;
        long age=DateTime.UtcNow.Ticks-c.Updated;
        if(age>TimeSpan.FromMinutes(30).Ticks||age<0)c.Stale=true;
        if(Shell.AwakeSeconds<next&&!c.Stale)return;
        if(Shell.AwakeSeconds<next&&Notice!="")return;
        var cancel=updates.Token;Busy=true;
        try{
            var data=await Current(c.Lat,c.Lon,cancel);
            if(cancel.IsCancellationRequested||!c.Local)return;
            c.SetWeather(data.SkyType(),(int)Math.Round(data.temperature_2m),data.wind_speed_10m,data.precipitation);
            c.Night=data.is_day==0;c.Updated=DateTime.UtcNow.Ticks;c.Stale=false;
            next=Shell.AwakeSeconds+900;Notice="";
        }catch(Exception){
            if(!cancel.IsCancellationRequested){c.Stale=true;Notice="Offline. Retrying in five minutes.";next=Shell.AwakeSeconds+300;}
        }finally{if(!cancel.IsCancellationRequested)Busy=false;}
    }
}
}
