using static DoroCursor.WindowQA;
using static DoroCursor.PointerKind;
using System.Numerics;

namespace DoroCursor;

// Reconstructed from visible motion in the 60 Hz recording. No original
// desktop pixels, window names, or captured device input belong in this data.
internal static class RecordingTests
{
    static void Recovery(string folder)
    {
        Vector2 tip=new(1264,381);
        var first=new Frame(new(1150,443),tip,new Pose(Yaw:1.10f),48,16);
        var begin=new PointerSample(tip,new(0,0,1920,1080),0,false);
        using var log=new StreamWriter(Path.Combine(folder,"discovery-chase.csv"));
        log.WriteLine("policy,hz,t,dx,dy,travel,speed,step,pace,phase");
        foreach(int hz in new[]{30,60,120,144,240})
        {
            Frame original=default;
            foreach(string policy in new[]{"immediate","fall","dizzy"})
            {
                var c=Chase.AfterRelease(first,begin);
                if(policy=="fall")c.EaseAfterFall();
                if(policy=="dizzy")c.EaseAfterDizzy();
                float peak=0,firstLeg=0,travel=0,peakStep=0,cycles=0,phase=0;
                int i=0;
                var prior=first;
                while(c.Chasing&&i<4*hz)
                {
                    double t=++i/(double)hz;
                    var f=c.Step(begin with {Time=t},48,16,1);
                    var step=Vector2.Distance(f.Doro,prior.Doro);
                    prior=f;
                    peak=Math.Max(peak,c.ActualSpeed);
                    peakStep=Math.Max(peakStep,step);
                    travel=Vector2.Distance(first.Doro,f.Doro);
                    if(t<=.084)firstLeg=travel;
                    cycles+=(c.StridePhase-phase+1)%1;
                    phase=c.StridePhase;
                    log.WriteLine(FormattableString.Invariant($"{policy},{hz},{t:F4},{f.Doro.X-first.Doro.X:F3},{f.Doro.Y-first.Doro.Y:F3},{travel:F3},{c.ActualSpeed:F2},{step:F3},{c.Pace},{c.StridePhase:F3}"));
                }
                if(policy=="immediate")original=prior;
                if(policy=="fall")Check(original.Doro==prior.Doro && original.Pose.Yaw==prior.Pose.Yaw &&
                    firstLeg<4 && peakStep<6 && cycles>3,"Recovery changed rest pose or skipped steps");
                Console.WriteLine($"Start {policy} {hz}Hz stopped {i/(float)hz:F3}s travel {travel:F1}px @{Math.Floor(.084*hz)*1000/hz:F1}ms {firstLeg:F1}px peak {peak:F1}px/s max step {peakStep:F2}px cycles {cycles:F2}");
            }
        }
    }

    // Drive the normal desktop input adapter all the way from acquiring a
    // wrist to a stationary fruit near the observed 1150,443 landing.
    static void LiveRecovery(int hz,int grade,string edge)
    {
        var prefs=new CursorPreferences(48,16,Speed:100);
        var timeline=new HandTimeline(20);
        var track=new PointerTrack();
        float velocity=grade==3?11:7;
        float dx=velocity*48/hz/(1-MathF.Exp(-1f/hz/.037f));
        int parts=(int)Math.Ceiling(120d/hz);
        // At lower sampling rates the last flick spans several physics steps.
        Vector2 tip=new((grade==3?1234:1215)+dx*(parts-1)/parts,375);
        int tick=0;
        Frame Step(PointerKind kind=Arrow,bool held=false)
        {
            var sample=new PointerSample(tip,new(0,0,1920,1080),tick++/(double)hz,held,Visible:kind.ShowsPet());
            var f=timeline.Step(track.Record(sample,kind,48,16),prefs);
            Check(f.Orange==tip,"Recovery moved the hotspot");
            return f;
        }

        while(tick<10*hz && timeline.Scene?.Cue!=Cue.Hold)Step(Hand);
        Check(timeline.Scene?.Cue==Cue.Hold,"Wrist catch before recovery");
        for(int k=0;k<hz;k++)Step(Hand);
        tip.X-=dx;
        Step();
        Check(timeline.Scene is {Cue:Cue.Drop} s && s.Landing==grade,"Release grade before discovery");
        tip=new(1264,381);
        while(timeline.Scene?.Cue==Cue.Drop && tick<16*hz)Step();
        Check(timeline.Scene?.Cue==Cue.Cheer,"Missing discovery");
        int hops=0;
        Frame last=default;
        bool held=edge=="held";
        while(timeline.Scene is {Cue:Cue.Cheer} hop && hops++<hz)
            last=Step(Arrow,held || edge=="fresh" && hop.Elapsed+1f/hz>=.84f);
        if(edge=="fresh")
        {
            Check(timeline.Scene==null && last.Pose.Jaw>0 && timeline.Motion.Click.Holding,
                "Lost press on the handoff frame");
            Step();
            Check(timeline.Motion.Click.Misses==1,"Deferred handoff click");
            return;
        }
        Check(timeline.Scene?.Cue==Cue.Return && Vector2.Distance(last.Doro,new(1150,443))<9,
            $"Wrong handoff {last.Doro} at {hz}Hz");
        var motion=timeline.Motion;
        if(edge=="held" || edge=="drag")
        {
            if(held)Check(motion.Dragging && !motion.Click.Holding,"Held input restarted as click");
            else Check(Step(Arrow,true).Pose.Jaw>0 && motion.Click.Holding,"Lost press after discovery");
            tip.X+=36;
            for(int i=0;i<hz && !motion.Attached;i++)Step(Arrow,true);
            Check(motion.Attached && motion.GripCount==1,"Did not resume drag");
            return;
        }
        if(edge=="click")
        {
            Check(Step(Arrow,true).Pose.Jaw>0 && motion.Click.Holding,"Click not immediate");
            Step();
            Check(motion.Click.Misses==1 && motion.Click.Hits==0,"Click buffered until arrival");
            return;
        }
        if(edge=="hand")
        {
            Step();
            Step(Hand);
            Check(timeline.Scene?.Cue==Cue.Retake,"Discovery erased retake");
            return;
        }
        var chase=motion.Chase;
        Vector2 origin=last.Doro;
        float peak=0,cycles=0,phase=0,lastSpeed=0;
        int n=0;
        while(chase.Chasing && n++<hz)
        {
            if(edge=="move" && n==4)tip.X+=580;
            var f=Step();
            Check(timeline.Scene==null && f.Squash==0,"New orange action");
            peak=Math.Max(peak,chase.ActualSpeed);
            cycles+=(chase.StridePhase-phase+1)%1;
            phase=chase.StridePhase;
            if(edge=="still" && n<=hz/3)
                Check(chase.Pace==Pace.Walk && MathF.Abs(chase.ActualSpeed-lastSpeed)<810f/hz && (n>hz/12 || Vector2.Distance(f.Doro,origin)<4),
                    $"Discovery sprint at {hz} Hz");
            lastSpeed=chase.ActualSpeed;
        }
        Check(!chase.Chasing && chase.RestOrange==tip,"Did not settle at current orange");
        if(edge=="move")Check(peak>1600,"Fresh pursuit kept the recovery cap");
        else Check(n/(float)hz is >.60f and <.92f && peak is >158 and <165 && cycles>2.8f,"Recovery cadence");
        tip.X-=740;
        for(int k=0;k<hz*.19;k++)Step();
        Check(chase.ActualSpeed>1800,"Normal pursuit did not recover");
    }

    internal static int Run(string folder)
    {
        Recovery(folder);
        DiscoveryPreview.Save(folder);
        foreach(int rate in new[]{30,60,120,144,240})
        foreach(int grade in new[]{2,3})
        foreach(string edge in new[]{"still","move","click","drag","held","hand","fresh"})
            LiveRecovery(rate,grade,edge);
        Console.WriteLine("PASS 70 discovery routes at five rates, stationary and moving fruit, click, new and held drag, wrist");
        using var log=new StreamWriter(Path.Combine(folder,"discovery.csv"));
        log.WriteLine("frame60,kind,x,y,bodyX,bodyY,cue,grade,mark,air,squash");
        var prefs=new CursorPreferences(48,16,100);
        var timeline=new HandTimeline(20);
        var track=new PointerTrack();
        double clock=0;
        Frame Step(int n,int x,int y,PointerKind kind)
        {
            var input=new PointerSample(new(x,y),new(0,0,1920,1080),clock,false,Visible:kind.ShowsPet());
            clock+=1d/60;
            var f=timeline.Step(track.Record(input,kind,48,16),prefs);
            var s=timeline.Scene;
            Check(f.Orange==input.Position && f.Squash==0,"Target changed on reconstructed path");
            if(n>=0)log.WriteLine(FormattableString.Invariant(
                $"{n},{kind},{x},{y},{f.Doro.X:F3},{f.Doro.Y:F3},{s?.Cue},{s?.Landing},{s?.Mark:F3},{s?.Air:F3},{f.Squash:F3}"));
            return f;
        }
        for(int i=0;i<900 && timeline.Scene?.Cue!=Cue.Hold;i++)Step(-1,1188,505,Hand);
        Check(timeline.Scene?.Cue==Cue.Hold,"Initial catch");
        for(int i=0;i<60;i++)Step(-1,1188,505,Hand);
        int[] flick=[1186,1181,1174,1163,1140,1119,1096,1070,1049];
        int starts=0,marked=0,cheer=0;
        float maxAir=0;
        Vector2 at=default;
        Frame last=default;
        Cue? prior=null;
        for(int n=1353;n<=1770;n++)
        {
            bool hand=n<1361 || n>=1406 && n<1454;
            int x=n<=1361?flick[n-1353]:n<1406?1049+Math.Clamp(n-1380,0,26)*2:
                n<1454?1101+(n-1406):1149+Math.Clamp(n-1454,0,18)*9;
            int y=n<1406?505:n<1454?514:508;
            last=Step(n,x,y,hand?Hand:Arrow);
            var s=timeline.Scene;
            if(n==1361)Check(s is {Cue:Cue.Drop,Landing:3},"Expected a hard release at frame 1361");
            if(n>=1361)
                Check(s==null || s.Value.Cue is Cue.Drop or Cue.Cheer or Cue.Return,"Unexpected counter to orange");
            if(s is {Cue:Cue.Cheer} hop)
            {
                if(prior!=Cue.Cheer){starts++;at=last.Doro;}
                Check(hop.Input.Hand==false && MathF.Abs(last.Doro.X-at.X)<.001f &&
                    MathF.Abs(last.Doro.Y+hop.Air-at.Y)<.001f,"Discovery moved toward the fruit");
                if(hop.Mark<-.9f)marked++;
                maxAir=Math.Max(maxAir,hop.Air);
                cheer++;
            }
            prior=s?.Cue;
        }
        Check(starts==1 && marked>25 && cheer is 50 or 51 && MathF.Abs(maxAir-48*.29f)<.05f,
            $"Discovery count {starts}, marked {marked}, frames {cheer}, lift {maxAir}");
        Check(prior==null && Vector2.Distance(last.Doro,last.Orange)<2*48,"Did not resume ordinary pursuit");
        Console.WriteLine($"Recorded path approximation: {starts} hop, {cheer} samples, {maxAir:F2}px lift at H=48, no orange pounce");
        return 0;
    }
}
