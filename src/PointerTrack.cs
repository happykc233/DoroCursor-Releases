using System.Numerics;
namespace DoroCursor;

[Flags]
internal enum PointerButtons { None=0, Primary=1, Secondary=2, Other=4 }

// Reuse the preview's GLB coordinates. The cursor width controls only the finger.
internal static class HandAnchors
{
    internal static readonly Vector3 Tip=new(-.18050052f,1.1094134f,-.07244330f);
    internal static readonly Vector3 Wrist=new(.005f,.050f,-.045f);
    internal static readonly float Unit=.58f/(Tip.Y-Wrist.Y);

    internal static int Size(int width)=>(int)MathF.Round(width*(178f/60));
    internal static Vector2 Offset(float yaw,int height)
    {
        var p=Vector3.Transform(Wrist-Tip,Matrix4x4.CreateRotationY(yaw));
        return new Vector2(p.X,-p.Y)*(Unit*height);
    }
}

// Physical screen pixels, monotonic seconds, radians. The origin can be negative.
// Delta includes the hand -> arrow sample, even when it coincides with button-up.
internal readonly record struct PointerFrame(
    PointerSample Input,PointerKind Kind,PointerKind Previous,int Height,int Width,
    PointerButtons Held,PointerButtons Pressed,PointerButtons Released,int Wheel,int HorizontalWheel,
    double Seconds,Vector2 Delta,bool Continuous,double HandSeconds,float Yaw,Vector2? Wrist)
{
    internal Vector2 Tip=>Input.Position;
    internal Vector2 Velocity=>Continuous && Seconds>0 ? Delta/(float)Seconds : default;
    internal float SpeedH=>Height>0?Velocity.Length()/Height:0;
}

internal sealed class PointerTrack
{
    PointerFrame? last;
    double entered;
    internal void Reset()=>last=null;

    internal PointerFrame Record(PointerSample input,PointerKind kind,int height,int width,int wheel=0,int horizontal=0)
    {
        var prior=last.GetValueOrDefault();
        var elapsed=last.HasValue?input.Time-prior.Input.Time:0;
        if(elapsed<0)throw new ArgumentException("Non-monotonic pointer time");
        var buttons=(input.Left?PointerButtons.Primary:0)|(input.Right?PointerButtons.Secondary:0)|
            (input.OtherButton?PointerButtons.Other:0);
        var before=last.HasValue?prior.Held:buttons;
        bool active=input.Visible && prior.Input.Visible;
        bool continuous=active && input.Bounds==prior.Input.Bounds;
        var delta=active?input.Position-prior.Tip:Vector2.Zero;
        if(kind!=PointerKind.Hand || prior.Kind!=kind)entered=input.Time;
        double age=input.Time-entered;
        float yaw=(float)(Math.Tau*(age%20)/20);
        Vector2? wrist=kind==PointerKind.Hand?input.Position+HandAnchors.Offset(yaw,HandAnchors.Size(width)):null;
        var frame=new PointerFrame(input,kind,prior.Kind,height,width,buttons,buttons&~before,before&~buttons,
            wheel,horizontal,elapsed,delta,continuous,age,yaw,wrist);
        last=frame;
        return frame;
    }
}
