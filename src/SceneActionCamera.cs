using System.Numerics;
namespace DoroCursor;

// A fixed composition for the whole trace, in ActionDemo's 360x400 space.
// Limits include the highest symbol, the longest pull and the furthest paw.
// No parameter below changes the recorded motion or its time base.
internal readonly record struct ActionGuide(float Left,float Right,float Top,float Floor,float Bottom)
{
    static readonly ActionGuide[] Guides=[
        new(43,346,68,296,318), new(10,345,60,289,319), new(6,355,97,263,289),
        new(52,326,24,304,332), new(32,349,81,272,295), new(22,347,31,305,345),
        new(10,352,40,300,342), new(23,346,56,299,344), new(44,349,39,285,309),
        new(39,340,35,296,333), new(40,336,27,284,319), new(23,340,38,309,356),
        new(73,289,28,338,381), new(72,306,93,338,381), new(16,310,70,312,326),
        new(75,299,101,338,381), new(64,288,95,340,381), new(64,310,10,341,381),
        new(59,279,119,341,381), new(11,354,10,313,327), new(47,299,56,317,353),
        new(61,309,10,342,385), new(47,299,25,318,353), new(50,302,26,330,359)
    ];
    internal float Center=>(Left+Right)/2;
    internal static ActionGuide For(int index)=>index>=HandGallery.First?new(0,360,0,320,400):Guides[index];
    internal static ActionGuide Blend(ActionGuide a,ActionGuide b,float t)=>
        new(float.Lerp(a.Left,b.Left,t),float.Lerp(a.Right,b.Right,t),float.Lerp(a.Top,b.Top,t),
            float.Lerp(a.Floor,b.Floor,t),float.Lerp(a.Bottom,b.Bottom,t));
}

internal sealed class SceneActionCamera : SceneCamera
{
    ActionGuide from=ActionGuide.For(3),to=ActionGuide.For(3);
    internal ActionGuide Guide=>ActionGuide.Blend(from,to,Progress);
    internal void Select(int index,bool animated)
    {
        var current=Guide;
        Restore(smooth:animated);
        from=current;
        to=ActionGuide.For(index);
    }
    internal override void Interrupt()
    {
        // On a drag or wheel event freeze the interpolated view exactly
        // where the user caught it, including the current pan and scale.
        to=Guide;
        base.Interrupt();
    }
}

internal readonly record struct ActionView(Frame Models,Frame Symbols,Vector2 Lips,bool Behind)
{
    // Motion is recorded as a physical mouse trace, at 45 degrees. Lift a
    // displacement to the tabletop, rotate it and project it back. A held
    // fruit instead uses the skinned lip and the projected direction of the
    // pull. Its grip length and white-dot offset are measured along that axis.
    internal static ActionView Project(Renderer source,Frame original,float yaw)
    {
        bool pull=original.Stretch!=1||original.GripAge>=0;
        source.SetView(yaw,MathF.PI/4,pull);
        if(yaw==0)return new(original,original,source.Mouth(original),false);
        var turn=Matrix4x4.CreateRotationY(yaw);
        Vector2 Rotate(Vector2 v)=>Camera.Project(Vector3.Transform(new Vector3(v.X,0,v.Y/Camera.K),turn));
        Vector2 center=new(180,213);
        Vector2 Offset(Vector2 p)=>center+Rotate(p-center);
        Vector2 Direction(Vector2 v)=>v.LengthSquared()<.00001f?v:Vector2.Normalize(Rotate(v));
        Vector2 axis=Direction(new(MathF.Cos(original.Axis),MathF.Sin(original.Axis)));
        // The two anchor points are not at the same height. In particular
        // the sleep traces place the fruit directly on the floor.
        Vector2 level=new(0,original.DoroHeight*(original.Pose.Sleep.Act!=SleepAct.None?.43f:.24f));
        var frame=original with {Doro=Offset(original.Doro),Orange=Offset(original.Orange-level)+level,
            Axis=MathF.Atan2(axis.Y,axis.X),FxBounds=Rectangle.Empty};
        var lips=source.Mouth(frame);
        var delta=original.Orange-Bite.Lips(original);
        float distance=delta.Length(),w=original.OrangeWidth;
        float contact=Joint.Smooth(w*1.09f,w*.56f,distance);
        if(original.GripAge>=0)contact=1;
        else if(original.ReleaseAge is >=0 and <.26f)
            contact=Math.Max(contact,Joint.Smooth(.26f,.08f,original.ReleaseAge));
        var direction=Direction(delta);
        var attached=lips+direction*distance;
        if(!pull&&distance>.01f&&original.Squash!=0)
        {
            float radius=Bite.Radius(frame,direction,frame.Squash);
            float was=Bite.Radius(original,delta/distance,original.Squash);
            attached+=direction*(radius-was);
        }
        // Preserve the projected midpoint while enforcing contact so a long
        // pull pivots around the pair rather than swinging around one tip.
        Vector2 correction=(frame.Orange-attached)*(.5f*contact);
        frame=frame with {Doro=frame.Doro+correction,Orange=frame.Orange-correction};
        lips+=correction;
        var pose=original.Pose;
        // Effect artwork faces the reader. Project its true 3D anchor after
        // skinning so orbiting cannot mirror a gesture or swap the raised paw.
        var point=new Skeleton(pose).OnHead(new(0,.55f,.29f));
        var head=frame.Doro+(Camera.Project(Vector3.Transform(point,turn))-source.Center)*
            (frame.DoroHeight/source.FrontHeight);
        var facing=pose with {Yaw=pose.Yaw+yaw,Reach=Vector3.Transform(pose.Reach,turn)};
        var symbols=frame with {Pose=facing,Doro=head-Chase.HeadOffset(facing,frame.DoroHeight),FxBounds=original.FxBounds};
        bool behind=!pull&&frame.Orange.Y-level.Y<frame.Doro.Y;
        return new(frame,symbols,lips,behind);
    }
}
