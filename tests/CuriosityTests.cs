using System.Numerics;
using static DoroCursor.PointerKind;
namespace DoroCursor;

// Physical positions and monotonic times only. Each named path starts with a
// fresh timeline. Replay the CSV in order, using the seed, bounds and scale below.
internal static class CuriosityTests
{
    static readonly Rectangle Area=new(0,0,1920,1080);
    static readonly CursorPreferences Prefs=new(90,30);
    sealed class PathRun(string name,int hz,StreamWriter log,int seed=20)
    {
        readonly HandTimeline story=new(seed);
        readonly PointerTrack track=new();
        int index;
        public double Now=>(index-1)/(double)hz;
        public double Tolerance=>1d/hz+HandEngine.Dt+1e-6;
        public Vector2 Tip=new(145,430);
        public Frame Last;
        public Shot? Scene=>story.Scene;
        public bool Running=>story.Motion.Chase.Chasing;
        public void Check(bool valid,string detail)
        {
            if(!valid)throw new InvalidDataException($"curiosity {name} {hz}Hz frame {index-1}: {detail} ({Scene?.Cue})");
        }
        public Shot? Step(PointerKind kind=Hand,bool left=false)
        {
            var input=new PointerSample(Tip,Area,index++/(double)hz,left,Visible:kind.ShowsPet());
            var sample=track.Record(input,kind,Prefs.Height,Prefs.Width);
            Last=story.Step(sample,Prefs);
            var s=Scene;
            log.WriteLine(FormattableString.Invariant($"{name},{hz},{seed},{Now:R},{kind},{left},{Tip.X:R},{Tip.Y:R},{Last.Doro.X:F3},{Last.Doro.Y:F3},{s?.Cue},{s?.Mark:F4},{s?.Air:F3},{s?.Search:F5},{Last.Pose.HeadRoll:F5},{Last.Pose.Sleep.Blink:F4},{sample.Wrist?.X:F3},{sample.Wrist?.Y:F3}"));
            Check(!kind.ShowsPet() || Last.Orange==Tip,"cursor lag");
            Check(kind!=Hand || s==null || s.Value.Wrist==sample.Wrist,"wrong wrist");
            Check(!s.HasValue || s.Value.Input.Hand==(kind==Hand),"stale pointer role");
            Check(kind.ShowsPet() || s==null,"special pointer kept scene");
            return s;
        }
        public double Start(int x)
        {
            if(x==0)Tip.X=775;
            Step(Arrow);
            // Already chasing a moving orange when it turns into a hand.
            if(x>0){
                Tip.X=x;
                for(int i=0;i<Math.Max(1,hz/20);i++)Step(Arrow);
                Check(Running,"setup did not start a chase");
            }else Tip=Last.Doro+Prefs.Height*new Vector2(1.045f,.162f)-HandAnchors.Offset(0,HandAnchors.Size(Prefs.Width));
            Step();
            Check(Scene is {Cue:Cue.Brake},"expected immediate surprise");
            return Now;
        }
        public double Until(Cue cue,PointerKind kind=Hand)
        {
            var start=Now;
            while(Scene?.Cue!=cue && Now-start<14)Step(kind);
            Check(Scene?.Cue==cue,"missing "+cue);
            return Now;
        }
        public void Duration(double from,double wanted,string name)
        {
            Check(Math.Abs(Now-from-wanted)<=Tolerance,$"{name} took {Now-from:F4}s");
        }
    }

    static void Arrival(int hz,int x,StreamWriter log,StreamWriter summary,int seed=20)
    {
        var r=new PathRun(x==0?"arrival-near":$"arrival-{x}",hz,log,seed);
        var start=r.Start(x);
        var origin=r.Last.Doro;
        float mark=0,tilt=0;
        while(r.Scene?.Cue==Cue.Brake && r.Now-start<1){
            mark=Math.Max(mark,r.Scene.Value.Mark);
            tilt=Math.Max(tilt,Math.Abs(r.Last.Pose.HeadRoll));
            r.Step();
        }
        r.Duration(start,.60,"brake");
        r.Check(mark>0 && tilt>0,"missing question or tilt");
        double walk=r.Now;
        float distance=Vector2.Distance(origin,r.Last.Doro);
        if(x==0)r.Check(r.Scene?.Cue==Cue.Search,"extra approach while already in place");
        if(x>0)r.Check(r.Scene?.Cue==Cue.Approach && distance<Vector2.Distance(origin,r.Tip)/2,"ran to the hand before looking");
        double still=0;
        int pauses=0;
        while(r.Scene?.Cue==Cue.Approach && r.Now-walk<10){
            var old=r.Last.Doro;
            r.Step();
            // Count a genuine pause between steps, excluding a stationary end.
            if(Vector2.DistanceSquared(old,r.Last.Doro)<.0001f)still+=1d/hz;
            else{
                if(still>=.05)pauses++;
                still=0;
            }
        }
        r.Check(r.Scene?.Cue==Cue.Search,"expected search after approach");
        double search=r.Now;
        if(x==1850){
            r.Check(search-walk>=2.5-r.Tolerance && search-walk<=3.5+r.Tolerance,"full-screen approach time "+(search-walk));
            r.Check(pauses is 1 or 2,"full-screen pause count "+pauses);
        }
        if(x>0)r.Check(Vector2.Distance(r.Last.Doro,r.Tip)<Vector2.Distance(origin,r.Tip),"walk did not approach");
        var probe=r.Until(Cue.Probe);
        r.Duration(search,2.1,"search");
        var load=r.Until(Cue.Load);
        r.Duration(probe,HandAct.ProbeTime,"probe");
        var leap=r.Until(Cue.Leap);
        r.Duration(load,HandAct.LoadTime,"load");
        var hold=r.Until(Cue.Hold);
        r.Duration(leap,HandAct.LeapTime,"leap");
        summary.WriteLine(FormattableString.Invariant($"{hz},{r.Tip.X:R},{seed},{walk-start:F4},{distance:F3},{search-walk:F4},{pauses},{probe-search:F4},{load-probe:F4},{leap-load:F4},{hold-leap:F4},{hold-start:F4}"));
    }

    static void Leave(Cue stage,int hz,StreamWriter log,bool returnEarly=false,bool midair=false)
    {
        var r=new PathRun($"orange-{stage}-{(returnEarly?"brief":midair?"midair":"stay")}",hz,log);
        r.Start(1850);
        r.Until(stage);
        for(int i=0;i<hz/6;i++)r.Step();
        r.Check(r.Scene?.Cue==stage,"fixture left stage before switch");
        r.Step(Arrow);
        double orange=r.Now;
        if(stage is Cue.Probe or Cue.Load){
            r.Until(Cue.OrangeLoad,Arrow);
            r.Until(Cue.OrangeLeap,Arrow);
            return;
        }
        if(stage==Cue.Brake){
            for(int i=0;i<hz;i++){
                r.Check(r.Scene?.Cue is not (Cue.Cheer or Cue.OrangeLeap or Cue.OrangeLoad),"early exit jumped");
                r.Step(Arrow);
            }
            return;
        }
        // Sample immediately before, at (if representable) and beyond the
        // continuous orange threshold. No prior hand time counts towards it.
        for(int i=1;i<.30*hz-1e-7-(returnEarly?1:0);i++){
            r.Check(r.Scene?.Cue!=Cue.Cheer,"jumped too soon");
            r.Step(Arrow);
        }
        r.Check(r.Scene?.Cue!=Cue.Cheer,"jumped before 300 ms");
        if(returnEarly){
            for(int i=0;i<hz;i++)r.Check(r.Step()?.Cue!=Cue.Cheer,"jumped after brief return");
            r.Until(Cue.Hold);
            return;
        }
        r.Step(Arrow);
        r.Check(r.Scene?.Cue==Cue.Cheer,"missed first eligible jump frame");
        var hop=r.Now;
        r.Duration(orange,.30,"confirmation");
        bool airborne=false;
        var land=Arrow;
        while(r.Scene?.Cue==Cue.Cheer && r.Now-hop<1.2){
            if(r.Scene.Value.Air>0)airborne=true;
            if(midair && r.Now-hop>=.35)land=Hand;
            r.Step(land);
        }
        r.Duration(hop,.84,"cheer");
        r.Check(airborne && (r.Scene?.Air??0)==0,"jump did not land");
        if(midair){
            var resume=r.Now;
            r.Check(r.Scene?.Cue==Cue.Brake,"missing short surprise");
            while(r.Scene?.Cue==Cue.Brake && r.Now-resume<.8)r.Step();
            r.Check(Math.Abs(r.Now-resume-.30)<=r.Tolerance,"unexpected short surprise duration");
            r.Until(Cue.Hold);
        }
        else for(int i=0;i<hz;i++)r.Check(r.Step(Arrow)?.Cue!=Cue.Cheer,"repeat cheer");
    }

    static void Redirect(int hz,StreamWriter log)
    {
        var r=new PathRun("redirect",hz,log);
        r.Start(920);
        r.Until(Cue.Search);
        for(int i=0;i<hz/2;i++)r.Step();
        var old=r.Last.Doro;
        var search=r.Scene!.Value.Search;
        r.Tip+=new Vector2(580,210);
        r.Until(Cue.Follow);
        r.Until(Cue.Search);
        r.Check(Math.Abs(r.Scene!.Value.Search-search)<=r.Tolerance,"search clock not paused during movement");
        r.Check(Vector2.Distance(r.Last.Doro,r.Tip)<Vector2.Distance(old,r.Tip),"lost moving hand");
        r.Until(Cue.Hold);
    }

    static void MovingApproach(int hz,StreamWriter log)
    {
        var r=new PathRun("moving-approach",hz,log);
        r.Start(920);
        r.Until(Cue.Approach);
        var at=r.Last.Doro;
        // Move off the original path, stop and check the actual wrist attachment.
        for(int i=0;i<hz;i++){
            r.Tip+=new Vector2(680,250)/hz;
            var s=r.Step();
            r.Check(s?.Cue is not (Cue.Brake or Cue.Cheer or Cue.Leap),"surprise restarted during movement");
        }
        r.Check(Vector2.Distance(at,r.Tip)>Vector2.Distance(r.Last.Doro,r.Tip),"not following during movement");
        r.Until(Cue.Hold);
        var grip=r.Scene!.Value;
        r.Check(Vector2.Distance(r.Last.Doro,grip.Wrist+grip.Grip.Offset*Prefs.Height)<.01f,"missed current wrist");
    }

    static void ClickOnReturn(Cue stage,int hz,StreamWriter log)
    {
        var r=new PathRun("press-"+stage,hz,log);
        r.Start(920);
        r.Until(stage);
        r.Step(Arrow);
        r.Step(Arrow,true);
        r.Check(r.Last.Pose.Jaw>0 && r.Scene==null,"lost fresh press on orange");
        r.Step(Arrow);
        for(int i=0;i<hz;i++)r.Check(r.Step(Arrow)?.Cue!=Cue.Cheer,"pending hop after a click");
    }

    static void Interruptions(int hz,StreamWriter log)
    {
        var r=new PathRun("text",hz,log);
        r.Start(940);
        r.Until(Cue.Search);
        r.Step(Text);
        r.Check(r.Step() is {Cue:Cue.Brake,Clicks:0,FingerYaw:0},"old hand after text");
    }

    static void Drag(int hz,StreamWriter log)
    {
        var drag=new PathRun("drag",hz,log);
        drag.Step(Arrow);
        drag.Step(Arrow,true);
        drag.Tip.X+=200;
        drag.Step(Arrow,true);
        for(int i=0;i<hz;i++){
            drag.Tip.X+=420f/hz;
            drag.Check(drag.Step(Hand,true)==null,"interrupted held drag");
        }
        drag.Check(drag.Step()?.Cue==Cue.Brake,"no curiosity after release");
    }

    static void Skim(int hz,StreamWriter log)
    {
        var pass=new PathRun("skim",hz,log);
        pass.Step(Arrow);
        int starts=0;
        bool braking=false;
        for(int i=0;i<hz;i++){
            pass.Tip.X+=1250f/hz;
            var s=pass.Step(i*10/hz%2==0?Hand:Arrow);
            bool b=s?.Cue==Cue.Brake;
            if(b && !braking)starts++;
            pass.Check(s?.Cue!=Cue.Cheer,"jumped on skim");
            braking=b;
        }
        pass.Check(starts==1,"braked "+starts+" times during rapid crossing");
    }

    internal static int Run(string folder)
    {
        using var log=new StreamWriter(Path.Combine(folder,"curiosity.csv"));
        using var summary=new StreamWriter(Path.Combine(folder,"arrival.csv"));
        log.WriteLine("path,hz,seed,time,pointer,left,tipX,tipY,bodyX,bodyY,cue,mark,air,search,headRoll,blink,wristX,wristY");
        summary.WriteLine("hz,tipX,seed,brakeSeconds,driftPx,walkSeconds,pauses,searchSeconds,probeSeconds,loadSeconds,leapSeconds,totalSeconds");
        List<string> failures=[];
        int total=0;
        void Test(Action fn)
        {
            total++;
            try{fn();}
            catch(InvalidDataException error){failures.Add(error.Message);}
        }
        foreach(int hz in new[]{30,60,120,144,240}){
            foreach(int x in new[]{0,920,1850})Test(()=>Arrival(hz,x,log,summary));
            foreach(var stage in new[]{Cue.Brake,Cue.Approach,Cue.Search,Cue.Probe,Cue.Load})
                Test(()=>Leave(stage,hz,log));
            foreach(var stage in new[]{Cue.Brake,Cue.Approach,Cue.Search,Cue.Probe,Cue.Load})
                Test(()=>ClickOnReturn(stage,hz,log));
            Test(()=>Leave(Cue.Approach,hz,log,returnEarly:true));
            Test(()=>Leave(Cue.Search,hz,log,midair:true));
            Test(()=>Leave(Cue.Search,hz,log,returnEarly:true));
            Test(()=>MovingApproach(hz,log));
            Test(()=>Redirect(hz,log));
            Test(()=>Interruptions(hz,log));
            Test(()=>Drag(hz,log));
            Test(()=>Skim(hz,log));
        }
        foreach(int seed in Enumerable.Range(0,24).Where(value=>value!=20))
            Test(()=>Arrival(120,1850,log,summary,seed));
        Console.WriteLine($"Curiosity: {total-failures.Count}/{total} groups passed.");
        if(failures.Count>0)throw new InvalidDataException(string.Join(Environment.NewLine,failures));
        return 0;
    }
}
