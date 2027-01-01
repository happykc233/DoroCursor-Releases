using System.Numerics;
namespace DoroCursor;

internal sealed partial class Interaction
{
    internal void FollowHeld(PointerSample input)
    {
        down=Dragging=true;
        ignoreUntilUp=false;
        pressOrigin=input.Position;
        pressedAt=previous=input.Time;
        Click.Cancel(true);
    }

    internal void ResumeFromHand(Frame visible,PointerSample input)
    {
        Cancel(input.Left);
        Chase=Chase.AfterRelease(visible,input);
        lastVisible=visible;
    }
}

internal sealed partial class HandEngine
{
    // Capture momentum before the first visible change of pointer.
    internal void CarryChase(Vector2 at,float yaw,Vector2 velocityPx)
    {
        Body=at;
        Face=yaw;
        carriedVelocity=velocityPx;
        running=Limit(velocityPx,H*4.15f*.725f*Pace);
        move=float.Clamp(running.Length()/(H*3.05f),0,1);
    }
}

// Desktop samples are in physical pixels. The acting rig works in the same
// proportional space as the reference film (178 units per standing Doro).
internal sealed class HandTimeline(int? seed=null)
{
    readonly Random random=seed.HasValue?new(seed.Value):new();
    internal readonly Interaction Motion=new(seed);
    internal Shot? Scene {get; private set;}
    HandEngine? engine;
    bool carriedDrag,remember;
    Frame last;
    PointerFrame previous;
    public void Reset(bool held)
    {
        carriedDrag=remember=false;engine=null;Scene=null;previous=default;last=default;
        Motion.Cancel(held);
    }

    public Frame Step(PointerFrame sample,CursorPreferences prefs)
    {
        var input=sample.Input;
        bool hand=sample.Kind==PointerKind.Hand;
        float pace=prefs.Speed/100f,opacity=prefs.Opacity/100f;
        float scale=HandEngine.H/(float)prefs.Height;
        Scene=null;
        bool interrupted=!sample.Continuous || previous.Height!=sample.Height || previous.Width!=sample.Width;
        if(interrupted)remember=carriedDrag=false;
        if(engine!=null && interrupted)
        {
            Motion.ResumeFromHand(last,input);
            engine=null;
        }
        if(engine==null)
        {
            // A held orange keeps its ordinary drag until release, even on a link.
            carriedDrag=hand && input.Left && !interrupted &&
                (carriedDrag || previous.Kind==PointerKind.Arrow && previous.Input.Left);
            var velocity=Motion.Chase.Velocity;
            var chase=prefs.Apply(Motion.Step(input,prefs.Height,prefs.Width,pace,opacity,hand && !carriedDrag));
            if(!hand || carriedDrag || chase.Pose.Sleep.Act>=SleepAct.Asleep)
            {
                previous=sample;
                return last=chase;
            }
            var r=input.Bounds;
            var start=interrupted || last.DoroHeight==0 || last.Pose.Sleep.Act>=SleepAct.Asleep ? chase : last;
            engine=new HandEngine(random.Next(),start.Doro*scale){
                Area=new(r.X*scale,r.Y*scale,r.Width*scale,r.Height*scale),
                HandScale=HandAnchors.Size(prefs.Width)/(float)prefs.Height,
                PhysicalHeight=prefs.Height,Face=start.Pose.Yaw,
                Curious=true,rememberHand=remember
            };
            engine.CarryChase(start.Doro*scale,start.Pose.Yaw,interrupted?default:velocity);
            previous=sample;
            last=start;
        }
        bool discovery=engine.State==Cue.Cheer;
        engine.Pace=pace;
        var now=new InputPoint(input.Position*scale,hand,input.Left,false,input.Right);
        // Distribute real movement, but never invent button or cursor transitions
        // between samples. A stalled process cannot replay minutes of stale input.
        double dt=Math.Clamp(input.Time-previous.Input.Time,0,.25);
        int count=Math.Max(1,(int)Math.Ceiling(dt*HandEngine.TicksPerSecond-1e-7));
        // A cursor-only change at the same position must retain the last flick.
        if(engine.State==Cue.Hold && !hand && engine.Current.Input.Tip==now.Tip)count=1;
        float step=(float)Math.Max(1e-7,dt/count);
        var old=engine.Current.Input;
        Shot shot=default;
        for(int i=1;i<=count;i++)
        {
            var point=i==count?now:old with {Tip=Vector2.Lerp(old.Tip,now.Tip,i/(float)count)};
            var yaw=i==count?sample.Yaw:(float)(Math.Tau*((previous.HandSeconds+i*step)%20)/20);
            var physicalTip=i==count?sample.Tip:Vector2.Lerp(previous.Tip,sample.Tip,i/(float)count);
            shot=engine.Advance(point,step,yaw,physicalTip);
        }
        previous=sample;
        var model=prefs.Apply(shot.Model with {
            Doro=shot.Model.Doro/scale,Orange=input.Position,
            DoroHeight=prefs.Height,OrangeWidth=prefs.Width,Opacity=opacity,FxBounds=input.Bounds
        });
        Scene=shot with {Model=model,Input=now with {Tip=input.Position},Wrist=sample.Wrist??shot.Wrist/scale,Air=shot.Air/scale};
        if(!hand && shot.Cue is Cue.Orange or Cue.Return){
            remember=engine.rememberHand;
            bool fresh=(sample.Pressed&PointerButtons.Primary)!=0;
            Motion.ResumeFromHand(model,input with {Left=input.Left && !fresh});
            if(discovery && shot.Cue==Cue.Return && !input.Left)Motion.Chase.EaseAfterFall();
            engine=null;
            if(fresh){
                Scene=null;
                return last=prefs.Apply(Motion.Step(input,prefs.Height,prefs.Width,pace,opacity));
            }
            if(input.Left)Motion.FollowHeld(input);
        }
        return last=model;
    }
}
