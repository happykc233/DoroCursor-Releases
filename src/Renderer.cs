using System.Numerics;
namespace DoroCursor;

internal sealed partial class Renderer : IDisposable
{
    private readonly Mesh pet, fruit;
    private readonly Joint[] weights;
    private readonly Raster bodyRaster, fruitRaster;
    private readonly Vector2 center;
    private readonly float frontHeight, fruitWidth;
    private (int Width, float Opacity, float Squash, float Length, float Axis, bool Linear, bool Extended, bool Dot, float Bend) lastOrange;
    private (int Height, Pose Pose, Vector4 Times, Vector4 Load,float Opacity,float SitAge) lastDoro;
    private (Vector2 Doro,Rectangle Bounds) lastFit;
    static partial void DrawCenter(Bitmap image,int width);

    public float FrontHeight => frontHeight;
    public Vector2 Center => center;
    internal bool Studio
    {
        get=>bodyRaster.Studio;
        init=>bodyRaster.Studio=fruitRaster.Studio=value;
    }
    internal bool UseStageLighting { init=>bodyRaster.UseStageLighting=fruitRaster.UseStageLighting=value; }
    internal bool Portrait {get;init;}
    // Only high-rate interactive playback opts in. The default path is single-threaded.
    internal bool ParallelBody
    {
        get=>bodyRaster.ParallelBody;
        set=>bodyRaster.ParallelBody=value && Environment.ProcessorCount>=6;
    }
    // Rotate after skinning. The camera cannot change a motion's handedness,
    // expression or chosen paw. The desktop renderer keeps the identity view.
    bool alignedFruit;
    internal void SetView(float yaw,float elevation,bool alignPull=false)
    {
        if(!Studio)throw new InvalidOperationException();
        var view=Matrix4x4.CreateRotationY(yaw)*Matrix4x4.CreateRotationX(elevation-MathF.PI/4);
        if(view==bodyRaster.View&&alignedFruit==alignPull)return;
        alignedFruit=alignPull;
        bodyRaster.View=view;
        Vector2 origin=(fruit.Min+fruit.Max)*.5f;
        Vector3 pivot=new(origin.X,-origin.Y/Camera.K,0);
        // Pull() already expresses the deformation along the reprojected
        // screen-space axis. Applying the view twice would detach the tip.
        fruitRaster.View=alignPull?Matrix4x4.Identity:
            Matrix4x4.CreateTranslation(-pivot)*view*Matrix4x4.CreateTranslation(pivot);
        lastDoro=default;
        lastOrange=default;
    }

    // Desktop, action preview and studio each have mutable screen/depth
    // buffers. Model coordinates, JPEG texels and rest weights never change.
    static class Shared
    {
        internal static readonly Mesh Pet=new("doro"),Fruit=new("orange");
        internal static readonly Joint[] Weights=new Joint[Pet.Vertices.Length];
        internal static readonly GripWeights[] Grip=new GripWeights[Weights.Length];
        internal static readonly float Height;
        internal static readonly Vector2 Center;

        static Shared()
        {
            var neutral=new Skeleton(default);
            float min=float.MaxValue,max=float.MinValue;
            for(int i=0;i<Weights.Length;i++){
                ref readonly Vertex v=ref Pet.Vertices[i];
                Weights[i]=new Joint(v.Point);
                Grip[i]=new GripWeights(v.Point,Weights[i]);
                neutral.Skin(v,Weights[i],out var p,out _);
                float y=Camera.Project(p).Y;
                min=MathF.Min(y,min);
                max=MathF.Max(y,max);
            }
            Height=max-min;
            Center=new Vector2(0,(max+min)*.5f);
        }
    }

    public Renderer()
    {
        pet=Shared.Pet;
        fruit=Shared.Fruit;
        weights=Shared.Weights;
        gripWeights=Shared.Grip;
        bodyRaster=new Raster(pet);
        fruitRaster=new Raster(fruit);
        frontHeight=Shared.Height;
        center=Shared.Center;
        fruitWidth=fruit.Max.X-fruit.Min.X;
    }

    // Returned images belong to the renderer. Draw before the next pose is submitted.
    public Bitmap Doro(Frame frame)
    {
        var pose=frame.Pose;
        // A quiet frame contains no time-varying channels other than the breath and eyelids.
        if(pose.Sleep.Act==SleepAct.Focus) pose=pose with { Sleep=pose.Sleep with {Time=0,T=0} };
        // The drifting letters are composited separately on the transparent canvas.
        if(pose.Sleep.Zzz!=0) pose=pose with {Sleep=pose.Sleep with {Zzz=0}};
        var key = (frame.DoroHeight, pose,
            new Vector4(frame.HeartAge,frame.PrevHeartAge,frame.GripAge,frame.StunAge),
            new Vector4(frame.Stretch,frame.ReleaseAge,frame.ReleaseForce,frame.GripDuration),frame.DoroOpacity,frame.SitAge);
        bool nearEdge=pose.Sleep.Act!=SleepAct.None && !frame.FxBounds.IsEmpty &&
            MathF.Min(MathF.Min(frame.Doro.X-frame.FxBounds.Left,frame.FxBounds.Right-frame.Doro.X),
                MathF.Min(frame.Doro.Y-frame.FxBounds.Top,frame.FxBounds.Bottom-frame.Doro.Y))<1.52f*frame.DoroHeight;
        var fit=nearEdge?(frame.Doro,frame.FxBounds):default;
        if (lastDoro == key && lastFit==fit) return bodyRaster.Image;
        lastFit=fit;
        lastDoro = key;
        int size = frame.DoroHeight;
        float puff=0,close=0;
        bodyRaster.PrepareFace(frame,ref puff,ref close);
        int samples = size <= 160 ? 2 : 1;
        bodyRaster.Begin((int)MathF.Ceiling((pose.Sleep.Act==SleepAct.Startle?1.52f:1.1f)*size), samples);
        Vector2 scale = new(samples * size / frontHeight);
        var rig = new Skeleton(frame.Pose);
        bodyRaster.ProjectRanges((self:this,rig,puff,close,scale),static (batch,start,stop)=>
        {
            var (self,rig,puff,close,scale)=batch;
            var pet=self.pet;
            var weights=self.weights;
            var bodyRaster=self.bodyRaster;
            var center=self.center;
            bool portrait=self.Portrait;
            for(int i=start;i<stop; ++i)
            {
                ref Vertex v = ref pet.Vertices[i];
                rig.Skin(v,weights[i],out var point,out var normal,puff,close);
                bodyRaster.Screen[i] = bodyRaster.Project(point, normal, v.UV, scale, center);
                // The source iris has an embossed rim. The eyelid skinning
                // softens the geometry when shut, so its old specular ring
                // should disappear along with it in the large portrait.
                if(portrait&&close>0&&v.Point.Z>.35f&&v.Point.Y is >.36f and <.65f)
                {
                    bool left=v.Point.X<0;
                    float x=(Math.Abs(v.Point.X)-(left?.123f:.137f))/.061f;
                    float y=(v.Point.Y-(left?.530f:.503f))/.061f;
                    bodyRaster.Screen[i].Highlight*=1-close*Joint.Smooth(3.2f,1.3f,x*x+.69f*y*y);
                }
            }
        });
        if(nearEdge) FitSleep(frame);
        bodyRaster.Draw();
        rig.Mouth(bodyRaster,scale,center,close);
        return bodyRaster.Finish(frame.DoroOpacity);
    }

    // Expanded poses can overhang the old standing clearance. Constrain only
    // the rendered pet. The sleeping origin, pointer and approach do not move.
    void FitSleep(Frame f)
    {
        var screen=bodyRaster.Screen.AsSpan();
        var lo=new Vector2(float.MaxValue);
        var hi=new Vector2(float.MinValue);
        foreach(ref readonly var vertex in screen)
        {
            Vector2 p=new(vertex.Point.X,vertex.Point.Y);
            lo=Vector2.Min(lo,p);
            hi=Vector2.Max(hi,p);
        }
        int samples=bodyRaster.Samples,half=bodyRaster.Side/2;
        var origin=new Vector2(MathF.Round(f.Doro.X),MathF.Round(f.Doro.Y))-new Vector2(half);
        var min=(new Vector2(f.FxBounds.Left+1,f.FxBounds.Top+1)-origin)*samples;
        var max=(new Vector2(f.FxBounds.Right-1,f.FxBounds.Bottom-1)-origin)*samples;
        var offset=Vector2.Max(min-lo,Vector2.Zero)+Vector2.Min(max-hi,Vector2.Zero);
        if(offset==Vector2.Zero)return;
        foreach(ref var vertex in screen) vertex.Point+=new Vector3(offset,0);
    }

    public Vector2 Mouth(Frame frame) => frame.Doro +
        (Camera.Project(Vector3.Transform(new Skeleton(frame.Pose).OnHead(Skeleton.Lips),bodyRaster.View)) - center) *
        (frame.DoroHeight / frontHeight);

    public Bitmap Orange(Frame frame,bool linear=false)
    {
        bool extended=frame.Stretch!=1 || frame.GripAge>=0;
        var key = (frame.OrangeWidth, frame.Opacity, frame.Squash,frame.Stretch,frame.Axis,linear,extended,frame.CenterDot,frame.Bend);
        // An upward pull can put the far side of the fruit behind the head.
        // That view also depends on the current pose, so it cannot reuse a
        // fruit-only cache entry. Keep the stationary white dot on top.
        bool behind=MathF.Sin(frame.Axis)<-.001f && extended && !linear &&
            (frame.GripAge>=0 || frame.ReleaseAge is >=0 and <.1f);
        if (!behind && lastOrange == key) return fruitRaster.Image;
        lastOrange = behind ? default : key;
        int size = frame.OrangeWidth;
        int samples = extended && size>24 ? 2 : size<=80 ? 3 : 2;
        // Measured from the pointer in the leafy bulb, the longer side
        // needs 84% of 5.6 widths, plus rear-facing antialiasing clearance.
        fruitRaster.Begin((int)MathF.Ceiling((extended?4.81f:.76f)*size), samples);
        float squash = Math.Clamp(frame.Squash,-.2f,.44f);
        var scale = new Vector2(1 + squash * .6f, 1 - squash) * (size * samples / fruitWidth);
        Vector2 origin = (fruit.Min + fruit.Max) * .5f;
        Vector2 axis = new(MathF.Cos(frame.Axis),MathF.Sin(frame.Axis));
        float shift=PendulumRig.Hotspot(frame.Stretch,size)*fruitWidth/size;
        if (extended) scale = new(size*samples/fruitWidth);
        for (int i=0; i<fruit.Vertices.Length; ++i)
        {
            ref Vertex v = ref fruit.Vertices[i];
            var point=v.Point;
            var normal=v.Normal;
            if(extended) Pull(ref point,ref normal,origin,axis,frame.Stretch,linear,frame.Bend,shift);
            fruitRaster.Screen[i] = fruitRaster.Project(point,normal,v.UV,scale,origin);
        }
        fruitRaster.Draw();
        if(behind)
        {
            Doro(frame);
            fruitRaster.Occlude(bodyRaster,frame,axis,frontHeight,fruitWidth,origin.Y);
        }
        var image=fruitRaster.Finish(frame.Opacity);
        if(frame.CenterDot) DrawCenter(image,size);
        return image;
    }

    // Deform the GLB in the orthographic camera basis around the real click point.
    // The skin, depth and shaded surface normals all follow the local cross section.
    void Pull(ref Vector3 p,ref Vector3 n,Vector2 origin,Vector2 axis,float length,bool linear,float bend,float shift)
    {
        const float k=Camera.K;
        float x=p.X-origin.X, y=(p.Z-p.Y)*k-origin.Y, z=(p.Z+p.Y)*k+origin.Y;
        float u=Math.Clamp(2*x/fruitWidth,-1,1);
        float nx=n.X,ny=(n.Z-n.Y)*k,nz=(n.Z+n.Y)*k;
        float width,dx,derivative=0;
        if(length>1 && !linear)
        {
            float force=MathF.Min((length-1)/2.4f,1);
            float t=Math.Clamp((MathF.Abs(u)-.1f)/.61f,0,1);
            width=1+force*(-.68f+.78f*t*t*(3-2*t));
            derivative=force*.78f*6*t*(1-t)*MathF.Sign(u)*2/(.61f*fruitWidth);
            x*=1+(length-1)*(1.5f-.5f*u*u);
            dx=1+1.5f*(length-1)*(1-u*u);
        }
        else
        {
            dx=length;
            x*=length;
            width=1/MathF.Sqrt(MathF.Max(.42f,length));
        }
        nx=(nx-derivative*(ny*y+nz*z)/width)/dx;
        ny/=width;
        nz/=width;
        y*=width;
        z*=width;
        if(bend!=0 && !linear && length>1)
        {
            // The body flexes about the fixed leafy end, even during the
            // transition. This polynomial is zero at the hotspot and tips.
            float t=2*x/(fruitWidth*length), q=1-t*t;
            float pin=2*shift/(fruitWidth*length);
            float a=3.494f*bend/(1+3*pin);
            y+=fruitWidth*a*(t-pin)*q*q;
            // Inverse transpose of y'=y+curve(x), retaining the real UVs.
            nx-=ny*(2*a/length)*q*(1-5*t*t+4*t*pin);
        }
        x-=shift;
        float py=origin.Y+x*axis.Y+y*axis.X,pz=z-origin.Y;
        p=new(origin.X+x*axis.X-y*axis.Y,(pz-py)*k,(pz+py)*k);
        float sy=nx*axis.Y+ny*axis.X;
        n=Vector3.Normalize(new(nx*axis.X-ny*axis.Y,(nz-sy)*k,(nz+sy)*k));
    }

    public void Paint(Graphics g, Frame frame)
    {
        PaintAt(g,Doro(frame),frame.Doro);
        PaintAt(g,Orange(frame),frame.Orange);
    }

    public static void PaintAt(Graphics g, Bitmap image, Vector2 anchor)
    {
        g.DrawImageUnscaled(image, (int)MathF.Round(anchor.X) - image.Width / 2,
            (int)MathF.Round(anchor.Y) - image.Height / 2);
    }

    public void Dispose() { finger?.Dispose(); bodyRaster.Dispose(); fruitRaster.Dispose(); }
}

internal sealed partial class Raster
{
    public void Occlude(Raster pet,Frame f,Vector2 axis,float height,float fruitWidth,float originY)
    {
        // Each model has its own view scale and MSAA grid. Match their
        // actual surface depths at the lips. Depth is measured at the
        // midpoint of the flesh regardless of the pointer location.
        Vector3 lips=Vector3.Transform(new Skeleton(f.Pose).OnHead(Skeleton.Lips),pet.View);
        float petScale=f.DoroHeight/height,fruitScale=f.OrangeWidth/fruitWidth;
        float overlap=(.5f*f.Stretch-.088f)*f.OrangeWidth;
        float lift=Math.Clamp(-axis.Y/.43f,0,1);
        float depth=(lips.Y+lips.Z)*Camera.K*petScale+overlap*axis.Y;
        // Ease the fruit forward for a profile view and for a very short
        // pull. This keeps the hotspot visible even on a tiny orange.
        depth+=(1-lift)*f.DoroHeight*.66f;
        depth+=Math.Max(0,.35f*f.DoroHeight-overlap)*3f;
        Vector2 delta=f.Orange-f.Doro;
        float mid=(stride-1)*.5f;

        float ratio=(float)pet.aa/aa;
        int a=Math.Clamp((int)MathF.Round(256*f.DoroOpacity),0,256);
        for(int y=0;y<stride;y++)
        {
            int py=(int)MathF.Floor((y-mid)*ratio+delta.Y*pet.aa+pet.stride*.5f);
            if((uint)py>=(uint)pet.stride)continue;
            for(int x=0;x<stride;x++)
            {
                int i=y*stride+x;
                int c=pixels[i];
                if(c==0)continue;
                int px=(int)MathF.Floor((x-mid)*ratio+delta.X*pet.aa+pet.stride*.5f);
                if((uint)px>=(uint)pet.stride)continue;
                int j=py*pet.stride+px;
                if(pet.depths[j]*petScale<=depth+(depths[i]+originY)*fruitScale)continue;
                // The fruit layer is drawn last. Precompose the foreground
                // sample at pet opacity to preserve both original alphas.
                int d=pet.pixels[j];
                int Mix(int k)=>(((d>>k&255)*a+(c>>k&255)*(256-a)+128)>>8)<<k;
                pixels[i]=unchecked((int)0xff000000)|Mix(16)|Mix(8)|Mix(0);
            }
        }
    }
}
