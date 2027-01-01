using System.Numerics;
namespace DoroCursor;

// Exercise live transitions on a negative-coordinate screen without a window.
internal static class SkimTests
{
    static readonly Rectangle Screen=new(-1920,-180,1920,1080);
    static void Check(bool ok,string tag)
    {
        if(!ok)throw new InvalidDataException("skim "+tag);
    }
    public static int Run(string folder)
    {
        using var log=new StreamWriter(Path.Combine(folder,"skim.csv"));
        log.WriteLine("hz,linkMs,height,step,kind,tipX,brakeX,actualX,slidePx,question,state");
        float maxSlide=0;
        int trials=0;
        foreach(int hz in new[]{30,60,120,144})
        foreach(int ms in new[]{50,100,150})
        foreach(var prefs in new[]{new CursorPreferences(),new(178,60,90,115)})
        {
            var track=new PointerTrack();
            var story=new HandTimeline(20);
            Vector2 initial=default;
            float mark=0;
            int start=(int)Math.Round(.18*hz),duration=(int)Math.Round(hz*ms/1000d),gap=(int)Math.Round(.05*hz);
            for(int i=0;i<start+3*(duration+gap)+.09*hz;i++)
            {
                double t=i/(double)hz;
                int offset=i-start;
                bool hand=offset>=0 && offset<3*(duration+gap) && offset%(duration+gap)<duration;
                var kind=hand?PointerKind.Hand:PointerKind.Arrow;
                var input=new PointerSample(new(-1730+1950*(float)t,320),Screen,t,false);
                var sample=track.Record(input,kind,prefs.Height,prefs.Width);
                var model=story.Step(sample,prefs);
                Check(model.Orange==sample.Tip,"hotspot");
                if(i==start)initial=model.Doro;
                if(i<start)continue;
                var s=story.Scene;
                float slide=Vector2.Distance(initial,model.Doro);
                maxSlide=Math.Max(maxSlide,slide);
                Check(s is {Cue:Cue.Brake} && s.Value.Mark>=mark && slide<=.166f*prefs.Height,"repeated brake or jump");
                mark=s!.Value.Mark;
                log.WriteLine(FormattableString.Invariant($"{hz},{ms},{prefs.Height},{i},{kind},{sample.Tip.X:F3},{initial.X:F3},{model.Doro.X:F3},{slide:F5},{mark:F6},{s?.Cue}"));
            }
            Check(mark>.95f,"lost question");
            trials++;
            if(ms==50)Dwell(hz,prefs);
        }
        Console.WriteLine($"H07 {trials} skim paths, one brake, peak slide {maxSlide:F3}px");
        SleepAndButtons();
        return 0;
    }

    static void Dwell(int hz,CursorPreferences prefs)
    {
        var track=new PointerTrack();
        var story=new HandTimeline(20);
        var parked=new PointerTrack();
        var still=new HandTimeline(20);
        for(int i=0;i/(double)hz<.72;i++)
        {
            double t=i/(double)hz;
            var sample=parked.Record(new(new(-930,280),Screen,t,false),PointerKind.Hand,prefs.Height,prefs.Width);
            still.Step(sample,prefs);
            Check((still.Scene?.Cue==Cue.Brake)==(t<.60),"stationary threshold "+hz);
        }
        double stop=0,activation=0;
        bool reached=false;
        for(int i=0;i<12*hz;i++)
        {
            double t=i/(double)hz;
            var input=new PointerSample(new(-1720+Math.Min(1240,2300*(float)t),300),Screen,t,false);
            bool hand=t>=.10;
            var sample=track.Record(input,hand?PointerKind.Hand:PointerKind.Arrow,prefs.Height,prefs.Width);
            var model=story.Step(sample,prefs);
            if(!hand)continue;
            var s=story.Scene!.Value;
            Check(s.Input.Tip==input.Position && s.Wrist==sample.Wrist && model.Orange==input.Position,"physical wrist");
            if(s.Speed>=.94f && activation==0)stop=t;
            if(s.Cue==Cue.Search && activation==0)activation=t;
            if(s.Cue==Cue.Hold){reached=true;break;}
        }
        Check(stop>.50 && activation-stop>=.30-1d/hz-1e-6 && reached,
            $"dwell {hz}Hz {stop:F3} -> {activation:F3} / hold {reached}");
    }

    static void SleepAndButtons()
    {
        var track=new PointerTrack();
        var story=new HandTimeline(20);
        var prefs=new CursorPreferences();
        Frame Push(double seconds,PointerKind kind,bool left=false)
        {
            var input=new PointerSample(new(-960,300),Screen,seconds,left,Visible:kind.ShowsPet());
            return story.Step(track.Record(input,kind,prefs.Height,prefs.Width),prefs);
        }
        Push(0,PointerKind.Arrow);
        Push(.01,PointerKind.Hand,true);
        Push(.09,PointerKind.Arrow,true);
        Push(.12,PointerKind.Arrow);
        Check(!story.Motion.Attached && !story.Motion.Dragging && story.Motion.HeartCount==0,"crossed press replayed");
        Push(.14,PointerKind.Hand);
        Push(.38,PointerKind.Hand);
        Push(.39,PointerKind.Text);
        Check(story.Scene==null,"special cursor kept hand");
        Push(.4,PointerKind.Hand);
        Push(.51,PointerKind.Hand);
        Check(story.Scene is {Cue:Cue.Brake},"stale wait after hidden");
        Push(.53,PointerKind.Arrow);
        for(int i=1;i<=3;i++)Push(.53+i*.15,PointerKind.Arrow);
        Push(92,PointerKind.Arrow);
        var sleeping=Push(92.1,PointerKind.Hand);
        Check(sleeping.Pose.Sleep.Act==SleepAct.Asleep && story.Scene==null,"interrupted sleep");
    }
}
