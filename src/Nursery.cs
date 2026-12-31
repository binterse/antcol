using System;

namespace Antcol {
public partial class Colony {
    public int[] BroodStock;
    public int EggsMoved;
    public double LayClock;
    internal int Soldiers {
        get {int n=0;foreach(var w in Workers)if(w.Soldier)n++;return n;}
    }

    internal void PrepareNursery(){
        // Existing colonies have no caste or egg inventory. Never interrupt
        // a delivery or take a stranded ant away from an active rescue.
        if(BroodStock==null){
            BroodStock=new int[Nest.Count];
            BroodStock[3]=5;
            BroodStock[Brood]=7;
            int needed=Workers.Count/10;
            for(int i=Workers.Count-1;i>=0 && needed>0;i--){
                var w=Workers[i];
                if(w.Load!=0||w.Stranded||w.Seek!=0||w.Nurse||w.Goal==Rooms)continue;
                w.Soldier=true;needed--;
            }
        }
        foreach(var m in Meals){
            m.Claims=0;
            foreach(var w in Workers)if(w.Seek==m.Id)m.Claims++;
        }
    }

    bool MoveEgg(Worker w){
        if(w.Route<0||w.Route==Brood||BroodStock[w.Route]==0)return false;
        BroodStock[w.Route]--;
        w.Load=3;w.Goal=Brood;w.Wait=.6;
        return true;
    }
    bool NurseTask(Worker w){
        if(MoveEgg(w))return true;
        // Move vulnerable young before returning for freshly laid eggs.
        int safe=Brood;
        for(int i=1;i<=6;i++){
            if(i!=3 && i!=safe && BroodStock[i]>0){w.Goal=i;return true;}
        }
        if(BroodStock[3]>0){w.Goal=3;return true;}
        if(w.Route!=safe&&Rand()<.35){w.Goal=safe;return true;}
        return false;
    }
    void RaiseBrood(double effort){
        int count=Workers.Count,capacity=Capacity;
        if(count>=capacity)return;
        int safe=Brood;
        double nutrition=Unit(NurseryHours/12);
        if(BroodStock[3]+BroodStock[safe]<Math.Min(30,8+Rooms)){
            LayClock+=effort*(1+nutrition);
            if(LayClock>=330){BroodStock[3]++;LayClock-=330;}
        }
        if(BroodStock[safe]<=0)return;
        double space=Math.Min(1,4.0*(1-(double)count/capacity));
        Incubation+=effort/2100*(Mild?1.15:1)*(1+1.6*nutrition)*Math.Max(.35*nutrition,space);
        if(Incubation>=1){
            BroodStock[safe]--;Hatch();
            Food-=.4;Incubation-=1;
        }
    }
}
}
