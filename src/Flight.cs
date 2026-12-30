using System.Numerics;

namespace DoroCursor;

/// <summary>Screen-space momentum at separation; model-space pose follows the same impact clock.</summary>
internal static class Flight
{
    static float Unit(float x)=>Math.Clamp(x,0,1);
    static float Ease(float x) { x=Unit(x);return x*x*(3-2*x); }

    public static Pose SpinHold(Pose p,float spinLift,float angularSpeed,float time)
    {
        if(spinLift<=0)return p;
        float a=spinLift,turn=Math.Clamp(angularSpeed*.105f,-1,1)*a;
        var (s,c)=MathF.SinCos(time*23f);
        // Four different phases prevent the hanging feet from merging into one long prong.
        Vector4 feet=new(.13f+.11f*s,.22f+.08f*c,.42f-.14f*c,.51f-.14f*s);
        return p with
        {
            AirTurn=turn, FoldPaws=true,
            Lean=p.Lean*(1-a), Plant=p.Plant*(1-a),
            Flip=float.Lerp(p.Flip,.42f+.022f*s,a),
            Heave=float.Lerp(p.Heave,.139f,a),
            HeadPitch=float.Lerp(p.HeadPitch,.30f,a),
            HeadYaw=p.HeadYaw+.055f*turn,
            Bank=float.Lerp(p.Bank,.032f*s,a)-.24f*turn,
            Kick=Vector4.Lerp(p.Kick,feet,a),
            Splay=Vector4.Lerp(p.Splay,new Vector4(-.018f,.018f,-.021f,.021f),a),
            Swing=Vector4.Lerp(p.Swing,new Vector4(.015f,.011f,-.012f,-.018f),a),
            Lift=Vector4.Lerp(p.Lift,new Vector4(.069f,.062f,.031f,.023f),a)
        };
    }

    public static Vector2 Travel(Vector2 outwards, Vector2 heldOffset,Vector2 velocity,
        float h,float power,float lift)
    {
        // The shrinking fruit gives a radial impulse. Preserve signed tangential speed,
        // without allowing a high mouse speed to throw Doro beyond the desktop.
        Vector2 tangent=new(-outwards.Y,outwards.X);
        float gain=.16f+.64f*lift;
        float side=MathF.Tanh(Vector2.Dot(velocity,tangent)/Math.Max(300,h*5f))*gain;
        float along=MathF.Tanh(Vector2.Dot(velocity,outwards)/Math.Max(300,h*7f))*.15f;
        float thrust=.94f+power*.55f+along;
        float fromHold=Vector2.Dot(outwards,heldOffset)/h;
        thrust=Math.Max(thrust,fromHold+.74f*lift);
        return h*(outwards*thrust+tangent*side);
    }

    // Intersect a single ray with the contracted viewport. A component-wise clamp
    // would slide the landing along the wall and change the direction of release.
    public static float Fraction(Vector2 from, Vector2 motion, Rectangle bounds,float margin)
    {
        float x=motion.X>0 ? bounds.Right-1-margin-from.X : from.X-bounds.Left-margin;
        float y=motion.Y>0 ? bounds.Bottom-1-margin-from.Y : from.Y-bounds.Top-margin;
        return Unit(MathF.Min(MathF.Abs(motion.X)>.001f?x/MathF.Abs(motion.X):1,
            MathF.Abs(motion.Y)>.001f?y/MathF.Abs(motion.Y):1));
    }

    public static float Coast(float age)
    {
        float t=Unit(age/.08f);
        return t*(2-t);
    }

    public static float Compression(float age,float power)
    {
        // Land on the back, flatten and recover, make one lighter second contact.
        float first=Ease((age-.43f)/.045f)*(1-Ease((age-.475f)/.052f));
        float second=Ease((age-.717f)/.029f)*(1-Ease((age-.746f)/.045f));
        return (.118f+.05f*power)*(first+.33f*second);
    }

    public static float Hop(float age,float h,float power)
    {
        float t=Unit((age-.527f)/.19f);
        return h*(.095f+.048f*power)*4*t*(1-t);
    }
}
