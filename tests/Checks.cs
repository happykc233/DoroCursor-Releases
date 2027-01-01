using System.Numerics;
using static DoroCursor.HandEngine;
namespace DoroCursor;

internal static class Checks
{
    static void Test(bool ok,string guard){if(!ok)throw new InvalidOperationException(guard);}
    public static void Verify(List<Chapter> chapters)
    {
        List<Shot> A(int i)=>chapters[i-1].Frames;
        bool In(int i,Cue cue)=>A(i).Any(s=>s.Cue==cue);
        var all=chapters.SelectMany(c=>c.Frames).ToArray();
        Test(chapters.Count==19 && Enum.GetValues<Cue>().Where(c=>c!=Cue.Touchdown).All(state=>all.Any(s=>s.Cue==state)) && !all.Any(s=>s.Cue==Cue.Touchdown),"coverage");
        Test(all.All(s=>float.IsFinite(s.Model.Doro.LengthSquared()+s.Grip.Angle+s.Lens+s.Pan+s.PanX) &&
            s.Hanging is >=0 and <=1 && s.Search<=s.Duration+.0001f && s.Duration>=HandAct.SearchMin && s.Duration<=HandAct.SearchMin+HandAct.SearchRange),"pose");
        var looking=all.Where(s=>s.Cue is Cue.Search or Cue.Probe).ToArray();
        Test(looking.All(s=>s.Model.Pose.Sleep.Act is SleepAct.None or SleepAct.Focus
            && s.Model.Pose.Jaw==0) && looking.Any(s=>s.Model.Pose.Sleep.Blink>.96f)
            && looking.Any(s=>s.Mark>.95f && MathF.Abs(s.Model.Pose.HeadRoll)>.31f),
            "natural eyes, closed omega smile, blink and question tilt");
        foreach(var (phase,seconds) in new[]{(Cue.Probe,HandAct.ProbeTime),(Cue.Load,HandAct.LoadTime),(Cue.Leap,HandAct.LeapTime)})
            Test(MathF.Abs(A(1).Count(s=>s.Cue==phase)*Dt-seconds)<Dt*1.1f,"timing "+phase);
        Test(!In(1,Cue.Approach)&&In(1,Cue.Hold)&&A(1).Any(s=>s.Scramble),"overview");
        Test(A(2).TakeWhile(s=>s.Wrist.X<822).All(s=>s.Cue is Cue.Wait or Cue.Orange)&&In(2,Cue.Brake),"pass / brake");
        var pause=A(3).FindIndex(s=>s.Cue==Cue.Follow);
        var resume=A(3).FindIndex(pause,s=>s.Cue==Cue.Search);
        Test(pause>0 && resume>pause+5 && A(3).GetRange(pause,resume-pause+1).All(s=>s.Search==A(3)[pause].Search),"search pause");
        Test(MathF.Abs(A(3).Count(s=>s.Cue==Cue.Probe)*Dt-HandAct.ProbeTime)<.036f,"probe did not restart");
        Test(!In(4,Cue.Cheer)&&!In(4,Cue.OrangeLoad)&&In(5,Cue.Cheer)&&In(6,Cue.OrangeLeap),"three returns");
        Test(In(7,Cue.Miss)&&A(7)[^1].Pass==2&&A(7)[^1].Cue==Cue.Hold
            && !A(7).SkipWhile(s=>s.Cue!=Cue.Miss).Any(s=>s.Cue is Cue.Search or Cue.Probe),"retry");
        Test(In(8,Cue.OrangeLoad)&&In(9,Cue.OrangeLeap)&&!In(9,Cue.Hold),"hand leaves");
        Test(A(10).Max(s=>MathF.Abs(s.Grip.Angle))>1.16f && A(10).All(s=>MathF.Abs(s.Grip.Angle)<=SwingDynamics.MaxSwing),"flick");
        Test(A(11).Any(s=>s.Wrist.X<125&&s.Grip.Angle>1.2f)&&A(11).Any(s=>s.Wrist.X>1150&&s.Grip.Angle< -1.2f)&&MathF.Abs(A(11)[^1].Grip.Angle)<.14f,"corners");
        Test(A(12).First(s=>s.Scramble).Clicks==5 && A(12)[^1].Clicks==0 &&
            A(12).Max(s=>s.Grip.Kick)>.95f && A(13).All(s=>s.Clicks==0&&s.Cue==Cue.Hold),"taps vs drag");
        var idles=A(14).Where((s,i)=>s.Idle!=0 && A(14)[i-1].Idle==0).ToArray();
        Test(idles.Length==4&&idles.DistinctBy(s=>s.Idle).Count()==4 && idles.Select((s,i)=>s.Clock-(i>0?idles[i-1].Clock:A(14)[0].Clock)).All(dt=>dt is >=2.99f and <=6.02f),"idle bag");
        for(int j=0;j<4;j++){
            var clip=A(15+j);
            Test(clip.First(s=>s.Cue==Cue.Drop).Landing==j && clip[^1].Cue==(j==3?Cue.Hold:Cue.Orange),"release "+j);
        }
        VerifyTurn(chapters);
        VerifyCounter(chapters);
        Test(In(19,Cue.Hidden)&&A(19)[^1].Cue==Cue.Orange,"special");
        var tip=Home-Palm;
        var ip=new InputPoint(tip);
        var e=new HandEngine(20,new(483,345));
        for(int i=1;i<36;i++)Test(e.Tick(ip).Cue==Cue.Wait,"early activation");
        Test(e.Tick(ip).Cue==Cue.Search,"300 ms");
        for(int j=0;j<24;j++){
            var sample=new HandEngine(j);
            for(int i=0;i<940&&sample.State!=Cue.Hold;i++)sample.Tick(ip);
            Test(sample.State==Cue.Hold,"random duration "+j);
        }
        foreach(var corner in new Vector2[]{new(90,118),new(1160,115),new(98,537),new(1160,537)}){
            var run=new HandEngine();
            for(int i=0;i<1100;i++)run.Tick(new(corner));
            Test(run.State==Cue.Hold && run.Body.Y<580 && run.Body.X is >92 and <1195,"edge "+corner+" "+run.State+" "+run.Body+" "+run.Current.Grip.Angle);
            Test(run.Tick(new(corner,false)).Landing==0,"stationary edge release");
        }
        e=new HandEngine();
        e.ForceCatch(Home);
        for(int j=0;j<5;j++){
            for(int i=0;i<15;i++) e.Tick(ip with {Left=true});
            for(int i=0;i<103;i++)Test(!e.Tick(ip).Scramble,"slow taps");
        }
        for(int i=0;i<720;i++)Test(e.Tick(ip with {Right=i%10<6}).Clicks<5,"right button");
        Test(e.Current.Clicks==0,"timeout");
        using var painter=new Painter();
        for(int i=0;i<chapters.Count;i++){
            var c=chapters[i];
            var frame=c.Frames[c.Frames.Count/2];
            var b=painter.Draw(frame,c,i,chapters.Count,.5f);
            Test(b.Width==1280 && b.Height==800 && b.GetPixel(641,367).A==255,"render chapter "+(i+1));
        }
        painter.Draw(e.Current,chapters[0],0,chapters.Count,0,true);
        Console.WriteLine($"PASS   {chapters.Count} chapters   {all.Length} simulation frames   24 seeds   4 corners   offscreen render");
    }
    static void VerifyTurn(List<Chapter> chapters){
        var cycle=chapters[13].Frames;
        var origin=cycle[0];
        float Error(float v)=>MathF.Abs(MathF.IEEERemainder(v,MathF.Tau));
        Test(cycle.Count>2400,"turn length");
        for(int i=0;i<=2400;i++){
            var f=cycle[i];
            Test(f.Cue==Cue.Hold&&f.Hanging==1&&f.Speed==0&&f.AngleRate==0,"no automatic fling");
            Test(f.Input.Tip==origin.Input.Tip&&f.Model.Orange==f.Input.Tip
                && f.Lens==origin.Lens&&f.Pan==origin.Pan&&f.PanX==origin.PanX,"locked tip");
            Test(Error(f.FingerYaw-MathF.Tau*i/2400)<.00001f&&Error(f.BodyYaw-f.FingerYaw)<.00001f,"20s turn");
            Test(Vector2.Distance(f.Wrist,f.Input.Tip+HandAnchors.Offset(f.FingerYaw,H))<.001f
                &&Vector2.Distance(f.Model.Doro,f.Wrist+f.Grip.Offset*H)<.001f,"wrist contact");
        }
        Test(origin.Wrist.X>origin.Input.Tip.X+15&&cycle[1200].Wrist.X<origin.Input.Tip.X-15&&cycle[2400].Wrist==origin.Wrist,"front rear front");
        // Check the projected, reduced GLB itself against the visible hotspot,
        // including the compression on press. Test at multiple display sizes.
        using(var pointer=new FingerRenderer()){
            foreach(int height in new[]{H,278})
            foreach(int tick in Enumerable.Range(0,16).Select(i=>i*150))
            foreach(bool pressed in new[]{false,true}){
                var shot=cycle[tick];
                var frame=shot.Model with {DoroHeight=height};
                pointer.Draw(frame,shot.FingerYaw,1,pressed);
                var r=pointer.Buffer;
                var v=r.Screen.MinBy(v=>v.Point.Y).Point;
                var p=pointer.Centre+(new Vector2(v.X,v.Y)-new Vector2((r.Side*r.Samples-1)*.5f))/r.Samples;
                Test(Vector2.Distance(p,frame.Orange)<.01f,"projected tip");
            }
        }
        var first=chapters[0].Frames.SkipWhile(x=>!x.Input.Hand).TakeWhile(x=>x.Input.Hand).ToList();
        Test(first[0].FingerYaw==0&&first.First(s=>s.Cue==Cue.Hold).FingerYaw>1,"turn before grip");
        for(int i=1;i<first.Count;i++)
            Test(Error(first[i].FingerYaw-first[i-1].FingerYaw-MathF.Tau/2400)<.00001f,"no reset on catch");
        foreach(int phase in new[]{0,600,1200,1800,2399}){
            foreach(int side in new[]{-1,1}){
                var run=new HandEngine();
                run.ForceCatch(Home);
                var tip=Home-Palm;
                for(int i=0;i<=phase;i++)run.Tick(new(tip));
                for(int i=1;i<=16;i++)run.Tick(new(tip+new Vector2(i*side*6,0)));
                var f=run.Current;
                Test(f.Grip.Angle*side<-.15f&&Error(f.FingerYaw-f.BodyYaw)<.00001f,"swing follows screen");
            }
        }
        foreach(var tip in new Vector2[]{new(80,115),new(1180,115),new(80,543),new(1180,543),Home-Palm}){
            var e=new HandEngine();
            e.ForceCatch(tip+Palm);
            for(int i=0;i<2401;i++){
                var f=e.Tick(new(tip));
                Test(f.Cue==Cue.Hold&&e.Swing!.Speed<.0001f,"stationary turn with edges");
            }
            Test(e.Tick(new(tip,false)).Landing==0&&e.Tick(new(tip)).FingerYaw==0,"quiet release and reappearance");
        }
        foreach(int side in new[]{-1,1}){
            var run=new HandEngine();
            run.ForceCatch(Home);
            run.Tick(new(Home-Palm));
            var f=run.Tick(new(Home-Palm+Vector2.UnitX*(56*side),false));
            Test(f.Cue==Cue.Drop&&f.Landing==2,"release on the same tick as a flick");
        }
        using(var probe=new Renderer()){
            foreach(int tick in new[]{1670,1700,1730}){
                float margin=probe.HairPastWing(cycle[tick]);
                Test(float.IsFinite(margin)&&margin>.025f,"hair silhouette at "+tick);
                Console.WriteLine($"PASS   {tick*360/2400f:F1} degrees / hair behind wing {margin:F3} body heights");
            }
            var profile=probe.HangingProfile(origin.Model);
            Test(MathF.Abs(profile.Hip)<.14f&&MathF.Abs(profile.Feet-profile.Hip)<.17f&&
                 profile.Clearance>.058f,"hips under wrist, feet below hips");
            Console.WriteLine($"PASS   side view / hip {profile.Hip:F3} / feet {profile.Feet:F3} / clearance {profile.Clearance:F3} body heights");
        }
        VerifyArcs();
        Console.WriteLine("PASS   20s @ 120Hz / stable tip / wrist / 5 turn phases x both flicks / centre and corners");
    }

    // Use continuous circular input in both directions, including the old
    // three-lap demonstration. Only the turntable may complete a revolution.
    static void VerifyArcs(){
        foreach(int period in new[]{48,72,104,152,240})
        foreach(int side in new[]{-1,1}){
            var run=new HandEngine();
            var tip=Home-Palm;
            float radius=.36f*H;
            run.ForceCatch(Home-Vector2.UnitY*radius);
            float lo=0,hi=0;
            for(int i=0;i<=2400;i++){
                float a=side*MathF.Tau*i/period;
                var f=run.Tick(new(tip+radius*new Vector2(MathF.Sin(a),-MathF.Cos(a))));
                Test(f.Cue==Cue.Hold&&f.Model.Doro.Y>f.Wrist.Y&&MathF.Abs(f.Grip.Angle)<=SwingDynamics.MaxSwing,"circle must only sway");
                Test(MathF.Abs(MathF.IEEERemainder(f.BodyYaw-MathF.Tau*i/2400,MathF.Tau))<.00001f,"same auto turn during circle");
                lo=MathF.Min(lo,f.Grip.Angle);hi=MathF.Max(hi,f.Grip.Angle);
            }
            Test(lo<-.2f&&hi>.2f&&MathF.Abs(lo+hi)<.1f,"balanced left and right sway");
            var stop=run.Current.Input;
            for(int i=0;i<300;i++)run.Tick(stop);
            Test(MathF.Abs(run.Current.Grip.Angle)<.02f&&run.Tick(stop with{Hand=false}).Landing==0,"circle settles and releases quietly");
        }
        Console.WriteLine("PASS   circular input / 5 speeds x 2 directions / bounded sway and settle");
    }

    // Exercise the same input path as the player. These tests never select a
    // desired pose, move the operating system cursor or manufacture a catch.
    static void VerifyCounter(List<Chapter> chapters){
        foreach(int n in new[]{1,15,16,17,18}){
            var flow=chapters[n-1].Frames.SkipWhile(s=>s.Cue!=Cue.Drop).ToArray();
            if(n==15||n==16){
                Test(flow.All(f=>f.Cue is not (Cue.Retake or Cue.Repounce) && f.Model.StunAge<0),"gentle release");
                continue;
            }
            var fall=flow.TakeWhile(f=>f.Cue==Cue.Drop).ToArray();
            Test(fall.Any(s=>s.Model.Pose.Sleep.Blink>.96f)&&fall.Any(s=>s.Model.StunAge is >.48f and <1.43f) &&
                fall.Any(s=>s.Model.StunAge is >1.55f and <2f) && fall.All(s=>s.Model.Pose.Jaw==0&&s.Model.StunAge is <0 or >=.4f),"squint dizzy fade "+n);
            Test(flow.All(s=>s.Cue is not (Cue.Search or Cue.Probe or Cue.Load or Cue.Wait)),"no redetection "+n);
            Test(flow.Zip(flow.Skip(1)).Max(p=>Vector2.Distance(p.First.Model.Doro,p.Second.Model.Doro))<.135f*H,"continuous travel "+n);
            if(n!=18){
                Test(flow[fall.Length].Cue==Cue.Cheer && flow[^1].Cue==Cue.Orange &&
                    flow.All(s=>s.Input.Hand==false && s.Model.Squash==0 &&
                        s.Cue is Cue.Drop or Cue.Cheer or Cue.Return or Cue.Orange),"recognise and follow "+n);
                continue;
            }
            Test(flow[fall.Length].Cue==Cue.Retake && flow.All(s=>s.Mark==0) &&
                flow.Any(s=>s.Cue==Cue.Repounce) && flow[^1].Cue==Cue.Hold,"hand counter");
            var jump=flow.First(s=>s.Cue==Cue.Repounce);
            Test(jump.Input.Hand && Vector2.Distance(jump.Model.Doro,jump.Wrist)<=1.50f*H,"no long hand leap");
        }
        HandEngine Throw(){
            var engine=new HandEngine();
            var begin=Home-new Vector2(238,0);var end=Home+new Vector2(170,0);
            engine.ForceCatch(begin);
            for(int i=1;i<=40;i++)engine.Tick(new(Vector2.Lerp(begin,end,i/40f)-Palm));
            var a=engine.Tick(new(end-Palm,false));
            Test(a.Cue==Cue.Drop&&a.Landing==2,"fast release");
            return engine;
        }
        var corners=new[]{ new Vector2(80,115),new Vector2(1180,115),new Vector2(80,543),new Vector2(1180,543),Home-Palm };
        foreach(var v in corners)foreach(var hand in new[]{false,true}){
            var engine=Throw();
            var ip=new InputPoint(v,hand);
            bool jumped=false,hit=false,cheer=false;
            for(int i=0;i<1000;i++){
                var a=engine.Tick(ip);
                Test(a.Cue is not(Cue.Search or Cue.Probe or Cue.Wait) && a.Model.Squash==0,"unexpected search or squash");
                if(!hand)Test(a.Cue is Cue.Drop or Cue.Cheer or Cue.Return or Cue.Orange,"fruit counter");
                if(a.Cue==Cue.Cheer && a.Mark<-.9f)cheer=true;
                if(a.Cue==Cue.Repounce)jumped=true;
                if(a.Cue==(hand?Cue.Hold:Cue.Orange)){hit=true;break;}
            }
            Test(hit && jumped==hand && cheer!=hand,"edge release "+hand+v);
        }
        var e=Throw();
        var first=new InputPoint(new(233,223));
        for(int i=0;i<850&&e.State!=Cue.Repounce;i++)e.Tick(first);
        Test(e.State==Cue.Repounce,"hand in range");
        for(int i=0;i<18;i++)e.Tick(first);
        bool miss=false;
        for(int i=0;i<940&&e.State!=Cue.Hold;i++){
            var old=e.Body;
            var a=e.Tick(new(new Vector2(1065,369)));
            Test(Vector2.Distance(old,a.Model.Doro)<H*.12f,"escape teleport");
            if(a.Cue==Cue.Miss)miss=true;
        }
        Test(miss&&e.State==Cue.Hold&&e.Attempts==2,"miss and redirect to hand");
        var later=Throw();
        for(int i=0;i<650;i++){
            var a=later.Tick(new(new Vector2(1065,369),false));
            Test(a.Cue is not(Cue.Repounce or Cue.Touchdown) && a.Model.Squash==0,"late fruit pounce");
        }
        Test(later.State==Cue.Orange&&later.Attempts==0,"ordinary fruit pursuit");
        for(int i=0;i<460&&later.State!=Cue.Hold;i++){
            var a=later.Tick(new(new Vector2(890,282)));
            Test(a.Cue is not(Cue.Probe or Cue.Search),"next hand approach");
        }
        Test(later.State==Cue.Hold && later.Attempts==1,"returning hand can be caught");
        var reversal=Throw();
        for(int i=0;i<500 && reversal.State!=Cue.Retake;i++)reversal.Tick(first);
        var ground=reversal.Body;
        for(int i=0;i<23;i++) reversal.Tick(first);
        for(int i=0;i<550&&reversal.State!=Cue.Repounce;i++)
            reversal.Tick(new(new(1140,424)));
        Test(reversal.State==Cue.Repounce&&reversal.Body.X>ground.X-200&&MathF.Sin(reversal.Face)>0,"turn toward new target");
        var close=Throw();
        for(int i=0;i<520&&close.State!=Cue.Retake;i++)close.Tick(first);
        var local=new InputPoint(close.Body-Palm+new Vector2(-H*.97f,0));
        int ticks=0;
        while(close.State!=Cue.Repounce&&ticks++<120)close.Tick(local);
        Test(ticks<54&&close.State==Cue.Repounce,"no full windup when near");
        var cancelled=Throw();
        cancelled.Tick(new(Home-Palm,false,false,true));
        for(int i=0;i<250;i++)Test(cancelled.Tick(first with { Hand=false }).Cue==Cue.Orange,"special must cancel");
        Console.WriteLine("PASS   joy and orange pursuit / wrist-only counter / four corners / escape / retry / turn / special");
    }
}
