using System.Numerics;
namespace DoroCursor;

internal sealed partial class Interaction
{
    double releaseTime=double.NegativeInfinity;
    float releasePower,arcHeight,releaseTurn,hopRoom;
    Pose releasePose;
    Vector2 impact,landing,flightAxis;
    float RecoveryDuration => ReleaseLevel==3 ? 2f : .68f;

    static float Ease(float t)
    {
        t=Math.Clamp(t,0,1);
        return t*t*(3-2*t);
    }
    static float Wrap(float a) => MathF.IEEERemainder(a,MathF.Tau);
    static Vector2 Forward(float yaw) => Vector2.Normalize(new(MathF.Sin(yaw),Camera.K*MathF.Cos(yaw)));
    static float Tip(float length,int width) => width*Math.Max(.16f,.5f*length-.088f)+PendulumRig.Hotspot(length,width);

    static Vector2 Fit(Vector2 point,Rectangle bounds,float radius)
    {
        float x=MathF.Min(radius,(bounds.Width-1)*.5f),y=MathF.Min(radius,(bounds.Height-1)*.5f);
        return Vector2.Clamp(point,new(bounds.Left+x,bounds.Top+y),new(bounds.Right-1-x,bounds.Bottom-1-y));
    }

    internal static int Classify(float stretch) => stretch<2 ? 1 : stretch<=3 ? 2 : 3;

    void BeginRelease(PointerSample input)
    {
        Attached=Dragging=closing=false;
        Click.Cancel(false);
        releaseTime=input.Time;
        ReleaseLevel=Classify(length);
        releasePower=Math.Clamp((length-1)/(Maximum-1),0,1);
        float variant=(float)((input.Time*.671+GripCount*.382+Math.Abs(input.Position.X)*.021)%1);
        releasePose=carried.Pose with {Variant=variant};
        flightAxis=Forward(linkAngle);
        int h=carried.DoroHeight;
        bool flip=ReleaseLevel==3;
        // Follow the contracting endpoint through the first impact. Then the fruit
        // and actor have separate paths, so moving the cursor cannot interrupt a fall.
        releaseTurn=flip?Math.Clamp(angularSpeed*.04f,-.56f,.56f)*spinLift:0;
        Pose at=FlyPose(.08f);
        impact=ContactAt(at,.08f,input.Bounds);
        var normal=-flightAxis;
        var radial=carried.Doro-carried.Orange;
        if(radial.LengthSquared()>1 && spinLift>0)
            normal=Vector2.Normalize(Vector2.Lerp(normal,Vector2.Normalize(radial),.88f*spinLift));
        var offset=flip ? Flight.Travel(normal,carried.Doro-impact,releaseVelocity,h,releasePower,spinLift)
                        : -flightAxis*h*.58f;
        var segment=Flight.Fraction(impact,offset,input.Bounds,.94f*h);
        landing=impact+segment*offset;
        float room=MathF.Max(0,MathF.Min(impact.Y,landing.Y)-input.Bounds.Top-h*.94f);
        arcHeight=flip?MathF.Min(h*(.23f+.08f*releasePower+.095f*spinLift)*MathF.Sqrt(segment),room):0;
        hopRoom=flip?MathF.Max(0,landing.Y-input.Bounds.Top-h*.94f):0;
    }

    Pose FlyPose(float age)
    {
        var p=Stunt.Release(releasePose,ReleaseLevel,age,releasePower) with {Variant=releasePose.Variant};
        if(releaseTurn==0)return p;
        float coast=Flight.Coast(age), flight=Ease((age-.08f)/.35f);
        return p with
        {
            Twist=p.Twist-releaseTurn*(coast+.48f*flight)*(1-Ease((age-.28f)/.36f)),
            Bank=p.Bank+.48f*releaseTurn*flight*(1-Ease((age-.43f)/.28f))
        };
    }

    Vector2 ContactAt(Pose pose,float age,Rectangle bounds)
    {
        int h=carried.DoroHeight;
        var axis=flightAxis;
        if(releaseTurn!=0)
        {
            var (s,c)=MathF.SinCos(releaseTurn*Flight.Coast(age));
            axis=new(c*axis.X-s*axis.Y,s*axis.X+c*axis.Y);
        }
        Vector2 contact=carried.Orange-axis*Tip(Spring(age),carried.OrangeWidth)-Chase.MouthOffset(pose,h);
        // At a wall the held tip already touches the face. Stop following it before
        // it would pull the body off screen. Ease inward if it started in a corner.
        Vector2 safe=Fit(contact,bounds,.94f*h);
        if(safe==contact) return safe;
        Vector2 held=carried.Doro;
        Vector2 limit=Vector2.Clamp(contact,Vector2.Min(held,safe),Vector2.Max(held,safe));
        return Vector2.Lerp(limit,safe,Ease(age/.08f));
    }

    // Three alternating, decaying pulses after the first squash. The zero-slope
    // endpoints avoid a velocity discontinuity at pickup or when returning to rest.
    float Spring(float t)
    {
        if(t<.08f) return float.Lerp(length,1-.12f-.30f*releasePower,Ease(t/.08f));
        if(t>=.6f) return 1;
        float time=t-.08f;
        float damp=MathF.Exp(-time*5.5f)*(1-Ease((time-.38f)/.14f));
        return 1-(.12f+.30f*releasePower)*damp*MathF.Cos(time*MathF.Tau/.205f);
    }

    Frame Bounce(Frame f,float age)
    {
        if(age>=.6f) return f;
        // Reorient the leaf smoothly as the extension decays.
        float angle=(carried.Axis+releaseTurn*Flight.Coast(age))*(1-Ease((age-.08f)/.52f));
        return f with {Stretch=Spring(age),Axis=angle,Bend=carried.Bend*(1-Ease(age/.08f))};
    }

    Frame Recover(PointerSample input,float age,int h,int w,float opacity)
    {
        bool flip=ReleaseLevel==3;
        var pose=FlyPose(age);
        Vector2 center;
        if(age<=.08f)
        {
            center=ContactAt(pose,age,input.Bounds);
        }
        else
        {
            float t=Math.Clamp((age-.08f)/(flip?.35f:.5f),0,1);
            float progress=flip?t*(1.6f-.6f*t):t*(2-t);
            float rebound=flip?Math.Min(Flight.Hop(age,h,releasePower),hopRoom):0;
            center=Vector2.Lerp(impact,landing,progress)-new Vector2(0,4*arcHeight*t*(1-t)+rebound);
        }
        var f=new Frame(center,input.Position,pose,h,w,opacity,StunAge:flip?age:-1);
        return Bounce(f,age);
    }
}
