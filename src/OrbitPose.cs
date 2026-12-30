using System.Numerics;

namespace DoroCursor;

// The controller owns the pointer and centre of rotation. Clockwise spin is +1,
// whereas Rig.Yaw increases toward screen right from a downward heading.
internal static class OrbitPose
{
    internal const float Duration=2.8f;
    static float Ease(float a,float b,float t)=>Face.Smooth(a,b,t);
    static float Wave(float turns)=>MathF.Sin(MathF.Tau*turns);
    static float Bump(float a,float b,float c,float t)=>Ease(a,b,t)*(1-Ease(b,c,t));
    static float Wrap(float angle)=>MathF.IEEERemainder(angle,MathF.Tau);

    // Each planted pair pushes against the angular travel. The front paw
    // oversteps toward the other one during two distinct near-stumbles.
    internal static Pose Turn(float yaw,float headYaw,float turns,float age,float spin)
    {
        float w=Ease(0,.12f,age);
        float lost=Ease(.91f,2.75f,turns);
        float tilt=Ease(1.56f,2.98f,turns);
        float tangle=Bump(1.50f,1.65f,1.78f,turns)+Bump(2.31f,2.51f,2.69f,turns);
        float gait=age*3.05f+lost*1.05f;
        float sway=Wave(age*1.52f+.11f)*spin;
        float side=Wave(gait);
        float left=MathF.Max(0,side),right=MathF.Max(0,-side);
        float rise=.049f+.025f*lost;
        float stride=Wave(gait-.25f)*spin;
        var lift=new Vector4(left,right,right,left)*rise;
        var swing=new Vector4(-1,-1,1,1)*(.047f*stride);
        var lateral=new Vector4(1,-1,1,-1)*(.045f*stride);
        int wrong=spin>0?1:0;
        lift[wrong]+=.075f*tangle;
        lateral[wrong]-=spin*.126f*tangle;
        swing[wrong]-=.074f*tangle;
        return new Pose(Yaw:yaw,
            HeadYaw:Math.Clamp(headYaw+w*spin*lost*(.29f+.12f*sway),-.63f,.63f),
            HeadPitch:w*(.09f+.063f*lost*Wave(1.9f*age)-.12f*tangle),
            HeadRoll:w*(.072f*spin+.13f*tilt*spin+.19f*tilt*sway),
            Bob:w*(.013f*Wave(2*gait-.23f)-.035f*tangle),
            Lean:w*(.04f*side*lost+.087f*tangle),
            Bank:w*(.027f*side+.11f*sway*tilt+.12f*spin*tangle),
            Plant:w,Swing:swing*w,Lift:lift*w,Splay:lateral*w);
    }

    internal static Pose Settle(Pose last,Pose target,float age)
    {
        float w=Ease(0,.125f,age);
        if(w==1)return target;
        if(w==0)return last;
        return target with{
            Yaw=last.Yaw+Wrap(target.Yaw-last.Yaw)*w,
            HeadYaw=float.Lerp(last.HeadYaw,target.HeadYaw,w),
            HeadPitch=float.Lerp(last.HeadPitch,target.HeadPitch,w),
            HeadRoll=float.Lerp(last.HeadRoll,target.HeadRoll,w),
            Bob=float.Lerp(last.Bob,target.Bob,w),
            Bank=float.Lerp(last.Bank,target.Bank,w),
            Lean=float.Lerp(last.Lean,target.Lean,w),
            Swing=Vector4.Lerp(last.Swing,target.Swing,w),
            Lift=Vector4.Lerp(last.Lift,target.Lift,w),
            Splay=Vector4.Lerp(last.Splay,target.Splay,w)
        };
    }

    internal static Pose Sit(float yaw,float age,float spin)
    {
        float t=Math.Clamp(age,0,Duration);
        // Coast in the original direction. When facing away, let the final
        // scramble take a few extra steps to reveal the face before sitting.
        float end=Wrap(yaw-1.25f*spin);
        float extra=MathF.Abs(end)>1.82f ? (spin*end-.98f+MathF.Tau)%MathF.Tau : 0;
        float coast=Math.Clamp(t/.37f,0,1);
        float angle=yaw-spin*(1.25f*coast*(2-coast)+extra*Ease(.025f,.705f,t));
        if(t>=Duration)return new Pose(Yaw:angle);
        float scramble=1-Ease(.52f,.70f,t);
        float sit=Ease(.59f,.885f,t)*(1-Ease(2.48f,Duration,t));
        float hit=Bump(.80f,.91f,1.05f,t)-.45f*Bump(.91f,1.035f,1.21f,t);
        float phase=t*5.25f;
        float side=Wave(phase)*scramble;
        float left=MathF.Max(0,side),right=MathF.Max(0,-side);
        float lull=Ease(.67f,.94f,t)*(1-Ease(1.88f,2.15f,t));
        float rock=lull*spin*Wave(1.26f*(t-.851f));
        float shake=Bump(1.99f,2.19f,2.51f,t)*Wave(5.06f*(t-1.98f))*spin;
        float look=-Math.Clamp(Wrap(angle),-.53f,.53f)*.78f*sit;
        float stand=Bump(2.43f,2.56f,2.77f,t);
        return new Pose(Yaw:angle,
            HeadYaw:look+.16f*rock+.51f*shake+.17f*side,
            HeadRoll:.34f*rock+.24f*spin*scramble+.16f*shake,
            HeadPitch:-.726f*sit-.12f*hit+.095f*Wave(t*2.52f)*lull-.17f*stand,
            Reach:new Vector3(.045f*MathF.Sin(angle),-.051f,.045f*MathF.Cos(angle))*sit,
            Bank:.075f*rock+.13f*side,
            Bob:.026f*Wave(phase*2-.2f)*scramble-.043f*hit-.029f*stand,
            Flip:-.92f*sit, Plant:1-sit, FoldPaws:true,
            Swing:new Vector4(1,-1,-1,1)*(.079f*Wave(phase+.25f)*scramble),
            Splay:new Vector4(-1,1,-1,1)*(.038f*scramble)+new Vector4(.038f,-.038f,-.075f,.075f)*sit,
            Kick:new Vector4(-.087f,-.087f,-.75f,-.75f)*sit,
            Lift:new Vector4(left,right,right,left)*.078f+new Vector4(.012f*rock,-.012f*rock,0,0)*sit);
    }

    // Reuse the depth-tested rc.6 eyelids and irises without entering its
    // collision state, which would emit three stars and flip the body.
    internal static (float Stun,float Blink) Eyes(float age)
    {
        if(age<.266f)return (-1,0);
        if(age<.42f)return (.313f+.169f*Ease(.266f,.42f,age),0);
        if(age<1.98f)return (float.Lerp(.482f,1.39f,(age-.42f)/1.56f),0);
        if(age<2.405f)return (float.Lerp(1.39f,2,(age-1.98f)/.425f),0);
        return (-1,Bump(2.443f,2.526f,2.677f,age));
    }
    internal static bool ShowStars(float t)=>t is >=.73f and <2.44f;
}

internal static partial class Effects
{
    static void OrbitStars(Graphics g,Frame f,Vector2 head)
    {
        float t=f.SitAge-.73f;
        float fly=Ease((t-1.31f)/.4f);
        float show=Ease(t/.19f)*(1-fly);
        float sign=f.OrbitSpin<0?-1:1;
        for(int i=0;i<2;i++)
        {
            float a=MathF.Tau*(sign*(.87f*t+.061f)+.5f*i);
            var (s,c)=MathF.SinCos(a);
            float x=(.405f+.37f*fly)*c;
            float y=-.637f+(.139f+.055f*fly)*s-.22f*fly;
            float r=MathF.Max(5.6f,.089f*f.DoroHeight)*(1+.10f*s)*(.72f+.28f*show);
            Stamp(g,f,Shape.Star,head+new Vector2(x,y)*f.DoroHeight,r,a*29,show);
        }
    }
}
