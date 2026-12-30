using System.Numerics;
namespace DoroCursor;

internal sealed partial class Chase
{
    float returnPace, regain;
    bool movingAway;
    bool dizzyReturn;
    float uprightTime;

    internal void EaseAfterDizzy()
    {
        // The seated pose tracks the fruit but not the body. Face its current
        // location instead of treating it as a release directly at the lips.
        var heading=Orange-body-new Vector2(0,AxisHeight*height);
        if(heading.LengthSquared()>1)(destination,targetYaw)=PlanStop(FacingLips(heading));
        dizzyReturn=true;
        uprightTime=0;
    }

    internal void EaseAfterFall()
    {
        // A few steps after standing up should scale with the pet, not the
        // width of the monitor. Short trips need less speed than a long throw.
        float distance=Vector2.Distance(body,destination);
        float shortTrip=Math.Max(.42f*height,2.8f*distance);
        float longTrip=Math.Max(3.4f*height,1.25f*distance);
        returnPace=Math.Min(shortTrip,longTrip);
        movingAway=false;
        regain=0;
    }

    internal void ClearReturn()
    {
        returnPace=0;
        dizzyReturn=false;
    }

    void AdjustReturn(float dt,float speed,bool held,ref float top,ref float accel)
    {
        if(dizzyReturn)
        {
            if(held || closing || uprightTime>=3){ClearReturn();return;}
            uprightTime+=dt;
            // The first steps are in body lengths, independent of how far the
            // pointer kept moving. Limit both acceleration and braking so the
            // last few steps don't become a dash immediately before the stop.
            float normal=top;
            float jog=Math.Min(top,Math.Min(.22f*bounds.Width,3*height*MathF.Sqrt(speed)));
            float t=Math.Clamp((uprightTime-.5f)/1.1f,0,1);
            top=float.Lerp(jog,normal,t*t*(3-2*t));
            accel=float.Lerp(Math.Min(top/.30f,normal),accel,Math.Clamp((uprightTime-2.4f)/.6f,0,1));
            return;
        }
        if(returnPace<=0)return;
        // Tiny cursor jitter does not call for a sprint. A new gesture or
        // departing orange smoothly hands the chase back to the normal gait.
        movingAway|=closing || Vector2.DistanceSquared(Orange,RestOrange)>width*width;
        if(movingAway)regain+=dt/.26f;
        if(regain>=1){ClearReturn();return;}
        float fade=regain*regain*(3-2*regain);
        float pace=Math.Min(.34f*bounds.Width,returnPace*MathF.Sqrt(speed));
        top=float.Lerp(Math.Min(top,pace),top,fade);
        accel=float.Lerp(Math.Min(accel,pace/.21f),accel,fade);
    }
}
