using System;
using System.IO;
using System.Runtime.Serialization.Json;

namespace Antcol {
internal sealed class Storage {
    readonly string file;
    bool backupOnly;
    internal string Status="";
    internal Storage(string directory){
        Directory.CreateDirectory(directory);
        file=Path.Combine(directory,"colony.json");
    }
    internal static Colony Read(string path){
        using(var stream=File.OpenRead(path)){
            if(stream.Length>1024*1024)throw new InvalidDataException();
            var c=(Colony)new DataContractJsonSerializer(typeof(Colony)).ReadObject(stream);
            if(c==null||c.Version!=1||c.Rooms<5||c.Rooms>Nest.Count||c.Workers.Count>Colony.Limit||
               c.PendingRisk<0||c.PendingRisk>Colony.Risks.Length||c.PendingRisk!=0&&c.Emergency!=null||
               !(c.WarningSeconds>=0&&c.WarningSeconds<=3&&c.NurseryHours>=0&&c.NurseryHours<=36)||
               c.Biome<0||c.Biome>2||(int)c.Weather<0||(int)c.Weather>6||c.Seed==0||
               c.History.Count>48||c.Meals.Count>13||c.Protection.Length!=6||c.ProtectedRoom.Length!=6||
               c.BroodStock!=null&&c.BroodStock.Length!=Nest.Count||
               c.Building>=6||c.Remember>=Colony.Risks.Length||c.Emergency!=null&&
               (c.Emergency.Kind<0||c.Emergency.Kind>=Colony.Risks.Length||c.Emergency.Room>=c.Rooms)||
               !(c.WestBank>=0&&c.WestBank<=17&&c.EastBank>=0&&c.EastBank<=17)||
               !(c.Saturation>=0&&c.Saturation<=1&&c.Puddle>=0&&c.Puddle<=1&&c.RainPower>=0&&c.RainPower<=1&&
                 c.Inflow>=0&&c.Inflow<=1&&c.Front>=0&&c.Front<=3000)||
               !(c.Dig>=0&&c.Dig<=1)||!(c.Time>=0)||!(c.Food>=0&&c.Food<=120))throw new InvalidDataException();
            foreach(var a in c.Workers)if(a==null||a.Route< -1||a.Goal< -1||a.Route>c.Tip||a.Goal>c.Tip||
                !(a.D>=0&&a.D<3000)||a.TargetX<0||a.TargetX>1600||a.Post<0||a.Post>Colony.FrontSize)throw new InvalidDataException();
            foreach(var e in c.History)if(e==null||!e.Contains("|"))throw new InvalidDataException();
            foreach(var m in c.Meals)if(m==null||m.Units<=0||m.X<0||m.X>1600||m.Chamber<0||m.Chamber>c.Rooms)throw new InvalidDataException();
            c.PrepareMap();
            c.PrepareNursery();
            // Old saves can still have up to 72 hours left on the former timer.
            c.Quiet=Math.Min(c.Quiet,Colony.Cooldown);
            return c;
        }
    }
    internal Colony Load(){
        foreach(string path in new[]{file,file+".bak"}){
            if(!File.Exists(path))continue;
            try{
                Colony c=Read(path);
                if(path!=file){backupOnly=true;c.Log("Colony restored from backup.");}
                return c;
            }catch(Exception){backupOnly=true;}
        }
        if(backupOnly){
            // Preserve unreadable originals before creating a fresh save.
            string suffix=".recovery-"+DateTime.UtcNow.Ticks;
            foreach(string path in new[]{file,file+".bak"})if(File.Exists(path))File.Copy(path,path+suffix);
            Status="Unable to load the colony. Original files preserved.";
        }
        return Colony.Create((uint)Guid.NewGuid().GetHashCode());
    }
    internal bool Save(Colony c,bool reset=false){
        try{
            using(var fs=new FileStream(file+".tmp",FileMode.Create,FileAccess.Write,FileShare.None)){
                new DataContractJsonSerializer(typeof(Colony)).WriteObject(fs,c);
                fs.Flush(true);
            }
            if(File.Exists(file))File.Replace(file+".tmp",file,reset||backupOnly?null:file+".bak",true);
            else File.Move(file+".tmp",file);
        }catch(Exception){Status="Could not save your colony. Check free disk space.";return false;}
        backupOnly=false;Status="";
        // The new primary is committed. Never rotate the discarded colony
        // into recovery or bring it back if the new save becomes unreadable.
        if(reset){
            try{File.Delete(file+".bak");}
            catch(IOException){Status="New colony saved. Old recovery file is in use.";}
            catch(UnauthorizedAccessException){Status="New colony saved. Old recovery file is protected.";}
        }
        return true;
    }
}
}
