using System.Globalization;
using System.Numerics;
using System.Text;

namespace DoroCursor;

// Replays physical pointer samples without registering a cursor, hooks or a settings store.
internal static partial class SleepTests
{
    static readonly Rectangle Screen=new(0,0,1920,1080);
    static readonly Vector2 Home=new(880,540);
    static void Expect(bool pass,string message)
    {
        if(!pass) throw new InvalidDataException(message);
    }
    sealed class Route(int seed=2026,int width=30,int height=90)
    {
        public readonly Interaction Sim=new(seed);
        public Frame Last;
        public SleepPose Rest=>Last.Pose.Sleep;
        public Frame At(double seconds, float dx=0,bool left=false,bool visible=true,bool right=false,
            float dy=0,int? w=null,bool other=false)
        {
            var sample=new PointerSample(Home+new Vector2(dx,dy),Screen,seconds,left,right,visible,other);
            Last=Sim.Step(sample,height,w??width);
            Expect(Last.Orange==sample.Position,"Pointer moved");
            return Last;
        }
    }
    public static int Run(string folder)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        var log=new StringBuilder();
        CheckSchedule(folder,log);
        CheckInterruptions(log);
        CheckRecovery(log);
        CheckDrowsy(log);
        CheckDreams(folder,log);
        CheckWake(folder,log);
        CheckTaps(folder,log);
        CheckEyes(folder,log);
        CheckVisuals(folder,log);
        File.WriteAllText(Path.Combine(folder,"sleep.txt"),log.ToString());
        return 0;
    }

    static void CheckSchedule(string folder,StringBuilder log)
    {
        using var csv=new StreamWriter(Path.Combine(folder,"schedule.csv"));
        csv.WriteLine("seed,rate,questionStart,questionEnd,blinksBefore10,yawnStart,yawnEnd,stretchStart,stretchEnd");
        int yawnFirst=0;
        var distinct=new HashSet<double>();
        foreach(int seed in Enumerable.Range(2026,24))
        {
            double expected=-1;
            double firstYawn=-1,firstStretch=-1;
            foreach(int rate in new[]{60,120})
            {
                var r=new Route(seed);
                double start=-1,end=-1,yawn=-1,yawnEnd=-1,stretch=-1,stretchEnd=-1;
                int blinks=0;
                SleepPose last=default;
                for(int tick=0; tick<=90*rate; ++tick)
                {
                    double t=tick/(double)rate;
                    r.At(t);
                    var p=r.Rest;
                    Expect(Math.Abs(t-p.Time)<.00001,"Idle clock drift at "+t);
                    if(t<10 && p.Blink>.65f && last.Blink<=.65f) blinks++;
                    if(p.Act==SleepAct.Question)
                    {
                        if(last.Act!=p.Act)
                        {
                            Expect(start<0 && t>=10,"Early or repeated question");
                            start=t;
                        }
                        else Expect(p.T>last.T,"Frozen question");
                    }
                    else if(last.Act==SleepAct.Question) end=t;
                    if(p.Act==SleepAct.Yawn && last.Act!=p.Act)
                    {
                        Expect(yawn<0 && t>=30,"Repeated/early yawn");
                        yawn=t;
                    }
                    if(last.Act==SleepAct.Yawn && last.Act!=p.Act) yawnEnd=t;
                    if(p.Act==SleepAct.Stretch && last.Act!=p.Act)
                    {
                        Expect(stretch<0 && t>=30,"Repeated/early stretch");
                        stretch=t;
                    }
                    if(last.Act==SleepAct.Stretch && last.Act!=p.Act) stretchEnd=t;
                    if(t>=60)
                    {
                        var act=t<70?SleepAct.Nod:t<80?SleepAct.Lie:t<90?SleepAct.Eyelids:SleepAct.Asleep;
                        Expect(p.Act==act,"Bad transition at "+t);
                    }
                    Expect(r.Last.Stretch==1 && r.Last.Squash==0 && r.Last.HeartAge<0 && r.Last.StunAge<0,
                        "Waiting changed orange or spawned effects");
                    last=p;
                }
                Expect(blinks is >0 and <5 && start>=10 && end<=30 && end-start is >=3.98 and <=6.02,"Question timing");
                if(expected<0) expected=start;
                else Expect(Math.Abs(expected-start)<.017,"Frame rate changed random plan");
                distinct.Add(expected);
                Expect(yawnEnd<=60 && stretchEnd<=60 && yawnEnd-yawn>=4 && stretchEnd-stretch>=4 &&
                    (yawnEnd+1<stretch || stretchEnd+1<yawn),"Truncated yawn/stretch");
                if(firstYawn<0) (firstYawn,firstStretch)=(yawn,stretch);
                else Expect(Math.Abs(yawn-firstYawn)<.017 && Math.Abs(stretch-firstStretch)<.017,"Random clip drift");
                if(yawn<stretch)yawnFirst++;
                csv.WriteLine($"{seed},{rate},{start:F5},{end:F5},{blinks},{yawn:F5},{yawnEnd:F5},{stretch:F5},{stretchEnd:F5}");
            }
        }
        Expect(yawnFirst is >0 and <48,"No order variation");
        log.AppendLine($"T03/T04: 48 rounds, yawn first {yawnFirst}, stretch first {48-yawnFirst}. Continuous 60, 70, 80, 90s transitions.");
        Expect(distinct.Count>18,"No variation");
        log.AppendLine("T01/T02: 24 seeds x 60/120 Hz. One 4-6s question entirely inside 10-30s. Blink and timing vary. See schedule.csv.");
    }

    static void CheckDrowsy(StringBuilder log)
    {
        foreach(double t in new[]{31d,42,51,60,67,70,75,80,84,89.99})
        {
            var r=new Route();
            r.At(0);
            r.At(t,left:true);
            Expect(r.Last.Pose.Jaw>0 && r.Rest.Act==SleepAct.None,"Did not interrupt on press at "+t);
            r.At(t+93,left:true);
            Expect(r.Last.Pose.Jaw>0 && r.Rest.Act==SleepAct.None,"Slept holding button");
            r.At(t+93.1);
            Expect(r.Sim.Click.Hits==1,"Click not forwarded");
        }
        var hidden=new Route();
        var body=hidden.At(0).Doro;
        hidden.At(82);
        hidden.At(82,500,visible:false);
        hidden.At(84,-30);
        Expect(hidden.Rest.Time==82 && hidden.Rest.Act==SleepAct.Eyelids && hidden.Last.Doro==body,"Hidden clock");
        hidden.At(91.99,-30);
        Expect(hidden.Rest.Act==SleepAct.Eyelids,"Slept early on return");
        hidden.At(92,-30);
        Expect(hidden.Rest.Act==SleepAct.Asleep,"No sleep at 90 on return");
        log.AppendLine("T01/T04/T10: 10 press interruptions before 90s; no sleep on long hold; 82s hidden for 2s, sleep at real 92s.");
    }

    static void CheckDreams(string folder,StringBuilder log)
    {
        using var csv=new StreamWriter(Path.Combine(folder,"sleep-loop.csv"));
        csv.WriteLine("seed,hz,seconds,action,smile");
        int total=0;
        foreach(int seed in Enumerable.Range(2026,8))
        foreach(int hz in new[]{30,120})
        {
            var r=new Route(seed);
            var body=r.At(0).Doro;
            r.At(90);
            SleepPose prior=default;
            int zzz=0,dream=0,roll=0,belly=0,prone=0;
            for(int tick=1;tick<=120*hz;tick++)
            {
                var t=90+tick/(double)hz;
                var frame=r.At(t);
                var s=r.Rest;
                Expect(frame.Doro==body && s.Act==SleepAct.Asleep && frame.Stretch==1 &&
                    frame.Squash==0 && frame.StunAge<0 && frame.GripAge<0 && frame.HeartAge<0 &&
                    s.Tap==0 && r.Sim.HeartCount==0,"Sleep leaked into awake gestures");
                Expect(Math.Abs(s.Roll-prior.Roll)<.06,"Roll discontinuity");
                void Record(string name)=>csv.WriteLine($"{seed},{hz},{t:F4},{name},{s.Smile}");
                if(s.Zzz>0 && prior.Zzz==0) { zzz++; Record("Zzz"); }
                if(s.Dream>0 && prior.Dream==0) { dream++; Record("Dream"); }
                if(s.Roll>0 && prior.Roll==0) { roll++; Record("Roll"); }
                if(s.Roll==1 && prior.Roll<1) { belly++; Record("Supine"); }
                if(s.Roll==0 && prior.Roll>0) { prone++; Record("Prone"); }
                prior=s;
            }
            Expect(zzz>=10 && dream>=6 && roll>=2 && belly>=2 && prone>=2,"Missing random event");
            total+=prone;
        }
        var hidden=new Route();
        hidden.At(0);
        double instant=90;
        do { hidden.At(instant+=.02); } while(hidden.Rest.Zzz==0 && instant<98);
        var frozen=hidden.Rest;
        hidden.At(instant,200,visible:false);
        Expect(hidden.Rest.Act==SleepAct.None && hidden.Rest.Zzz==0,"Hidden Zzz");
        hidden.At(instant+5);
        Expect(Math.Abs(hidden.Rest.Zzz-frozen.Zzz)<.0001,"Replayed Zzz instead of resuming");
        hidden.Sim.Cancel();
        hidden.At(instant+6);
        Expect(hidden.Rest.Act==SleepAct.Focus && hidden.Rest.Time==0,"Sleep survived manual pause");
        log.AppendLine($"T05/T10: 8 seeds x 30/120 Hz x 120s asleep. {total} complete rollovers, no real bites, hearts or stars. See sleep-loop.csv.");
    }

    static void CheckRecovery(StringBuilder log)
    {
        foreach(bool tumble in new[]{true,false})
        {
            var sim=new Interaction(2026);
            var p=Home;
            double time=0;
            Frame Sample(bool held=false)
            {
                var f=sim.Step(new(p,Screen,time+=1d/120,held));
                if(held || sim.Sitting || sim.Recovering || sim.Orbiting || sim.Chase.Chasing)
                    Expect(f.Pose.Sleep.Act==SleepAct.None,"Idle started during recovery");
                return f;
            }
            var center=Sample().Doro;
            if(tumble)
            {
                Sample(true);
                p.X+=Interaction.DragThreshold.Width;
                for(int i=0;i<50;i++) Sample(true);
                Expect(sim.Attached,"No grip");
                for(int i=0;i<28;i++) { p.X+=15; Sample(true); }
                Sample();
                Expect(sim.ReleaseLevel==3,"No tumble");
            }
            else
            {
                for(int i=0;i<312 && !sim.Sitting;i++)
                {
                    var a=.53f+MathF.Tau*i/92;
                    p=center+108*new Vector2(MathF.Cos(a),MathF.Sin(a));
                    Sample();
                }
                Expect(sim.Sitting,"No dizzy sit");
            }
            Frame rested;
            do { rested=Sample(); } while(rested.Pose.Sleep.Act==SleepAct.None && time<12);
            Expect(rested.Pose.Sleep.Act==SleepAct.Focus && rested.Pose.Sleep.Time==0,"No clean recovery");
            log.AppendLine($"T01: {(tumble?"tumble":"dizzy sit")} settled at {time:F4}s, wait clock starts at zero.");
        }
    }

    static void CheckInterruptions(StringBuilder log)
    {
        var state=new DesktopState();
        foreach(var id in new[]{DesktopTray.Pause,DesktopTray.Lock,DesktopTray.Sleep,DesktopTray.Unlock,DesktopTray.Wake})
        {
            state.Command(id);
            Expect(!state.Active && state.Paused,"System transition undid manual pause");
        }
        state.Command(DesktopTray.Pause);
        Expect(state.Active,"Manual resume failed");
        state.Command(DesktopTray.Lock);
        state.Command(DesktopTray.Sleep);
        state.Command(DesktopTray.Wake);
        Expect(!state.Active,"Power event overrode session lock");
        state.Command(DesktopTray.Unlock);
        Expect(state.Active,"No return on unlock");
        log.AppendLine("T10: simulated tray pause, session lock/unlock and power suspend/resume, including nested transitions.");
        foreach(int w in new[]{16,30})
        {
            var r=new Route(2026,w,w*3);
            r.At(0,right:true);
            r.At(4,other:true);
            Expect(r.Rest.Act==SleepAct.None,"Waited with mouse buttons down");
            var start=r.At(6);
            Expect(r.Rest.Act==SleepAct.Focus && r.Rest.Time==0,"No wait on release");
            double t=6;
            do { t+=.025; r.At(t); } while(r.Rest.Act!=SleepAct.Question && t<36);
            t+=2;
            for(int i=0;i<12;i++)
            {
                t+=.025;
                var f=r.At(t,i%2==0?w:-w);
                Expect(f.Doro==start.Doro && r.Rest.Act==SleepAct.Question && !r.Sim.Chase.Chasing,"Micro move restarted");
            }
            var pose=r.Rest;
            r.At(t,500,visible:false);
            Expect(r.Rest.Act==SleepAct.None,"Hidden question");
            r.At(t+1,-600,visible:false);
            r.At(t+=2);
            Expect(pose==r.Rest,"Did not resume exact question");
            var press=r.At(t+=.03,left:true);
            Expect(r.Rest.Act==SleepAct.None && press.Pose.Jaw>0,"Press failed to interrupt");
            r.At(t+=.05);
            Expect(r.Sim.Click.Hits==1,"Release failed after question");
            r.At(t+.1);
            Expect(r.Rest.Act==SleepAct.None,"Clock started before bite ended");
            r.At(t+=.9);
            Expect(r.Rest.Act==SleepAct.Focus && r.Rest.Time==0,"No fresh round");
            r.At(t+=1,w);
            r.At(t+=.01,w+1);
            Expect(r.Sim.Chase.Chasing && r.Rest.Act==SleepAct.None,"Width + 1 did not chase");
            r.At(t+=.01,800);
            while(r.Sim.Chase.Chasing && t<50)
            {
                r.At(t+=.01,800);
                if(r.Sim.Chase.Chasing) Expect(r.Rest.Act==SleepAct.None,"Chasing clock");
            }
            Expect(!r.Sim.Chase.Chasing && r.Rest.Time==0 && r.Rest.Act==SleepAct.Focus,"No wait after pursuit");
            r.At(t+=1,800);
            r.Sim.Cancel();
            r.At(t+3,800);
            Expect(r.Rest.Time==0,"Cancel retained wait");
        }
        log.AppendLine("T01/T10: right/middle button, micro-move, return from hidden, press during question, click settling, pursuit, cancellation at both sizes.");
    }
}
