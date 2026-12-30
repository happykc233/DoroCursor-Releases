using System.Numerics;
namespace DoroCursor;

internal sealed partial class Interaction
{
    const float Maximum=5.6f;
    float yaw,linkAngle,length,footPhase,walking;
    double reverseAt,pullTime,brakingAt;
    bool drawingIn;
    Pose pickup;
    Vector2? catchBase;
    // Virtual load on the two-dimensional desktop. Its separation vector points
    // from the braced body to the cursor. Only the projecting jaw touches the tip.
    Vector2 pullPoint, span, smoothDrag;
    float gripAim;
    Vector2 releaseVelocity;
    float angularSpeed, spinLift;

    void BeginGrip(Frame f)
    {
        catchBase=f.Doro;
        pickup=f.Pose;
        yaw=pickup.Yaw;
        Vector2 delta=f.Orange-Bite.Lips(f);
        linkAngle=delta.LengthSquared()>1 ? Camera.Facing(delta) : yaw;
        gripAim=yaw;
        span=Forward(linkAngle)*RestSpan(f);
        pullPoint=f.Orange;
        pullTime=gripAt;
        reverseAt=double.NegativeInfinity;
        brakingAt=double.NaN;
        drawingIn=false;
        smoothDrag=releaseVelocity=default;
        footPhase=walking=angularSpeed=spinLift=0;
        ResetMass(f.Orange);
        length=1;
    }

    // The screen-space lever includes the chin and a tucked front stance.
    static float RestSpan(Frame f) => f.DoroHeight*.36f+.36f*f.OrangeWidth;

    // The spring still stores extension in half-width units. During a pullback
    // the actual hand travels over the additional length from the waist to
    // the free lobe. Convert that part before shortening the spring, otherwise
    // Doro moves forward when the pointer moves back towards the mouth.
    static float Retract(float length,int width,float travel)
    {
        float target=Tip(length,width)-travel;
        if(target<=Tip(1,width))return 1;
        float lo=1,hi=length;
        for(int i=0;i<20;i++)
        {
            float mid=(lo+hi)*.5f;
            if(Tip(mid,width)<target)lo=mid;
            else hi=mid;
        }
        return (lo+hi)*.5f;
    }
    static float TurnBetween(Vector2 from,Vector2 to) =>
        MathF.Atan2(from.X*to.Y-from.Y*to.X,Vector2.Dot(from,to));

    float SafeDirection(Frame frame,Rectangle bounds,float target)
    {
        // A turn close to an edge may otherwise swing the entire pet off screen.
        float h=frame.DoroHeight,radius=Tip(length,frame.OrangeWidth);
        float reach=h*1.85f+radius;
        Vector2 p=frame.Orange;
        if(p.X>bounds.Left+reach && p.X<bounds.Right-reach && p.Y>bounds.Top+reach && p.Y<bounds.Bottom-reach)
            return target;
        float best=target,score=float.MaxValue;
        for(int i=0;i<24;i++)
        {
            float angle=target+(i%2==0?-i/2:(i+1)/2)*MathF.Tau/24;
            var center=p-Forward(angle)*radius-Chase.MouthOffset(new Pose(Yaw:angle),frame.DoroHeight);
            float miss=Vector2.DistanceSquared(center,Fit(center,bounds,.77f*h));
            float cost=miss+MathF.Pow(h*.11f*(angle-target),2);
            if(cost<score) (score,best)=(cost,angle);
            if(cost==0) break;
        }
        // Minimax headings measured on the braced mesh, balancing the asymmetric
        // fringe, feet and bun when both horizontal and vertical margins run out.
        float edgeX=Math.Min(p.X-bounds.Left,bounds.Right-1-p.X);
        float edgeY=Math.Min(p.Y-bounds.Top,bounds.Bottom-1-p.Y);
        float corner=Ease(1-Math.Max(edgeX,edgeY)/Math.Max(.74f*h,radius*.6f));
        bool right=p.X>bounds.Left+bounds.Width*.5f, bottom=p.Y>bounds.Top+bounds.Height*.5f;
        float optimum=(right ? (bottom?28:143) : (bottom?-25:-135))*MathF.PI/180;
        return best+corner*Wrap(optimum-best);
    }

    void MoveLoad(Frame f,PointerSample input,float dt)
    {
        float radius=.5f*f.OrangeWidth;
        float rest=RestSpan(f);
        var delta=f.Orange-pullPoint;
        float distance=delta.Length();
        float gap=(float)(input.Time-pullTime);
        bool toward=drawingIn && gap<.085f && Vector2.Dot(span,delta)<0;
        if(distance<.01f || (distance<2.55f && !toward))return;
        // Reject extremely slow drift after a hold. Accumulate subpixel-rate
        // samples by distance, so a 30 px/s drag still reads at 240 Hz.
        if(distance<3.5f && gap>.55f)
        {
            pullTime=input.Time;
            pullPoint=f.Orange;
            smoothDrag=default;
            return;
        }
        float elapsed=gap>.18f ? Math.Max(.055f,dt) : Math.Clamp(gap,.001f,.18f);
        if(distance>8 && gap>.085f)elapsed=Math.Max(.001f,dt);
        pullTime=input.Time;
        pullPoint=f.Orange;
        Vector2 motion=delta/elapsed;
        if(gap>.18f)smoothDrag=default;
        var prior=smoothDrag;
        smoothDrag=Vector2.Lerp(prior,motion,prior==default?1:1-MathF.Exp(-elapsed/.022f));
        float before=span.Length();
        float back=before>1 ? -Vector2.Dot(span,delta)/before : 0;
        if(back>0 && length>1)
        {
            float reduced=Retract(length,f.OrangeWidth,back);
            float offset=PendulumRig.Hotspot(length,f.OrangeWidth)-PendulumRig.Hotspot(reduced,f.OrangeWidth);
            // A sharp uninterrupted reversal also sweeps the airborne body
            // towards the incoming hand. A measured pullback leaves it braced.
            float sweep=gap>.18f ? 0 : Ease((back/elapsed-930)/650);
            delta+=span*(offset*(1-sweep)/before);
        }
        Vector2 stretched=span+delta;
        float after=stretched.Length();
        float extra=MathF.Max(0,after-rest);
        float outward=after-before;
        drawingIn=back>.55f*distance;
        if(extra>0 && outward>0)
        {
            // Spring force pulls the feet forward only while travelling. Solve
            // the linear drag analytically to preserve the same response at
            // different sample rates. A decisive flick first takes up the
            // available slack, then drags the body at the hard extension limit.
            float v=outward/elapsed;
            float resistance=335f*(1-.98f*Ease((v-720)/910));
            // Side-to-side hand tremor should not let the body reel in a
            // taut fruit. Only radial travel does work against the spring.
            float omega=(resistance/radius)*Ease((outward/distance-.11f)/.6f);
            float old=MathF.Max(0,before-rest);
            float active=MathF.Min(elapsed,extra/v);
            if(omega>.01f)
            {
                float candidate=old+(v/omega-old)*(1-MathF.Exp(-active*omega));
                // A flick can coast a few reports before stopping. Keep its
                // load until slow forward travel persists. This pause never
                // applies when the user is pulling back toward the body.
                if(candidate<old && old>radius*2.1f)
                {
                    if(double.IsNaN(brakingAt))brakingAt=input.Time;
                    if(input.Time-brakingAt<.10)candidate=old;
                }
                else brakingAt=double.NaN;
                extra=candidate;
            }
        }
        else brakingAt=double.NaN;
        // Deliberate motion back toward Doro first shortens the fruit. The
        // vector may collapse through zero before her facing actually changes.
        if(after>rest)stretched*= (rest+Math.Clamp(extra,0,radius*(Maximum-1)))/after;
        span=stretched;
        float previousLength=length;
        length=Math.Clamp(1+extra/radius,1.06f,Maximum);
        if(length>Maximum-.00001f)length=Maximum;
        float along=Vector2.Dot(Forward(linkAngle),motion);
        bool reverse=along< -340 && after<=rest+radius*.6f;
        bool yank=length>4.8f && previousLength<=4.8f && along>950;
        if((reverse && input.Time-reverseAt>.18) || (yank && input.Time-reverseAt>.38))
            reverseAt=input.Time;
    }

    Frame Carry(Frame frame,float dt,PointerSample input)
    {
        float time=(float)(input.Time-gripAt);
        bool first=catchBase.HasValue;
        if(!first && dt>0)
        {
            if(frame.OrangeWidth!=carried.OrangeWidth || frame.DoroHeight!=carried.DoroHeight)
                span=Forward(linkAngle)*(RestSpan(frame)+.5f*(length-1)*frame.OrangeWidth);
            bool airborne=MoveMass(frame,input,dt);
            if(!airborne)MoveLoad(frame,input,dt);
            float delay=(float)(input.Time-pullTime);
            float drive=smoothDrag.Length()*MathF.Exp(-MathF.Max(0,delay-.026f)/.031f);
            if(!airborne && span.LengthSquared()>4)
            {
                var aim=Camera.Facing(span);
                if(delay<.00001f)gripAim=aim;
                float target=SafeDirection(frame,input.Bounds,gripAim);
                float limit=dt*float.Lerp(14.2f,24,spinLift);
                float step=Math.Clamp(Wrap(target-yaw)*(1-MathF.Exp(-dt/.037f)),-limit,limit);
                yaw=Wrap(yaw+step);
                linkAngle=Wrap(yaw+Wrap(linkAngle+step-yaw)*MathF.Exp(-dt/.07f));
            }
            float walk=Ease(drive/78)*(1-Ease((length-1.35f)/1.30f));
            walking=float.Lerp(walking,walk,1-MathF.Exp(-dt/.045f));
            footPhase=(footPhase+Math.Clamp(drive/frame.DoroHeight*1.9f,1.9f,5.6f)*dt)%1;
        }

        float swingAge=(float)Math.Min(10,input.Time-reverseAt);
        float decay=MathF.Exp(-dt/.06f);
        pickup=pickup with
        {
            Yaw=yaw, Jaw=.18f, Bob=pickup.Bob*decay, Lean=pickup.Lean*decay,
            Swing=pickup.Swing*decay, Lift=pickup.Lift*decay, Breath=0,
            HeadPitch=pickup.HeadPitch*decay, HeadYaw=pickup.HeadYaw*decay,
            Reach=pickup.Reach*decay
        };
        Vector2 axis=Forward(linkAngle);
        Vector2 lips=frame.Orange-axis*Tip(length,frame.OrangeWidth);
        float tension=(length-1)/(Maximum-1);
        Pose pose=Stunt.Hold(pickup,tension,swingAge,time);
        if(tension>.15f)pose=pose with {Lean=Math.Min(pose.Lean,-.012f*tension)};
        if(walking>.001f)
        {
            float amount=walking*(1-Ease(MathF.Abs(pose.Flip)*7));
            float phase=footPhase*MathF.Tau;
            float step=.072f*MathF.Cos(phase)*amount;
            float lift=.041f*MathF.Sin(phase)*amount;
            float a=MathF.Max(0,lift),b=MathF.Max(0,-lift);
            pose=pose with {
                Swing=pose.Swing+new Vector4(step,-step,-step,step),
                Lift=pose.Lift+new Vector4(a,b,b,a),
                Plant=pose.Plant*(1-amount),
                Bob=pose.Bob+.009f*MathF.Abs(MathF.Sin(phase))*amount
            };
        }
        if(catchBase is Vector2 start)
        {
            // Preserve the body's exact incoming position on the first contact frame.
            Vector2 offset=lips-start-Chase.MouthOffset(pose,frame.DoroHeight);
            float amount=.77625453f / frame.DoroHeight;
            if(offset.Length()>.18f*frame.DoroHeight)
                amount *= .18f*frame.DoroHeight/offset.Length();
            Vector3 reach=new Vector3(offset.X,-offset.Y*Camera.K,offset.Y*Camera.K)*amount;
            pickup=pickup with {Reach=reach};
            pose=pose with {Reach=pose.Reach+reach};
            catchBase=null;
        }
        var before=frame with {Doro=lips-Chase.MouthOffset(pose,frame.DoroHeight),Pose=pose,
            Squash=0,Stretch=length,Axis=MathF.Atan2(axis.Y,axis.X),GripAge=time};
        var held=PendulumRig.Apply(before,Momentum,spinLift,LoadYaw,Impact);
        if(flying)held=WallResponse(before,held,input);
        var body=held.Doro;
        if(!first && dt>.00001f)
        {
            Vector2 speed=(body-carried.Doro)/dt;
            float spin=TurnBetween(carried.Doro-carried.Orange,body-frame.Orange)/dt;
            float blend=1-MathF.Exp(-dt/(flying?.012f:.035f));
            angularSpeed=float.Lerp(angularSpeed,Math.Clamp(spin,-40,40),blend);
            float travel=(float)(input.Time-pullTime);
            if(travel>.048f && !flying)
            {
                speed=default;
                angularSpeed*=MathF.Exp(-dt/.04f);
            }
            if(speed.LengthSquared()>4200*4200)speed=Vector2.Normalize(speed)*4200;
            releaseVelocity=Vector2.Lerp(releaseVelocity,speed,blend);
        }
        return held;
    }
}
