using System.Globalization;
using System.Numerics;
using static DoroCursor.HandEngine;
using static System.MathF;

namespace DoroCursor;

// 03. Offline inputs only. Probe and OrangeLoad are the two hand-off points to 04.
internal static class SearchTests
{
    static readonly InputPoint Hand=new(Home-Palm);
    static readonly Vector2 Nearby=new(483,345);
    static InputPoint Shift(float x)=>Hand with { Tip=Hand.Tip+new Vector2(x,0) };
    static void Check(bool ok,string name)
    {
        if(!ok)throw new InvalidDataException("03 "+name);
    }
    static Shot Advance(HandEngine engine,int count)
    {
        Shot s=default;
        for(int i=0;i<count;i++)s=engine.Tick(Hand);
        return s;
    }

    public static int Run(string folder)
    {
        var story=Replay(folder);
        Travel(story);
        Timing(folder);
        Follows(folder);
        Poses(folder,story);
        return 0;
    }

    // Compare the actual outputs frame by frame with the 0.1.5 reference in card 01.
    static List<Shot> Replay(string folder)
    {
        using var input=new StreamReader(typeof(SearchTests).Assembly.GetManifestResourceStream("story.csv")!);
        using var trace=new StreamWriter(Path.Combine(folder,"search-story.csv"));
        trace.WriteLine("tick120,referenceCue,cue,wristErrorPx,bodyX,bodyY,smoothHps,searchSec,mark,airH");
        var engine=new HandEngine(20,new(166,302));
        var frames=new List<Shot>();
        var phases=new List<Cue>();
        int mismatches=0;
        float error=0;
        input.ReadLine();
        while(input.ReadLine() is string line)
        {
            var c=line.Split(',');
            if(c[0]!="2")break;
            float Number(int i)=>float.Parse(c[i],CultureInfo.InvariantCulture);
            var point=new InputPoint(new(Number(3),Number(4)),c[2]=="Hand",bool.Parse(c[5]),Right:bool.Parse(c[6]));
            var s=engine.Tick(point);
            if(s.Cue.ToString()!=c[10])mismatches++;
            if(phases.Count==0 || phases[^1]!=s.Cue)phases.Add(s.Cue);
            float delta=Vector2.Distance(s.Wrist,new(Number(8),Number(9)));
            error=Max(error,delta);
            if(s.Cue is Cue.Wait or Cue.Approach or Cue.Brake)
                Check(s.Search==0 && s.Mark==0,"early search");
            trace.WriteLine(FormattableString.Invariant($"{c[1]},{c[10]},{s.Cue},{delta:F6},{s.Model.Doro.X:F3},{s.Model.Doro.Y:F3},{s.Speed:F5},{s.Search:F6},{s.Mark:F4},{s.Air/H:F5}"));
            frames.Add(s);
        }
        Check(frames.Count==492 && error<.01f && mismatches==0,"scene 02 cue / wrist drift "+mismatches+" / "+error);
        Check(phases.SequenceEqual([Cue.Orange,Cue.Wait,Cue.Orange,Cue.Wait,Cue.Approach,Cue.Brake,Cue.Search,Cue.Cheer,Cue.Orange]),"scene 02 phases");
        Check(frames[88].Model.Doro.X-frames[64].Model.Doro.X>70,"fast pass froze");
        int start=frames.FindIndex(s=>s.Cue==Cue.Brake),stop=frames.FindIndex(s=>s.Cue==Cue.Search);
        Vector2 at=frames[start].Model.Doro,slide=frames[stop].Model.Doro-at;
        var brace=frames[start+25].Model.Pose;
        Check(stop-start==36 && slide.Length()/H is >.1f and <=.1651f && Vector2.Dot(slide,at-frames[start-1].Model.Doro)>0,"brake distance / direction");
        Check(Vector2.Distance(frames[start+32].Model.Doro,frames[stop].Model.Doro)<.01f &&
            brace.Plant==1 && brace.Lean<0 && brace.LandSquash>.05f && frames[stop].Model.Pose.HeadPitch>brace.HeadPitch,"brace / settle / look up");
        var joy=frames.Where(s=>s.Cue==Cue.Cheer).ToArray();
        var peak=joy.MaxBy(s=>s.Air);
        Check(Abs(joy.Length*Dt-.84f)<=Dt && Abs(peak.Air/H-.29f)<.001f && peak.Mark<0 &&
            peak.Model.Pose.HeadPitch>0 && peak.Model.Pose.Kick.Length()>1 && joy[12].Model.Pose.LandSquash>.04f &&
            joy[77].Model.Pose.LandSquash>.07f && joy[77].Model.Pose.Sleep.Blink>.9f && joy[^1].Mark>-.01f,"joy");
        Console.WriteLine($"H07-H10 02: {frames.Count} steps, cue mismatches {mismatches}, max wrist error {error:F5}px, brake {slide.Length()/H:F4}H / {(stop-start)*Dt:F3}s, cheer {peak.Air/H:F4}H");
        return frames;
    }


    static void Travel(List<Shot> scene)
    {
        // Reconstruct the foot cycle from the observed displacements, not absolute time.
        var gait=new Gait();
        var paces=new HashSet<Pace>();
        var last=new Vector2(166,302);
        float maxStep=0,peakTurn=0;
        for(int i=0;scene[i].Cue!=Cue.Brake;i++)
        {
            var s=scene[i];
            var delta=s.Model.Doro-last;
            maxStep=Max(maxStep,delta.Length());
            var predicted=gait.Apply(new Pose(),delta,Dt,H,850,false,delta.LengthSquared()>.00001f);
            paces.Add(gait.Pace);
            if(s.Cue==Cue.Approach)
                Check(Vector4.Distance(predicted.Swing,s.Model.Pose.Swing)<.001f &&
                    Vector4.Distance(predicted.Lift,s.Model.Pose.Lift)<.001f,"gait phase "+i);
            last=s.Model.Doro;
        }
        Check(maxStep<4.7f && paces.IsSupersetOf([Pace.Walk,Pace.Trot,Pace.Sprint]),"pace bands");
        foreach(int side in new[]{-1,1})
        {
            var input=Shift(side<0?-545:490);
            var e=new HandEngine(20,new(640,345));
            var s=e.Tick(input);
            for(int i=1;i<240 && s.Cue!=Cue.Search;i++)
            {
                var prior=s;
                s=e.Tick(input);
                peakTurn=Max(peakTurn,Abs(s.Model.Pose.Yaw-prior.Model.Pose.Yaw));
                Check(Vector2.Distance(s.Model.Doro,prior.Model.Doro)<4.7f,"teleport");
            }
            Check(s.Cue==Cue.Search && (s.Wrist.X-s.Model.Doro.X)*side/H is >.9f and <1.2f &&
                  s.Model.Pose.Yaw*side>0,"edge observation "+side);
            for(int i=0;i<Round(s.Duration*.23f/Dt);i++)s=e.Tick(input);
            Check(s.Model.Pose.HeadRoll*side>.32f,"mirrored head tilt");
        }
        Check(peakTurn<=6.5f*Dt+.00001f,"turn discontinuity");
        Console.WriteLine($"H08 walk / trot / sprint, max step {maxStep:F3}px, mirrored peak turn {peakTurn*180/PI:F3} deg/step");
    }

    static void Timing(string folder)
    {
        using var log=new StreamWriter(Path.Combine(folder,"search-boundaries.csv"));
        log.WriteLine("test,ticks,seconds,actualCue,searchSec");
        void Row(string tag,int ticks,Shot shot)=>log.WriteLine(FormattableString.Invariant($"{tag},{ticks},{ticks/(double)TicksPerSecond:F7},{shot.Cue},{shot.Search:F7}"));
        Check(Slow(BitDecrement(.94f)) && !Slow(.94f) && !Slow(BitIncrement(.94f)),"strictly below 0.94H/s");
        var gate=new HandEngine(20,Nearby);
        for(int i=1;i<=37;i++)
        {
            var s=gate.Tick(Hand);
            Check(s.Cue==(i<36?Cue.Wait:Cue.Search) && s.Model.Doro==Nearby,"near threshold "+i);
            if(i>=35)Row("slow",i,s);
        }
        gate=new HandEngine(20,Nearby);
        Advance(gate,35);
        int slow=0;
        for(int i=1;i<=48;i++)
        {
            var s=gate.Tick(Shift(20));
            if(i==1)Check(s.Speed>.94f,"interruption");
            slow=s.Speed<.94f?slow+1:0;
            Check(s.Cue==(slow<36?Cue.Wait:Cue.Search),"continuous slow gate "+i);
            if(slow==36){Row("after-stop",i,s);break;}
        }
        Check(slow==36,"slow gate did not rearm");
        var walk=new HandEngine(20,new(383,345));
        var quiet=Advance(walk,36);
        Check(quiet.Cue==Cue.Search && quiet.Model.Doro.X>410 && quiet.Model.Pose.Plant==0,"natural stop");
        foreach(int ticks in new[]{10,50,80})
        {
            var e=new HandEngine(20,new(183,345));
            var before=Advance(e,ticks);
            Check(before.Cue==(ticks==10?Cue.Wait:ticks==50?Cue.Approach:Cue.Brake),"pre-search setup");
            var end=e.Tick(Hand with{Hand=false});
            Check(end.Cue==Cue.Orange && end.Search==0,"leave "+before.Cue);
            Row("leave-"+before.Cue,ticks,end);
        }
        foreach(int seed in new[]{0,20})
        foreach(int ticks in new[]{59,60,61,179,180,181})
        {
            var e=new HandEngine(seed,Nearby);
            var before=Advance(e,36+ticks);
            var end=e.Tick(Hand with{Hand=false});
            Row("seed-"+seed,ticks,end);
            Check(Abs(before.Search-ticks*Dt)<.00001f &&
                end.Cue==(ticks<60?Cue.Orange:ticks<=180?Cue.Cheer:Cue.OrangeLoad),"interrupt "+ticks);
            if(ticks==60 || ticks==181)
            {
                var again=e.Tick(Hand);
                Check(again.Cue==Cue.Wait && again.Search==0 && again.Duration!=before.Duration,"restart on new hand");
            }
        }
    }

    static void Follows(string folder)
    {
        using var log=new StreamWriter(Path.Combine(folder,"search-follow.csv"));
        log.WriteLine("input,tick120,bodyX,bodyY,tipX,cue,smoothHps,searchSec,durationSec,mark");
        void Row(string tag,int i,Shot s)=>log.WriteLine(FormattableString.Invariant($"{tag},{i},{s.Model.Doro.X:F3},{s.Model.Doro.Y:F3},{s.Input.Tip.X:F3},{s.Cue},{s.Speed:F5},{s.Search:F6},{s.Duration:F6},{s.Mark:F3}"));

        // Compensate the rotating wrist, then bracket the three displacement thresholds.
        var origin=Advance(new HandEngine(20,Nearby),181).Wrist-new Vector2(1.045f,.162f)*H;
        foreach(float gap in new[]{.189f,.191f,.269f,.271f})
        {
            var sample=new HandEngine(20,Nearby);
            Advance(sample,180);
            float step=Sqrt(Pow(gap*H,2)-Pow(origin.Y-Nearby.Y,2))+Nearby.X-origin.X;
            var result=sample.Tick(Shift(step));
            Row("jump-"+gap.ToString("F3",CultureInfo.InvariantCulture),1,result);
            Check(result.Speed>2.3f && result.Cue==(gap>.27f?Cue.Follow:Cue.Search) &&
                (result.Model.Doro!=Nearby)==(gap>.19f && gap<.27f),"displacement priority "+gap);
        }
        var moving=new HandEngine(20,Nearby);
        var last=Advance(moving,180);
        int count=0;
        while(last.Cue==Cue.Search && count<180)
        {
            var step=moving.Tick(Shift(++count*2.7f));
            Row("steady",count,step);
            float gap=Vector2.Distance(last.Model.Doro,step.Wrist-new Vector2(1.045f,.162f)*H)/H;
            Check(step.Speed<2.3f && step.Cue==(gap>.76f?Cue.Follow:Cue.Search),"large but slow "+count);
            last=step;
        }
        Check(last.Cue==Cue.Follow,"large displacement ignored");

        var e=new HandEngine(20,Nearby);
        var before=Advance(e,36+144);
        var s=e.Tick(Shift(17));
        Row("micro",0,s);
        Check(s.Cue==Cue.Search && s.Model.Doro==before.Model.Doro && s.Mark==1 &&
            s.Search>before.Search && s.Model.Pose.HeadYaw!=before.Model.Pose.HeadYaw,"micro");
        for(int i=1;i<120;i++)
        {
            var prior=s;
            s=e.Tick(Shift(17+i*.625f));
            Row("walk",i,s);
            Check(s.Cue==Cue.Search && s.Search>prior.Search && s.Duration==before.Duration && s.Mark==1,"slow walk");
        }
        Check(s.Model.Doro.X>before.Model.Doro.X+50,"no walking");
        var saved=s;
        int k=0;
        do
        {
            s=e.Tick(Shift(400));
            Row("catch-up",++k,s);
            Check(s.Search==saved.Search && s.Duration==saved.Duration && s.Mark==1,"lost progress");
        }while(s.Cue==Cue.Follow && k<220);
        Check(k>20 && s.Cue==Cue.Search && s.Speed<1.6f && e.Tick(Shift(400)).Search>saved.Search,"resume");
        // Keep the target out of reach for two seconds after 1.2 s of searching.
        e=new HandEngine(20,Nearby);
        before=Advance(e,36+144);
        InputPoint hand=Hand;
        for(int i=0;i<240;i++)
        {
            hand=Shift(i/60%2==0?400:-400);
            s=e.Tick(hand);
            Row("chase",i,s);
            Check(s.Cue==Cue.Follow && s.Search==before.Search && s.Duration==before.Duration,"long chase "+i);
        }
        Check(e.Tick(hand with{Hand=false}).Cue==Cue.Cheer,"paused time crossed 1.5s");
        Console.WriteLine($"H11 micro fixed, walk +{saved.Model.Doro.X-before.Model.Doro.X:F2}px, saved {saved.Search:F4}s for {k-1} follow steps, 1.2s + 2s chase -> Cheer");
    }

    static void Poses(string folder,List<Shot> story)
    {
        using var log=new StreamWriter(Path.Combine(folder,"search-seeds.csv"));
        log.WriteLine("seed,durationSec,ticks,blink,tiltDeg,leftYaw,rightYaw,sniff1,sniff2,pat1,pat2,lockPitch");
        var durations=new HashSet<float>();
        for(int seed=0;seed<24;seed++)
        {
            var e=new HandEngine(seed,Nearby);
            var start=Advance(e,36);
            var sequence=new List<Shot>{start};
            while(sequence[^1].Cue==Cue.Search && sequence.Count<440)sequence.Add(e.Tick(Hand));
            var end=sequence[^1];
            durations.Add(start.Duration);
            Check(start.Duration is >=2.4f and <=3.60001f && end.Cue==Cue.Probe && end.Search==start.Duration &&
                Abs((sequence.Count-1)*Dt-start.Duration)<=Dt+.00001f,"duration "+seed);
            Shot At(float u)=>sequence.MinBy(s=>Abs(s.Search/start.Duration-u));
            Pose P(float u)=>At(u).Model.Pose;
            var blink=P(.045f);
            var tilt=P(.23f);
            var left=P(.37f);
            var right=P(.51f);
            var lockOn=P(.98f);
            Check(sequence.All(s=>s.Model.Pose.Jaw==0 && s.Duration==start.Duration && s.Model.Doro==Nearby),"stationary "+seed);
            Check(blink.Sleep.Blink>.95f && blink.Lean<0 && blink.HeadPitch>.12f &&
                At(.045f).Mark is >.15f and <.75f && At(.11f).Mark==1 && At(.98f).Mark==1,"blink / question "+seed);
            Check(tilt.HeadRoll is >.32f and <.38f && right.HeadYaw-left.HeadYaw>.8f && left.HeadRoll<0 &&
                right.HeadRoll>0 && left.HipTurn*left.SpineTurn<0,"tilt / scan "+seed);
            float sniff1=P(.638f).HeadPitch-P(.665f).HeadPitch, sniff2=P(.699f).HeadPitch-P(.665f).HeadPitch;
            float pat1=P(.802f).Lift.X-P(.835f).Lift.X, pat2=P(.864f).Lift.X-P(.835f).Lift.X;
            Check(P(.665f).Lean>.13f && sniff1>.05f && sniff2>.05f,"sniff twice "+seed);
            Check(pat1>.021f && pat2>.021f && P(.802f).Lift.X>.09f && P(.864f).Lift.X>.09f &&
                lockOn.Lift.Length()<.001f && lockOn.HeadPitch>.13f,"paw twice / lock "+seed);
            log.WriteLine(FormattableString.Invariant($"{seed},{start.Duration:F7},{sequence.Count-1},{blink.Sleep.Blink:F4},{tilt.HeadRoll*180/PI:F4},{left.HeadYaw:F4},{right.HeadYaw:F4},{sniff1:F5},{sniff2:F5},{pat1:F5},{pat2:F5},{lockOn.HeadPitch:F4}"));
            if(seed==20)Draw(folder,story,[At(.045f),At(.23f),At(.37f),At(.51f),At(.638f),At(.802f),At(.98f)]);
        }
        Check(durations.Count==24,"duration draw");
        Console.WriteLine($"H09 {durations.Count} seeds, {durations.Min():F5}..{durations.Max():F5}s, seven stages -> Probe");
    }

    // Use the embedded meshes and the measured poses, never a desktop window.
    static void Draw(string folder,List<Shot> story,Shot[] stages)
    {
        using var sheet=new Bitmap(1500,1276);
        using var g=Graphics.FromImage(sheet);
        using var renderer=new Renderer{Studio=true};
        using var hand=new FingerRenderer();
        using var actor=new PetCanvas();
        using var headline=new Font("Microsoft YaHei UI",33,FontStyle.Bold,GraphicsUnit.Pixel);
        using var label=new Font("Microsoft YaHei UI",23,FontStyle.Bold,GraphicsUnit.Pixel);
        using var small=new Font("Microsoft YaHei UI",18,FontStyle.Regular,GraphicsUnit.Pixel);
        using var dark=new SolidBrush(Color.FromArgb(61,46,83));
        using var cool=new SolidBrush(Color.FromArgb(93,83,123));
        using var accent=new SolidBrush(Color.FromArgb(197,53,98));
        using var path=new Pen(Color.FromArgb(206,192,216),3);
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.Clear(Color.FromArgb(255,247,246));
        g.DrawString("快掠不停，慢下来后再追近",headline,dark,34,21);
        g.DrawString("试玩第 02 幕  ·  原轨迹叠帧  ·  120 步 / 秒",small,cool,1080,34);
        void Paint(Shot s,Vector2 at,bool drawHand)
        {
            var f=s.Model with{Doro=at,Orange=at+s.Input.Tip-s.Model.Doro};
            if(drawHand)Renderer.PaintAt(g,hand.Draw(f,s.FingerYaw,renderer.FrontHeight,false),hand.Centre);
            Renderer.PaintAt(g,actor.Actor(renderer,s),at);
        }
        Vector2 Plot(Shot s)=>s.Model.Doro-new Vector2(30,50);
        g.DrawLines(path,story.Skip(64).Take(196).Select(s=>new PointF(Plot(s).X,Plot(s).Y)).ToArray());
        foreach(int i in new[]{72,123,177,248})Paint(story[i],Plot(story[i]),i==248);
        g.DrawString("掠过",label,dark,125,430);
        g.DrawString("继续跑",label,dark,351,430);
        g.DrawString("追近",label,dark,590,430);
        g.DrawString("撑地刹住",label,dark,791,430);
        g.DrawString("连续慢停  0.30 秒",label,accent,1150,197);
        g.DrawString("顺来向滑行，再抬头",label,dark,1150,243);
        g.DrawString("靠得近时原地找",small,cool,1150,291);
        g.FillRectangle(Brushes.White,0,485,1500,793);
        g.DrawString("找橘子的七个动作",headline,dark,31,639);
        g.DrawString($"近处停稳  ·  这轮 {stages[0].Duration:F2} 秒",small,cool,34,701);
        g.DrawString("按实际进度取样，保留眨眼和问号",small,cool,34,738);
        string[] captions=["眨眼后仰","歪头","往左找","回头往右","低头闻两下","摸两下空气","收爪盯住"];
        for(int i=0;i<stages.Length;i++)
        {
            var s=stages[i];
            int x=375*((i+1)%4),y=529+389*((i+1)/4);
            Paint(s,new(x+132,y+177),true);
            g.DrawString($"{i+1:00}  {captions[i]}",label,dark,x+41,y+292);
            g.DrawString($"{s.Search:F2} 秒",small,cool,x+256,y+296);
        }
        sheet.Save(Path.Combine(folder,"search.png"),System.Drawing.Imaging.ImageFormat.Png);
    }
}
