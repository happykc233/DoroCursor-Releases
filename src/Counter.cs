using System.Numerics;
using static System.MathF;

namespace DoroCursor;
internal sealed partial class HandEngine
{
    // After a strong release only a hand can trigger another leap.
    // Ordinary orange tracking keeps the next wrist eligible.
    internal bool rememberHand;
    float push,launchDuration;
    const float Range=1.49f*H;

    float FlungFace(float age)
    {
        // The original dizzy animation opens with very round eyes. Start at
        // the compressed eyelid instead, then let the purple curls unwind.
        float recovery=HandAct.LandTime(LandKind);
        float close=Joint.Smooth(0,.073f,age);
        float spiral=age<.395f?-1:float.Lerp(.4f,1.49f,S((age-.395f)/(recovery-.75f)));
        if(age>=recovery-.355f)spiral=float.Lerp(1.49f,2,S((age-recovery+.355f)/.184f));
        if(spiral>=2)spiral=-1;
        if(age>=.395f)close=SleepMotion.Pulse(age,recovery-.16f,recovery-.10f,recovery-.078f,recovery-.008f);
        pose=pose with {Jaw=0,Sleep=close>0?new SleepPose(SleepAct.Focus,Blink:close):default};
        return spiral;
    }
    // Use the actual direction on the 45 degree ground plane rather than just
    // the sign of X. Continuous yaw unwrap avoids turning the long way round.
    void CloseIn(InputPoint ip)
    {
        Vector2 anchor=ip.Tip+CurrentPalm;
        var delta=anchor-Body;
        var distance=delta.Length();
        float desired=distance>H*.14f?Camera.Facing(delta):Face;
        float turn=IEEERemainder(desired-Face,Tau);
        Face+=float.Clamp(turn,-stepTime*11,stepTime*11);
        float error=IEEERemainder(desired-Face,Tau);
        float facing=Cos(error);
        float excess=Max(distance-Range*.81f,0);
        Vector2 goal=Safe(Body+Dir(delta)*excess);
        // Leave a little launch room when closing in. The rotating wrist
        // must not keep cancelling the push on the range boundary.
        float startRange=push==0?Range*.96f:Range;
        if(distance>startRange || Abs(error)>.18f){
            push=0;
            float speed=4.75f*Joint.Smooth(.17f,.85f,facing);
            Walk(goal,speed);
            pose=pose with {HeadYaw=float.Clamp(error,-.45f,.45f),Bank=-.11f*Sin(error),
                HeadPitch=.045f,Plant=speed<.1f?1:pose.Plant};
            return;
        }
        // Just the physical push-off. No hand dwell, investigation, probing
        // or full wind-up. A moving target can still leave range during it.
        running=default;
        float p=S((push+=stepTime)/.091f);
        pose=OrbitPose.Settle(new Pose(Yaw:Face),HandAct.Leap(Face,0),p*.125f);
        if(p<1)return;
        push=0;
        aim=ip.Tip;
        flightEnd=LandingPoint(ip);
        jumpLock=CopySign(1,Sin(Face));
        launchDuration=float.Lerp(.315f,.415f,S((flightEnd-Body).Length()/(H*1.78f)));
        failed=hasMissed=false;remaining=0;Attempts++;
        Set(Cue.Repounce);
    }

    Vector2 LandingPoint(InputPoint ip)
    {
        var wrist=ip.Tip+CurrentPalm;
        grip=new GripPose(SwingDynamics.CatchAngle(wrist,Area,H),1);
        return wrist+grip.Offset*H;
    }

    void Pounce(InputPoint ip)
    {
        float u=float.Min(1,T/launchDuration);
        // Losing the hand commits this jump to the existing arc. Even a
        // returning hand must wait for the miss to land before another try.
        if(!ip.Hand)failed=hasMissed=true;
        if(!failed){
            if((ip.Tip-aim).Length()>.62f*H)failed=true;
            else{
                Vector2 gap=LandingPoint(ip)-flightEnd;
                const float budget=2.45f;
                if(gap.Length()>(1-u)*launchDuration*H*budget+.12f*H)failed=true;
                else flightEnd+=Limit(gap,stepTime*H*budget);
            }
        }
        if(failed&&!hasMissed)flightEnd+=Limit(Safe(flightEnd)-flightEnd,stepTime*H*2.6f);
        float fraction=u*(1.18f-.18f*u);
        float jump=float.Lerp(.32f,.52f,S((flightEnd-source).Length()/(1.45f*H)));
        // Reduce the arc under the top edge instead of moving the pointer.
        float room=Max(0,Min(source.Y,flightEnd.Y)-Area.Top-H*.68f);
        air=Min(room,H*jump)*Arc(u);
        Body=Vector2.Lerp(source,flightEnd,fraction)-Vector2.UnitY*air;
        pose=HandAct.Leap(Face,u);
        float wrap=failed?0:S((u-.35f)/.65f);
        remaining+=float.Clamp(wrap-remaining,-stepTime*9,stepTime*9);
        blend=remaining;
        if(u<1)return;
        if(failed || Vector2.Distance(Body,LandingPoint(ip))>=.07f*H){
            Set(Cue.Miss);
        }else{
            remaining=0;blend=1;ForceCatch(ip.Tip+CurrentPalm);
        }
    }
}
