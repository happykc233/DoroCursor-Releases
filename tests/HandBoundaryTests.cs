using static DoroCursor.WindowQA;
namespace DoroCursor;

internal static partial class HandTests
{
    static void Boundaries(string folder,Target target,DesktopOutput output)
    {
        using var log=new StreamWriter(Path.Combine(folder,"boundaries.txt"));
        var session=new DesktopSession(output,20);
        var bounds=new Rectangle(0,0,760,500);
        void Step(double time,string kind,int x,bool left=false,bool right=false)
        {
            session.Update(()=>session.Sample(Shape(kind,new(x,235)),bounds,time,left,right,false,false,new()));
        }
        void NoClick()=>Check(session.Motion.Click.Hits==0&&session.Motion.Click.Misses==0&&
            !session.Motion.Click.Holding&&!session.Motion.Attached,"Delayed bite");
        Step(0,"Arrow",340);
        session.Command(DesktopTray.Pause,false);
        Step(.05,"Hand",340,true);
        session.Command(DesktopTray.Pause,true);
        Step(.1,"Arrow",340,true);
        Step(.15,"Arrow",340);
        NoClick();
        log.WriteLine("Press during pause, resume while held, release: no synthetic bite.");
        session.Sample(Shape("Hand",new(340,235)),bounds,.16,true,false,false,true,new());
        session.Command(DesktopTray.Pause,true);
        session.Command(DesktopTray.Pause,false);
        Step(.18,"Hand",340);
        Check(session.Current.Kind==PointerKind.Hand && output.PetVisible,"Stale settings drag after pause");
        log.WriteLine("Release settings drag during pause: 3D finger visible on first frame.");
        Step(.19,"Arrow",340);
        Step(.2,"Arrow",340,true);
        Step(.25,"Arrow",356,true);
        for(int i=1;i<=24;i++)Step(.25+i/120d,"Arrow",356,true);
        Check(session.Motion.Attached&&output.FruitVisible,"Grip setup");
        var held=session.Model;
        Step(.46,"Hand",380,true);
        Check(output.FruitVisible&&target.Changed&&output.PetVisible&&session.Motion.Attached &&
            session.Scene==null && System.Numerics.Vector2.Distance(session.Model.Doro,held.Doro)<=26,
            "Drop layer or discontinuity at hand entry");
        Step(.47,"Text",406,true);
        Step(.48,"Hand",450);
        Check(session.Current.Yaw==0 && session.Current.SpeedH==0,"Special re-entry");
        Step(.50,"Arrow",450);
        NoClick();
        log.WriteLine("Layered grip to 3D finger: held drag continues within pointer travel, no duplicate fruit. Text interrupts, fresh hand yaw and speed.");
        session.Stop();
        Step(1,"Hand",430);
        for(int i=1;i<=5;i++)
        {
            Step(1+i*.1,"Hand",430,true);
            Step(1.04+i*.1,"Hand",430);
        }
        Step(1.6,"Hand",430,true,true);
        Step(1.61,"Arrow",430,true);
        Step(1.66,"Arrow",430);
        NoClick();
        Check(session.Motion.TapCount==0&&!session.Motion.Orbiting,"Cross-mode inputs");
        log.WriteLine("Five hand clicks and held chord to orange: no orange click, orbit or sleep tap.");
        session.Stop();
        Step(2,"Arrow",430);
        Step(93,"Arrow",430);
        Check(session.Model.Pose.Sleep.Act==SleepAct.Asleep,"Sleep setup");
        Step(93.01,"Hand",430,true);
        Step(93.2,"Hand",430);
        Check(session.Model.Pose.Sleep.Act==SleepAct.Asleep&&session.Motion.TapCount==0,"Hand click became sleep tap");
        Step(93.25,"Hand",430,true);
        Step(93.30,"Arrow",430,true);
        Step(93.35,"Arrow",430);
        Check(session.Motion.TapCount==0,"Crossed press counted as sleep tap");
        Step(93.40,"Hand",430);
        Step(93.45,"Arrow",430,true);
        Step(93.50,"Arrow",430);
        Check(session.Motion.TapCount==1,"Fresh sleep tap lost");
        NoClick();
        log.WriteLine("Already asleep, hand click and crossing release: no tap. Next full orange click registered.");
        session.Stop();
        Step(94,"Arrow",320);
        Step(94.1,"Arrow",320,true);
        Step(94.15,"Arrow",320);
        Check(session.Motion.Click.Hits==1,"Fresh orange click");
        log.WriteLine("New orange press and release after reset: one hit.");
        session.Stop();
        Console.WriteLine("PASS hand/arrow interruption boundaries");
    }
}
