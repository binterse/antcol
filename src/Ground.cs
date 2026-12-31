using System;

namespace Antcol {
public partial class Colony {
    // Surface runoff takes seconds. A wet chamber drains over minutes, while
    // saturation retains a history of showers over hours of active colony time.
    public double RainPower,Inflow,Front,Puddle,Saturation;
    public bool SeepUsed;
    double surfaceSpeed,shaftSpeed,deepSpeed;
    float floodLine;
    internal double RainRate {get{return Weather==Sky.Storm?1:Weather!=Sky.Rain?0:RainPower>0?RainPower:.46;}}
    internal double SurfacePace {
        get {
            double temperature=1-.76*Unit((21-Temperature)/21.0)-.58*Unit((Temperature-27)/10.0);
            double wind=1-.42*Unit((Wind-3)/14);
            double footing=1-.52*RainRate-.24*Snow-.15*Saturation;
            return Math.Max(.11,temperature*wind*footing);
        }
    }
    internal double Pool(int room){
        double level=room==Map.Drain(Rooms)?Puddle*.38:0;
        float depth=Map.Room(room).Y,low=Map.Room(Map.Deepest(Rooms)).Y;
        if(depth>=low-48){
            double groundwater=.32*Unit((Saturation-.43)/.57);
            level=Math.Max(level,Math.Max(Water,groundwater)*(1-(low-depth)/85));
        }
        return level;
    }
    void UpdateGround(double dt){
        double melt=Temperature>2?Snow*.32:0;
        double runoff=(Stale?0:RainRate)+melt;
        double bank=1-.028*Math.Min(WestBank,EastBank);
        double barrier=Protection[(int)Zone.Flood];
        double input=Unit(runoff*bank*(1-.74*barrier)*(Blocked?.43:1));
        Inflow+=(input-Inflow)*(1-Math.Exp(-dt/(input>Inflow?.72:7)));
        int drain=Map.Drain(Rooms);
        int distance=Nest.Exit.Length-1+Map.Paths[drain].Length-1;
        if(Inflow>.01)Front=Math.Min(distance,Front+dt*(37+77*Inflow));
        else {if(input==0)Inflow=0;Front=0;}
        double inflowAtFloor=Front>=distance?Inflow:0;
        double drainage=Biome==2?1.65:Biome==1?.86:1;
        Puddle+=(inflowAtFloor-Puddle)*(1-Math.Exp(-dt/(inflowAtFloor>Puddle?18:135/drainage)));
        if(inflowAtFloor==0&&Puddle<.001)Puddle=0;
        double absorption=Unit(runoff)*(.55+.45*bank)*(1-.48*barrier);
        double drying=drainage*(Weather==Sky.Heat?2.3:Rain&&!Stale?.27:1);
        double previous=Saturation;
        Saturation=Unit(Saturation+dt*(absorption/4400-drying/16800));
        if(Saturation<.22)SeepUsed=false;
        if(previous<.6&&Saturation>=.6)Log("The ground is saturated. Water is rising in the lowest chambers.");
        if(previous>=.22&&Saturation<.22)Log("The lower soil has drained.");

        // Compute weather factors once per simulation tick. Deeper passages
        // buffer wind and temperature, but standing water slows traffic there.
        surfaceSpeed=SurfacePace;
        shaftSpeed=1-.62*(1-surfaceSpeed)-.16*Inflow;
        deepSpeed=(1-.31*(1-surfaceSpeed))*(1-.56*Cold)*(1-.30*Saturation);
        floodLine=Map.Room(Map.Deepest(Rooms)).Y-48;
    }
    double Pace(Worker a){
        if(a.Route<0){
            int shaft=(a.Exit==0?Nest.Exit.Length:Nest.Spare.Length)-1;
            return (a.D>=shaft?surfaceSpeed:shaftSpeed)*(Blocked?.48:1);
        }
        if(deepSpeed==1&&shaftSpeed==1&&Water==0&&Puddle==0)return 1;
        var path=Map.Paths[a.Route];
        float y=path[Math.Min(path.Length-1,(int)a.D)].Y;
        double speed=shaftSpeed+(deepSpeed-shaftSpeed)*Unit((y-Nest.HubY)/245);
        if(y>=floodLine)speed*=1-.68*Unit(Water+.38*Saturation);
        if(Puddle>.01&&a.Route==Map.Drain(Rooms)&&a.D>path.Length-48)speed*=1-.36*Puddle;
        return Math.Max(.09,speed);
    }
}
}
