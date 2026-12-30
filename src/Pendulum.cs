using System.Numerics;
namespace DoroCursor;

// Positive angles are clockwise in the desktop plane. The load is free to keep
// its tangential speed when the pivot (actual click point) stops or reverses.
internal sealed partial class Interaction
{
    public float Momentum {get;private set;}
    public float LoadYaw {get;private set;}
    public float Impact {get;private set;}
    readonly Queue<(double t,Vector2 p)> path=new();
    float theta,rate,restAngle,balance,travelled,carriedStretch,still;
    bool flying,sway,returnStroke;
    Vector2 stroke;
    double turned,wall,driveAt;

    void ResetMass(Vector2 p)
    {
        path.Clear();
        path.Enqueue((gripAt,p));
        Momentum=LoadYaw=Impact=rate=travelled=carriedStretch=still=0;
        flying=sway=returnStroke=false;
        turned=wall=driveAt=double.NegativeInfinity;
        stroke=default;
    }

    static Vector2 UnitAt(float a)=>new(MathF.Cos(a),MathF.Sin(a));
    static float AngleOf(Vector2 v)=>MathF.Atan2(v.Y,v.X);

    Vector2 At(double t)
    {
        var before=path.Peek();
        foreach(var next in path)
        {
            if(next.t>=t)
                return Vector2.Lerp(before.p,next.p,(float)Math.Clamp((t-before.t)/Math.Max(1e-6,next.t-before.t),0,1));
            before=next;
        }
        return before.p;
    }

    bool MoveMass(Frame f,PointerSample input,float dt)
    {
        double now=input.Time;
        Vector2 p=f.Orange;
        const float chord=.070f;
        path.Enqueue((now,p));
        while(path.Peek().t<now-2*chord-.08)path.Dequeue();
        Vector2 middle=At(now-chord);
        Vector2 v=(p-middle)/chord,prior=(middle-At(now-2*chord))/chord;
        float movement=Vector2.Distance(p,carried.Orange);
        float speed=v.Length();
        still=movement>.01f?0:still+dt;
        bool moving=still<.020f && speed>135;
        float curve=TurnBetween(prior,v)/chord;
        // Two adjacent chords supply curvature, not an absolute angle to snap to.
        // Reject a single 180-degree flick and the final chord of a stopped arc.
        bool arc=moving && prior.LengthSquared()>135*135 && Math.Abs(curve) is >2.7f and <22;
        if(arc)
        {
            if(now-driveAt>.17)rate=0;
            rate=float.Lerp(rate,curve,1-MathF.Exp(-dt/.068f));
            driveAt=now;
        }
        bool rotate=arc && Math.Abs(rate)>3.35f;
        if(speed>240 && moving)
        {
            var direction=v/speed;
            if(Vector2.Dot(stroke,direction)<-.88f)
            {
                returnStroke=travelled>58 && now-turned<.71;
                if(travelled>58)turned=now;
                travelled=0;
            }
            stroke=direction;
            travelled+=movement;
        }
        bool rock=returnStroke && now-turned<.27 && travelled>40;
        if(!flying)
        {
            if(!rotate&&!rock)return false;
            flying=true;
            sway=rock;
            theta=AngleOf(Forward(linkAngle));
            Momentum=0;
            carriedStretch=length;
            reverseAt=double.NegativeInfinity;
            if(sway)
            {
                // Hang below a horizontal stroke. For vertical sweeps, choose
                // the side that keeps the body's current facing closest.
                restAngle=AngleOf(stroke)+MathF.PI/2;
                if(MathF.Abs(stroke.X)>.45f?MathF.Sin(restAngle)>0:MathF.Cos(restAngle-theta)<0)
                    restAngle+=MathF.PI;
                balance=0;
            }
        }
        if(rotate)sway=false;

        // Integrate a finite torque. Counter-steering has to spend the current
        // angular momentum before it can accelerate in the other direction.
        int count=Math.Max(1,(int)MathF.Ceiling(120*dt));
        float step=dt/count;
        for(int i=0;i<count;i++)
        {
            float before=Momentum;
            if(sway)
            {
                float cross=Vector2.Dot(UnitAt(restAngle+MathF.PI/2),v);
                balance=float.Lerp(balance,.95f*MathF.Tanh(cross/560f),1-MathF.Exp(-step/.036f));
                float damping=moving?10.8f:4.4f;
                float force=Wrap(restAngle+balance-theta)*106-damping*Momentum;
                Momentum+=force*step;
            }
            else if(rotate && now-wall>.19)
            {
                float target=AngleOf(v)+rate*chord/2+MathF.CopySign(.98f,rate);
                float error=Wrap(target-theta);
                float torque=7.5f*(rate-Momentum);
                if(rate*Momentum>=0)torque+=22*error;
                // The hand may restart on the opposite side of the circle from
                // the coasting load. A faster, same-direction stroke still adds
                // energy even while the two phases are far apart.
                if(now-wall>.5 && rate*Momentum>0 && MathF.Abs(rate)>MathF.Abs(Momentum))
                    torque=MathF.CopySign(MathF.Max(MathF.Abs(rate-Momentum)*1.15f,
                        torque*MathF.Sign(rate)),rate);
                Momentum+=Math.Clamp(torque,-65,65)*step;
            }
            else
            {
                // Rolling resistance rises a little as the feet approach the floor.
                // This gives about 1/4 turn at 6 rad/s and .7 at 10 rad/s.
                float friction=11.8f+2.4f*(1-Ease((MathF.Abs(Momentum)-4)/3));
                Momentum=MathF.CopySign(Math.Max(0,MathF.Abs(Momentum)-friction*step),Momentum);
            }
            Momentum=Math.Clamp(Momentum,-14.35f,14.35f);
            theta=Wrap(theta+(before+Momentum)*.5f*step);
            float lag=-.73f*MathF.Tanh(.082f*Momentum);
            LoadYaw=float.Lerp(LoadYaw,lag,1-MathF.Exp(-step/.080f));
        }
        float angular=MathF.Abs(Momentum);
        float raised=sway?MathF.Max(Ease(angular/7),.68f*Ease(MathF.Abs(Wrap(theta-restAngle))/.72f)):
            Ease((angular-.7f)/5.1f);
        spinLift=float.Lerp(spinLift,raised,1-MathF.Exp(-dt/(raised>spinLift?.115f:.122f)));
        float forceLoad=Math.Clamp(angular/10,0,1);
        float retained=sway?.40f:.64f;
        carriedStretch=MathF.Max(carriedStretch,1+(Maximum-1)*forceLoad);
        float stable=1+(carriedStretch-1)*retained;
        float targetLength=MathF.Max(stable,1+(Maximum-1)*forceLoad);
        length=float.Lerp(length,targetLength,1-MathF.Exp(-dt/.12f));
        float squash=1-Ease((float)(input.Time-wall)/.23f);
        Impact=float.Lerp(Impact,squash,1-MathF.Exp(-dt/.026f));
        yaw=gripAim=linkAngle=Camera.Facing(UnitAt(theta));
        span=Forward(linkAngle)*(RestSpan(f)+.5f*(length-1)*f.OrangeWidth);
        pullPoint=p;
        pullTime=now;
        smoothDrag=default;
        brakingAt=double.NaN;
        if(!rotate && spinLift<.004f && angular<.08f && (!sway||MathF.Abs(Wrap(theta-restAngle))<.023f))
        {
            flying=sway=false;
            spinLift=Momentum=LoadYaw=Impact=0;
        }
        return true;
    }

    Frame WallResponse(Frame before,Frame held,PointerSample input)
    {
        float h=held.DoroHeight;
        if(held.Doro==Fit(held.Doro,input.Bounds,1.15f*h))return held;
        // Solve contact on the articulated silhouette. A single radius makes a
        // foreshortened pose bounce well before it reaches the edge.
        float incoming=Momentum;
        for(int i=0;i<4;i++)
        {
            Vector2 correction=CollisionHull.Correction(held,input.Bounds);
            float depth=correction.Length();
            if(depth<.15f)break;
            Vector2 axis=UnitAt(theta);
            Vector2 inward=correction/depth;
            Vector2 tangent=new(axis.Y,-axis.X);
            float signed=Vector2.Dot(tangent,inward);
            if(i==0 && input.Time-wall>.18 && signed*Momentum<0)
            {
                wall=input.Time;
                Momentum*=-.45f;
                Impact=.24f;
            }
            float derivative=MathF.Max(.4f,Math.Abs(signed))*Vector2.Distance(held.Doro,held.Orange);
            theta=Wrap(theta+MathF.CopySign(Math.Clamp(depth/derivative,0,.18f),signed));
            axis=UnitAt(theta);
            yaw=gripAim=linkAngle=Camera.Facing(axis);
            span=axis*(RestSpan(held)+.5f*(length-1)*held.OrangeWidth);
            var pose=before.Pose with {Yaw=yaw};
            var body=before.Orange-axis*Tip(length,held.OrangeWidth)-Chase.MouthOffset(pose,held.DoroHeight);
            held=PendulumRig.Apply(before with {Doro=body,Pose=pose,Axis=theta},incoming,spinLift,LoadYaw,Impact);
        }
        return held;
    }
}
