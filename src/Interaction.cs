using System;
using System.Drawing;
using System.Windows.Forms;

namespace Antcol {
public partial class Colony {
    internal bool Intervene(Incident target,bool drag){
        if(target==null||target!=Emergency||target.Helped)return false;
        if(target.Fighting){
            if(drag)target.DrivenOff=true;
            else{
                if(target.Flinch>0)return false;
                target.Health=Math.Max(0,target.Health-target.Strength*.26);
                target.Flinch=.32;
                if(target.Fighting)return true;
            }
        }else{
            if((target.Movable&&!drag)||!ClearObstacle())return false;
            if(!drag)return true;
            foreach(var w in Workers)w.Stranded=false;
        }
        // End in the same transaction as the gesture, even while paused.
        // EndFight owns the only path that creates a prey portion pile.
        target.Remaining=0;
        Hazards(0);
        return true;
    }
}

internal sealed partial class Overlay {
    Incident grabbed;
    PointF anchor;
    static readonly Color Amber=Color.FromArgb(255,201,121);
    PointF DragOffset {
        get {
            if(grabbed==null||grabbed!=world.Emergency||!grabbed.Movable)return PointF.Empty;
            return new PointF(mouse.X-anchor.X,mouse.Y-anchor.Y);
        }
    }
    bool PanelAt(PointF p){
        return (tool=="env"||tool=="log")&&new RectangleF(1140,108,428,674).Contains(p);
    }
    bool OverIncident(PointF p){
        var e=world.Emergency;
        if(e==null||e.Helped||PanelAt(p))return false;
        PointF at=e.Site(world);
        float width=e.Kind==25?56:e.Kind==15?69:e.Kind==3?36:32;
        return Math.Abs(at.X-p.X)<=width && p.Y>=at.Y-(e.Kind==9?36:24)&&p.Y<=at.Y+19;
    }
    bool BeginGesture(PointF p){
        var e=world.Emergency;
        if(e==null||PanelAt(p))return false;
        if(OverIncident(p)){
            grabbed=e;mouse=anchor=p;Capture=true;Invalidate();return true;
        }
        foreach(var w in world.Workers){
            if(!w.Stranded)continue;
            var q=world.Position(w,w.D);
            if(Math.Abs(q.X-p.X)>10||Math.Abs(q.Y-p.Y)>10)continue;
            w.Stranded=false;e.Freed++;
            if(Changed!=null)Changed();
            Invalidate();return true;
        }
        return false;
    }
    void CancelGesture(){
        if(grabbed==null)return;
        grabbed=null;Capture=false;Invalidate();
    }
    protected override void OnMouseCaptureChanged(EventArgs e){
        if(!Capture)grabbed=null;
        base.OnMouseCaptureChanged(e);
    }
    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);
        if(e.Button!=MouseButtons.Left||grabbed==null)return;
        var target=grabbed;
        mouse=Here(e);
        var offset=DragOffset;
        double d=offset.X*offset.X+offset.Y*offset.Y;
        CancelGesture();
        if(target!=world.Emergency)return;
        if(d>64 && d<42*42)return;
        if(world.Intervene(target,d>=42*42)&&Changed!=null)Changed();
    }
    void IncidentStatus(Graphics g){
        var e=world.Emergency;
        if(e==null && world.PendingRisk==0)return;
        string title,detail;
        if(e==null){
            title=Colony.Risks[world.PendingRisk-1].Name;
            detail=world.Paused?"Paused  ·  Resume in Habitat":"Starts in "+(int)Math.Ceiling(world.WarningSeconds)+" s";
        }else{
            title=e.Risk.Name;
            detail=e.Helped?"Rescue underway":e.Fighting?
                e.Contacts+" fighting  ·  Click to strike or drag away":
                e.Trapped(world.Workers)+" trapped  ·  "+(e.Movable?"Drag the obstacle away":"Click the affected area");
            if(!e.Helped){
                PointF p=e.Site(world),d=DragOffset;
                bool over=OverIncident(mouse)||grabbed==e;
                using(var pen=new Pen(Color.FromArgb(over?238:145,Amber),over?2f:1.5f)){
                    float r=e.Kind==25?65:29;
                    g.DrawArc(pen,p.X+d.X-r,p.Y+d.Y-27,r*2,42,155,48);
                    g.DrawArc(pen,p.X+d.X-r,p.Y+d.Y-27,r*2,42,-25,48);
                    if(d!=PointF.Empty)g.DrawLine(pen,p.X,p.Y,p.X+d.X,p.Y+d.Y);
                }
            }
        }
        Box(g,744,28,416,62,24,Glass,true);
        Label(g,title,demi,Amber,764,34,376,24);
        Small(g,detail,764,55,376);
        if(e!=null&&e.Fighting){
            using(var pen=new Pen(Amber,2))g.DrawLine(pen,764,82,764+370*(float)(e.Health/e.Strength),82);
        }
    }
}
}
