using System.Numerics;
using static System.MathF;
using static DoroCursor.HandEngine;

namespace DoroCursor;

// 06. All coordinates are synthetic. Replay with the same seed, dimensions,
// clock and tip samples as the interactive 0.1.5 engine.
internal static class SwingTests
{
    static readonly Vector2 Centre=Home-Palm;
    const int Turn=20*TicksPerSecond;
    static void Check(bool valid,string detail)
    {
        if(!valid)throw new InvalidDataException("06 "+detail);
    }

    public static int Run(string folder)
    {
        using var log=new StreamWriter(Path.Combine(folder,"swing.csv"));
        using var notes=new StreamWriter(Path.Combine(folder,"swing.txt")){AutoFlush=true};
        void Report(FormattableString line)
        {
            var text=FormattableString.Invariant(line);
            notes.WriteLine(text);
            Console.WriteLine(text);
        }
        log.WriteLine("route,tick120,seconds,seed,pointer,cue,x,y,dx,dy,wristX,wristY,bodyX,bodyY,yaw,bodyYaw,angleRad,rateRadSec,tipSpeedHSec,stretch,grip,legs,hair,search,clicks,landing,target,result");
        var engine=new HandEngine();
        Vector2 prior=default;
        int tick=0,seed=20;
        string route="";
        void Start(string label,Vector2 tip,int phase=0)
        {
            route=label;
            prior=tip;
            engine=new HandEngine(seed);
            engine.ForceCatch(tip+Palm);
            for(tick=0;tick<=phase;tick++){
                var s=engine.Tick(new(tip));
                Check(engine.Swing!.Speed<1e-5f && s.Speed<1e-5f,"turn generated speed");
            }
        }
        Shot Step(Vector2 tip)
        {
            var s=engine.Tick(new(tip));
            var p=s.Grip;
            var delta=tip-prior;
            prior=tip;
            var sw=engine.Swing!;
            Check(s.Cue==Cue.Hold && s.Hanging==1 && s.Model.Orange==tip && s.Input.Tip==tip,route+" hold / tip");
            Check(Abs(IEEERemainder(s.BodyYaw-Tau*tick/Turn,Tau))<1e-5f &&
                Abs(IEEERemainder(s.FingerYaw-s.BodyYaw,Tau))<1e-5f,route+" yaw");
            Check(Vector2.Distance(s.Model.Doro,s.Wrist+p.Offset*H)<.001f && p.Stretch is >=.81f and <=1.22f,route+" grip");
            Check(Abs(s.AngleRate-sw.AngularVelocity)<1e-5f,route+" release rate");
            log.WriteLine(FormattableString.Invariant($"{route},{tick},{tick/(double)TicksPerSecond:F6},{seed},Hand,{s.Cue},{tip.X:R},{tip.Y:R},{delta.X:R},{delta.Y:R},{s.Wrist.X:R},{s.Wrist.Y:R},{s.Model.Doro.X:R},{s.Model.Doro.Y:R},{s.FingerYaw:R},{s.BodyYaw:R},{p.Angle:R},{s.AngleRate:R},{sw.Speed:R},{p.Stretch:R},{p.Grip:R},{p.Legs:R},{p.Hair:R},{s.Search:R},{s.Clicks},{s.Landing},wrist,held"));
            tick++;
            return s;
        }
        void Settle()
        {
            for(int j=0;j<300;j++)Step(prior);
            Check(Abs(engine.Current.Grip.Angle)<.02f && engine.Swing!.Speed<.001f,route+" settling");
        }

        foreach(int phase in new[]{0,600,1200,1800,2399})
        foreach(int dir in new[]{-1,1})
        {
            Vector2 x=Vector2.UnitX*dir,y=Vector2.UnitY*dir;
            Start($"slow-{phase}-{dir}",Centre,phase);
            for(int i=1;i<=16;i++)Step(Centre+x*i*.9f);
            float slow=-dir*engine.Current.Grip.Angle;
            Start($"accelerate-stop-{phase}-{dir}",Centre,phase);
            for(int i=1;i<=16;i++)Step(Centre+x*(i*i*.375f));
            var swing=engine.Current;
            float fast=-dir*swing.Grip.Angle;
            Check(fast>.15f && slow>0 && fast>slow,route+" speed");
            var coast=Enumerable.Range(0,120).Select(i=>Step(prior)).ToArray();
            Check(-dir*coast[0].Grip.Angle>fast && coast.Any(s=>s.Grip.Angle*dir>.02f),route+" inertial overshoot");
            Check(swing.Grip.Grip>.05f && coast.Max(s=>Abs(s.Grip.Hair))>.03f &&
                coast.Max(s=>Abs(s.Grip.Legs))>.1f,route+" paws, hair, legs");
            Settle();
            Start($"reverse-{phase}-{dir}",Centre,phase);
            for(int i=1;i<=16;i++)Step(Centre+x*i*6);
            var before=engine.Current;
            var after=Step(prior-x*6);
            Check(after.AngleRate*before.AngleRate>0 && after.Grip.Angle*dir<0,route+" speed reversed instantly");
            for(int i=0;i<36;i++)Step(prior-x*6);
            Check(engine.Current.Grip.Angle*dir>.15f,route+" reversal did not complete");
            Start($"vertical-{phase}-{dir}",Centre,phase);
            for(int i=1;i<=17;i++)Step(Centre+y*i*4);
            float stretch=engine.Current.Grip.Stretch;
            Check(dir*(stretch-1)<-.01f,route+" vertical response");
            for(int i=0;i<90;i++)Step(prior);
            Check(Abs(engine.Current.Grip.Stretch-1)<.01f,route+" failed to settle");
            Report($"phase {phase} sign {dir} slow {slow:F4} fast {fast:F4} rad, grip {swing.Grip.Grip:F3} stretch {stretch:F4}");
        }

        foreach(int period in new[]{48,72,104,152,240})
        foreach(int dir in new[]{-1,1})
        {
            float r=.36f*H,lo=0,hi=0;
            Start($"circle-{period}-{dir}",Centre-Vector2.UnitY*r);
            for(int i=1;i<=Turn;i++){
                float a=dir*Tau*i/period;
                var s=Step(Centre+r*new Vector2(Sin(a),-Cos(a)));
                Check(s.Model.Doro.Y>s.Wrist.Y && Abs(s.Grip.Angle)<=SwingDynamics.MaxSwing,route+" circle");
                lo=Min(lo,s.Grip.Angle);hi=Max(hi,s.Grip.Angle);
            }
            Check(lo<-.2f && hi>.2f && Abs(lo+hi)<.1f,route+" balanced motion");
            Settle();
            Report($"circle {period} sign {dir} {lo*180/PI:F3}..{hi*180/PI:F3} deg, settled {engine.Current.Grip.Angle:F5} rad");
        }

        foreach(var tip in new Vector2[]{new(80,115),new(1180,115),new(80,543),new(1180,543),Centre})
        {
            Start($"still-{(int)tip.X}-{(int)tip.Y}",tip);
            float initial=engine.Current.Grip.Angle;
            if(tip.Y>500)Check(Abs(initial)>1.2f && (640-tip.X)*initial>0,route+" catch tilt");
            for(int i=1;i<=Turn;i++){
                var s=Step(tip);
                Check(engine.Swing!.Speed<.0001f && s.Speed<.0001f,route+" fake motion");
            }
            float residual=engine.Swing!.ResidualSwing(engine.Current.Wrist,Arena,H);
            Check(residual<.04f,route+" quiet edge "+residual);
            Report($"{route} angle {engine.Current.Grip.Angle:F5} residual {residual:F6} rad, speed {engine.Swing.Speed:F6} H/s");
        }
        foreach(int dir in new[]{1,-1})
        {
            Vector2 start=new(dir>0?80:1180,543),end=new(dir>0?1180:80,543);
            Start($"bottom-{dir}",start);
            float largest=0;
            bool crossed=false;
            for(int i=1;i<=480;i++){
                float previous=engine.Current.Grip.Angle;
                var s=Step(Vector2.Lerp(start,end,Min(1,i/360f)));
                largest=Max(largest,Abs(previous-s.Grip.Angle));
                if(i==180)Check(dir*s.Grip.Angle>1,route+" midline flip");
                if(Abs(s.Grip.Angle)<.1f)crossed=true;
            }
            Check(crossed && largest<.121f && dir*engine.Current.Grip.Angle< -1,route+" transition");
            for(int i=1;i<=210;i++)Step(Vector2.Lerp(end,Centre,i/210f));
            Settle();
            Report($"bottom {dir} largest frame step {largest:F5} rad, return to centre {engine.Current.Grip.Angle:F5} rad");
        }
        // Tabulate the physical bound separately from the smaller excursions
        // of the circular traces. A wide virtual desktop isolates edge forces.
        foreach(int dir in new[]{-1,1})
        {
            var sw=new SwingDynamics(Centre,seed);
            float maximum=0;
            var screen=new RectangleF(-4000,-4000,8000,8000);
            for(int i=1;i<=240;i++)
            {
                Vector2 point=Centre+Vector2.UnitX*dir*Min(i,60)*22;
                sw.Step(Dt,point+Palm,false,screen,H,point);
                maximum=Max(maximum,Abs(sw.Angle));
            }
            Check(maximum>1.2f && maximum<=SwingDynamics.MaxSwing &&
                Abs(SwingDynamics.MaxSwing*180/PI-78)<1,"central swing bound");
            Report($"central high speed sign {dir} maximum {maximum*180/PI:F3} deg, bound {SwingDynamics.MaxSwing*180/PI:F3} deg");
        }

        using var catches=new StreamWriter(Path.Combine(folder,"corner-catch.csv"));
        catches.WriteLine("seed,tick120,pointer,x,y,stage,priorBodyX,priorBodyY,bodyX,bodyY,wristX,wristY,angleRad,bodyYaw,search,tipSpeed,clicks,landing");
        int count=0;
        foreach(var tip in new Vector2[]{new(90,118),new(1160,115),new(98,537),new(1160,537),Centre})
        for(int n=0;n<24;n++)
        {
            var flight=new HandEngine(n);
            Shot prev=default;
            for(int i=0;i<1200;i++)
            {
                var s=flight.Tick(new(tip));
                Check(s.Model.Orange==tip,"edge hotspot");
                if(s.Cue!=prev.Cue || s.Cue==Cue.Hold)
                    catches.WriteLine(FormattableString.Invariant($"{n},{i},Hand,{tip.X:R},{tip.Y:R},{s.Cue},{prev.Model.Doro.X:R},{prev.Model.Doro.Y:R},{s.Model.Doro.X:R},{s.Model.Doro.Y:R},{s.Wrist.X:R},{s.Wrist.Y:R},{s.Grip.Angle:R},{s.BodyYaw:R},{s.Search:R},{s.Speed:R},{s.Clicks},{s.Landing}"));
                if(s.Cue==Cue.Hold){
                    Check(prev.Cue==Cue.Leap && Abs(s.Grip.Angle-SwingDynamics.CatchAngle(s.Wrist,Arena,H))<1e-5f &&
                        Vector2.Distance(s.Model.Doro,s.Wrist+s.Grip.Offset*H)<.001f,"tilt on catch");
                    count++;
                    break;
                }
                prev=s;
            }
        }
        Check(count==120,"24 seeds x centre and four corners");
        Report($"natural catches {count} / 120, 24 seeds");

        return 0;
    }
}
