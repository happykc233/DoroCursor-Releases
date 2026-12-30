using System.Numerics;
using System.Text;
using static DoroCursor.WindowQA;

namespace DoroCursor;

// Replay only the settings / desktop boundary. No hooks, cursor changes or OS input.
internal static class WindowQAInput
{
    internal static void Run(StringBuilder log)
    {
        var gate=new WindowPointerGate();
        Check(!gate.Suppressed(false,true)&&gate.Suppressed(true,true)&&!gate.Suppressed(false,true),
            "Drag originating on the desktop was claimed by settings");

        // A press from another app may return across the window while
        // still held. Re-entering the desktop must not arm a new sleep tap.
        gate=new WindowPointerGate();
        var sleeping=new Interaction(2026);
        void Cross(double t,int x,bool over,bool left)
        {
            var raw=new PointerSample(new(x,500),WorkAreas[2],t,left);
            sleeping.Step(gate.Filter(raw,over,sleeping));
        }
        Cross(0,500,false,false);
        Cross(91,500,false,true);
        Cross(91.07,700,true,true);
        Cross(91.14,910,false,true);
        Cross(91.22,910,false,false);
        Check(sleeping.TapCount==0,"Outside press across settings counted as a new sleep tap at release");

        foreach(var route in new[]{"awake","move","taps","waking"})
        {
            var sim=new Interaction(2026);
            gate=new WindowPointerGate();
            double time=0;
            Frame Tick(int x,bool over=false,bool down=false,bool ordinary=true,bool visible=true)
            {
                PointerSample raw=new(new(x,500),WorkAreas[2],time,down,Visible:ordinary);
                var input=gate.Filter(raw,over,sim);
                Check(input.Visible==visible,$"Unexpected visibility in {route} at {time}");
                time+=.02;
                return sim.Step(input);
            }
            Tick(450);
            if(route!="awake")
            {
                time=91;
                Check(Tick(450).Pose.Sleep.Act==SleepAct.Asleep,"Sleep setup");
            }
            if(route=="waking")Check(Tick(600).Pose.Sleep.Act==SleepAct.Startle,"Wake setup");
            Tick(740,over:true,visible:false);
            Tick(770,over:true,down:true,visible:false);
            Tick(910,down:true,visible:false);
            Tick(980,visible:false); // release outside
            Tick(1020,ordinary:false,visible:false); // a text cursor must remain hidden
            var frame=Tick(1120);
            Check(sim.Click.Hits==0&&sim.Click.Misses==0&&sim.GripCount==0&&sim.TapCount==0&&
                !sim.Dragging&&!sim.Attached&&!sim.Click.Holding,"Settings drag became a desktop gesture");
            int target=1120;
            if(route=="waking")
                Check(frame.Pose.Sleep.Act==SleepAct.Startle,"Settings interrupted an existing wake");
            if(route is "move" or "taps")
            {
                Check(frame.Pose.Sleep.Act==SleepAct.Asleep,"Leaving settings woke the pet");
                if(route=="move")
                {
                    Check(Tick(target+30).Pose.Sleep.Act==SleepAct.Asleep,"New wake origin off by one width");
                    target+=31;
                    Check(Tick(target).Pose.Sleep.Act!=SleepAct.Asleep,"Deliberate movement failed to wake the pet");
                }
                else
                {
                    for(int i=0;i<5;i++) { Tick(target,down:true); frame=Tick(target); }
                    Check(frame.Pose.Sleep.Act==SleepAct.Grumpy,"Five taps failed to wake the pet");
                }
            }
            // The sleeping origin and the visible body must both follow the
            // new resting point, even when waking with no pointer movement.
            for(int i=0;i<360;i++)frame=Tick(target);
            Check(!sim.Chase.Chasing&&sim.Chase.RestOrange==new Vector2(target,500)&&
                Vector2.Distance(frame.Doro,frame.Orange)<180&&sim.Click.Hits==0&&sim.GripCount==0,
                "Failed to settle near the orange after "+route);
        }
        log.AppendLine("Settings input replay: outside drag with release after 220ms, inside press, drag out, release, text cursor, normal return, sleep, boundary wake, five taps and wake in progress passed.");
    }
}
