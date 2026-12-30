using System.Numerics;

namespace DoroCursor;

/// <summary>Physical pixel coordinates. Monotonic input time in seconds. The fruit never interpolates.</summary>
internal sealed partial class Chase
{
    public float InitialYaw { private get; init; }=.95f;
    public void RestHere()=>RestOrange=Orange;
    public void RestAt(Vector2 point)=>RestOrange=Orange=point;
    public bool Chasing { get; private set; }
    public Vector2 Velocity { get; private set; }
    public float ActualSpeed => Velocity.Length();
    public Vector2 Mouth { get; private set; }
    public Vector2 Orange { get; private set; }
    public Vector2 RestOrange { get; private set; }
    public const float HeadLimit = .61f;

    // Measured on the no-tail mesh in Renderer, after applying the neutral head lift.
    const float FrontHeight = .77625453f;
    static readonly Vector2 Center = new(0, -.21899013f);
    static readonly Vector3 NeutralMouth = new Skeleton(default).OnHead(Skeleton.Lips);
    static readonly float AxisHeight = (-NeutralMouth.Y * Camera.K - Center.Y) / FrontHeight;

    bool ready, closing;
    Vector2? retreatFrom;
    double retreatTime;
    double lastTime, lastChange;
    Rectangle bounds;
    int height, width;
    Vector2 body, destination;
    float yaw, targetYaw, head;
    float speedPx;

    public static Vector2 MouthOffset(Pose pose, int height) =>
        (Camera.Project(new Skeleton(pose).OnHead(Skeleton.Lips))-Center)*(height/FrontHeight);
    public static Vector2 HeadOffset(Pose pose, int height) =>
        (Camera.Project(new Skeleton(pose).OnHead(new(0,.55f,.29f)))-Center)*(height/FrontHeight);

    // The painted mouth sits a little left of the model axis. Without removing this
    // lateral offset, every new pointer sample would rotate the next stopping pose.
    float FacingLips(Vector2 offset)
    {
        float distance = new Vector2(offset.X, offset.Y / Camera.K).Length();
        float side = NeutralMouth.X * height / FrontHeight;
        return Camera.Facing(offset) - MathF.Asin(Math.Clamp(side / Math.Max(distance,1),-.25f,.25f));
    }

    static float Wrap(float radians) => MathF.IEEERemainder(radians, MathF.Tau);

    public Frame Step(PointerSample input, int doroHeight=90, int orangeWidth=30,
        float speed=1f, float opacity=.70f, bool closeIn=false)
    {
        var oldOrange = Orange;
        Orange = input.Position;
        float dt = ready ? Math.Clamp((float)(input.Time-lastTime),0,.08f) : 0;
        lastTime = input.Time;
        bool resized = bounds != input.Bounds || doroHeight != height || orangeWidth != width;
        bounds = input.Bounds;
        height = doroHeight;
        width = orangeWidth;
        if (!ready)
        {
            ready = true;
            RestOrange = Orange;
            lastChange = input.Time;
            (body, yaw) = PlanStop(InitialYaw);
            (destination, targetYaw) = (body, yaw);
        }
        else if (resized)
        {
            // Re-lay out the pose after changing scale, independently of pointer travel.
            (destination, targetYaw) = PlanStop(yaw);
            if (!Chasing)
            {
                body = destination;
                yaw = targetYaw;
                RestOrange = Orange;
            }
        }

        bool changedGoal = closing!=closeIn;
        closing=closeIn;
        bool started = !Chasing && (changedGoal || Vector2.DistanceSquared(Orange,RestOrange) > width * (float)width);
        if (started) Chasing = true;
        if (Chasing && (started || changedGoal || resized || oldOrange != Orange))
        {
            lastChange = input.Time;
            var heading = Orange - body - new Vector2(0, AxisHeight*height);
            (destination,targetYaw) = PlanStop(heading.LengthSquared()>1 ? FacingLips(heading) : yaw);
        }

        var previous = body;
        if (resized || changedGoal || Vector2.DistanceSquared(Orange,RestOrange)>width*width) retreatFrom=null;
        bool braking = Chasing && AdvanceBrake(destination-body,dt);
        if (retreatFrom is Vector2 from)
        {
            float t=Math.Clamp((float)(input.Time-retreatTime)/.205f,0,1);
            body=Vector2.Lerp(from,destination,t*t*(3-2*t));
            if (t>=1)
            {
                retreatFrom=null;
                Chasing=false;
                RestOrange=Orange;
            }
        }
        else if (Chasing && !braking)
        {
            var delta = destination-body;
            float remaining = delta.Length();
            float top = Math.Max(1,bounds.Width*speed);
            float accel = top * 10;
            AdjustReturn(dt,speed,input.Left,ref top,ref accel);
            float desired = MathF.Min(top,MathF.Sqrt(2*accel*remaining));
            speedPx = MathF.Min(speedPx + accel*dt,desired);
            float turn = Wrap(targetYaw-yaw);
            float spin = turnRecovery>0 ? 21 : 17;
            yaw = Wrap(yaw + Math.Clamp(turn,-spin*dt,spin*dt));
            float alignment = Math.Clamp(1.5f-MathF.Abs(Wrap(targetYaw-yaw)),0,1);
            if(dizzyReturn && alignment<=0)speedPx=0;
            // When waking with the target behind her, plant the feet through
            // the first part of the turn. Normal chase, braking and drags are unchanged.
            if(turningAfterWake)
            {
                turningAfterWake=MathF.Abs(Wrap(targetYaw-yaw))>1.05f;
                if(turningAfterWake) speedPx=0;
            }
            float travel = speedPx * dt * alignment;
            if (remaining <= travel+.001f)
            {
                body=destination;
                speedPx=0;
            }
            else body += delta * (travel/remaining);
            if (body==destination && MathF.Abs(turn)<.001f && input.Time-lastChange>=.04)
            {
                Chasing=false;
                RestOrange=Orange;
            }
        }
        if(!Chasing)ClearReturn();
        Velocity=dt>0 ? (body-previous)/dt : Vector2.Zero;

        // Looking around does not rotate the body or change the remembered resting point.
        var look = Orange - body - new Vector2(0,AxisHeight*height);
        float aim = Chasing || look.LengthSquared()<.001f ? 0 :
            Math.Clamp(Wrap(FacingLips(look)-yaw), -HeadLimit, HeadLimit);
        // Avoid swinging the bun outside the screen when a large fruit still lies inside the idle zone.
        if (width>height*.65f && Math.Min(Math.Min(body.X-bounds.Left,bounds.Right-1-body.X),
                Math.Min(body.Y-bounds.Top,bounds.Bottom-1-body.Y))<height)
            aim=Math.Clamp(aim,-.255f,.255f);
        head += (aim-head)*(1-MathF.Exp(-18*dt));
        var pose = new Pose(Yaw:yaw,HeadYaw:head,
            Breath:Chasing ? 0 : .014f*(float)Math.Sin(input.Time*Math.Tau/2.7));
        pose = gait.Apply(pose,Chasing ? body-previous : Vector2.Zero,dt,height/FrontHeight,bounds.Width,braking,Chasing);
        pose = AimAtEdge(pose,dt);
        var frame = new Frame(body,Orange,pose,height,width,opacity);
        Mouth = frame.Doro + MouthOffset(frame.Pose,height);
        return frame;
    }

    // Tilt the face toward the fruit at the top/bottom. Body placement, lip range
    // and pointer position stay independent. Preserve natural misses at corners.
    float edgeBias;
    Pose AimAtEdge(Pose pose,float dt)
    {

        float y=RestOrange.Y;
        float toTop=y-bounds.Top;
        float toBottom=bounds.Bottom-1-y;
        float sign=toTop<toBottom?-1:1;
        float amount=Math.Clamp(1-MathF.Min(toTop,toBottom)/(.35f*height),0,1);

        float toward=sign*MathF.Cos(pose.Yaw);
        amount*=Math.Clamp((toward-.1f)*1.6f,0,1);
        float target = Chasing ? 0 : sign*amount*Math.Clamp((.62f-(float)width/height)*2.35f,0,1);
        edgeBias+=(target-edgeBias)*(1-MathF.Exp(-dt*23));
        return pose with
        {
            HeadPitch=pose.HeadPitch-(edgeBias>0 ? .48f : .265f)*edgeBias,
            Lean=pose.Lean+(edgeBias>0 ? .157f : .059f)*edgeBias
        };
    }

    // Screen-space overhang beyond the projected lips, in units of Doro height.
    // Measured radially against the actual rounded mesh including feet, fringe and bun.
    // tools/Spacing repeats the measurement at 15 degree intervals for three fruit sizes.
    static ReadOnlySpan<float> Overhang =>
    [
        .245f,.262f,.182f,.135f,.104f,.065f,.027f,.020f,
        .020f,.022f,.065f,.109f,.132f,.119f,.088f,.053f,
        .036f,.018f,.048f,.101f,.149f,.186f,.206f,.256f
    ];

    public static float RestDistance(float angle,int h,int w)
    {
        float sample=(Wrap(angle)/MathF.Tau+1)*24;
        int index=(int)sample;
        float silhouette=float.Lerp(Overhang[index%24],Overhang[(index+1)%24],sample-index);
        float air=MathF.Max(8,.094f*h+.12f*w);
        return w*.5f + silhouette*h + air;
    }

    // Stopping distance, reach and the orange-wide movement dead zone are independent.
    (Vector2 position,float yaw) PlanStop(float approach)
    {
        // An approach parallel to the border leaves no room for the cheek. Smoothly
        // prefer a straight-on approach between the corners where space permits.
        float xInset=Math.Min(Orange.X-bounds.Left,bounds.Right-1-Orange.X);
        float yInset=Math.Min(Orange.Y-bounds.Top,bounds.Bottom-1-Orange.Y);
        float faceEdge=Math.Clamp(1-Math.Min(xInset,yInset)/(.3f*height),0,1)
            *Math.Clamp((Math.Max(xInset,yInset)/height-.85f)*2,0,1);
        if(faceEdge>0)
        {
            float normal = xInset<yInset ? (Orange.X<bounds.Left+bounds.Width*.5f ? -MathF.PI/2 : MathF.PI/2)
                : (Orange.Y<bounds.Top+bounds.Height*.5f ? MathF.PI : 0);
            approach+=faceEdge*Wrap(normal-approach);
        }
        float bestScore = float.PositiveInfinity;
        Vector2 best = default;
        float bestYaw = approach;
        for (int i=0;i<24;++i)
        {
            float turn = (i%2==0 ? -i/2 : (i+1)/2) * (MathF.Tau/24);
            float angle = approach + turn;
            float gap = closing ? .435f*width+.013f*height : RestDistance(angle,height,width);
            Vector2 forward = Vector2.Normalize(new Vector2(MathF.Sin(angle),Camera.K*MathF.Cos(angle)));
            var raw = Orange - MouthOffset(new Pose(Yaw:angle),height) - gap*forward;
            var fitted = Fit(raw,angle);
            float score = Vector2.DistanceSquared(raw,fitted) + height*height*.0225f*turn*turn;
            if (score<bestScore)
            {
                (best,bestYaw,bestScore)=(fitted,angle,score);
                if (score==0) break;
            }
        }
        if (bestScore>0)
        {
            // A corner can force both axes inward. Aim at the actual fruit after fitting.
            bestYaw = FacingLips(Orange-best-new Vector2(0,AxisHeight*height));
            best = Fit(best,bestYaw);
            bestYaw = FacingLips(Orange-best-new Vector2(0,AxisHeight*height));
            best = Fit(best,bestYaw);
        }
        return (best,Wrap(bestYaw));
    }

    static float ClampToSpan(float value,float low,float high) =>
        low<=high ? Math.Clamp(value,low,high) : (low+high)*.5f;

    Vector2 Fit(Vector2 point,float angle)
    {
        float step = (Wrap(angle)/MathF.Tau+1)*24;
        int index=(int)step;
        Vector4 ext = Vector4.Lerp(Extents[index%24],Extents[(index+1)%24],step-index);
        ext = ext * height + new Vector4(2+.035f*height);
        // Asymmetric hair bun needs a little more room during the downward tilt.
        if (MathF.Sin(angle)>.03f && MathF.Cos(angle)>.25f && Orange.Y>bounds.Bottom-height) ext.Z+=.045f*height;
        if (MathF.Cos(angle)>.93f) ext.W-=.022f*height;
        return new(ClampToSpan(point.X,bounds.Left+ext.X,bounds.Right-1-ext.Z),
            ClampToSpan(point.Y,bounds.Top+ext.Y,bounds.Bottom-1-ext.W));
    }

    // From no-tail mesh extremes at 15° increments. Left, top, right, bottom in units of height.
    static readonly Vector4[] Extents =
    [
        new(0.502f,0.507f,0.629f,0.501f),
        new(0.414f,0.539f,0.660f,0.526f),
        new(0.478f,0.628f,0.666f,0.542f),
        new(0.525f,0.715f,0.698f,0.541f),
        new(0.551f,0.793f,0.733f,0.525f),
        new(0.556f,0.855f,0.734f,0.493f),
        new(0.542f,0.896f,0.712f,0.469f),
        new(0.568f,0.917f,0.745f,0.515f),
        new(0.570f,0.921f,0.735f,0.548f),
        new(0.546f,0.901f,0.688f,0.563f),
        new(0.570f,0.863f,0.619f,0.561f),
        new(0.614f,0.849f,0.581f,0.540f),
        new(0.629f,0.851f,0.502f,0.513f),
        new(0.660f,0.839f,0.414f,0.550f),
        new(0.666f,0.811f,0.478f,0.570f),
        new(0.698f,0.781f,0.525f,0.572f),
        new(0.733f,0.758f,0.551f,0.556f),
        new(0.734f,0.722f,0.556f,0.522f),
        new(0.712f,0.679f,0.542f,0.473f),
        new(0.745f,0.633f,0.568f,0.499f),
        new(0.735f,0.583f,0.570f,0.531f),
        new(0.688f,0.535f,0.546f,0.547f),
        new(0.619f,0.507f,0.570f,0.546f),
        new(0.581f,0.501f,0.614f,0.530f),
    ];
}
