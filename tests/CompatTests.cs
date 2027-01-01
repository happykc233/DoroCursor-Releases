using System.Numerics;
using static DoroCursor.PointerKind;
using static System.MathF;
namespace DoroCursor;

// Pure replay through the pointer gate and the production animation timeline.
// No raw input registration, hardware events, system cursor or settings store.
internal static class CompatTests
{
    static readonly Vector2 Home=new(640,480),Far=new(1500,480);
    static void Check(bool ok,string message)
    {
        if(!ok)throw new InvalidDataException(message);
    }

    sealed class Track
    {
        readonly HandTimeline timeline=new(20);
        readonly WindowPointerGate gate=new();
        readonly PointerTrack track=new();
        internal CursorPreferences Prefs=new();
        internal Rectangle Bounds=new(0,0,1920,1080);
        internal Interaction Motion=>timeline.Motion;
        internal Shot? Scene=>timeline.Scene;
        internal PointerFrame Pointer;
        internal Frame Frame;
        internal int Steps;
        double time;
        internal Frame Tick(PointerKind kind=Arrow,Vector2? point=null,bool left=false,bool right=false,
            double dt=1d/60,int wheel=0,int horizontal=0,bool overSettings=false)
        {
            time+=dt;
            Steps++;
            var p=point??Home;
            var input=gate.Filter(new(p,Bounds,time,left,right,kind.ShowsPet()),overSettings,Motion,Prefs.Height,Prefs.Width);
            if(gate.Yielding)kind=Settings;
            Pointer=track.Record(input,kind,Prefs.Height,Prefs.Width,wheel,horizontal);
            Frame=timeline.Step(Pointer,Prefs);
            Check(Frame.Orange==p && Pointer.Tip==p && Pointer.Wheel==wheel && Pointer.HorizontalWheel==horizontal,"hotspot / wheel changed");
            if(!input.Visible)Check(Scene==null,"hidden hand continued");
            return Frame;
        }

        internal void Sleep()
        {
            Tick(dt:0);
            for(int t=1;t<=90;t++)
            {
                Tick(dt:1,wheel:t%2==0?120:-120,horizontal:t%7==0?120:0);
                Check((Frame.Pose.Sleep.Act==SleepAct.Asleep)==(t==90),"wheel reset 90s sleep");
            }
        }
        internal void Hang(bool held=false)
        {
            for(int i=0;i<720;i++)
            {
                Tick(Hand,left:held);
                if(Scene?.Cue==Cue.Hold)return;
            }
            throw new InvalidDataException("natural grip timeout");
        }
        internal void NoBite()=>Check(Motion.Click.Hits+Motion.Click.Misses==0 && !Motion.Click.Holding && !Motion.Attached,"extra orange gesture");
    }

    internal static int Run(string folder)
    {
        using var log=new StreamWriter(Path.Combine(folder,"compat.csv"));
        log.WriteLine("syntheticCase,result,samples,endKind,sleep,cue,bites,misses,grips,sits,sleepTaps,detail");
        List<string> failures=[];
        void Case(string name,Action<Track> run)
        {
            var a=new Track();
            string issue="";
            try { run(a); }
            catch(InvalidDataException ex){issue=ex.Message;failures.Add(name+" "+issue);}
            var m=a.Motion;
            log.WriteLine($"{name},{(issue==""?"PASS":"FAIL")},{a.Steps},{a.Pointer.Kind},{a.Frame.Pose.Sleep.Act},{a.Scene?.Cue},{m.Click.Hits},{m.Click.Misses},{m.GripCount},{m.SitCount},{m.TapCount},{issue}");
        }
        Case("sleep-wheel-motion",SleepAndMotion);
        Case("sleep-hand-orange-taps",SleepAndTaps);
        Case("hand-press-before-catch",PressedBeforeCatch);
        Case("hand-circles",HandCircles);
        Case("held-after-landing",a=>{
            a.Hang();
            for(int i=0;i<60;i++)a.Tick(Hand,left:true);
            a.Tick(left:true);
            Check(a.Scene is {Cue:Cue.Drop,Landing:0} && !a.Motion.Attached,"stationary hand release");
            for(int i=0;i<250;i++)a.Tick(Arrow,Far,true);
            Check(a.Motion.Attached && a.Motion.GripCount==1,"held drag not resumed after landing");
            a.Tick(Arrow,Far);
            a.NoBite();
        });
        Case("attached-to-hand-release",a=>{
            a.Tick();a.Tick(left:true);
            for(int k=0;k<140;k++)a.Tick(Arrow,Far,true);
            Check(a.Motion.Attached,"missing original grip");
            a.Tick(Hand,Far,true);
            Check(a.Scene==null && a.Motion.Attached,"dropped an active drag at a link");
            a.Tick(Hand,Far);
            Check(a.Scene?.Cue==Cue.Brake && !a.Motion.Attached,"did not brake on button up");
            a.Tick(Text,Far);
            for(int i=0;i<90;i++)a.Tick(Arrow,Far);
            Check(a.Motion.GripCount==1 && a.Motion.ReleaseLevel==0,"stale grip");
            a.NoBite();
        });
        Case("secondary-released-on-arrow",a=>{
            for(int i=0;i<27;i++)a.Tick(Hand,right:true);
            for(int i=0;i<100;i++)a.Tick(Arrow,Far,right:i<10);
            a.NoBite();
            Check(a.Motion.GripCount==0 && a.Motion.TapCount==0,"secondary crossed into a primary gesture");
        });
        Case("arrow-click-miss",a=>{
            a.Tick();a.Tick(point:Far,left:true);a.Tick(point:Far);
            for(int i=0;i<120;i++)a.Tick(point:Far);
            Check(a.Motion.Click.Misses==1 && a.Motion.Click.Hits==0 && a.Motion.GripCount==0,"delayed bite");
        });
        foreach(bool early in new[]{false,true})
        {
            Case($"arrow-drag-early-{early}",a=>Drag(a,early));
            foreach(int ticks in new[]{6,27})
                Case($"held-hand-{ticks}-early-{early}",a=>Cross(a,ticks,early));
        }
        foreach(int ticks in new[]{6,27})
            Case($"fresh-press-on-arrow-{ticks}",a=>{
                a.Tick();
                for(int k=0;k<ticks;k++)a.Tick(Hand);
                a.Tick(left:true);a.Tick();
                Check(a.Motion.Click.Hits+a.Motion.Click.Misses==1,"fresh primary press lost");
            });
        foreach(bool swapped in new[]{false,true})
        foreach(bool primaryFirst in new[]{false,true})
            Case($"text-chord-swapped-{swapped}-primaryFirst-{primaryFirst}",a=>Chord(a,swapped,primaryFirst));
        foreach(bool near in new[]{false,true})Case(near?"three-turn-dizzy":"distant-circles",a=>Orbit(a,near));
        Case("settings-capture",SettingsDrag);
        Case("negative-screen-scale",Screens);
        if(failures.Count>0)throw new InvalidDataException("09 "+string.Join(" / ",failures));
        return 0;
    }

    static void SleepAndMotion(Track a)
    {
        a.Sleep();
        var spot=a.Frame.Doro;
        a.Tick(Hand);
        Check(a.Pointer.Wrist!=null && a.Frame.Doro==spot && a.Scene==null,"static hand woke pet");
        for(int n=1;n<=30;n++)
        {
            a.Tick(Hand,Home+new Vector2(n,0),wheel:-120);
            Check(a.Frame.Pose.Sleep.Act==SleepAct.Asleep && a.Scene==null,"woke inside width");
        }
        var target=Home+new Vector2(31,0);
        a.Tick(Hand,target);
        Check(a.Frame.Pose.Sleep.Act==SleepAct.Rub && a.Scene==null,"slow wake beyond one width");
        for(int i=0;i<310 && a.Scene==null;i++)a.Tick(Hand,target);
        Check(a.Scene?.Cue==Cue.Brake,"missing fresh hand observation after wake");
    }

    static void SleepAndTaps(Track a)
    {
        a.Sleep();
        for(int i=0;i<5;i++){a.Tick(Hand,left:true);a.Tick(Hand);}
        a.Tick(Hand,left:true);a.Tick(left:true);a.Tick();
        Check(a.Motion.TapCount==0 && a.Frame.Pose.Sleep.Act==SleepAct.Asleep,"cross-mode sleep count");
        for(int i=1;i<=5;i++)
        {
            a.Tick(left:true);a.Tick();
            Check(a.Motion.TapCount==i && a.Frame.Pose.Sleep.Act==(i==5?SleepAct.Grumpy:SleepAct.Asleep),"five orange taps");
        }
        a.NoBite();
    }

    static void PressedBeforeCatch(Track a)
    {
        a.Tick();a.Tick(Hand,left:true);a.Hang(true);
        a.Tick(Hand);
        Check(a.Scene?.Clicks==0,"half tap counted");
        a.Tick(Hand,right:true);a.Tick(Hand);
        Check(a.Scene?.Clicks==0,"secondary tap counted");
        for(int i=0;i<5;i++){a.Tick(Hand,left:true);a.Tick(Hand);}
        Check(a.Scene is {Clicks:5,Scramble:true},"five fresh hand taps");
        a.Tick(Text);
        a.Tick();
        a.NoBite();
        Check(a.Motion.TapCount==0 && !a.Motion.Orbiting,"tap leakage");
    }

    static void HandCircles(Track a)
    {
        a.Hang();
        for(int i=0;i<240;i++)
        {
            float t=Tau*i/48;
            a.Tick(Hand,Vector2.Round(Home+new Vector2(Cos(t),Sin(t))*32));
            Check(a.Scene?.Cue==Cue.Hold && !a.Motion.Orbiting && a.Motion.SitCount==0,"hand circle became orange gesture");
        }
        a.Tick(Unknown);a.Tick();
        a.NoBite();
    }

    static void Drag(Track a,bool early)
    {
        a.Tick();a.Tick(left:true);
        for(int k=0;k<(early?3:140);k++)a.Tick(Arrow,Far,true);
        Check(a.Motion.Attached!=early,"ordinary drag timing");
        for(int k=0;k<130;k++)a.Tick(Arrow,Far);
        Check(a.Motion.GripCount==(early?0:1),"drag caught late");
        a.NoBite();
    }

    static void Cross(Track a,int ticks,bool early)
    {
        a.Tick();a.Tick(left:true);
        for(int i=0;i<ticks;i++)a.Tick(Hand,Home,true);
        a.Tick(Arrow,Far,true);
        Check(!a.Motion.Attached,"instant reattachment");
        for(int k=0;k<(early?2:180);k++)a.Tick(Arrow,Far,true);
        Check(a.Motion.Attached!=early,"rejoin while held");
        for(int k=0;k<90;k++)a.Tick(Arrow,Far);
        Check(a.Motion.GripCount==(early?0:1),"wrong rejoin count");
        a.NoBite();
    }

    static void Chord(Track a,bool swapped,bool primaryFirst)
    {
        a.Hang();
        a.Tick(Text);
        bool left=false,right=false;
        void Buttons(ushort flags,PointerKind kind)
        {
            PointerFeed.Decode(flags,0,swapped,n=>{
                left=n.Primary??left;right=n.Secondary??right;
                a.Tick(kind,left:left,right:right);
            });
        }
        Buttons(5,Text);
        Check(a.Pointer.Pressed==(PointerButtons.Primary|PointerButtons.Secondary),"combined press");
        ushort first=(ushort)(swapped==primaryFirst?8:2);
        Buttons(first,Hand);
        Check(a.Pointer.Released==(primaryFirst?PointerButtons.Primary:PointerButtons.Secondary),"swapped release");
        Buttons((ushort)(10-first),Hand);
        Check(a.Pointer.Held==0 && a.Scene is {Clicks:0,Cue:Cue.Brake},"chord leaked");
        a.Tick();
        a.NoBite();
    }

    static void Orbit(Track a,bool near)
    {
        var center=a.Tick().Doro;
        for(int i=0;i<12;i++)a.Tick();
        for(int i=0;i<=198 && !a.Motion.Sitting;i++)
        {
            float t=.53f+Tau*i/(.92f*60);
            var p=Vector2.Round(center+(near?130:315)*new Vector2(Cos(t),Sin(t)));
            a.Tick(point:p);
            if(!near)Check(!a.Motion.Orbiting,"distant orbit latched");
        }
        Check(a.Motion.Sitting==near,"three-circle result");
        if(!near)return;
        var origin=a.Frame.Doro;
        for(int k=0;k<210 && a.Motion.Sitting;k++)a.Tick(point:Far);
        Check(!a.Motion.Sitting && a.Frame.Doro==origin,"dizzy return snapped");
        for(int k=0;k<30;k++)
        {
            a.Tick(point:Far);
            Check(a.Motion.Chase.Pace is not (Pace.Sprint or Pace.Braking),"sprint after dizzy");
        }
        Check(a.Frame.Doro!=origin && a.Motion.SitCount==1,"no slow return");
    }

    static void SettingsDrag(Track a)
    {
        a.Tick();
        a.Tick(Hand,left:true,overSettings:true);
        a.Tick(Hand,Far,left:true);
        a.Tick(Hand,Far);
        Check(a.Pointer.Kind==Settings && a.Scene==null,"settings release leaked");
        a.Tick(Hand,Far);
        Check(a.Scene?.Cue==Cue.Brake && a.Pointer.Yaw==0,"settings return");
        a.NoBite();
    }

    static void Screens(Track a)
    {
        a.Hang();
        a.Prefs=new(48,64,20,50,false,36);
        a.Bounds=new(-2560,-200,2560,1440);
        var p=new Vector2(-1750,440);
        a.Tick(Hand,p);
        Check(!a.Pointer.Continuous && a.Pointer.SpeedH==0 && a.Scene is {Speed:0,Landing:-1},"false fling");
        Check(a.Frame.DoroHeight==48 && a.Frame.OrangeWidth==64 && a.Frame.Opacity==.2f &&
            a.Frame.DoroOpacity==.36f && a.Pointer.Wrist==p+HandAnchors.Offset(a.Pointer.Yaw,HandAnchors.Size(64)),"independent scales");
        a.Tick(Forbidden,p);
        a.Tick(Unknown,p);
        a.Tick(Hand,p);
        Check(a.Pointer.Yaw==0 && a.Scene?.Cue==Cue.Brake,"unknown cursor resume");
    }
}
