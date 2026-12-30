using System.Numerics;

namespace DoroCursor;

internal enum BiteTiming { Press, Release }

/// <summary>One result per left gesture, including releases between animation ticks.</summary>
internal sealed class Bite(BiteTiming timing=BiteTiming.Release)
{
    public BiteTiming Timing => timing;
    public int Hits { get; private set; }
    public int Misses { get; private set; }
    public bool Holding { get; private set; }

    bool left, armed, hit;
    double releaseTime=double.NegativeInfinity, pressTime;
    float releaseOpen;
    Vector2 releaseTarget;

    public static Vector2 Lips(Frame frame) =>
        frame.Doro + Chase.MouthOffset(frame.Pose,frame.DoroHeight);

    // Intersect the ray from the fruit centre to the projected lip with the current fruit ellipse.
    // Width and height were measured after the 45° projection. The stem stays inside this silhouette.
    public static float Radius(Frame frame, Vector2 direction, float squash)
    {
        float rx = frame.OrangeWidth*.5f*(1+.6f*squash);
        float ry = frame.OrangeWidth*.48194f*(1-squash);
        return 1 / new Vector2(direction.X/rx,direction.Y/ry).Length();
    }

    public static float Reach(Frame frame) =>
        Chase.RestDistance(frame.Pose.Yaw,frame.DoroHeight,frame.OrangeWidth) + .048f*frame.DoroHeight;

    public static bool Reaches(Frame frame,bool touching=false)
    {
        Vector2 delta = frame.Orange-Lips(frame);
        float d = delta.Length();
        if(d<.0001f) return true;
        float radius = Radius(frame,delta/d,0);
        // A short step can close the normal gap. Dragging requires actual contact first.
        float angle = frame.Pose.Yaw+frame.Pose.HeadYaw;
        Vector2 forward = new(MathF.Sin(angle),Camera.K*MathF.Cos(angle));
        float limit=touching ? radius+frame.DoroHeight*.037f : Reach(frame);
        return d<=radius || (d<=limit && Vector2.Dot(delta/d,Vector2.Normalize(forward))>.58f);
    }

    public bool InProgress(double now)=>Holding || now-releaseTime<(hit?.315:.075);

    public void Cancel(bool leftDown)
    {
        left=leftDown;
        Holding=armed=hit=false;
        releaseTime=double.NegativeInfinity;
    }

    static float Ease(float t)
    {
        t=Math.Clamp(t,0,1);
        return t*t*(3-2*t);
    }

    internal static float Open(double age) => .28f+.72f*Ease((float)age/.07f);

    public Frame Step(PointerSample input, Frame frame, bool cancelClick=false)
    {
        if(cancelClick || !input.Visible)
        {
            Cancel(input.Left);
            return frame;
        }
        if(input.Left && !left)
        {
            Holding=true;
            pressTime=input.Time;
            armed=timing==BiteTiming.Release || Reaches(frame);
            releaseTime=double.NegativeInfinity;
        }
        else if(!input.Left && left && Holding)
        {
            Holding=false;
            releaseOpen=Open(input.Time-pressTime);
            hit=armed && Reaches(frame);
            if(hit) Hits++; else Misses++;
            releaseTarget=frame.Orange;
            releaseTime=input.Time;
        }
        left=input.Left;
        if(Holding) return frame with {Pose=frame.Pose with {Jaw=Open(input.Time-pressTime)}};
        float age=(float)(input.Time-releaseTime);
        if(age<0 || age>=.315f) return frame;
        if(!hit)
        {
            return frame with { Pose=frame.Pose with { Jaw=releaseOpen*(1-Ease(age/.075f)) }};
        }

        // The entire model takes a small step, keeping the cheeks and head in proportion.
        // Hold through peak compression so slower frames still show contact.
        // Keep the original 306 ms return and never squeeze a moved fruit.
        float lunge=Ease(age/.088f)*(1-Ease((age-.155f)/.151f));
        // Ease back to rest once. A negative squeeze stretches the fruit past round.
        float squash=.10f*Ease((age-.082f)/.062f)*(1-Ease((age-.144f)/.127f));
        if(Vector2.DistanceSquared(frame.Orange,releaseTarget)>9) squash=0;
        var pose=frame.Pose with
        {
            Jaw=releaseOpen*(1-Ease((age-.038f)/.062f)),
            Lean=frame.Pose.Lean+.042f*lunge,
            Bob=frame.Pose.Bob+.009f*MathF.Sin(lunge*MathF.PI)
        };
        var posed=frame with {Pose=pose,Squash=squash};
        var delta=releaseTarget-Lips(posed);
        float distance=delta.Length();
        if(distance<.0001f || lunge<=0) return posed;
        Vector2 forward=delta/distance;
        float overlap=MathF.Min(.08f*frame.OrangeWidth,.04f*frame.DoroHeight);
        // Follow the surface inward, but do not let the widening sides push Doro back.
        float surface=MathF.Min(Radius(frame,forward,0),Radius(frame,forward,squash));
        float rest=MathF.Max(0,surface-overlap);
        float shift=Math.Clamp(distance-rest,0,Reach(frame)-rest+.03f*frame.DoroHeight);
        return posed with { Doro=posed.Doro+forward*(lunge*shift) };
    }
}
