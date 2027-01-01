using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Threading;
using System.Collections.Generic;

namespace Antcol {
internal sealed partial class Overlay : Form {
    readonly Scene scene;
    Colony world;
    readonly WeatherService weather;
    readonly TextBox query=new TextBox();
    readonly Dictionary<string,RectangleF> hits=new Dictionary<string,RectangleF>();
    Bitmap thumbs;
    readonly Font regular=new Font("Segoe UI",15,FontStyle.Regular,GraphicsUnit.Pixel);
    readonly Font small=new Font("Segoe UI",13,FontStyle.Regular,GraphicsUnit.Pixel);
    readonly Font demi=new Font("Segoe UI Semibold",16,FontStyle.Regular,GraphicsUnit.Pixel);
    readonly Font title=new Font("Segoe UI Semibold",24,FontStyle.Regular,GraphicsUnit.Pixel);
    readonly Font symbol=new Font("Segoe MDL2 Assets",20,FontStyle.Regular,GraphicsUnit.Pixel);
    static readonly Color Ink=Color.FromArgb(21,32,28),Light=Color.FromArgb(250,250,242);
    static readonly Color Dim=Color.FromArgb(191,203,191),Green=Color.FromArgb(218,244,142);
    static readonly Color Tile=Color.FromArgb(53,66,59),Border=Color.FromArgb(62,239,253,215);
    static readonly Color Glass=Color.FromArgb(235,20,30,26),Panel=Color.FromArgb(249,24,35,30);
    string tool="",hover="",message="",lookup="";
    int journal;
    CancellationTokenSource lookupRequest;
    double until;
    bool locationMode,consent;
    Place[] options=new Place[0];
    PointF mouse;
    IntPtr previous;
    internal Action Changed;
    internal Action Hidden;
    internal Action ToggleWallpaper;
    internal Action ExitAntcol;
    internal Func<Colony> ResetColony;
    internal bool ResetPending {get;private set;}
    internal bool WallpaperReady;
    internal string Warning="";
    internal bool RequestPending {get{return lookupRequest!=null;}}
    internal Overlay(Colony c,Scene view,WeatherService service){
        world=c;scene=view;weather=service;locationMode=c.Local;
        Text="Antcol";FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
        // Only the interactive view has a taskbar button. It remains reachable
        // when Windows declines an activation request from the tray process.
        ShowInTaskbar=true;KeyPreview=true;BackColor=Ink;DoubleBuffered=true;
        AutoScaleMode=AutoScaleMode.None;
        query.BorderStyle=BorderStyle.None;query.BackColor=Tile;query.ForeColor=Light;
        query.Visible=false;query.MaxLength=80;
        query.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;FindPlace();}};
        Controls.Add(query);
    }
    protected override void Dispose(bool disposing){
        if(disposing){
            CancelLookup();
            if(thumbs!=null)thumbs.Dispose();
            regular.Dispose();small.Dispose();demi.Dispose();title.Dispose();symbol.Dispose();
            if(query.Font!=Control.DefaultFont)query.Font.Dispose();
        }
        base.Dispose(disposing);
    }
    internal void Open(string chosen,IntPtr last){
        previous=last;Bounds=Screen.PrimaryScreen.Bounds;
        ResetPending=false;tool=chosen;locationMode=world.Local;journal=0;
        Show();Bounds=Screen.PrimaryScreen.Bounds;
        Activate();Shell.SetForegroundWindow(Handle);
        InputState();Invalidate();
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;LeaveView();return;}
        base.OnFormClosing(e);
    }
    internal void LeaveView(){
        ResetPending=false;
        CancelGesture();
        ResetPlaces();
        // Transfer focus while this process still owns it, before hiding the form.
        if(Shell.GetForegroundWindow()==Handle&&previous!=IntPtr.Zero&&Shell.IsWindowVisible(previous)&&!Shell.IsIconic(previous))Shell.SetForegroundWindow(previous);
        Hide();query.Visible=false;tool="";hover="";
        if(Hidden!=null)Hidden();
    }
    protected override void OnKeyDown(KeyEventArgs e){
        if(e.KeyCode==Keys.Escape){
            e.Handled=true;e.SuppressKeyPress=true;
            if(ResetPending)Choose("cancelReset",0,0);else LeaveView();
            return;
        }
        base.OnKeyDown(e);
    }
    internal void InputState(){
        bool visible=tool=="env"&&locationMode&&!consent;
        if(visible){
            float sx=ClientSize.Width/1600f,sy=ClientSize.Height/900f;
            query.SetBounds((int)(1179*sx),(int)(444*sy),(int)(217*sx),(int)(26*sy));
            Font f=query.Font;query.Font=new Font("Segoe UI",16*sy,FontStyle.Regular,GraphicsUnit.Pixel);
            if(f!=Control.DefaultFont)f.Dispose();
        }
        query.Visible=visible;
    }
    static GraphicsPath Round(float x,float y,float w,float h,float r){
        var p=new GraphicsPath();
        p.AddArc(x,y,2*r,2*r,180,90);p.AddArc(x+w-2*r,y,2*r,2*r,270,90);
        p.AddArc(x+w-2*r,y+h-2*r,2*r,2*r,0,90);p.AddArc(x,y+h-2*r,2*r,2*r,90,90);
        p.CloseFigure();return p;
    }
    static void Box(Graphics g,float x,float y,float w,float h,float r,Color fill,bool line=false){
        using(var path=Round(x,y,w,h,r))using(var b=new SolidBrush(fill)){
            g.FillPath(b,path);if(line)using(var pen=new Pen(Border,1))g.DrawPath(pen,path);
        }
    }
    static void Label(Graphics g,string s,Font f,Color color,float x,float y,float w,float h,bool center=false){
        using(var b=new SolidBrush(color))using(var fmt=new StringFormat(StringFormat.GenericTypographic)){
            fmt.Alignment=center?StringAlignment.Center:StringAlignment.Near;
            fmt.LineAlignment=StringAlignment.Center;fmt.Trimming=StringTrimming.EllipsisCharacter;
            fmt.FormatFlags=StringFormatFlags.NoWrap;
            g.DrawString(s,f,b,new RectangleF(x,y,w,h),fmt);
        }
    }
    void Small(Graphics g,string s,int x,int y,int w){Label(g,s,small,Dim,x,y,w,23);}
    void Hit(string id,float x,float y,float w,float h){hits[id]=new RectangleF(x,y,w,h);}
    void Button(Graphics g,string id,string s,int x,int y,int w,int h,bool active=false,string glyph=""){
        Hit(id,x,y,w,h);
        Color ink=active?Ink:Light;
        Box(g,x,y,w,h,Math.Min(13,h/2),active?Green:hover==id?Color.FromArgb(78,93,78):Tile);
        if(glyph!="")Label(g,glyph,symbol,ink,x+7,y,31,h,true);
        Label(g,s,regular,ink,x+(glyph==""?0:30),y,w-(glyph==""?0:34),h,true);
    }
    static void ToolIcon(Graphics g,int index,int x,int y,Color color){
        var state=g.Save();g.TranslateTransform(x,y);
        using(var p=new Pen(color,1.75f)){
            p.LineJoin=LineJoin.Round;p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;
            if(index==0){
                g.DrawLine(p,-7,8,6,-6);
                for(int i=0;i<3;i++){
                    int k=3*i-4;
                    g.DrawBezier(p,k,-k,k-4,-k-1,k-5,-k-4,k-4,-k-7);
                    g.DrawBezier(p,k,-k,k+1,-k+4,k+4,-k+4,k+7,-k+3);
                }
                g.DrawBezier(p,3,-3,3,-8,6,-9,9,-9);g.DrawBezier(p,9,-9,9,-5,7,-4,3,-3);
            }else if(index==1){
                g.DrawBezier(p,-7,6,-14,-10,2,-5,9,-10);
                g.DrawBezier(p,9,-10,10,5,5,10,-7,6);
                g.DrawLine(p,-10,10,3,-3);
            }else{
                using(var book=Round(-8,-10,16,20,3))g.DrawPath(p,book);
                g.DrawLine(p,-4,-10,-4,10);g.DrawLine(p,-1,-5,4,-5);g.DrawLine(p,-1,-1,3,-1);
            }
        }
        g.Restore(state);
    }
    void Info(string text){message=text;until=Shell.AwakeSeconds+3.6;}
    protected override void OnPaintBackground(PaintEventArgs e){}
    protected override void OnPaint(PaintEventArgs e){Render(e.Graphics,ClientSize);}
    internal void Render(Graphics g,Size size){
        scene.Draw(g,world,size,DragOffset);
        g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        g.ScaleTransform(size.Width/1600f,size.Height/900f);hits.Clear();
        var c=world;
        Box(g,32,28,454,62,24,Glass,true);
        Mark.Draw(g,66,59,32,Green);
        Label(g,"Antcol",title,Light,94,26,98,62);
        using(var bar=new Pen(Border))g.DrawLine(bar,186,46,186,72);
        Label(g,c.Workers.Count+" ants",demi,Light,207,33,105,28);
        Label(g,c.Soldiers+" soldiers",small,Dim,207,56,105,22);
        Label(g,c.Rooms+" rooms",regular,Dim,318,27,71,62);
        Label(g,(int)c.Food+" food",regular,Dim,393,27,86,62);
        Box(g,498,28,234,62,24,Glass,true);
        Label(g,String.Format("{0:00}:{1:00}",c.Hour,(int)c.Time/60%60),demi,Light,505,28,80,62,true);
        Button(g,"hour","+1 hour",590,37,132,44,true,"\uE101");
        IncidentStatus(g);
        Box(g,1172,28,322,62,24,hover=="envTop"?Tile:Glass,true);
        Hit("envTop",1172,28,322,62);
        string icon=c.Weather==Sky.Snow?"\uE9C8":c.Rain?"\uE9C4":c.Dark?"\uE708":c.Weather==Sky.Cloud?"\uE753":"\uE706";
        Label(g,icon,symbol,Green,1186,28,37,62,true);
        string source=c.Local?c.Place:Colony.Biomes[c.Biome];
        string sky=c.Dark&&c.Weather==Sky.Sun?"Clear":Colony.Weathers[(int)c.Weather];
        string conditions=sky+"  "+c.Temperature+"°C"+(c.Stale?" *":"");
        if(source.Length+conditions.Length>22){
            Label(g,source,regular,Dim,1230,34,214,21);
            Label(g,conditions,demi,Light,1230,54,214,25);
        }else Label(g,source+"   ·   "+conditions,demi,Light,1230,27,220,62);
        Label(g,"\uE70D",symbol,Dim,1452,28,25,62,true);
        Hit("close",1507,28,61,62);
        Box(g,1507,28,61,62,25,hover=="close"?Tile:Glass,true);
        Label(g,"\uE711",symbol,Light,1507,28,61,62,true);
        bool enabled=!c.WallpaperDisabled;
        Box(g,32,797,272,73,25,hover=="wallpaper"?Tile:Glass,true);
        Hit("wallpaper",32,797,272,73);
        Label(g,"Desktop wallpaper",demi,Light,52,805,177,28);
        string status=!enabled?"Off  ·  Click to enable":WallpaperReady?"On  ·  Esc, then Win + D":"Connecting  ·  Retrying";
        Label(g,status,small,enabled&&!WallpaperReady?Amber:Dim,52,831,180,25);
        Box(g,235,820,49,26,13,enabled?Green:Dim);
        using(var knob=new SolidBrush(Ink))g.FillEllipse(knob,enabled?261:238,823,20,20);
        Hit("reset",1126,797,212,73);
        Box(g,1126,797,212,73,25,hover=="reset"?Tile:Glass,true);
        Label(g,"\uE72C",symbol,Green,1137,797,43,73,true);
        Label(g,"Reset colony",demi,Light,1184,805,144,28);
        Label(g,"Start over",small,Dim,1184,831,144,25);
        Hit("exit",1352,797,216,73);
        Box(g,1352,797,216,73,25,hover=="exit"?Tile:Glass,true);
        Label(g,"\uE7E8",symbol,Green,1364,797,43,73,true);
        Label(g,"Exit Antcol",demi,Light,1411,805,140,28);
        Label(g,"Save and stop",small,Dim,1411,831,140,25);
        Box(g,592,797,416,73,28,Glass,true);
        string[] names={"Feed","Habitat","Journal"},ids={"food","env","log"};
        for(int i=0;i<ids.Length;i++){
            int x=606+i*132;
            bool active=tool==ids[i];
            Hit(ids[i],x,808,126,51);
            if(active||hover==ids[i])Box(g,x,808,126,51,19,active?Green:Tile);
            ToolIcon(g,i,x+27,833,active?Ink:Green);
            Label(g,names[i],demi,active?Ink:Light,x+49,807,76,51);
        }
        if(tool=="food" && grabbed==null && !OverIncident(mouse)){
            float x=Math.Min(1580,Math.Max(20,mouse.X));
            float y=c.Surface(x);
            using(var p=new Pen(Green,1.8f)){
                g.DrawEllipse(p,x-14,y-14,28,28);g.DrawLine(p,x,y-18,x,y-43);
            }
            using(var brush=new SolidBrush(Green))g.FillEllipse(brush,x-3,y-3,6,6);
        }
        string note=tool=="food"?"Click above ground to drop a crumb":
            c.Paused?"Paused  ·  Resume in Habitat":Warning;
        if(until>Shell.AwakeSeconds)note=message;
        if(c.Emergency!=null&&c.Emergency.Room>=0&&c.Map.Room(c.Emergency.Room).Y>710)note="";
        if(!String.IsNullOrEmpty(note)){
            int width=(int)Math.Min(680,g.MeasureString(note,regular).Width+50);
            Box(g,800-width/2,737,width,42,19,Glass,true);
            Label(g,note,regular,Light,805-width/2,737,width-10,42,true);
        }
        if(tool=="env"||tool=="log"){
            Box(g,1140,108,428,674,25,Panel,true);
            Label(g,tool=="env"?"Habitat & weather":"Colony journal",title,Light,1166,126,321,42);
            Hit("dismiss",1506,124,44,44);
            Label(g,"\uE711",symbol,hover=="dismiss"?Green:Dim,1506,124,44,44,true);
            if(tool=="env")EnvironmentPanel(g);
            else Journal(g);
        }
        if(ResetPending)DrawReset(g);
        g.ResetTransform();
    }
    void DrawReset(Graphics g){
        // Only the two buttons in this panel can receive clicks.
        hits.Clear();
        using(var shade=new SolidBrush(Color.FromArgb(153,8,15,12)))g.FillRectangle(shade,0,0,1600,900);
        Box(g,514,309,572,282,27,Panel,true);
        Label(g,"\uE72C",symbol,Amber,542,332,38,43,true);
        Label(g,"Start a new colony?",title,Light,590,329,452,46);
        Label(g,"Your ants, tunnels and journal will be replaced.",demi,Light,552,387,502,29);
        Label(g,"This cannot be undone. Local weather will turn off.",regular,Dim,552,417,502,27);
        Label(g,"Your landscape, wallpaper and Eco settings will stay.",regular,Dim,552,444,502,27);
        using(var bar=new Pen(Border))g.DrawLine(bar,552,492,1048,492);
        Label(g,"Esc to cancel",small,Dim,552,512,130,48);
        Button(g,"cancelReset","Cancel",702,512,152,48,true);
        Hit("confirmReset",866,512,182,48);
        Box(g,866,512,182,48,13,hover=="confirmReset"?Amber:Color.FromArgb(93,60,42));
        Label(g,"Reset colony",demi,hover=="confirmReset"?Ink:Amber,866,512,182,48,true);
    }
    void EnvironmentPanel(Graphics g){
        var c=world;
        Small(g,"LANDSCAPE",1166,179,340);
        if(thumbs==null)thumbs=Terrain.Thumbnails();
        for(int i=0;i<3;i++){
            int x=1166+i*128;string key="biome"+i;
            Hit(key,x,210,116,94);
            Box(g,x,210,116,94,13,c.Biome==i?Green:hover==key?Color.FromArgb(70,87,74):Tile);
            var state=g.Save();
            using(var clip=Round(x+3,213,110,56,10))g.SetClip(clip);
            g.DrawImage(thumbs,new Rectangle(x+3,213,110,56),i*116,0,116,60,GraphicsUnit.Pixel);g.Restore(state);
            Label(g,Colony.Biomes[i],regular,c.Biome==i?Ink:Light,x,268,116,34,true);
        }
        Small(g,"WEATHER",1166,319,350);
        Button(g,"sim","Simulated",1166,350,181,41,!locationMode);
        Button(g,"live","Local weather",1357,350,181,41,locationMode);
        if(locationMode)Places(g);
        else{
            for(int i=0;i<7;i++)Button(g,"sky"+i,Colony.Weathers[i],1166+96*(i%4),411+i/4*48,85,39,!c.Local&&(int)c.Weather==i);
            Label(g,"Surface pace  "+(int)Math.Round(c.SurfacePace*100)+"%     ·     Saturation  "+(int)(c.Saturation*100)+"%",regular,Light,1167,524,368,26);
            Small(g,c.Rain?"Watch water follow the slope of the passages.":"The tunnels shelter workers from wind and cold.",1167,558,366);
            Small(g,c.Saturation>=.6?"Saturated soil raises the risk of flooding.":"Soil retains water between showers.",1167,578,366);
            Small(g,"Simulated weather works offline.",1167,618,366);
        }
        using(var bar=new Pen(Border))g.DrawLine(bar,1166,666,1539,666);
        Button(g,"eco",c.Eco?"Eco mode on":"Eco mode off",1166,687,180,41,c.Eco);
        Button(g,"pause",c.Paused?"Resume":"Pause",1357,687,181,41,false,c.Paused?"\uE768":"\uE769");
        Small(g,"Eco mode reduces the wallpaper frame rate.",1166,735,373);
    }
    void Places(Graphics g){
        if(consent){
            Label(g,"Use local weather until you exit?",demi,Light,1166,407,375,33);
            Small(g,"Antcol reads your Windows location once. It sends",1166,447,372);
            Small(g,"coordinates rounded to two decimals to Open-Meteo",1166,469,372);
            Small(g,"about every 15 minutes, even in the tray or on pause.",1166,491,372);
            Small(g,"Choose Simulated or Exit Antcol to stop updates.",1166,520,372);
            Small(g,"Antcol keeps your location in memory only.",1166,542,372);
            Button(g,"locate","Use this session",1166,587,180,40,true);
            Button(g,"cancel","Cancel",1357,587,181,40);
            return;
        }
        Small(g,"Search sends your text to Open-Meteo.",1166,403,375);
        Box(g,1166,434,245,42,11,Tile,true);
        Button(g,"search","Search",1421,434,117,42,true);
        if(options.Length>0){
            for(int i=0;i<options.Length;i++)Button(g,"pick"+i,options[i].Label,1166,484+i*37,372,33);
        }else{
            Button(g,"stockholm","Stockholm",1166,488,162,39);
            Button(g,"position","My location",1338,488,200,39,false,"\uE707");
            var c=world;
            string time=c.Updated==0?"":new DateTime(c.Updated,DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH:mm");
            string label=RequestPending?"Searching …":lookup!=""?lookup:weather.Busy?"Updating weather …":
                c.Local?(c.Stale?"Outdated  ·  ":"")+c.Place+"  ·  "+time:"Search for a town or use your location.";
            Label(g,label,regular,Light,1166,539,376,25);
            if(c.Local&&weather.Notice!="")Small(g,weather.Notice,1166,570,377);
        }
        Small(g,"Pick a place to share coordinates with Open-Meteo",1166,596,375);
        Small(g,"every ~15 min. Simulated or Exit Antcol stops this.",1166,616,375);
        Label(g,"Weather by Open-Meteo  ↗    ·    Places by GeoNames",small,Green,1166,636,375,25);
        Hit("source",1166,636,167,25);
    }
    void Journal(Graphics g){
        var c=world;
        Label(g,"Day "+c.Day+"   ·   "+c.Workers.Count+" / "+c.Capacity+" ants   ·   "+c.Soldiers+" soldiers",demi,Green,1166,178,368,32);
        Small(g,c.Emergency!=null?c.Emergency.Risk.Work:c.Building>=0?"Building  ·  "+Colony.Fix[c.Building]:
              c.Cold>.55?"Winter rest in the lower chambers":c.Hungry>0?"Workers are searching for food":c.Rooms==Nest.Count?"Maintaining the nest":
              "Digging a new chamber  ·  "+(int)(c.Dig*100)+" %",1166,215,377);
        Small(g,c.BroodStock[c.Brood]+" in nursery   ·   Brood "+(int)(c.Incubation*100)+"%   ·   "+c.PreyTaken+" prey taken",1166,235,377);
        Small(g,"Extra food  "+(int)Math.Ceiling(c.NurseryHours)+" h   ·   Soil moisture  "+(int)(100*c.Wet)+"%",1166,253,377);
        Small(g,"Surface pace  "+(int)Math.Round(c.SurfacePace*100)+"%   ·   Saturation  "+(int)(c.Saturation*100)+"%",1166,273,377);
        using(var line=new Pen(Border))g.DrawLine(line,1166,302,1539,302);
        for(int i=0;i<5&&i+journal<c.History.Count;i++){
            string[] item=c.History[i+journal].Split('|');
            int y=312+i*79;Small(g,item[0],1166,y,365);
            using(var b=new SolidBrush(Light))g.DrawString(item[1],regular,b,new RectangleF(1163,y+22,376,48));
        }
        if(journal>0)Button(g,"newer","Newer",1166,718,121,38);
        if(journal+5<c.History.Count)Button(g,"older","Older",1416,718,121,38);
    }
    internal void SetTool(string id){ResetPending=false;hits.Clear();ResetPlaces();tool=id;locationMode=world.Local;InputState();}
    string Target(PointF p){
        foreach(var pair in hits)if(pair.Value.Contains(p))return pair.Key;
        return "";
    }
    PointF Here(MouseEventArgs e){return new PointF(e.X*1600f/ClientSize.Width,e.Y*900f/ClientSize.Height);}
    protected override void OnMouseMove(MouseEventArgs e){
        mouse=Here(e);hover=Target(mouse);
        Cursor=grabbed!=null?Cursors.SizeAll:hover!=""||(!ResetPending&&OverIncident(mouse))?Cursors.Hand:tool=="food"?Cursors.Cross:Cursors.Default;
        if(grabbed!=null)Invalidate();
        base.OnMouseMove(e);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Button==MouseButtons.Right){CancelGesture();Choose("dismiss",0,0);return;}
        if(e.Button!=MouseButtons.Left)return;
        var p=Here(e);
        string target=Target(p);
        if(target=="" && !ResetPending && BeginGesture(p))return;
        Choose(target,p.X,p.Y);
    }
    internal void Choose(string id,float x,float y){
        var c=world;
        until=0;
        if(ResetPending){
            if(id=="confirmReset"){
                var fresh=ResetColony==null?null:ResetColony();
                if(fresh==null)Info("Reset failed. Your current colony is still here.");
                else{
                    world=fresh;journal=0;locationMode=false;
                    Info(Warning!=""?Warning:"New colony started. Choose Feed and click in the grass.");
                }
            }
            ResetPending=false;hover="";hits.Clear();InputState();Invalidate();
            return;
        }
        if(id=="confirmReset"||id=="cancelReset")return;
        if(id=="reset"){
            CancelGesture();SetTool("");ResetPending=true;hover="";Invalidate();return;
        }
        if(id=="close"){LeaveView();return;}
        if(id=="exit"){if(ExitAntcol!=null)ExitAntcol();return;}
        if(id!="search"&&id!="locate"&&id!="source")CancelLookup();
        switch(id){
            case "envTop":case "env":case "food":case "log":
                if(id=="envTop")id="env";
                ResetPlaces();tool=tool==id?"":id;journal=0;locationMode=c.Local;break;
            case "dismiss":tool="";break;
            case "wallpaper":
                if(ToggleWallpaper!=null)ToggleWallpaper();
                Info(c.WallpaperDisabled?"Wallpaper off. The colony keeps running.":
                    WallpaperReady?"Press Esc, then Win + D to see your wallpaper.":"Waiting for the Windows desktop. Retrying automatically.");
                break;
            case "eco":c.Eco=!c.Eco;break;
            case "pause":c.Paused=!c.Paused;break;
            case "hour":
                CancelGesture();
                int before=c.Pellets,food=c.Delivered,rooms=c.Rooms;
                int workers=c.Workers.Count;
                c.AdvanceHour();
                journal=0;
                Info("+1 hour  ·  "+(c.Workers.Count-workers).ToString("+0;-0;0")+" ants  ·  "+(c.Pellets-before)+" soil loads  ·  "+(c.Delivered-food)+" food delivered  ·  "+(c.Rooms-rooms)+" rooms added");
                break;
            case "live":locationMode=true;consent=false;break;
            case "sim":
                ResetPlaces();locationMode=false;
                if(c.Local)weather.Offline(c,c.Weather);
                break;
            case "stockholm":if(CanSearch)SelectPlace(new Place{name="Stockholm",latitude=59.33,longitude=18.07});break;
            case "position":if(CanSearch)consent=true;break;
            case "cancel":consent=false;break;
            case "locate":Locate();break;
            case "search":FindPlace();break;
            case "source":
                try{System.Diagnostics.Process.Start("https://open-meteo.com/");}catch(Exception){Info("open-meteo.com");}
                break;
            case "newer":journal=Math.Max(0,journal-5);break;
            case "older":journal+=5;break;
            case "":
                if(tool=="food"){
                    if(y>96&&y<364){
                        if(c.Drop((int)x,true))Info("Crumb placed. Follow the workers home.");
                        else Info("The surface is full of food right now.");
                    }else Info("Click in the landscape above the tunnels.");
                }else if(x<1140||y<108||y>782)tool="";
                break;
            default:
                int i=id[id.Length-1]-'0';
                if(id.StartsWith("biome"))c.Biome=i;
                if(id.StartsWith("sky"))weather.Offline(c,(Sky)i);
                if(id.StartsWith("pick")&&CanSearch&&i<options.Length)SelectPlace(options[i]);
                break;
        }
        InputState();Invalidate();
        if(Changed!=null)Changed();
    }
    bool CanSearch {get{return tool=="env"&&locationMode&&!consent;}}
    internal void CancelLookup(){
        lookup="";
        var old=lookupRequest;lookupRequest=null;
        if(old!=null){old.Cancel();old.Dispose();}
    }
    void ResetPlaces(){
        CancelLookup();consent=false;options=new Place[0];query.Clear();
    }
    void FinishLookup(CancellationToken cancel){
        if(cancel.IsCancellationRequested)return;
        lookupRequest.Dispose();lookupRequest=null;
    }
    void SelectPlace(Place p){
        query.Clear();options=new Place[0];lookup="";weather.Use(world,p);
    }
    async void FindPlace(){
        if(!CanSearch)return;
        CancelLookup();options=new Place[0];
        if(query.Text.Trim().Length<2){lookup="Enter at least two letters.";return;}
        var cancel=(lookupRequest=new CancellationTokenSource()).Token;
        try{
            var results=await weather.Search(query.Text,cancel);
            if(cancel.IsCancellationRequested)return;
            options=results;lookup=results.Length==0?"No matches. Try another location.":"";
        }catch(Exception){if(!cancel.IsCancellationRequested)lookup="Search failed. Try again.";}
        finally{FinishLookup(cancel);}
    }
    async void Locate(){
        if(tool!="env"||!locationMode||!consent)return;
        consent=false;CancelLookup();
        var cancel=(lookupRequest=new CancellationTokenSource()).Token;
        try{
            Place result=await weather.Locate(cancel);
            if(!cancel.IsCancellationRequested){SelectPlace(result);if(Changed!=null)Changed();}
        }catch(Exception){if(!cancel.IsCancellationRequested)lookup="Location unavailable. Search for a town.";}
        finally{FinishLookup(cancel);}
    }
}
}
