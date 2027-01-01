using System.Numerics;
using static System.MathF;

namespace DoroCursor;

// The timeline owns the target and travel. Only the paws and hips use gait
// phase, so stopping to look around never makes the feet run in place.
internal static class CuriousAct
{
    static float S(float a,float b,float t)=>Joint.Smooth(a,b,t);
    static float Side(float face)=>Sin(face)<-.001f?-1:1;

    internal static Pose Start(float face,float seconds,float momentum)
    {
        float t=seconds,side=Side(face);
        float brace=SleepMotion.Pulse(t,0,.065f,.103f,.244f)*float.Clamp(momentum,0,1);
        float raise=SleepMotion.Pulse(t,.036f,.154f,.226f,.448f);
        float tilt=S(.243f,.49f,t);
        float blink=SleepMotion.Pulse(t,.205f,.259f,.276f,.345f);
        return new Pose(Yaw:face,HeadYaw:-side*(.12f*tilt+.065f*raise),
            HeadPitch:.141f*tilt+.175f*raise-.07f*brace,HeadRoll:side*.347f*tilt,
            Lean:-.117f*brace-.094f*raise-.027f*tilt,Bob:-.026f*brace+.022f*raise,
            Swing:new Vector4(.106f,.106f,.046f,.046f)*brace,
            LandSquash:.047f*brace,Plant:1,FoldPaws:true,Bank:.031f*side*S(.31f,.54f,t),
            Sleep:blink>0?new(SleepAct.Focus,Blink:blink):default);
    }

    internal static Pose Creep(Pose basis,float face,float time,float gaitPhase,float stepAmount,float pause,float look)
    {
        float side=Side(face),watch=float.Clamp(pause,0,1);
        float step=float.Clamp(stepAmount,0,1)*(1-watch);
        float swing=Sin(Tau*(gaitPhase-.12f))*step;
        float rock=Sin(Tau*(gaitPhase-.27f))*step;
        float breath=Sin(time*3.36f);
        // Amplify the existing lift only during swing. The planted paws
        // retain their original ground contact even as the chest drops.
        var lift=basis.Lift*step*new Vector4(1.93f,1.93f,1.36f,1.36f);
        var crouch=basis with
        {
            Yaw=face,HeadYaw=float.Clamp(look,-.46f,.46f)-side*.066f,
            HeadPitch=.157f+.048f*watch-.014f*step+.011f*breath,
            HeadRoll=side*(.101f+.193f*watch)+.032f*rock,
            Bob=-.051f+.016f*watch+basis.Bob*step,Lean=.155f-.058f*watch,
            LandSquash=.039f-.013f*watch,Breath=.011f*breath,
            HipTurn=.217f*swing,SpineTurn=-.049f*rock,Bank=-.033f*swing+.021f*side*watch,
            Swing=basis.Swing*step+new Vector4(.048f,.048f,-.019f,-.019f),
            Lift=lift,Kick=lift*new Vector4(-4.4f,-4.4f,2.2f,2.2f),
            Splay=new Vector4(-.024f,.024f,-.017f,.017f),Plant=1,FoldPaws=true
        };
        return time>=.19f?crouch:Blend(Start(face,.6f,0),crouch,time/.19f);
    }

    internal static Pose Find(Pose basis,float face,float seconds,float now,float move)
    {
        // Retain the five original search actions and their overlaps. The
        // first two (surprise and tilt) have already played before the walk.
        float t=float.Clamp(seconds,0,2.1f);
        float u=t switch
        {
            <.4f => float.Lerp(.246f,.394f,t/.4f),
            <.8f => float.Lerp(.394f,.547f,(t-.4f)/.4f),
            <1.4f => float.Lerp(.547f,.733f,(t-.8f)/.6f),
            <1.9f => float.Lerp(.733f,.898f,(t-1.4f)/.5f),
            _ => float.Lerp(.898f,1,(t-1.9f)/.2f)
        };
        var p=HandAct.Search(basis,face,u,now,move);
        if(u<.34f)
        {
            float tilt=.35f*Side(face)*SleepMotion.Pulse(u,.09f,.225f,.244f,.34f);
            p=p with {HeadRoll=p.HeadRoll-tilt};
            p=Blend(Creep(default,face,.19f,0,0,0,0),p,t/.22f);
        }
        if(t>1.9f)p=Blend(p,HandAct.Probe(face,0),(t-1.9f)/(2.1f-1.9f));
        return p;
    }

    internal static Pose Blend(Pose a,Pose b,float t)
    {
        if(t<=0)return a;
        if(t>=1)return b;
        // OrbitPose.Settle interpolates yaw along the short arc. Include
        // the extra spine and paw channels used for the low crouch.
        var p=OrbitPose.Settle(a,b,.125f*t);
        float w=S(0,1,t);
        return p with {Breath=float.Lerp(a.Breath,b.Breath,w),Kick=Vector4.Lerp(a.Kick,b.Kick,w),
            Plant=float.Lerp(a.Plant,b.Plant,w),LandSquash=float.Lerp(a.LandSquash,b.LandSquash,w),
            HipTurn=float.Lerp(a.HipTurn,b.HipTurn,w),SpineTurn=float.Lerp(a.SpineTurn,b.SpineTurn,w)};
    }
}
