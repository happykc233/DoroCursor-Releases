using System.Numerics;
namespace DoroCursor;

internal sealed partial class Interaction
{
    readonly OrbitTracker orbit=new();
    double turnAt,satAt,coolUntil;
    Vector2 pivot;
    float orbitYaw,neckYaw,sitSpin;
    Pose approachPose,finalTurn;

    public bool Orbiting=>orbit.Active;
    public bool Sitting {get;private set;}
    public int SitCount {get;private set;}
    public double CoolUntil=>coolUntil;

    bool TryOrbit(PointerSample input,float dt,int h,int w,float opacity,bool justReleased,out Frame frame)
    {
        frame=default;
        bool started=Orbiting;
        var point=input.Position;
        if(input.Left || input.Right || input.OtherButton || ignoreUntilUp || justReleased || input.Time<coolUntil ||
            ReleaseLevel!=0 || lastVisible.DoroHeight!=h || lastVisible.OrangeWidth!=w ||
            input.Bounds!=lastVisible.FxBounds)
            orbit.Reset();
        else if(started || point!=lastVisible.Orange)
            orbit.Sample(point,lastVisible.Doro,input.Time,h,w,lastVisible.Orange,Chase.Chasing);

        if(!Orbiting)
        {
            // Resume chasing from the exact pose that was last visible. A fresh
            // left press is still dispatched as a real press on this same tick.
            if(started)Chase=Chase.AfterRelease(lastVisible,input);
            return false;
        }

        if(!started)
        {
            turnAt=input.Time;
            pivot=lastVisible.Doro;
            approachPose=lastVisible.Pose;
            orbitYaw=approachPose.Yaw;
            neckYaw=approachPose.HeadYaw;
            Click.Cancel(false);
        }

        // Keep the last visible position. The gesture anchor is never a destination.
        float age=(float)(input.Time-turnAt);
        Vector2 look=point-pivot;
        float target=look.LengthSquared()>1 ? Camera.Facing(look) : orbitYaw;
        float error=Wrap(target-orbitYaw);
        float fatigue=Ease((orbit.Turns-1)*.5f);
        // Keep turning through wrap-around when a fast arc overtakes the neck.
        if(MathF.Abs(error)>2.45f && error*orbit.Spin>0)
            error-=MathF.Tau*orbit.Spin;
        float turn=error*(1-MathF.Exp(-dt/(.079f+.044f*fatigue)));
        orbitYaw=Wrap(orbitYaw+Math.Clamp(turn,-dt*19,dt*19));
        float aim=Math.Clamp(Wrap(target-orbitYaw),-Chase.HeadLimit,Chase.HeadLimit);
        neckYaw+=(aim-neckYaw)*(1-MathF.Exp(-dt*24));
        var pose=OrbitPose.Turn(orbitYaw,neckYaw,orbit.Turns,age,orbit.Spin);
        if(age<.125f)pose=OrbitPose.Settle(approachPose,pose,age);
        if(!orbit.Complete)
        {
            frame=new(pivot,point,pose,h,w,opacity,OrbitTurns:orbit.Turns,OrbitSpin:orbit.Spin);
            return true;
        }
        finalTurn=pose;
        satAt=input.Time;
        sitSpin=orbit.Spin;
        coolUntil=satAt+OrbitPose.Duration+3;
        Sitting=true;
        SitCount++;
        orbit.Reset();
        frame=Seated(input,0,h,w,opacity);
        return true;
    }

    Frame Seated(PointerSample input,float age,int h,int w,float opacity)
    {
        Pose pose=OrbitPose.Sit(finalTurn.Yaw,age,sitSpin);
        if(age<.125f)pose=OrbitPose.Settle(finalTurn,pose,age);
        if(input.Bounds!=lastVisible.FxBounds||h!=lastVisible.DoroHeight) pivot=Fit(pivot,input.Bounds,.96f*h);
        return new(pivot,input.Position,pose,h,w,opacity,
            OrbitTurns:3,SitAge:age,OrbitSpin:sitSpin);
    }
}
