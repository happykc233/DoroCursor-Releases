using System.Text;
using System.Numerics;

namespace DoroCursor;

internal static partial class SleepTests
{
    // A motionless pointer at the end of a wake is the hard case. No later
    // position change will replan a faulty first destination or facing.
    static void CheckApproach(string folder,StringBuilder log)
    {
        using var csv=new StreamWriter(Path.Combine(folder,"wake-approach.csv"));
        csv.WriteLine("width,direction,turn,action,targetX,targetY,bodyX,bodyY,yaw,alignment,approach,minForwardStep,pass");
        int count=0,failed=0;
        foreach(int width in new[]{16,30})
        foreach(var (name,dir) in new[]{("left",-Vector2.UnitX),("right",Vector2.UnitX),
            ("up",-Vector2.UnitY),("down",Vector2.UnitY)})
        foreach(bool reverse in new[]{false,true})
        {
            var sim=new Interaction(2026);
            Frame Tick(double t,Vector2 point)=>sim.Step(new(point,Screen,t,false),3*width,width);
            var from=Tick(0,Home).Doro;
            Tick(90,Home);
            Tick(91,Home);
            var target=Home+dir*390;
            if(reverse)
            {
                for(int i=1;i<=width+1;i++)Tick(91+i/65d,Home-i*dir);
            }
            var f=Tick(reverse?91.6:91.01,target);
            var act=f.Pose.Sleep.Act;
            Expect(act==(reverse?SleepAct.Rub:SleepAct.Startle),"Unexpected wake kind in approach replay");
            float minForward=1;
            static Vector2 Facing(float yaw)=>Vector2.Normalize(new(MathF.Sin(yaw),Camera.K*MathF.Cos(yaw)));
            bool moved=false;
            for(int i=1;i<=760;i++)
            {
                var prior=f.Doro;
                f=Tick((reverse?91.6:91.01)+i/120d,target);
                var step=f.Doro-prior;
                if(step.LengthSquared()>.01f)
                {
                    moved=true;
                    minForward=Math.Min(minForward,Vector2.Dot(Vector2.Normalize(step),Facing(f.Pose.Yaw)));
                }
            }
            float alignment=Vector2.Dot(Facing(f.Pose.Yaw),Vector2.Normalize(target-from));
            float approach=Vector2.Dot(Vector2.Normalize(target-f.Doro),dir);
            bool pass=moved && minForward>0 && alignment>.98f && approach>.8f && !sim.Chase.Chasing &&
                sim.Chase.RestOrange==target && sim.GripCount==0 && sim.Click.Hits==0;
            if(!pass)failed++;
            count++;
            csv.WriteLine($"{width},{name},{reverse},{act},{target.X},{target.Y},{f.Doro.X:F3},{f.Doro.Y:F3},{f.Pose.Yaw:F4},{alignment:F4},{approach:F4},{minForward:F4},{pass}");
        }
        Expect(failed==0,$"Wake approach: {failed}/{count} wrong side, alignment or backward movement");
        log.AppendLine($"T07/V1-03: {count} post-wake approaches, both widths, four directions x flick-and-stop and reverse during a slow wake. See wake-approach.csv.");
    }

    static void CheckWake(string folder,StringBuilder log)
    {
        CheckApproach(folder,log);
        using var csv=new StreamWriter(Path.Combine(folder,"wake.csv"));
        csv.WriteLine("width,hz,routeSpeed,expected,selected,measured,shortWindow,longWindow");
        int groups=0;
        foreach(int w in new[]{16,30})
        {
            var r=new Route(2026,w,w*3);
            r.At(0);
            r.At(85,8);
            r.At(90,8);
            r.At(92,17);
            Expect(r.Rest.Act==SleepAct.Asleep,"Awake origin reused");
            double now=92;
            foreach(float dx in new float[]{w-1,w,-w,0,w,-w,w})
            {
                r.At(now+=.08,8+dx);
                Expect(r.Rest.Act==SleepAct.Asleep,"Micro-move woke at "+dx);
            }
            r.At(now+.09,8+w+1);
            Expect(r.Rest.Act==SleepAct.Rub,"Width+1 did not wake");

            var fractional=new Route(2026,w,w*3);
            fractional.At(0);
            fractional.At(89.99,8);
            fractional.At(90.01,8+w+1);
            Expect(fractional.Rest.Act!=SleepAct.Asleep,"Anchor drifted to first frame after 90s");

            var atBoundary=new Route(2026,w,w*3);
            atBoundary.At(0);
            atBoundary.At(89.99,8);
            atBoundary.At(90,550,visible:false);
            atBoundary.At(91,8+w+1);
            Expect(atBoundary.Rest.Act!=SleepAct.Asleep,"Hidden at 90s reset the origin");

            var resized=new Route(2026,w,w*3);
            resized.At(0);
            resized.At(90);
            resized.At(91,29,w:30);
            Expect(resized.Rest.Act==SleepAct.Asleep,"Displayed width not respected on enlargement");
            resized.At(91.1,29,w:16);
            Expect(resized.Rest.Act!=SleepAct.Asleep,"Displayed width not respected on reduction");
            var hidden=new Route(2026,w,w*3);
            hidden.At(0);
            hidden.At(90);
            hidden.At(92,500,visible:false);
            hidden.At(94,w);
            Expect(hidden.Rest.Act==SleepAct.Asleep && hidden.Rest.Time==92,"Hidden travel woke");
            hidden.At(95,600,visible:false);
            hidden.At(96,100,visible:false);
            hidden.At(96.4,50,visible:false);
            hidden.At(96.48,49,visible:false);
            hidden.At(96.5,48);
            Expect(hidden.Rest.Act==SleepAct.Rub,"Slow return used hidden displacement");
            hidden.At(96.6,700,visible:false);
            hidden.At(98,-800);
            Expect(hidden.Rest.Act==SleepAct.Rub,"Changed wake on return");

            foreach(var fps in new[]{30,60,120,240})
            foreach(var (speed,kind) in new[]{(65,SleepAct.Rub),(320,SleepAct.Grumpy),(1700,SleepAct.Startle)})
            {
                var sim=new Interaction(2026);
                var f=sim.Step(new(Home,Screen,0,false),3*w,w);
                for(int i=0;i<=fps;i++)sim.Step(new(Home,Screen,90+i/(double)fps,false),3*w,w);
                double t=91;
                for(int i=1;i<=fps;i++)
                {
                    t=91+i/(double)fps;
                    float pos=MathF.Round(i*speed/(float)fps);
                    f=sim.Step(new(Home+new Vector2(pos,0),Screen,t,false),3*w,w);
                    if(pos<=w) Expect(f.Pose.Sleep.Act==SleepAct.Asleep,"Early wake");
                    else break;
                }
                csv.WriteLine($"{w},{fps},{speed},{kind},{f.Pose.Sleep.Act},{sim.WakeSpeed:F2},{sim.PointerSpeed(.018):F2},{sim.PointerSpeed(.11):F2}");
                Expect(f.Pose.Sleep.Act==kind,$"Wrong wake: {w}px {fps}Hz {speed} -> {f.Pose.Sleep.Act}");
                Vector2 target=Home-new Vector2(420,0);
                var wake=sim.Step(new(target,Screen,t+.2,false),3*w,w);
                Expect(wake.Doro==f.Doro && wake.Pose.Sleep.Act==kind && wake.Pose.Sleep.Zzz==0,"Wake reaction switched");
                bool pursued=false;
                for(int i=1;i<=380;i++)
                {
                    sim.Step(new(target,Screen,t+.2+i/60d,false),3*w,w);
                    pursued|=sim.Chase.Chasing;
                }
                Expect(pursued && sim.Chase.RestOrange==target && sim.Click.Hits==0,"Latest pursuit location");
                groups++;
            }
        }
        var roll=new Route();
        roll.At(0);
        roll.At(106);
        Expect(roll.Rest.Roll==1,"No supine");
        roll.At(106.01,100);
        Expect(roll.Rest.Act==SleepAct.Unroll && roll.Rest.Roll==1,"Supine pop");
        roll.At(106.4,100);
        Expect(roll.Rest.Act==SleepAct.Unroll && roll.Rest.Roll is >0 and <1,"No unroll");
        roll.At(106.95,100);
        Expect(roll.Rest.Act==SleepAct.Startle && roll.Rest.Roll==0,"Wrong supine wake");
        log.AppendLine($"T06/T07/T10: {groups} speed routes, both widths, stationary samples, 85/90/92s and 89.99/90.01s, hidden travel and supine return. See wake.csv.");
    }
}
