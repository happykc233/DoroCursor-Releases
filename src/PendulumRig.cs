using System.Numerics;

namespace DoroCursor;

internal static partial class PendulumRig
{
    public static Frame Apply(Frame frame, float omega, float lift, float bodyLag, float impact)
    {
        var p=frame.Pose;
        float time=frame.GripAge, dt=Math.Clamp(time-frame.Trail.Time,0,.1f);
        float Follow(float before,float goal,float duration)=>float.Lerp(before,goal,1-MathF.Exp(-dt/duration));
        float air=Math.Clamp(lift,0,1), speed=Math.Clamp(omega/12,-1,1);
        float shoulder=Math.Clamp(bodyLag,-.74f,.74f);
        float hips=Follow(frame.Trail.Hips,shoulder,.062f);
        float paws=Follow(frame.Trail.Paws,hips,.049f);
        float load=Ease((frame.Stretch-1)/2.2f);
        float turn=Math.Clamp(shoulder/.69f,-1,1);
        float taut=Ease((frame.Stretch-3)/2.6f);
        float bendGoal=Math.Clamp(.16f*turn*(1-.52f*taut)+.35f*(hips-shoulder),-.27f,.27f);
        float bend=Follow(frame.Trail.Bend,bendGoal,.037f);

        // Screen angles increase clockwise. Undo the 45 degree camera
        // foreshortening before rotating in the model's ground plane.
        static float Yaw(float axis)=>Camera.Facing(new Vector2(MathF.Cos(axis),MathF.Sin(axis)));
        float lag=MathF.IEEERemainder(Yaw(frame.Axis+shoulder)-Yaw(frame.Axis),MathF.Tau);
        float spine=.59f*MathF.Tanh(1.52f*lag);
        float lower=.30f*MathF.Tanh((.30f*shoulder-hips)*1.65f);
        float slide=Math.Clamp(.6f*speed-.45f*turn,-1,1);
        var (s,c)=MathF.SinCos(time*24);
        var (u,v)=MathF.SinCos(time*19.8f+.74f);
        // Hinge short, round paws at the actual shoulders and hips. Their
        // separate phases preserve readable silhouettes through the swing.
        Vector4 kicks=new(-.36f+.34f*s,-.30f-.40f*s,.52f+.35f*u,.48f-.38f*u);
        Vector4 rise=new(.018f+.013f*c,.018f-.013f*c,.012f+.016f*v,.012f-.016f*v);
        Vector4 spread=new(-.031f,.031f,-.035f,.035f);
        spread+=new Vector4(1,1,.55f,.55f)*Math.Clamp(.055f*paws,-.038f,.038f);
        float pitch=.23f+.23f*MathF.Abs(speed)+.023f*v;
        var pose=p with
        {
            SpineTurn=spine, HipTurn=lower, WallSquash=.145f*Math.Clamp(impact,0,1),
            AirTurn=speed*air, FoldPaws=true,
            Plant=p.Plant*(1-air), Lean=p.Lean*(1-air),
            Flip=float.Lerp(p.Flip,pitch,air), Heave=float.Lerp(p.Heave,.13f,air),
            HeadPitch=float.Lerp(p.HeadPitch,pitch-.069f,air),
            Bank=float.Lerp(p.Bank,.037f*c,air)-slide*(.095f+.245f*air),
            HeadRoll=.102f*slide*air,
            Kick=Vector4.Lerp(p.Kick,kicks,air),
            Splay=Vector4.Lerp(p.Splay,spread,air),
            Swing=p.Swing*(1-air),
            Lift=Vector4.Lerp(p.Lift,rise,air)
        };
        var lips=Bite.Lips(frame);
        return frame with
        {
            Doro=lips-Chase.MouthOffset(pose,frame.DoroHeight), Pose=pose,
            Bend=bend*load, Trail=new(time,hips,paws,bend)
        };
    }
}
