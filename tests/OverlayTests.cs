using static DoroCursor.WindowQA;

namespace DoroCursor;

internal static partial class HandTests
{
    // Force a platform where neither the ordinary layer nor the native cursor
    // can be used. Normal panels never take this last-resort recovery path.
    internal static int Overlay(string folder)=>InstanceTests.OnPrivateDesktop((_,_)=>
    {
        using var renderer=new Renderer();
        using var window=new Target();
        using var pet=new DesktopLayer("Overlay.Tests.Pet");
        using var fruit=new DesktopLayer("Overlay.Tests.Fruit");
        var session=new DesktopSession(new(renderer,window.Cursor,pet,fruit),20);
        using var log=new StreamWriter(Path.Combine(folder,"overlay.csv"));
        log.WriteLine("case,ms,shape,x,y,covered,left,right,other,paused,kind,pet,fruit,changed,armed,handSeconds,speedH,cue,hits,misses");
        var screen=new Rectangle(0,0,760,500);
        var prefs=new CursorPreferences();
        var p=new Point(340,235);
        int ms=0;
        void Step(string label,int elapsed,string shape,PointerKind? expected,bool overlay=false,
            bool left=false,bool right=false,bool other=false)
        {
            ms+=elapsed;
            session.Update(()=>session.Sample(Shape(shape,p),screen,ms/1000d,left,right,other,false,prefs,overlay:overlay));
            var f=session.Current;
            var click=session.Motion.Click;
            log.WriteLine(FormattableString.Invariant($"{label},{ms},{shape},{p.X},{p.Y},{overlay},{left},{right},{other},{session.State.Paused},{f.Kind},{pet.Visible},{fruit.Visible},{window.Changed},{window.Armed},{f.HandSeconds:F3},{f.SpeedH:F3},{session.Scene?.Cue},{click.Hits},{click.Misses}"));
            Check(expected.HasValue ? f.Kind==expected.Value : f.Kind is PointerKind.Overlay or PointerKind.Arrow,
                $"{label}: expected {expected}, got {f.Kind}");
            if(f.Kind is PointerKind.Hand or PointerKind.Arrow)
            {
                Check(fruit.Visible && pet.Visible==(session.Scene is not {Hanging:>=.75f}) && window.Changed && window.Armed && f.Input.Visible,label+" missing active cursor");
                Check(f.Tip==new System.Numerics.Vector2(p.X,p.Y),label+" shifted hotspot");
            }
            else
            {
                Check(!window.Changed && !window.Armed && !pet.Visible && !fruit.Visible,label+" leaked cursor or layer");
                Check(!f.Input.Visible && session.Scene==null && f.Wrist==null,label+" retained hand scene");
            }
            Check(click.Hits==0 && click.Misses==0 && !click.Holding,label+" inherited click");
        }
        void FreshHand()
        {
            var f=session.Current;
            Check(f.Kind==PointerKind.Hand && f.Wrist!=null && f.HandSeconds==0 && f.SpeedH==0 &&
                !f.Continuous && fruit.Visible && session.Scene?.Cue==Cue.Brake,"Stale hand on return");
        }
        const PointerKind covered=PointerKind.Overlay;
        Step("hand",0,"Hand",PointerKind.Hand);
        Check(fruit.Visible && !session.MoveOnly(Shape("Hand",p),false,overlay:true),"Same hand bypassed overlay");
        window.FailRestore=true;
        try
        {
            session.Sample(Shape("Hand",p),screen,0,false,false,false,false,prefs,overlay:true);
            throw new InvalidOperationException("Missing restore failure");
        }
        catch(System.ComponentModel.Win32Exception)
        {
            Check(window.Armed && window.Changed && !pet.Visible && !fruit.Visible,"Failed overlay return lost protection");
        }
        finally { window.FailRestore=false; }
        Step("same-hand",1,"Hand",covered,true);
        Step("brief-clear",1,"Hand",covered);
        Step("clear-99ms",98,"Hand",covered);
        Step("covered-again",5,"Hand",covered,true);
        Step("fresh-delay",1,"Hand",covered);
        Step("restart-99ms",98,"Hand",covered);
        Step("clear",250,"Hand",PointerKind.Hand);
        FreshHand();

        // A caught hand shares the pet surface. The independent hand surface is gone.
        for(int i=0;i<240 && session.Scene is not {Cue:Cue.Hold,Hanging:>=.999f};i++)
            Step("approach",100,"Hand",PointerKind.Hand);
        Check(session.Scene is {Cue:Cue.Hold,Hanging:>=.999f} && !pet.Visible && fruit.Visible,"Shared grip setup");
        Check(!session.MoveOnly(Shape("Hand",p),false,overlay:true),"Combined layer bypassed overlay");
        Step("covered-grip",1,"Hand",covered,true);
        Step("still-covered",6000,"Arrow",covered,true);
        Step("covered-link",20,"Hand",covered,true);
        Step("leave-grip",1,"Hand",covered);
        p=new(585,300);
        Step("restart-hand",300,"Hand",PointerKind.Hand);
        FreshHand();
        Step("arrow",20,"Arrow",PointerKind.Arrow);
        Check(!session.MoveOnly(Shape("Arrow",p),false,overlay:true),"Same arrow bypassed overlay");
        Step("same-arrow",1,"Arrow",covered,true);

        // Each button alone must prevent reinstallation even after the delay.
        foreach(string button in new[]{"left","right","other"})
        {
            bool left=button=="left",right=button=="right",other=button=="other";
            Step(button+"-press",20,"Hand",covered,true,left,right,other);
            Step(button+"-leave",1,"Arrow",covered,false,left,right,other);
            p=new(p.X-70,p.Y-30);
            Step(button+"-held",500,"Arrow",covered,false,left,right,other);
            // A release may itself be the first clear sample or finish the hold-off.
            Step(button+"-release",1,"Arrow",null);
            Step(button+"-clear",300,"Arrow",PointerKind.Arrow);
            Check(!session.Motion.Dragging && !session.Motion.Attached,"Inherited "+button+" drag");
        }
        Step("before-text",5,"Arrow",covered,true);
        Step("leave-to-text",1,"Arrow",covered);
        Step("text",300,"Text",PointerKind.Text);
        Step("hand-after-text",20,"Hand",PointerKind.Hand);
        FreshHand();
        Step("before-pause",5,"Hand",covered,true);
        session.Command(DesktopTray.Pause,false);
        session.Command(DesktopTray.Lock,false);
        session.Command(DesktopTray.Unlock,false);
        Step("closed-while-paused",2000,"Hand",PointerKind.Unknown);
        Check(session.State.Paused && !session.State.Active,"Unlock or panel closure resumed manual pause");
        session.Command(DesktopTray.Pause,false);
        Step("resume-under-cover",5,"Hand",covered,true);
        Step("last-clear",1,"Hand",covered);
        Step("resumed",300,"Hand",PointerKind.Hand);
        FreshHand();
        session.Command(DesktopTray.Quit,false);
        Step("quit",20,"Hand",PointerKind.Unknown);
        Check(!session.State.Active,"Quit left overlay polling active");
    });
}
