using System.Numerics;
using static DoroCursor.HandEngine;
using static System.MathF;

namespace DoroCursor;

// 04. Replay the same synthetic inputs against 0.1.5 and the integrated engine.
// Stop on the first Hold sample. The hanging simulation belongs to 05.
internal static class PounceTests
{
    static readonly InputPoint Hand=new(Home-Palm);
    static InputPoint At(float x,bool hand=true)=>new(Hand.Tip+new Vector2(x,0),hand);
    static void Check(bool ok,string name)
    {
        if(!ok)throw new InvalidDataException("04 "+name);
    }

    sealed class Track(string name,StreamWriter log)
    {
        readonly HandEngine engine=new(20,new(483,345));
        int tick;
        public Shot Current {get; private set;}
        public Shot Step(InputPoint input)
        {
            var s=Current=engine.Tick(input);
            var p=s.Model.Pose;
            log.WriteLine(FormattableString.Invariant($"{name},{tick++},{s.Input.Hand},{s.Input.Tip.X:F3},{s.Input.Tip.Y:F3},{s.Wrist.X:F3},{s.Wrist.Y:F3},{s.Speed:F5},{s.Cue},{s.Elapsed:F6},{s.Model.Doro.X:F3},{s.Model.Doro.Y:F3},{s.Mark:F4},{HandAct.ProbeStar(s)},{p.Lift.X:F4},{p.Swing.X:F4},{p.HipTurn:F4},{p.Bob:F4},{p.Sleep.Blink:F4},{s.Air/H:F5},{s.Hanging:F4},{p.Kick.Z-p.Kick.W:F4},{s.Pass}"));
            Check(s.Model.Orange==input.Tip,"hotspot "+name);
            return s;
        }
        public void Start(Cue cue)
        {
            for(int i=0;i<720;i++)if(Step(Hand).Cue==cue)return;
            throw new InvalidDataException(name+" did not reach "+cue);
        }
        public void Stay(Cue cue,int steps,InputPoint input)
        {
            for(int i=0;i<steps;i++)Check(Step(input).Cue==cue,name+" interrupted "+cue);
        }
        // Include the entry and exclude the next stage's first sample.
        public Shot[] Stage(Cue from,Cue to,InputPoint input)
        {
            var frames=new List<Shot>();
            while(Current.Cue==from && frames.Count<300)
            {
                frames.Add(Current);
                Step(input);
            }
            Check(frames.Count>0 && Current.Cue==to,name+" "+from+" -> "+Current.Cue);
            return frames.ToArray();
        }
    }

    public static int Run(string folder)
    {
        using var log=new StreamWriter(Path.Combine(folder,"pounce.csv"));
        log.WriteLine("run,tick120,hand,tipX,tipY,wristX,wristY,smoothHps,cue,elapsed,bodyX,bodyY,mark,probeStar,pawLift,pawReach,hip,bob,blink,airH,hanging,rearKickDiff,attempt");
        Nominal(log);
        Pause(log);
        Displacement(log);
        Miss(log,false);
        Miss(log,true);
        Orange(log);
        return 0;
    }

    static int CountPulses(IEnumerable<Shot> steps,Func<Shot,bool> active)
    {
        bool prior=false;
        int count=0;
        foreach(var s in steps)
        {
            bool on=active(s);
            if(on && !prior)count++;
            prior=on;
        }
        return count;
    }
    static void CheckCatch(Shot s,int pass)
    {
        Check(s.Cue==Cue.Hold && s.Pass==pass && s.Hanging>.999f &&
            Vector2.Distance(s.Wrist,s.Model.Doro-s.Grip.Offset*H)<.002f,"wrist contact");
    }

    static void Nominal(StreamWriter log)
    {
        var e=new Track("normal",log);
        e.Start(Cue.Probe);
        var probe=e.Stage(Cue.Probe,Cue.Load,Hand);
        Check(probe.Length==150 && CountPulses(probe,HandAct.ProbeStar)==2,"probe time / sparks");
        var times=new List<float>();
        foreach(float peak in new[]{.49f,.98f})
        {
            var flash=probe.Where(s=>HandAct.ProbeStar(s) && Abs(s.Elapsed-peak)<.1f).ToArray();
            var tap=probe.MinBy(s=>Abs(s.Elapsed-peak));
            var p=tap.Model.Pose;
            var side=(tap.Wrist-tap.Model.Doro)/H;
            Check(flash.Length>=14 && HandAct.ProbeStar(tap) && p.Lift.X>.16f && p.Swing.X>.18f &&
                p.Kick.X< -1.6f && tap.Mark==1 && Vector2.Distance(side,new(.763f,.29f))<.02f,"paw tap "+peak);
            float middle=flash.Average(s=>s.Elapsed);
            Check(Abs(middle-peak)<Dt,"star timing");
            times.Add(middle);
        }
        Check(probe[81].Model.Pose is {Lean:<-.10f,Sleep.Blink:>.8f} &&
            probe[149].Model.Pose.Lift.X<.001f,"probe recoil / retract");
        var load=e.Stage(Cue.Load,Cue.Leap,Hand);
        float shift=((load[^1].Wrist.X-load[^1].Model.Doro.X)-(load[0].Wrist.X-load[0].Model.Doro.X))/H;
        var mid=load[65].Model.Pose;
        Check(load.Length==96 && Abs(shift-.21f)<.01f && load[1].Mark==-1 && mid.Plant==1 &&
            mid.Splay.X<0 && mid.Splay.Y>0 && mid.Sleep.Blink is >.55f and <.70f &&
            load.Max(s=>s.Model.Pose.HipTurn)>.3f && load.Min(s=>s.Model.Pose.HipTurn)<-.3f &&
            load[89].Model.Pose.Bob<mid.Bob-.01f,"wind up");
        var flight=e.Stage(Cue.Leap,Cue.Hold,Hand);
        var high=flight.MaxBy(s=>s.Air);
        Check(flight.Length==51 && Abs(high.Air/H-.59f)<.009f && high.Elapsed is >.15f and <.24f &&
            flight[10].Air<high.Air && flight[44].Air<high.Air && flight[25].Mark==0 &&
            flight[18].Hanging==0 && flight[20].Hanging>0 && flight[^1].Hanging>.99f,"flight arc and grip blend");
        var paws=high.Model.Pose;
        Check(paws.Plant==0 && paws.Kick.X< -1 && paws.Kick.Y< -1 && paws.Kick.Z>.9f && paws.Kick.W>.8f &&
            paws.Splay.X<-.08f && paws.Splay.Y>.08f,"paw extension");
        CheckCatch(e.Current,1);
        Console.WriteLine($"H12-H14 taps {times[0]:F4}/{times[1]:F4}s, probe {probe.Length*Dt:F3}s, load {load.Length*Dt:F3}s / {shift:F4}H, leap {flight.Length*Dt:F3}s / {high.Air/H:F4}H");
    }

    static void Pause(StreamWriter log)
    {
        var e=new Track("probe-pause",log);
        e.Start(Cue.Probe);
        var first=new List<Shot>{e.Current};
        for(int i=0;i<80;i++)first.Add(e.Step(Hand));
        var far=At(320);
        Check(e.Step(far).Cue==Cue.Follow,"probe must pause");
        var chase=e.Stage(Cue.Follow,Cue.Probe,far);
        var rest=e.Stage(Cue.Probe,Cue.Load,far);
        Check(chase.All(s=>!HandAct.ProbeStar(s) && s.Search==first[0].Search) &&
            Abs(rest[0].Elapsed-first[^1].Elapsed)<=Dt+.00001f &&
            CountPulses(first,HandAct.ProbeStar)==1 && CountPulses(rest,HandAct.ProbeStar)==1 &&
            first.Count+rest.Length==150,"paused probe replayed a tap");
        Check(e.Stage(Cue.Load,Cue.Leap,far).Length==96,"load after resumed probe");
        e.Stage(Cue.Leap,Cue.Hold,far);
        CheckCatch(e.Current,1);


        // Leaving during a flash must not light it again on the first frame back.
        foreach(int after in new[]{60,118})
        {
            var edge=new Track("pause-flash-"+after,log);
            edge.Start(Cue.Probe);
            var frames=new List<Shot>{edge.Current};
            for(int i=0;i<after;i++)frames.Add(edge.Step(Hand));
            Check(HandAct.ProbeStar(frames[^1]),"interrupt during spark "+after);
            Check(edge.Step(far).Cue==Cue.Follow,"interrupt during tap "+after);
            frames.AddRange(edge.Stage(Cue.Follow,Cue.Probe,far));
            var resume=edge.Stage(Cue.Probe,Cue.Load,far);
            frames.AddRange(resume);
            Check(Abs(resume[0].Elapsed-after*Dt)<=Dt+.00001f && CountPulses(frames,HandAct.ProbeStar)==2 &&
                CountPulses(resume,HandAct.ProbeStar)==(after==60?1:0),"spark replayed "+after);
        }

        e=new Track("load-pause",log);
        e.Start(Cue.Load);
        e.Stay(Cue.Load,40,Hand);
        Check(e.Step(far).Cue==Cue.Follow,"long-range load");
        var pursuit=e.Stage(Cue.Follow,Cue.Load,far);
        Check(pursuit.All(s=>s.Mark==0) && e.Stage(Cue.Load,Cue.Leap,far).Length==96,"direct load after chase");
        e.Stage(Cue.Leap,Cue.Hold,far);
        CheckCatch(e.Current,1);
        Console.WriteLine($"H12-H13 paused after {first[^1].Elapsed:F4}s, {chase.Length} chase steps, resumed at {rest[0].Elapsed:F4}s, chase from load {pursuit.Length} steps");
    }

    static void Displacement(StreamWriter log)
    {
        // A sudden single shift tops out at 3.6H/s after smoothing. Use two
        // samples to cross 4.15H/s and keep the displacement independently small.
        foreach(var (id,px,fast,miss) in new[]{
            ("slow-close",43,false,false), ("fast-close",38,true,false), ("fast-slip",41,true,true),
            ("slow-far",109,false,false), ("far-slip",112,false,true)})
        {
            var e=new Track(id,log);
            e.Start(Cue.Leap);
            var aim=e.Current.Wrist;
            if(fast)Check(e.Step(At(18)).Cue==Cue.Leap,"approach sample");
            var s=e.Step(At(px));
            float gap=Vector2.Distance(s.Wrist,aim)/H;
            Check((s.Speed>4.15f)==fast && (gap>.62f || gap>.22f && fast)==miss,"threshold setup "+id);
            // Move the escaped wrist straight back before impact. A miss is irreversible.
            var final=miss?Hand:At(px);
            e.Stage(Cue.Leap,miss?Cue.Miss:Cue.Hold,final);
            if(!miss)CheckCatch(e.Current,1);
        }
    }

    static void Miss(StreamWriter log,bool orange)
    {
        var e=new Track(orange?"miss-orange":"miss-retry",log);
        e.Start(Cue.Leap);
        e.Stay(Cue.Leap,8,Hand);
        for(int i=1;i<=13;i++)Check(e.Step(At(19*i)).Cue==Cue.Leap,"miss setup");
        var target=At(247);
        e.Stage(Cue.Leap,Cue.Miss,target);
        var recovery=new List<Shot>();
        while(e.Current.Cue==Cue.Miss && recovery.Count<200)
        {
            recovery.Add(e.Current);
            e.Step(orange && recovery.Count>45?At(40,false):target);
        }
        float slide=(recovery[^1].Model.Doro.X-recovery[0].Model.Doro.X)/H;
        Check(recovery.Count==166 && Abs(slide-.39f)<.0001f &&
            recovery[60].Model.Doro==recovery[^1].Model.Doro && recovery[17].Model.Pose.LandSquash>.17f &&
            recovery[17].Model.Pose.Bob<-.10f && recovery[^1].Model.Pose.Lean<.005f,"slide and rise");
        int blinks=CountPulses(recovery,s=>s.Model.Pose.Sleep.Blink>.85f);
        int kicks=CountPulses(recovery,s=>s.Model.Pose.Kick.Z-s.Model.Pose.Kick.W>.65f);
        Check(blinks==2 && kicks==2 && recovery.Any(s=>s.Model.Pose.Kick.W-s.Model.Pose.Kick.Z>.65f) &&
            recovery.All(s=>s.Hanging==0 && s.Pass==1),"kick / blink");
        if(orange)
        {
            Check(e.Current.Cue==Cue.Return,"orange after miss");
            e.Stage(Cue.Return,Cue.Orange,At(40,false));
            return;
        }
        var chase=e.Stage(Cue.Follow,Cue.Load,target);
        Check(chase.All(s=>s.Mark==0) && e.Stage(Cue.Load,Cue.Leap,target).Length==96,"skip new search");
        e.Stage(Cue.Leap,Cue.Hold,target);
        CheckCatch(e.Current,2);
        Console.WriteLine($"H15 slide {slide:F3}H, recovered in {recovery.Count*Dt:F4}s, {kicks} kicks, {blinks} blinks, chased {chase.Length} steps before second load");
    }

    static void Orange(StreamWriter log)
    {
        var fruit=At(80,false);
        foreach(var cue in new[]{Cue.Probe,Cue.Load})
        {
            var e=new Track("orange-"+cue,log);
            e.Start(cue);
            e.Stay(cue,cue==Cue.Probe?75:40,Hand);
            Check(e.Step(fruit).Cue==Cue.OrangeLoad,"re-aim "+cue);
            Check(e.Stage(Cue.OrangeLoad,Cue.OrangeLeap,fruit).Length==96 &&
                e.Stage(Cue.OrangeLeap,Cue.Return,fruit).Length==51,"orange timings");
            Check(Abs(Vector2.Distance(e.Current.Model.Doro,fruit.Tip)/H-.67f)<.002f,"land near orange");
            e.Stage(Cue.Return,Cue.Orange,fruit);
        }
        foreach(bool back in new[]{false,true})
        {
            var e=new Track(back?"hand-back":"midair-orange",log);
            e.Start(Cue.Leap);
            e.Stay(Cue.Leap,30,Hand);
            var launch=e.Current;
            var step=e.Step(fruit);
            Check(step.Cue==Cue.OrangeLeap && step.Hanging>0 && step.Hanging<launch.Hanging,"fold paws");
            for(int i=32;i<=51;i++)
            {
                step=e.Step(At(175,back && i>=38));
                Check(step.Cue==(i==51?Cue.Return:Cue.OrangeLeap),"land first");
            }
            Check(step.Hanging==0 && step.Air<.01f &&
                Vector2.Distance(step.Model.Doro,launch.Wrist+launch.Grip.Offset*H)<.01f,"preserve trajectory");
            if(back)
            {
                var nearby=At(175);
                e.Stay(Cue.Wait,35,nearby);
                Check(e.Step(nearby).Cue!=Cue.Wait,"new wait");
            }
            else e.Stage(Cue.Return,Cue.Orange,fruit);
        }
    }
}
