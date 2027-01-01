using System.Numerics;
using static System.MathF;
using static DoroCursor.HandEngine;
namespace DoroCursor;

// Synthetic clock and local model only. No hooks, real button events or desktop cursor.
internal static class PlayTests
{
    static readonly Vector2 Tip=Home-Palm;
    static void Check(bool ok,string message)
    {
        if(!ok)throw new InvalidDataException("07 "+message);
    }

    internal static int Run(string folder)
    {
        using var report=new StreamWriter(Path.Combine(folder,"play.txt"));
        report.WriteLine("Synthetic 120 Hz, 60 Hz physical-coordinate replay and boundary samples. No OS input.");
        Idle(folder,report);
        Limits(folder);
        Play(folder,report);
        return 0;
    }

    static void Idle(string folder,StreamWriter report)
    {
        using var log=new StreamWriter(Path.Combine(folder,"idle.csv"));
        log.WriteLine("seed,round,index,action,startSeconds,intervalSeconds,peak,firstBlink,durationBlink");
        for(int seed=0;seed<24;seed++)
        {
            var e=new HandEngine(seed);
            e.ForceCatch(Home);
            int tick=0,start=0,blink=0,eyesOpen=0,done=0,prior=0;
            List<int> order=[];
            float peak=0,interval=0;
            while(done<8 && ++tick<6400)
            {
                var s=e.Tick(new(Tip));
                var g=s.Grip;
                Check(s.Cue==Cue.Hold && s.Model.Pose.Jaw==0 && s.Clicks==0,"disturbed idle");
                if(blink==0 && g.Blink>0)blink=tick;
                if(blink>0 && eyesOpen==0 && g.Blink==0)eyesOpen=tick;
                if(s.Idle!=0 && prior==0)
                {
                    interval=(tick-start)*Dt;
                    Check(interval>=3 && interval<=6+Dt,"idle interval");
                    Check(order.Count==0 || order[^1]!=s.Idle,"repeated idle");
                    order.Add(s.Idle);
                    start=tick;
                    peak=0;
                }
                if(s.Idle!=0)
                    peak=Max(peak,s.Idle switch {1=>Abs(g.Legs),2=>g.Rub*g.Blink,3=>g.Look,4=>g.Climb,_=>0});
                if(s.Idle==0 && prior!=0)
                {
                    Check(peak>.7f,"action did not animate");
                    log.WriteLine(FormattableString.Invariant($"{seed},{done/4+1},{done%4+1},{prior},{start*Dt:F5},{interval:F5},{peak:F5},{blink*Dt:F5},{(eyesOpen-blink)*Dt:F5}"));
                    ++done;
                }
                prior=s.Idle;
            }
            Check(done==8 && order.Chunk(4).All(batch=>batch.Order().SequenceEqual([1,2,3,4])),"shuffle bag");
            Check(blink*Dt>=.8f && blink*Dt<=1.8f+Dt && Abs((eyesOpen-blink)*Dt-.16f)<=Dt,"first blink");
        }

        foreach(bool press in new[]{true,false})
        {
            var e=new HandEngine();
            e.ForceCatch(Home);
            for(int i=0;i<730 && e.Current.Idle==0;i++)e.Tick(new(Tip));
            Check(e.Current.Idle!=0,"expected idle");
            var input=new InputPoint(press?Tip:Tip+new Vector2(H*.38f,0),Left:press);
            Check(e.Tick(input).Idle==0,"interrupt");
            int steps=0;
            while(++steps<1050 && e.Tick(input with {Left=false}).Idle==0){ }
            Check(steps>=360 && steps<1050,"idle interrupted and immediately replayed");
            report.WriteLine(FormattableString.Invariant($"Idle reset after {(press?"press":"motion")} at {steps*Dt:F4}s including settle time"));
        }
        report.WriteLine("24 seeds, 2 bags each, 192 actions. Four distinct actions per bag, no consecutive duplicates.");
    }

    static void Limits(string folder)
    {
        using var log=new StreamWriter(Path.Combine(folder,"tap-limits.csv"));
        log.WriteLine("case,physicalHeight,testValue,downEdges,upEdges,taps,scramble");
        void Result(SwingDynamics d,string name,int height,double value,int pairs,int taps)
        {
            log.WriteLine(FormattableString.Invariant($"{name},{height},{value:F6},{pairs},{pairs},{d.Taps},{d.Scrambling}"));
            Check(d.Taps==taps && d.Scrambling==(taps==5),$"{name} {height} {value}: expected {taps}, got {d.Taps}");
        }
        static void Advance(SwingDynamics d,double seconds,bool left=false)
        {
            int count=(int)Math.Ceiling(seconds*120);
            for(int k=0;k<count;k++)d.Step((float)(seconds/count),Home,left,Arena,H,default);
        }
        foreach(int sign in new[]{-1,0,1})
        {
            double hold=.42+sign*.0001;
            var d=new SwingDynamics(default,20);
            Advance(d,Dt,true);
            Advance(d,hold-Dt,true);
            Advance(d,Dt);
            Result(d,"heldSeconds",H,hold,1,sign>0?0:1);
            foreach(int height in new[]{48,90,178,180})
            {
                float pixel=H/(float)height;
                float excursion=Max(.055f*H,4*pixel)+sign*.01f*pixel;
                d=new SwingDynamics(default,20,false,pixel);
                Advance(d,Dt,true);
                d.Step(Dt,Home+new Vector2(excursion,0),true,Arena,H,new(excursion,0));
                Advance(d,Dt,true); // A drag remains invalid even after returning.
                Advance(d,Dt);
                Result(d,"maxTravelPx",height,excursion/pixel,1,sign>0?0:1);
            }
            double span=3+sign*.0001;
            d=new SwingDynamics(default,20);
            for(int i=0;i<5;i++)
            {
                if(i!=0)Advance(d,span/4-2*Dt);
                Advance(d,Dt,true);
                Advance(d,Dt);
                if(i<4)Check(!d.Scrambling && d.Taps==i+1,"premature scramble");
            }
            Result(d,"releaseSpanSeconds",H,span,5,sign>0?4:5);
        }
        // Multiplying absolute physical positions by 178/H before subtracting
        // can round a four-pixel step up when the origin is not zero.
        foreach(int x in new[]{-650,650,1915})
        {
            var timeline=new HandTimeline(20);
            var track=new PointerTrack();
            var bounds=new Rectangle(x<0?-2560:0,0,2560,1440);
            int step=0;
            Shot Sample(int offset=0,bool left=false)
            {
                var point=new PointerSample(new(x+offset,300),bounds,step++/60d,left);
                timeline.Step(track.Record(point,PointerKind.Hand,48,16),new CursorPreferences(48,16));
                return timeline.Scene??throw new InvalidDataException("07 missing hand scene");
            }
            while(step<810 && Sample().Cue!=Cue.Hold){ }
            Check(timeline.Scene?.Cue==Cue.Hold,"translated entry");
            Sample(0,true);
            var valid=Sample(4);
            log.WriteLine($"translatedX{x},48,4,1,1,{valid.Clicks},{valid.Scramble}");
            Check(valid.Clicks==1,$"translatedX{x} four physical pixels");
            Sample(0,true);
            Sample(5,true);
            var invalid=Sample();
            log.WriteLine($"translatedX{x},48,5,2,2,{invalid.Clicks},{invalid.Scramble}");
            Check(invalid.Clicks==1,$"translatedX{x} five physical pixels and back");
        }
        var slow=new SwingDynamics(default,20);
        for(int i=0;i<5;i++)
        {
            Advance(slow,.1,true);
            Advance(slow,.9);
            Check(!slow.Scrambling && slow.Taps<=3,"slow taps");
        }
        Result(slow,"slowIntervals",H,1,5,3);
        float before=slow.Slip;
        Advance(slow,.25);
        Check(slow.Slip<before && slow.Slip>.043f,"expiry should ease");
        Advance(slow,3);
        Check(slow.Taps==0 && slow.Slip<.001f,"expired taps");
    }

    static void Play(string folder,StreamWriter report)
    {
        using var log=new StreamWriter(Path.Combine(folder,"play.csv"));
        log.WriteLine("tick120,tipX,primary,secondary,taps,scrambling,grip,stretch,slipH,kick,climb");
        var e=new HandEngine();
        int tick=0,downs=0,ups=0,rightEdges=0,climbs=0;
        InputPoint old=default;
        Shot Step(bool left=false,bool right=false,float offset=0)
        {
            var input=new InputPoint(Tip+new Vector2(offset,0),Left:left,Right:right);
            if(left!=old.Left){if(left)downs++;else ups++;}
            if(right!=old.Right)rightEdges++;
            old=input;
            bool climbing=e.Current.Scramble;
            var s=e.Tick(input);
            if(s.Scramble && !climbing)climbs++;
            var g=s.Grip;
            log.WriteLine(FormattableString.Invariant($"{tick++},{input.Tip.X:F3},{left},{right},{s.Clicks},{s.Scramble},{g.Grip:F6},{g.Stretch:F6},{g.Slip:F6},{g.Kick:F6},{g.Climb:F6}"));
            Check(s.Cue==Cue.Hold && s.Model.Pose.Jaw==0 && s.Model.Orange==input.Tip,"unexpected release or changed expression");
            return s;
        }
        // Start pressing before the natural catch. The first release is not a tap.
        for(int k=0;k<1200 && e.State!=Cue.Hold;k++)e.Tick(new(Tip,Left:true));
        Check(e.State==Cue.Hold,"natural grip");
        old=new(Tip,Left:true);
        Check(Step().Clicks==0,"pre-held release");
        for(int i=0;i<90;i++)Check(Step(right:i%10<5).Clicks==0,"right button");
        for(int i=0;i<96;i++)Step(true);
        Check(e.Current.Grip.Grip>.95f && e.Current.Grip.Stretch<.91f,"press did not tighten");
        var rebound=Enumerable.Range(0,85).Select(_=>Step().Grip.Stretch).ToArray();
        int peaks=Enumerable.Range(1,rebound.Length-2).Count(i=>rebound[i]>1.005f && rebound[i]>rebound[i-1] && rebound[i]>=rebound[i+1]);
        Check(peaks==2 && Abs(rebound[^1]-1)<.002f && e.Current.Clicks==0,"long hold / two rebounds "+peaks);
        for(int i=0;i<=36;i++)Step(true,offset:60*Sin(PI*i/36));
        Check(Step().Clicks==0,"drag out and back");
        for(int i=0;i<145;i++)Step();
        for(int i=1;i<=5;i++)
        {
            for(int j=0;j<12;j++)Step(true);
            var release=Step();
            Check(release.Clicks==i && release.Scramble==(i==5),"tap "+i);
            if(i==5)break;
            for(int j=0;j<30;j++)Step();
            Check(Abs(e.Current.Grip.Slip-i*.022f)<.001f,"incremental slip");
        }
        var frames=new List<Shot>();
        while(e.Current.Scramble && frames.Count<180)
        {
            frames.Add(e.Current);
            Step(frames.Count<=60 && frames.Count%12<6);
        }
        float slip=frames.Max(s=>s.Grip.Slip);
        Check(Abs(slip-.14f)<.002f && frames.Max(s=>s.Grip.Kick)>.95f && frames.Max(s=>s.Grip.Climb)>.9f,"fifth tap motion");
        Check(climbs==1 && frames.All(s=>s.Clicks==5 && s.Idle==0) && e.Current.Clicks==0 &&
            Abs(frames.Count*Dt-1.13f)<.015f,"climb retrigger or duration");
        Stars(folder,frames[28]);
        report.WriteLine(FormattableString.Invariant($"Natural catch, one pre-held release. Recorded primary down/up {downs}/{ups}, secondary edges {rightEdges}, rebounds {peaks}, climbs {climbs}, duration {frames.Count*Dt:F5}s, max slip {slip:F6}H."));
        for(int i=0;i<5;i++){Step(true);Step();}
        Check(e.Current.Scramble,"new round");
        var hidden=e.Tick(new(Tip,false,Special:true));
        Check(hidden.Cue==Cue.Hidden && hidden.Clicks==0 && !hidden.Scramble,"leave mid-climb");
        Check(climbs==2 && downs+1==ups && rightEdges==18,"edge totals");
        report.WriteLine($"Including the second round interrupted by hiding: primary down/up {downs}/{ups}, secondary edges {rightEdges}, climbs started {climbs}, completed 1, cancelled 1. First press predates this log.");
    }

    static void Stars(string folder,Shot s)
    {
        using var renderer=new Renderer(){Studio=true};
        using var canvas=new PetCanvas();
        // Hold every pose parameter fixed. Only the animation clock changes,
        // so a non-identical render confirms breathing and subtle head movement.
        var neutral=s with {Grip=new GripPose(0,1),Scramble=false,Clock=0,BodyYaw=0,FingerYaw=0};
        renderer.DrawFinger(neutral.Model,0,false);
        using var a=(Bitmap)canvas.Actor(renderer,neutral).Clone();
        var b=canvas.Actor(renderer,neutral with {Clock=.75f});
        int changed=0;
        for(int y=0;y<b.Height;y+=2)
        for(int x=0;x<b.Width;x+=2)
            if(a.GetPixel(x,y)!=b.GetPixel(x,y))changed++;
        Check(changed>10,"frozen suspended puppet");
        renderer.DrawFinger(s.Model,s.FingerYaw,s.Input.Left);
        var image=canvas.Actor(renderer,s);
        image.Save(Path.Combine(folder,"climb-stars.png"),System.Drawing.Imaging.ImageFormat.Png);
        for(int k=0;k<3;k++)
        {
            int x=image.Width/2+(int)Round(H*(.55f+.088f*k)),y=image.Height/2+(int)Round(H*(.35f-.19f*k));
            var c=image.GetPixel(x,y);
            Check(c.A>180 && c.R>220 && c.G>115 && c.B<120,"missing star "+k);
        }
    }
}
