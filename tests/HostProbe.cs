using System;
using System.Drawing;
using System.Windows.Forms;
using Windows.Devices.Geolocation;
namespace Antcol {
static class HostProbe {
 [STAThread] static int Main(){
    Application.EnableVisualStyles();
    Console.WriteLine("Location contract: "+typeof(Geolocator).Name);
    using(var wall=new DesktopSurface())using(var scene=Image.FromFile(@"assets\meadow.png")){
        bool covered=Shell.IsCovered(Screen.PrimaryScreen.WorkingArea);
        IntPtr fg=Shell.GetForegroundWindow();
        wall.Draw=g=>g.DrawImage(scene,wall.Area);
        bool ok=wall.Attach();
        for(int i=0;i<24;i++){Application.DoEvents();if(i%5==0)wall.Refresh(); System.Threading.Thread.Sleep(35);}
        Console.WriteLine("ok={0} status={1} icons={2} previous={3} paints={4} visible={5} foregroundUnchanged={6} covered={7}",
           ok,wall.Status,wall.Icons,Shell.GetWindow(wall.Handle,3),wall.Paints,wall.Attached,fg==Shell.GetForegroundWindow(),covered);
        return (ok&&wall.Paints>0&&wall.Attached)?0:1;
    }
 }
}
}
