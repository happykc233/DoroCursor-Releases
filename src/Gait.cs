using System.Numerics;

namespace DoroCursor;

internal enum Pace { Idle, Walk, Trot, Sprint, Braking }

/// <summary>Phase is integrated from actual ground travel, independently of display refresh.</summary>
internal sealed class Gait
{
    public Pace Pace { get; private set; }
    public float Phase { get; private set; }
    public float Speed { get; private set; }
    public float Stride { get; private set; }
    public float Stance { get; private set; }
    Pose lastPose;
    static float Smooth(float a,float b,float x)
    {
        float t=Math.Clamp((x-a)/(b-a),0,1);
        return t*t*(3-2*t);
    }

    public Pose Apply(Pose pose, Vector2 travel, float dt, float scale, int screenWidth, bool braking, bool chasing)
    {
        if (braking)
        {
            Pace=Pace.Braking;
            // Plant all four paws, lean back and brace against the original velocity.
            return pose with { Lean=-.115f, Bob=-.028f, HeadPitch=-.06f,
                Swing=new(.106f,.106f,.046f,.046f) };
        }
        if (chasing && travel.LengthSquared()<.00001f && Pace is Pace.Walk or Pace.Trot)
        {
            // Pixel-quantized slow input often repeats the previous coordinate. Keep the
            // stance fixed without advancing its phase until motion or confirmed rest.
            Speed*=MathF.Exp(-dt/.05f);
            return pose with { Swing=lastPose.Swing, Lift=lastPose.Lift, Bob=lastPose.Bob, Lean=lastPose.Lean };
        }
        if (dt<=0 || travel.LengthSquared()<.00001f)
        {
            Speed=0;
            Pace=Pace.Idle;
            return pose;
        }
        float actual=travel.Length()/dt;
        float smoothTime=actual>.5f*screenWidth ? .05f : .105f;
        Speed+=(actual-Speed)*(1-MathF.Exp(-dt/smoothTime));
        float rate=Speed/Math.Max(screenWidth,1);
        float trot=Smooth(.08f,.18f,rate);
        float sprint=Smooth(.37f,.57f,rate);
        Pace=sprint>.5f ? Pace.Sprint : trot>.5f ? Pace.Trot : Pace.Walk;
        float floorDistance=new Vector2(travel.X,travel.Y/Camera.K).Length()/scale;
        float groundRate=floorDistance/dt;
        // A longer airborne arc keeps even a full-screen sprint legible at desktop frame rates.
        float stepReach=.104f + .074f*trot + .074f*sprint;
        float naturalStride=.19f + .26f*trot + .42f*sprint;
        float frequencyLimit=5.0f+1.6f*trot+1.4f*sprint;
        Stride=Math.Max(naturalStride,groundRate/frequencyLimit);
        Stance=stepReach/Stride;
        Phase=(Phase + floorDistance/Stride)%1;
        Vector4 timing=Vector4.Lerp(new(0,.5f,.25f,.75f),new(0,.5f,.5f,1f),trot);
        timing=Vector4.Lerp(timing,new(0,.14f,.53f,.66f),sprint);
        float arc=.028f + .024f*trot + .014f*sprint;
        Vector4 swing=default,lift=default;
        for(int limb=0;limb<4;limb++)
        {
            float phase=(Phase+timing[limb])%1;
            if (phase<Stance)
            {
                // Linear travel exactly cancels forward motion while this paw is planted.
                swing[limb]=stepReach*.5f-phase*Stride;
            }
            else
            {
                float flight=(phase-Stance)/(1-Stance);
                swing[limb]=stepReach*(Smooth(0,1,flight)-.5f);
                lift[limb]=arc*MathF.Pow(MathF.Sin(flight*MathF.PI),2);
            }
        }
        float bounce=.006f+.009f*trot+.010f*sprint;
        float wave=MathF.Cos(Phase*MathF.Tau*2);
        return lastPose = pose with { Swing=swing, Lift=lift, Bob=bounce*(.4f-wave),
            Lean=.015f*trot+sprint*(.122f+.019f*MathF.Sin(Phase*MathF.Tau)), HeadPitch=.056f*sprint };
    }
}

internal sealed partial class Chase
{
    readonly Gait gait=new();
    Vector2 slideVelocity;
    float slideDuration, slideElapsed;
    float turnRecovery;
    public Pace Pace => gait.Pace;
    public float StridePhase => gait.Phase;
    public float SmoothedSpeed => gait.Speed;

    bool AdvanceBrake(Vector2 goal, float dt)
    {
        turnRecovery=Math.Max(0,turnRecovery-dt);
        if (slideDuration<=0 && turnRecovery<=0 && gait.Speed>=.57f*bounds.Width &&
            ActualSpeed>.53f*bounds.Width && goal.LengthSquared()>height*height*.12f &&
            Vector2.Dot(Velocity,goal)<-.5f*ActualSpeed*goal.Length())
        {
            slideVelocity=Velocity;
            slideElapsed=0;
            slideDuration=Math.Min(.088f,1.2f*height/ActualSpeed);
        }
        if (slideDuration<=0) return false;
        float end=Math.Min(slideDuration,slideElapsed+dt);
        // Exact integral of linearly decreasing velocity, including the last partial frame.
        float delta=(end-slideElapsed)*(1-(end+slideElapsed)/(2*slideDuration));
        body=Fit(body+slideVelocity*delta,yaw);
        slideElapsed=end;
        if (slideElapsed>=slideDuration)
        {
            slideDuration=0;
            turnRecovery=.18f;
            speedPx=0;
        }
        return true;
    }
}

