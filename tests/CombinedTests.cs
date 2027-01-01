using static DoroCursor.WindowQA;
using System.Numerics;
using static DoroCursor.PointerKind;

namespace DoroCursor;

// All coordinates and input events are synthetic. Use the production desktop
// adapter from the first hand sample through to the last release, no ForceCatch.
internal static class CombinedTests
{
    static void Check(bool ok,string name)
    {
        if(!ok)throw new InvalidDataException("combined "+name);
    }
    sealed class Route(string name,StreamWriter log)
    {
        readonly HandTimeline timeline=new(20);
        readonly PointerTrack track=new();
        readonly CursorPreferences prefs=new(178,60);
        internal Rectangle Area=new(0,0,1920,1080);
        internal Vector2 Tip=new(900,385);
        int index;
        public Frame Last {get; private set;}
        public Shot? Step(PointerKind kind=Hand,bool left=false)
        {
            var input=new PointerSample(Tip,Area,index/120d,left,Visible:kind.ShowsPet());
            var sample=track.Record(input,kind,prefs.Height,prefs.Width);
            var model=Last=timeline.Step(sample,prefs);
            if(kind==Arrow && !left)Check(model.Squash==0,name+" automatic orange squash");
            var s=timeline.Scene;
            Check(model.Orange==Tip && (!s.HasValue || s.Value.Input.Tip==Tip),name+" tip");
            if(kind==Hand && s.HasValue)Check(sample.Wrist==s.Value.Wrist,name+" wrist");
            log.WriteLine(FormattableString.Invariant($"{name},{index++},{kind},{left},{Tip.X:F3},{Tip.Y:F3},{sample.Wrist?.X:F3},{sample.Wrist?.Y:F3},{sample.Yaw:F6},{model.Doro.X:F3},{model.Doro.Y:F3},{s?.Cue},{s?.Search:F5},{s?.Speed:F4},{s?.Landing},{s?.Clicks},{s?.Scramble},{s?.Pass},{s?.Mark:F4},{model.Squash:F4}"));
            return s;
        }
        public Shot Until(Cue cue,PointerKind kind=Hand,bool direct=false)
        {
            for(int i=0;i<1500;i++)
            {
                var s=Step(kind);
                if(s?.Cue==cue)return s.Value;
                if(direct)Check(s is {Mark:<=0} && s.Value.Cue is Cue.Retake or Cue.Repounce or Cue.Miss or Cue.Drop,
                    name+" unexpected "+s?.Cue);
            }
            throw new InvalidDataException(name+" did not reach "+cue);
        }
        public void Grip()
        {
            Until(Cue.Hold);
            for(int i=0;i<60;i++)Check(Step()?.Cue==Cue.Hold,"settle");
        }
        public void Fling(int grade)
        {
            Grip();
            Tip.X+=grade==3?96:56;
            Check(Step(Arrow) is {Cue:Cue.Drop} s && s.Landing==grade,name+" drop");
        }
    }

    public static int Run(string folder)
    {
        using var log=new StreamWriter(Path.Combine(folder,"combined.csv"));
        log.WriteLine("run,tick120,pointer,left,tipX,tipY,wristX,wristY,yaw,bodyX,bodyY,cue,search,speedHps,landing,clicks,scramble,attempt,mark,squash");
        var climb=new Route("climb",log);
        climb.Grip();
        for(int tap=1;tap<=5;tap++)
        {
            for(int k=0;k<6;k++)climb.Step(Hand,true);
            Check(climb.Step()?.Clicks==tap,"tap "+tap);
            for(int k=0;k<5;k++)climb.Step();
        }
        for(int i=0;i<36;i++)Check(climb.Step() is {Scramble:true},"climb cancelled too soon");
        Check(climb.Step(Arrow) is {Cue:Cue.Drop,Landing:0,Scramble:false,Clicks:0},"climb to arrow");
        climb.Until(Cue.Return,Arrow);
        Check(climb.Step() is {Cue:Cue.Brake,Clicks:0},"gentle release restarted with taps");

        foreach(int grade in new[]{2,3})
        {
            var text=new Route("text-"+grade,log);
            text.Fling(grade);
            for(int i=0;i<20;i++)text.Step(Arrow);
            Check(!text.Step(Text).HasValue,"text did not hide");
            Check(text.Step() is {Cue:Cue.Brake,Search:0,Clicks:0,FingerYaw:0},"stale pursuit after text");

            var later=new Route("later-"+grade,log);
            later.Fling(grade);
            // beta.2 recording at 22-28 s: hand flickers during a strong
            // drop then stays an orange on the opposite side of the screen.
            for(int k=0;k<80;k++)Check(later.Step(k is >=12 and <45?Hand:Arrow)?.Cue==Cue.Drop,"early retake");
            later.Tip.X=1580;
            var stable=later.Until(Cue.Cheer,Arrow,true);
            for(int k=0;k<80;k++)
            {
                var hop=later.Step(Arrow)!.Value;
                Check(hop.Cue==Cue.Cheer && hop.Mark<=0 && hop.Model.Doro.X==stable.Model.Doro.X,"unstable hop");
            }
            var upright=later.Until(Cue.Return,Arrow);
            Check(upright is {Air:0,Mark:0,Pass:1},"jumped before hand returned");
            for(int i=0;i<240;i++)Check(!later.Step(Arrow).HasValue,"repeat orange pounce");
            Check(Vector2.Distance(later.Last.Doro,later.Tip)<Vector2.Distance(upright.Model.Doro,later.Tip),
                  "ordinary orange chase stalled");
            later.Tip.X-=195;
            Check(later.Step() is {Cue:Cue.Retake,Mark:0},"lost hand memory");
            var caught=later.Until(Cue.Hold,Hand,true);
            Check(Vector2.Distance(caught.Model.Doro,caught.Wrist+caught.Grip.Offset*178)<.01f,"new wrist");
            later.Step(Arrow);
            later.Until(Cue.Return,Arrow);
            Check(later.Step()?.Cue==Cue.Brake,"memory survived catch");
        }

        foreach(int grade in new[]{2,3})
        {
            var during=new Route("hop-to-hand-"+grade,log);
            during.Fling(grade);
            var baseFrame=during.Until(Cue.Cheer,Arrow,true);
            for(int k=0;k<45;k++)Check(during.Step(Arrow)?.Cue==Cue.Cheer,"short discovery");
            during.Tip.X-=420;
            for(int k=0;k<55;k++)
            {
                var hop=during.Step()!.Value;
                Check(hop.Cue==Cue.Cheer && (k!=0 || hop.Air>48 && hop.Mark<-.90f) &&
                      hop.Model.Doro.X==baseFrame.Model.Doro.X &&
                      MathF.Abs(hop.Model.Doro.Y+hop.Air-baseFrame.Model.Doro.Y)<.001f,"wrist moved hop");
            }
            var grounded=during.Step()!.Value;
            Check(grounded.Cue==Cue.Retake && grounded.Air==0 && grounded.Model.Doro==baseFrame.Model.Doro,
                  "wrist retake started airborne");
            during.Until(Cue.Hold,Hand,true);

            var approach=new Route("approach-cancel-"+grade,log);
            approach.Fling(grade);
            approach.Tip.X=265;
            approach.Until(Cue.Retake,Hand,true);
            for(int k=0;k<30;k++)Check(approach.Step()?.Cue==Cue.Retake,"not chasing a distant wrist");
            Check(approach.Step(Arrow) is {Cue:Cue.Return,Air:0},"wrist approach continued on orange");
            Check(!approach.Step(Arrow).HasValue,"orange chase not restored");
            Check(approach.Step()?.Cue==Cue.Retake,"wrist forgotten on approach cancel");
            approach.Until(Cue.Hold,Hand,true);

            // Move one orange far away after takeoff. Both bodies must finish
            // the same missed arc even though the two orange positions differ.
            var near=new Route("air-near-"+grade,log);
            var far=new Route("air-far-"+grade,log);
            foreach(var flight in new[]{near,far})
            {
                flight.Fling(grade);
                flight.Until(Cue.Repounce,Hand,true);
                for(int k=0;k<24;k++)Check(flight.Step()?.Cue==Cue.Repounce,"flight setup");
            }
            far.Tip.X-=660;
            float grip=1;
            for(int k=0;k<60;k++)
            {
                var a=near.Step(Arrow)!.Value;
                var b=far.Step(Arrow)!.Value;
                Check(a.Cue==b.Cue && a.Cue is Cue.Repounce or Cue.Miss && a.Model.Doro==b.Model.Doro &&
                      a.Air==b.Air && a.Hanging<=grip && a.Hanging==b.Hanging,"orange redirected flight");
                grip=a.Hanging;
                if(a.Cue==Cue.Miss)break;
            }
            Check(grip==0,"paws did not release");
            foreach(var flight in new[]{near,far})
            {
                flight.Until(Cue.Return,Arrow,true);
                Check(!flight.Step(Arrow).HasValue,"miss did not restore ordinary chase");
            }
            Check(near.Step()?.Cue==Cue.Retake,"wrist forgotten after airborne cancellation");
            near.Until(Cue.Hold,Hand,true);
            Check(!far.Step(Text).HasValue && far.Step()?.Cue==Cue.Brake,"stale retake after text");

            var flicker=new Route("air-flicker-"+grade,log);
            flicker.Fling(grade);
            flicker.Until(Cue.Repounce,Hand,true);
            Check(flicker.Step(Arrow)?.Cue==Cue.Repounce,"early landing");
            flicker.Until(Cue.Miss,Hand,true);
            flicker.Until(Cue.Retake,Hand,true);
            flicker.Until(Cue.Hold,Hand,true);
        }

        var cross=new Route("new-screen",log);
        cross.Fling(3);
        cross.Until(Cue.Repounce,Hand,true);
        cross.Area=new(-1920,-180,1920,1080);
        cross.Tip=new(-900,315);
        Check(cross.Step() is {Cue:Cue.Brake,Speed:0,Landing:-1,Mark:0},"cross-screen release");
        cross.Until(Cue.Hold);
        Console.WriteLine("H03/H22-H29 climb, text, 2s delay, wrist-only retake, cancelled approach and fixed airborne arc, negative screen");
        return HandTests.StopDuringDrop(folder);
    }
}

internal static partial class HandTests
{
    internal static int StopDuringDrop(string folder)=>InstanceTests.OnPrivateDesktop((_,_)=>
    {
        using var renderer=new Renderer();
        using var target=new Target();
        using var pet=new DesktopLayer();
        using var fruit=new DesktopLayer("DoroCursor.Tests.Combined");
        var output=new DesktopOutput(renderer,target.Cursor,pet,fruit);
        using var log=new StreamWriter(Path.Combine(folder,"combined-stop.csv"));
        log.WriteLine("command,drop,changedBefore,changedAfter,armedAfter,petVisible,fruitVisible");
        foreach(int id in new[]{DesktopTray.Pause,DesktopTray.Quit})
        {
            var session=new DesktopSession(output,20);
            double t=0;
            void Sample(string kind,int x,double dt)
            {
                t+=dt;
                session.Update(()=>session.Sample(Shape(kind,new(x,205)),new(0,0,760,500),t,false,false,false,false,new()));
            }
            for(int k=0;k<60 && session.Scene?.Cue!=Cue.Hold;k++)Sample("Hand",365,.2);
            Check(session.Scene?.Cue==Cue.Hold,"mock wrist hold");
            Sample("Arrow",420,1d/120);
            Check(session.Scene is {Cue:Cue.Drop,Landing:3} && target.Changed,"strong drop setup");
            session.Command(id,false);
            log.WriteLine($"{id},3,true,{target.Changed},{target.Armed},{pet.Visible},{fruit.Visible}");
            Check(!session.State.Active && session.Scene==null && !target.Changed && !target.Armed &&
                !pet.Visible && !fruit.Visible,"private pause / quit restoration");
            if(id==DesktopTray.Pause)session.Command(id,false);
            Sample("Hand",365,.2);
            Check(id==DesktopTray.Pause?session.Scene?.Cue==Cue.Brake:session.Scene==null,"stale action after stop");
            session.Stop();
        }
        Console.WriteLine("H03 private target restored during strong drop on pause and quit");
    });
}
