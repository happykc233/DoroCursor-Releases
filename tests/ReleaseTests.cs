using System.Numerics;
using static DoroCursor.HandEngine;
using static System.MathF;

namespace DoroCursor;

// H23 / H24. Use the live grip physics, then follow only the landing. Retake
// Cheer and Return distinguish a wrist, a rediscovered orange and a gentle release.
internal static class ReleaseTests
{
    static readonly InputPoint Hand=new(Home-Palm);
    static void Check(bool ok,string name)
    {
        if(!ok)throw new InvalidDataException("release "+name);
    }

    public static int Run(string folder)
    {
        Thresholds(folder);
        Inputs(folder);
        Clearance();
        Refresh(folder);
        using var log=new StreamWriter(Path.Combine(folder,"release.csv"));
        log.WriteLine("kind,handBack,tick120,elapsed,cue,hand,tipX,bodyX,bodyY,airH,blend,flip,kickDiff,compression,jaw,blink,stun");
        for(int kind=0;kind<4;kind++)
        {
            var reference=Landing(kind,false,log);
            var repeated=Landing(kind,true,log);
            Check(reference.Count==repeated.Count && reference.Zip(repeated).All(pair=>
                pair.First.Model.Doro==pair.Second.Model.Doro && pair.First.Model.Pose==pair.Second.Model.Pose),
                "reappearing hand changed the landing");
        }
        return 0;
    }

    static void Thresholds(string folder)
    {
        using var log=new StreamWriter(Path.Combine(folder,"release-thresholds.csv"));
        log.WriteLine("speedHps,signedRateRadps,residualRad,expected,actual");
        int total=0;
        void Test(float speed,float rate,float wrap,int expect)
        {
            int actual=Grade(speed,rate,wrap);
            log.WriteLine(FormattableString.Invariant($"{speed:R},{rate:R},{wrap:R},{expect},{actual}"));
            Check(actual==expect,$"boundary {speed}/{rate}/{wrap}");
            total++;
        }
        foreach(int side in new[]{-1,0,1})
        {
            float V(float x)=>side<0?BitDecrement(x):side>0?BitIncrement(x):x;
            Test(V(.25f),0,0,side>0?1:0);
            Test(V(5),0,0,side>=0?2:1);
            Test(V(9.25f),0,0,side>=0?3:2);
            Test(0,0,V(.10f),side>0?1:0);
            foreach(int sign in new[]{-1,1})
            {
                Test(0,sign*V(.5f),0,side>0?1:0);
                Test(0,sign*V(6),0,side>=0?2:1);
            }
        }
        Test(.25f,-.50f,.10f,0);
        Test(.25f,-6,.11f,2);
        Test(9.25f,-14,.93f,3);
        Console.WriteLine($"H23 {total} thresholds and priorities including both signs");
    }

    static HandEngine Grip(Vector2 tip,int ticks=30)
    {
        var e=new HandEngine(20);
        e.ForceCatch(tip+Palm);
        for(int i=0;i<ticks;i++)Check(e.Tick(new(tip)).Cue==Cue.Hold,"early release");
        return e;
    }

    static void Inputs(string folder)
    {
        using var log=new StreamWriter(Path.Combine(folder,"release-input.csv"));
        log.WriteLine("run,stillSteps,tipX,tipY,finalDx,heldSpeedHps,signedRateRadps,residualRad,expected,actual");
        void Leave(string id,HandEngine e,Vector2 tip,int steps,int expect)
        {
            var prior=e.Current;
            var swing=e.Swing!;
            float rate=swing.AngularVelocity,wrap=swing.ResidualSwing(prior.Wrist,Arena,H),speed=swing.Speed;
            var s=e.Tick(new(tip,false));
            log.WriteLine(FormattableString.Invariant($"{id},{steps},{tip.X:F4},{tip.Y:F4},{tip.X-prior.Input.Tip.X:F4},{speed:F6},{rate:F6},{wrap:F6},{expect},{s.Landing}"));
            Check(s.Cue==Cue.Drop && s.Landing==expect && s.Model.Orange==tip,id+" "+steps);
        }
        foreach(var tip in new Vector2[]{new(80,115),new(1180,115),new(80,543),new(1180,543)})
        {
            var e=Grip(tip,2401);
            Check(e.Swing!.Speed==0 && e.Swing.ResidualSwing(e.Current.Wrist,Arena,H)<.10f,"corner bias");
            Leave("corner",e,tip,2401,0);
        }
        Vector2 origin=Hand.Tip;
        foreach(int side in new[]{-1,1})
        {
            foreach(var (pixels,grade) in new[]{(0,0),(16,1),(56,2),(96,3)})
                Leave("final-flick",Grip(origin),origin+Vector2.UnitX*(side*pixels),0,grade);
            foreach(var (steps,grade) in new[]{(0,3),(1,3),(4,2),(8,1),(30,1),(240,0)})
            {
                var e=Grip(origin);
                var p=origin+Vector2.UnitX*(side*96);
                for(int i=0;i<=steps;i++)
                    Check(e.Tick(new(p)).Cue==Cue.Hold,"straight line detached without arrow");
                Leave("stop",e,p,steps,grade);
            }
        }
        Console.WriteLine("H23 4 static corners / 8 same-sample releases / 12 no-delta releases and stops");
    }


    // The same effective flick can end on the arrow sample, or on the sample
    // just before it. A stationary cursor transition is not an extra stop.
    static void Refresh(string folder)
    {
        using var log=new StreamWriter(Path.Combine(folder,"release-refresh.csv"));
        log.WriteLine("hz,samePosition,expectedHps,dx,expectedGrade,actualGrade,travelXH");
        int total=0;
        foreach(int hz in new[]{30,60,120,144,240})
        foreach(bool same in new[]{false,true})
        foreach(var (speed,grade) in new[]{(1f,1),(4.7f,1),(5.1f,2),(8.9f,2),(9.4f,3),(10.1f,3),(11f,3),(12f,3)})
        {
            var path=new PointerTrack();
            var story=new HandTimeline(20);
            var prefs=new CursorPreferences(H,60);
            int i=0;
            Shot Next(Vector2 tip,PointerKind kind)
            {
                var input=new PointerSample(tip,Rectangle.Round(Arena),i++/(double)hz,false);
                story.Step(path.Record(input,kind,H,60),prefs);
                return story.Scene!.Value;
            }
            while(i<hz*11 && Next(Hand.Tip,PointerKind.Hand).Cue!=Cue.Hold){}
            Check(i<hz*11,"hold before flick");
            for(int k=0;k<2*hz;k++)Next(Hand.Tip,PointerKind.Hand);
            // Solve the existing 37 ms low-pass filter for the displacement at
            // this display cadence. All tests start with a stationary grip.
            float dx=speed*H/hz/(1-Exp(-1f/hz/.037f));
            var at=Hand.Tip+Vector2.UnitX*dx;
            if(same)Check(Next(at,PointerKind.Hand).Cue==Cue.Hold,"flick without arrow");
            var drop=Next(at,PointerKind.Arrow);
            Shot end=drop;
            for(int k=0;k<3*hz && end.Cue==Cue.Drop;k++)end=Next(at,PointerKind.Arrow);
            float travel=(end.Model.Doro.X-drop.Model.Doro.X)/H;
            log.WriteLine(FormattableString.Invariant($"{hz},{same},{speed:F2},{dx:F6},{grade},{drop.Landing},{travel:F5}"));
            Check(drop.Cue==Cue.Drop && drop.Landing==grade && drop.Model.Orange==at &&
                end.Cue==(grade>=2?Cue.Cheer:Cue.Return) && end.Model.Squash==0,"refresh "+hz+" / "+speed+" / "+same);
            if(grade>=2)Check(travel>.95f && travel<1.75f,"release direction / distance");
            total++;
        }
        Console.WriteLine($"H23 {total} final-sample / unchanged-position releases at 30, 60, 120, 144 and 240 Hz");
    }

    static void Clearance()
    {
        foreach(int side in new[]{-1,1})
        {
            var tip=new Vector2(side<0?220:1040,Hand.Tip.Y);
            var e=Grip(tip);
            var input=new InputPoint(tip+new Vector2(side*96,0),false);
            var drop=e.Tick(input);
            var s=drop;
            for(int i=0;i<340 && s.Cue==Cue.Drop;i++)s=e.Tick(input);
            float travel=side*(s.Model.Doro.X-drop.Model.Doro.X)/H;
            Check(drop.Landing==3 && s.Cue==Cue.Cheer && travel is >0 and <1.71f &&
                Arena.Contains(s.Model.Doro.X,s.Model.Doro.Y),"trim near edge "+side);
        }
    }

    static int Pulses(IEnumerable<Shot> frames,Func<Shot,bool> high)
    {
        bool before=false;
        int count=0;
        foreach(var s in frames)
        {
            bool now=high(s);
            if(now&&!before)count++;
            before=now;
        }
        return count;
    }

    static List<Shot> Landing(int kind,bool back,StreamWriter log)
    {
        int[] dx=[0,16,56,96];
        float[] duration=[1.60f,.82f,2.04f,2.63f],distance=[0,.38f,1.31f,1.71f];
        var e=Grip(Hand.Tip);
        var arrow=new InputPoint(Hand.Tip+Vector2.UnitX*dx[kind],false);
        var s=e.Tick(arrow);
        var frames=new List<Shot>();
        while(s.Cue==Cue.Drop && frames.Count<400)
        {
            var f=s.Model;
            var p=f.Pose;
            log.WriteLine(FormattableString.Invariant($"{kind},{back},{frames.Count},{s.Elapsed:F6},{s.Cue},{s.Input.Hand},{s.Input.Tip.X:F3},{f.Doro.X:F3},{f.Doro.Y:F3},{s.Air/H:F5},{s.Hanging:F5},{p.Flip:F5},{p.Kick.Z-p.Kick.W:F5},{p.LandSquash:F5},{p.Jaw:F4},{p.Sleep.Blink:F5},{f.StunAge:F5}"));
            Check(s.Landing==kind && s.Model.Orange==s.Input.Tip && s.Mark==0,"landing changed");
            frames.Add(s);
            s=e.Tick(back && frames.Count>=10?new InputPoint(Hand.Tip-Vector2.UnitX*190):arrow);
        }
        float seconds=frames.Count*Dt;
        Check(Abs(seconds-duration[kind])<Dt && s.Cue==(kind>=2?(back?Cue.Retake:Cue.Cheer):Cue.Return),"duration or hand-off "+kind);
        float travel=(s.Model.Doro.X-frames[0].Model.Doro.X)/H;
        Check(Abs(travel-distance[kind])<.001f,"landing distance "+kind);
        int blinks=Pulses(frames,f=>f.Model.Pose.Sleep.Blink>.90f);
        if(kind<=1)
        {
            Check(frames.All(f=>f.Model.StunAge<0),"gentle dizziness");
            if(kind==0)
                Check(frames.Take(18).All(f=>f.Hanging==1 && f.Model.Doro==frames[0].Model.Doro) &&
                    frames[20].Hanging<1 && frames.Max(f=>f.Model.Pose.LandSquash)>.12f &&
                    frames.Max(f=>Abs(f.Model.Pose.HeadRoll))>.06f && blinks==2,"sit and blink");
            else
                Check(frames.Max(f=>f.Air/H) is >.11f and <.13f &&
                    frames.Any(f=>f.Model.Pose is {Plant:>.90f,Lean:>.18f,LandSquash:>.09f}),"light step");
            var next=e.Tick(back?Hand:arrow);
            Check(next.Cue==(back?Cue.Wait:Cue.Return),"gentle retake");
        }
        else
        {
            CheckFace(frames);
            Check(e.rememberHand && s.Model.Squash==0,"lost strong release memory");
            if(!back)
            {
                // The recording shows the old code jumping on a stationary
                // orange after getting up. Follow the whole post-landing window.
                int attempts=e.Attempts;
                var hop=new List<Shot>();
                var at=s;
                for(int i=0;i<110 && at.Cue==Cue.Cheer;i++)
                {
                    hop.Add(at);
                    Check(at.Model.Doro.X==s.Model.Doro.X && Abs(at.Model.Doro.Y+at.Air-s.Model.Doro.Y)<.001f &&
                          at.Pass==attempts && at.Model.Squash==0,"hop moved toward orange");
                    at=e.Tick(arrow);
                }
                Check(Abs(hop.Count*Dt-.84f)<Dt && at.Cue==Cue.Return && at.Model.Doro==s.Model.Doro &&
                      Abs(hop.Max(q=>q.Air)/H-.29f)<.001f && Pulses(hop,q=>q.Air>0)==1 &&
                      Pulses(hop,q=>q.Mark<-.90f)==1,"strong release discovery hop");
                Console.WriteLine($"H25 kind {kind}: hop {hop.Count*Dt:F4}s, {hop.Max(q=>q.Air)/H:F3}H, one exclamation");
                for(int i=0;i<360;i++)
                {
                    var idle=e.Tick(arrow);
                    Check(idle.Cue is Cue.Return or Cue.Orange && idle.Air==0 &&
                        idle.Model.Squash==0 && idle.Pass==attempts,"autonomous orange pounce");
                }
                Check(e.Tick(Hand).Cue==Cue.Retake,"no delayed wrist retake");
            }
            if(kind==2)
            {
                Check(frames.Any(f=>f.Elapsed<.50f && f.Model.Pose is {Kick.X:<-.3f,Kick.Y:<-.3f,Flip:>.12f}) &&
                    frames.Any(f=>f.Elapsed>.72f && f.Air/H>.13f) &&
                    frames.Any(f=>f.Model.Pose.HeadPitch<-.48f && f.Model.Pose.Flip>1) &&
                    frames.Max(f=>f.Model.Pose.Flip)<=Tau+.001f &&
                    Pulses(frames,f=>f.Model.Pose.Flip>Tau-.01f)==1,"single forepaw roll");
            }
            else
            {
                var belly=frames.Where(f=>f.Elapsed is >=1.45f and <2.05f).ToArray();
                Check(frames.Any(f=>f.Model.Pose.LandSquash>.15f) && frames.All(f=>Abs(f.Model.Pose.Flip)<PI) &&
                    belly.All(f=>f.Model.Pose.Flip< -2f) &&
                    Pulses(belly,f=>f.Model.Pose.Kick.Z-f.Model.Pose.Kick.W>.95f)==2,"belly-up double kick");
            }
        }
        if(!back)Console.WriteLine($"H23/24 kind {kind}: {seconds:F4}s, {travel:F3}H, {blinks} blinks, {s.Cue}");
        return frames;
    }

    static void CheckFace(List<Shot> frames)
    {
        int start=frames.FindIndex(f=>f.Model.StunAge>=0);
        Check(start>=0 && Abs(start*Dt-.52f)<=Dt && frames.Take(start).Any(f=>f.Model.Pose.Sleep.Blink>.96f) &&
            frames.All(f=>f.Model.Pose.Jaw==0 && f.Model.StunAge is <0 or >=.4f),"closed mouth / no round eyes");
        Check(frames.Any(f=>f.Model.StunAge is >1.55f and <1.82f) &&
            frames.Skip(start).Any(f=>f.Model.Pose.Sleep.Blink>.95f) && frames[^1].Model.StunAge<0,"squint / blink / fade");
        var middle=frames.First(f=>f.Model.StunAge>.85f).Model;
        var face=new DoroCursor.Face(middle);
        float light=1;
        int purple=face.Paint(new(.137f,.503f,.41f),0xedeaec,ref light);
        Check((purple&255)>(purple>>16) && (purple>>16)>((purple>>8)&255),"purple spiral");
        Check(face.Paint(new(-.01f,.432f,.45f),0x36172e,ref light)==0x36172e,"omega smile");
    }
}
