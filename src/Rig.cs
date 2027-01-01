using System.Numerics;

namespace DoroCursor;

/// <summary>Yaw is measured in radians. Zero faces down the screen. Positive yaw turns towards the right.</summary>
internal readonly record struct Pose(
    float Yaw = 0, float HeadYaw = 0, float Jaw = 0,
    float Bob = 0, float Lean = 0, float Breath = 0,
    Vector4 Swing = default, Vector4 Lift = default, float HeadPitch = 0, Vector3 Reach = default,
    float Flip = 0, float Bank = 0, float Twist = 0, float Heave = 0, float Plant = 0,
    Vector4 Kick = default, Vector4 Splay = default, float Variant = 0, float HeadRoll = 0, bool FoldPaws = false,
    float LandSquash = 0, float AirTurn = 0,
    float SpineTurn = 0, float HipTurn = 0, float WallSquash = 0, SleepPose Sleep = default);

internal readonly record struct Frame(
    Vector2 Doro, Vector2 Orange, Pose Pose, int DoroHeight = 90, int OrangeWidth = 30,
    float Opacity = .70f, float Squash = 0,
    float Stretch = 1, float Axis = 0, float HeartAge = -1, float GripAge = -1, float StunAge = -1,
    float PrevHeartAge = -1, Rectangle FxBounds = default,
    float ReleaseAge = -1, float ReleaseForce = 0,float GripDuration=0,
    float DoroOpacity=1, bool CenterDot=false, float OrbitTurns=0, float SitAge=-1, float OrbitSpin=0,
    float Bend=0, TrailingPose Trail=default);

// Per-gesture history travels with the held frame. No shared clock or global
// state, so interrupting a drag also drops the delayed motion.
internal readonly record struct TrailingPose(float Time, float Hips, float Paws, float Bend);

internal static partial class PendulumRig
{
    static float Ease(float t)
    {
        t=Math.Clamp(t,0,1);
        return t*t*(3-2*t);
    }

    // The real pointer is Frame.Orange. At full extension it sits inside
    // the leafy bulb, 16% of the projected length behind its outer tip.
    // Both lips and fruit use exactly this continuous displacement.
    public static float Hotspot(float length,int width) =>
        .34f*width*length*Ease((length-1)/2.5f);
}

internal readonly struct Joint
{
    public readonly float Head, Jaw, Leg, Sole, Rear;
    public readonly int Paw;

    internal static float Smooth(float a, float b, float v)
    {
        float t = Math.Clamp((v - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }

    public Joint(Vector3 p)
    {
        // Continuous neck blend on this single mesh. Keep the tail off the head and the fringe off the feet.
        Head = Smooth(.18f, .438f, p.Y + .48f * (p.Z - .18f) + .13f * MathF.Abs(p.X))
            * Smooth(-.38f,-.13f,p.Z);
        Jaw = Smooth(.423f,.365f,p.Y) * Smooth(.257f,.342f,p.Y)
            * Smooth(.18f,.043f,MathF.Abs(p.X + .009f)) * Smooth(.35f,.476f,p.Z);
        Leg = Smooth(.255f,.076f,p.Y) * Smooth(.02f,.105f,MathF.Abs(p.X))
            * Smooth(.025f,.145f,MathF.Abs(p.Z));
        Sole = Smooth(.125f,.036f,p.Y) * Leg;
        Rear = Smooth(.046f,-.189f,p.Z);
        Paw = (p.X < 0 ? 0 : 1) + (p.Z > 0 ? 0 : 2);
    }
}

internal readonly struct Skeleton
{
    // Measured on the aligned GLB. The slight lift keeps the face visible from the 45° camera.
    public static readonly Vector3 Neck = new(0,.53f,.235f);
    public static readonly Vector3 Lips = new(-.009f,.43f,.5f);
    static readonly Vector3 Pivot = new(0, .38f, 0);
    public const float LiftAngle = .50f;
    readonly Matrix4x4 head, body;
    readonly Pose pose;
    readonly Vector3 rise;
    readonly Matrix4x4 shading;
    readonly Vector4 kickSin, kickCos;
    readonly Matrix4x4 chest, pelvis, chestNormal, pelvisNormal;
    readonly bool flexible,resting;
    readonly SleepSkin sleepSkin;

    public Skeleton(Pose pose)
    {
        var action=pose.Sleep.Act;
        // Focus only drives eyelids. It has no SleepSkin deformation.
        resting=action is not (SleepAct.None or SleepAct.Focus);
        var motion=action==SleepAct.None ? default : new SleepMotion(pose);
        if(action!=SleepAct.None) pose=motion.Apply(pose);
        this.pose = pose;
        flexible = pose.SpineTurn!=0 || pose.HipTurn!=0 || pose.WallSquash!=0;
        chest=pelvis=chestNormal=pelvisNormal=default;
        if(flexible)
        {
            // Turn at the shoulders and again at the hips, before the overall
            // lean and bank. The face stays on its own original transform.
            Vector3 shoulder=new(0,.30f,.185f), hip=new(0,.27f,-.070f);
            float length=1-pose.WallSquash, width=1/MathF.Sqrt(length);
            var rotation=Matrix4x4.CreateRotationY(pose.SpineTurn);
            chest=Matrix4x4.CreateScale(width,width,length,shoulder) *
                Matrix4x4.CreateRotationY(pose.SpineTurn,shoulder);
            pelvis=Matrix4x4.CreateRotationY(pose.HipTurn,hip)*chest;
            chestNormal=Matrix4x4.CreateScale(1/width,1/width,1/length)*rotation;
            pelvisNormal=Matrix4x4.CreateRotationY(pose.HipTurn)*chestNormal;
        }
        head = Matrix4x4.CreateRotationX(-LiftAngle - pose.HeadPitch) * Matrix4x4.CreateRotationY(pose.HeadYaw);
        if(pose.HeadRoll!=0) head=Matrix4x4.CreateRotationZ(pose.HeadRoll)*head;
        if(action!=SleepAct.None)sleepSkin=new SleepSkin(motion,head);
        body = Matrix4x4.CreateRotationX(pose.Lean + pose.Flip)
            * Matrix4x4.CreateRotationY(pose.Yaw + pose.Twist);
        if (pose.Bank != 0) body = Matrix4x4.CreateRotationZ(pose.Bank) * body;
        shading = body;
        rise = new(0, pose.Bob + pose.Heave, 0);
        if(pose.LandSquash>0)
        {
            // Compress vertically about the ground, preserving volume, joints and painted details.
            // The inverse transpose keeps normals on the deformed surface.
            float height=1-pose.LandSquash,width=1/MathF.Sqrt(height);
            body*=Matrix4x4.CreateScale(width,height,width);
            shading*=Matrix4x4.CreateScale(1/width,1/height,1/width);
            rise.Y-=Pivot.Y*pose.LandSquash;
        }
        kickSin = default;
        kickCos = Vector4.One;
        if (pose.Kick != Vector4.Zero)
        {
            for (int i=0; i<4; ++i) (kickSin[i],kickCos[i])=MathF.SinCos(pose.Kick[i]);
        }
    }

    // Directions follow the head's normal transform. Subtracting two transformed
    // positions would also include the differing sleep weights of those points.
    internal Vector3 HeadNormal(Vector3 n) =>
        Vector3.TransformNormal(Vector3.TransformNormal(n,head),shading);

    public Vector3 OnHead(Vector3 v)
    {
        Vector3 point = Vector3.Transform(v - Neck, head) + Neck;
        if(resting)
        {
            var normal=Vector3.Zero;
            sleepSkin.Rest(ref point,ref normal,new Vertex{Point=v},new Joint(v));
        }
        point.Y += pose.Breath * (point.Y - .07f);
        return Vector3.Transform(point - Pivot, body) + Pivot + rise + pose.Reach;
    }

    public void Skin(in Vertex v, in Joint w, out Vector3 point, out Vector3 normal,float puff=0,float close=0)
    {
        Vector3 p = v.Point;
        normal = v.Normal;
        // Fully weighted head vertices do not need four limb tests or
        // a blend with the trunk. Retain the original transform order.
        if(!resting && w.Head==1 && w.Leg==0 && w.Jaw==0 && puff==0 && close==0)
        {
            p=Vector3.Transform(p-Neck,head)+Neck;
            p.Y+=pose.Breath*(p.Y-.07f);
            point=Vector3.Transform(p-Pivot,body)+Pivot+rise+pose.Reach;
            normal=HeadNormal(normal);
            if(pose.LandSquash>0 || flexible)normal=Vector3.Normalize(normal);
            return;
        }
        if (w.Leg > 0)
        {
            if (pose.Kick[w.Paw] != 0)
            {
                // Each paw hinges at its own shoulder or hip. Smooth the attachment into the trunk.
                float s=kickSin[w.Paw], c=kickCos[w.Paw]-1;
                float pivot=pose.FoldPaws ? (w.Paw>=2 ? -.229f : .221f) : (w.Paw>=2 ? .221f : -.229f);
                float dy=p.Y-.184f, dz=p.Z-pivot;
                p.Y += w.Leg * (c*dy-s*dz);
                p.Z += w.Leg * (s*dy+c*dz);
                float ny=normal.Y, nz=normal.Z;
                normal.Y += w.Leg * (c*ny-s*nz);
                normal.Z += w.Leg * (s*ny+c*nz);
            }
            p.X += w.Leg * pose.Splay[w.Paw];
            p.Y += w.Leg * (pose.Lift[w.Paw] - pose.Bob + pose.Lean * p.Z);
            p.Z += w.Leg * pose.Swing[w.Paw];
        }
        if(resting)sleepSkin.Apply(ref p,ref normal,w);
        Vector3 unbent=p,unbentNormal=normal;
        if (flexible && w.Head<1)
        {
            p=Vector3.Lerp(Vector3.Transform(p,chest),Vector3.Transform(p,pelvis),w.Rear);
            normal=Vector3.Lerp(Vector3.TransformNormal(normal,chestNormal),Vector3.TransformNormal(normal,pelvisNormal),w.Rear);
        }
        if (w.Head > 0)
        {
            var trunk=p;
            var trunkNormal=normal;
            p=unbent;
            normal=unbentNormal;
            // The painted eyeballs have an embossed rim. When the lids close,
            // follow the measured curve of each cheek instead of leaving the
            // old circular ridge under the new expression. Keep hair separate.
            if(close>0 && p.Z>.355f && p.Y is >.397f and <.617f && MathF.Abs(p.X) is >.044f and <.223f)
            {
                bool left=p.X<0;
                float x=(MathF.Abs(p.X)-(left?.123f:.137f))/.061f;
                float y=(p.Y-(left?.530f:.503f))/.061f;
                float depth=left
                    ?.444394f-.019297f*x-.027990f*y-.003459f*x*x-.009676f*x*y+.001838f*y*y
                    :.461103f-.017386f*x-.010985f*y-.006039f*x*x+.000429f*x*y+.000778f*y*y;
                float d=depth-p.Z;
                float band=Math.Clamp((2.05f-x*x-.71f*y*y)/.67f,0,1);
                float bridge=Math.Clamp((p.Y-.462f)/.04f,0,1);
                float inner=Math.Clamp((MathF.Abs(p.X)-.064f+.020f*bridge)/.016f,0,1);
                band*=Math.Clamp((.023f-MathF.Abs(d))/.010f,0,1)*inner;
                p.Z+=close*d*band*band*(3-2*band);
            }
            if(puff>0 && p.Z>.36f && p.Y is >.328f and <.532f)
            {
                float x=(MathF.Abs(p.X)-.166f)/.103f;
                float y=(p.Y-(p.X<0?.447f:.426f))/.083f;
                float r=MathF.Max(0,1-x*x-y*y);
                float weight=puff*r*r*Math.Clamp((p.Z-.36f)/.065f,0,1);
                p.X+=MathF.CopySign(.012f*weight,p.X);
                p.Z+=.023f*weight;
                normal=Vector3.Normalize(normal+weight*new Vector3(.58f*x*MathF.Sign(p.X),.73f*y,0));
            }
            p.Y -= w.Jaw * pose.Jaw * .013f;
            p.Z += w.Jaw * pose.Jaw * .002f;
            p = Vector3.Lerp(flexible && w.Head<1 ? trunk:p, Vector3.Transform(p - Neck, head) + Neck, w.Head);
            normal = Vector3.Lerp(flexible && w.Head<1 ? trunkNormal:normal, Vector3.TransformNormal(normal, head), w.Head);
        }
        if(resting)sleepSkin.Rest(ref p,ref normal,v,w);
        p.Y += pose.Breath * (p.Y - .07f);
        point = Vector3.Transform(p - Pivot, body) + Pivot + rise + w.Head*pose.Reach;
        if (pose.Plant>0 && w.Sole>0)
        {
            // Counter the lean at the pads while braced. Never pin paws during a flip.
            float ground=v.Point.Y+pose.Lift[w.Paw];
            point.Y += (ground-point.Y)*(pose.Plant*w.Sole);
        }
        normal = Vector3.TransformNormal(normal, shading);
        if(pose.LandSquash>0 || flexible)normal=Vector3.Normalize(normal);
    }

    // Keep the original painted cat smile visible. Only the middle of its lower edge opens.
    // The small curved lip, mouth and tongue share the head transform and the depth buffer.
    public void Mouth(Raster raster, Vector2 scale, Vector2 center,float close=0)
    {
        float open = Math.Clamp(pose.Jaw,0,1);
        if (open < .015f) return;
        const int slices = 32;
        Span<ScreenVertex> prev = stackalloc ScreenVertex[4];
        Span<ScreenVertex> next = stackalloc ScreenVertex[4];
        ReadOnlySpan<int> colors = [unchecked((int)0xffbc5771),unchecked((int)0xffffafbf),
                                    unchecked((int)0xff77374f)];
        for (int i=0; i<=slices; ++i)
        {
            float a = i * (MathF.PI/slices);
            float x = -MathF.Cos(a);
            float arc = MathF.Max(0,MathF.Sin(a));
            float width = .023f + .014f*MathF.Sqrt(open);
            float line = .418f - .002f*x;
            float smile = .014f*(1-MathF.Abs(x))*(1-MathF.Abs(x));
            float top = line + smile;
            float drop = MathF.Min(1,open*4)*smile;
            float bottom = top - drop - .044f*open*arc;
            float inner = MathF.Sqrt(MathF.Max(0,1-1.43f*x*x));
            float lip = top - (drop+.0365f*open)*inner;
            float tongue = lip + .034f*open*inner*inner;
            for (int j=0; j<4; ++j)
            {
                // Close the sub-pixel strip of exposed skin between upper lip
                // and tongue during expressive bites. Keep the outer lip and
                // tongue contour unchanged, including the contact anchor.
                float seal=.0037f*close*MathF.Min(1,arc*2)*MathF.Min(1,open*12);
                float y = j switch {0=>top+seal,1=>tongue,2=>lip,_=>bottom};
                float z = .502f-.002f*x*x-.0006f*x;
                Vector3 p = new(Lips.X+width*x,y,z);
                next[j] = raster.Project(OnHead(p), default, default, scale, center);
                if (i > 0 && j > 0)
                {
                    raster.Triangle(in prev[j-1], in prev[j], in next[j-1], colors[j-1]);
                    raster.Triangle(in prev[j], in next[j], in next[j-1], colors[j-1]);
                }
            }
            next.CopyTo(prev);
        }
    }
}
