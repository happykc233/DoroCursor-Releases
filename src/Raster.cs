using System.Numerics;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;

namespace DoroCursor;

internal static class Camera
{
    public const float K = .70710678f; // sin(45°) = cos(45°)
    public static Vector2 Project(Vector3 p) => new(p.X, (p.Z - p.Y) * K);
    public static float Facing(Vector2 delta) => MathF.Atan2(delta.X * K, delta.Y);
}

internal struct ScreenVertex
{
    public Vector3 Point; // pixel-space XY and camera depth
    public Vector2 Tex;
    public float Light;
    public float Highlight;
}

/// <summary>Orthographic triangle rasterizer. Buffers are reused even on a transparent overlay.</summary>
internal sealed partial class Raster : IDisposable
{
    public readonly ScreenVertex[] Screen;
    private readonly Mesh model;
    private float[] depths = [];
    private int[] pixels = [];
    private int stride, aa;
    private Bitmap? output;
    public int Side => output!.Width;
    public Bitmap Image => output!;
    public int Samples => aa;
    internal bool Studio { get; set; }
    internal bool UseStageLighting=true;
    Matrix4x4 view=Matrix4x4.Identity;
    bool rotate;
    internal Matrix4x4 View
    {
        get=>view;
        set { view=value; rotate=value!=Matrix4x4.Identity; }
    }

    public Raster(Mesh model)
    {
        this.model = model;
        Screen = new ScreenVertex[model.Vertices.Length];
    }

    public void Begin(int radius, int samples)
    {
        int side = radius * 2 + 1;
        if (output == null || output.Width != side || aa != samples)
        {
            output?.Dispose();
            output = new(side, side, PixelFormat.Format32bppPArgb);
            aa = samples;
            stride = side * samples;
            depths = new float[stride * stride];
            pixels = new int[stride * stride];
        }
        Array.Fill(depths, float.NegativeInfinity);
        Array.Clear(pixels);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ScreenVertex Project(Vector3 point, Vector3 normal, Vector2 tex, Vector2 scale, Vector2 origin)
    {
        if(Studio && rotate)
        {
            point=Vector3.Transform(point,View);
            normal=Vector3.TransformNormal(normal,View);
        }
        // A pixel's centre is its integer index. Odd sides place the mathematical origin exactly on the centre pixel.
        Vector2 xy = (Camera.Project(point) - origin) * scale + new Vector2((stride - 1) * .5f);
        float light = Vector3.Dot(normal, new Vector3(-.46f,.82f,.34f));
        float soft = .81f + .24f * MathF.Max(-.48f, light);
        float highlight=0;
        if(Studio&&UseStageLighting)
        {
            // Broad key and a cream edge light, locked to the camera.
            float edge=1-Math.Clamp((normal.Y+normal.Z)*Camera.K,0,1);
            float spec=Math.Max(0,Vector3.Dot(normal,new Vector3(-.29f,.82f,.492f)));
            spec*=spec; spec*=spec; spec*=spec; spec*=spec;
            soft=.79f+.29f*MathF.Max(-.5f,light);
            highlight=43*edge*edge*edge+23*spec;
        }
        return new ScreenVertex
        {
            Point = new(xy, (point.Z + point.Y) * Camera.K),
            Tex = tex, Light = soft, Highlight=highlight
        };
    }

    // Small stand-alone model and icon utilities link this rasterizer without the character controller.
    internal void PrepareFace(Frame f,ref float puff,ref float close)=>BeginExpression(f,ref puff,ref close);
    partial void BeginExpression(Frame f,ref float puff,ref float close);
    partial void ShadeSkin(int index,float u,float v,ref int rgb,ref float light);
    // Doro models have many independent vertices. Split the screen into
    // disjoint horizontal bands and retain the original depth order within each.
    // For large surfaces put smaller bands in the densely covered middle.
    internal bool ParallelBody;
    bool UseBands => ParallelBody && Screen.Length>=20000 && Environment.ProcessorCount>=6;
    // Keep projection state on the stack for a normal desktop frame. Only
    // capture a copy for worker threads when high-rate playback opts into parallelism.
    internal void ProjectRanges<T>(T state,Action<T,int,int> work)
    {
        if(!UseBands) work(state,0,Screen.Length);
        else ProjectParallel(state,work,Screen.Length);
    }

    static void ProjectParallel<T>(T state,Action<T,int,int> work,int n) =>
        Parallel.For(0,4,k=>work(state,k*n/4,(k+1)*n/4));

    public void Draw()
    {
        if(UseBands) { DrawBands(); return; }
        int[] list = model.Indices;
        for (int i = 0; i < list.Length; i += 3)
            Triangle(in Screen[list[i]], in Screen[list[i+1]], in Screen[list[i+2]],index:i);
    }

    void DrawBands()
    {
        int[] list=model.Indices;
        Parallel.For(0,4,k =>
        {
            int first=k==0?0:stride*(k+2)/8;
            int last=k==3?stride-1:stride*(k+3)/8-1;
            for (int i=0;i<list.Length;i+=3)
            {
                ref var a=ref Screen[list[i]];
                ref var b=ref Screen[list[i+1]];
                ref var c=ref Screen[list[i+2]];
                if(float.MaxNative(a.Point.Y,float.MaxNative(b.Point.Y,c.Point.Y))<first ||
                    float.MinNative(a.Point.Y,float.MinNative(b.Point.Y,c.Point.Y))>last) continue;
                Triangle(in a,in b,in c,index:i,first:first,last:last);
            }
        });
    }

    public void Triangle(in ScreenVertex a, in ScreenVertex b, in ScreenVertex c, int solid = 0,int index=-1, int first=0, int last=int.MaxValue)
    {
        float ax = a.Point.X, ay = a.Point.Y;
        Vector3 ab = b.Point - a.Point, ac = c.Point - a.Point;
        // glTF vertices wind anticlockwise. The screen Y axis goes down.
        float area = ab.Y * ac.X - ab.X * ac.Y;
        if (area <= .000001f) return;
        int x0 = Math.Max(0, (int)MathF.Ceiling(float.MinNative(ax,float.MinNative(b.Point.X,c.Point.X))));
        int x1 = Math.Min(stride - 1, (int)MathF.Floor(float.MaxNative(ax,float.MaxNative(b.Point.X,c.Point.X))));
        int y0 = Math.Max(first, (int)MathF.Ceiling(float.MinNative(ay,float.MinNative(b.Point.Y,c.Point.Y))));
        int y1 = Math.Min(Math.Min(last,stride - 1), (int)MathF.Floor(float.MaxNative(ay,float.MaxNative(b.Point.Y,c.Point.Y))));
        if (x0 > x1 || y0 > y1) return;
        float inv = 1 / area;
        for (int y = y0; y <= y1; ++y)
        {
            int i = y * stride + x0;
            float lo=(y-ay)*ac.X, hi=(y-ay)*ab.X;
            for (int x = x0; x <= x1; ++x, ++i)
            {
                float u = lo - (x - ax) * ac.Y;
                float v = (x - ax) * ab.Y - hi;
                if (u < 0 || v < 0 || u + v > area + .000005f) continue;
                u *= inv; v *= inv;
                float z = a.Point.Z + u * ab.Z + v * ac.Z;
                if (z <= depths[i]) continue;
                depths[i] = z;
                if (solid != 0) { pixels[i] = solid; continue; }
                Vector2 uv = a.Tex + (b.Tex - a.Tex) * u + (c.Tex - a.Tex) * v;
                int rgb = model.Sample(uv.X, uv.Y);
                float l = a.Light + u * (b.Light - a.Light) + v * (c.Light - a.Light);
                ShadeSkin(index,u,v,ref rgb,ref l);
                float shine=Studio?a.Highlight+u*(b.Highlight-a.Highlight)+v*(c.Highlight-a.Highlight):0;
                int r = Math.Min(255, (int)((rgb >> 16) * l + 3 + shine));
                int g = Math.Min(255, (int)(((rgb >> 8) & 255) * l + 2 + .87f*shine));
                int bl = Math.Min(255, (int)((rgb & 255) * l + 4 + .9f*shine));
                pixels[i] = unchecked((int)0xff000000) | (r << 16) | (g << 8) | bl;
            }
        }
    }

    /// <summary>Resolve colour, coverage and opacity once, including for hidden triangles.</summary>
    public unsafe Bitmap Finish(float opacity,int tipY=-1)
    {
        int size = Side;
        int n = aa * aa;
        int bias = n * 128;
        int baseAlpha = (int)Math.Clamp(MathF.Round(256 * opacity), 0, 256);
        var bits = Image.LockBits(new(0,0,size,size), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        if (aa == 2 || (baseAlpha == 256 && aa == 1))
        {
            ResolveSamples(bits, size, baseAlpha, tipY);
            Image.UnlockBits(bits);
            return Image;
        }
        for (int y = 0; y < size; ++y)
        {
            uint* line = (uint*)(bits.Scan0 + bits.Stride * y);
            int row = y * aa * stride;
            for (int x = 0; x < size; ++x)
            {
                int r=0, g=0, b=0, count=0;
                for (int sy = 0; sy < aa; ++sy)
                {
                    int i = row + sy * stride + x * aa;
                    for (int sx = 0; sx < aa; ++sx)
                    {
                        int color = pixels[i + sx];
                        if (color == 0) continue;
                        r += color >> 16 & 255; g += color >> 8 & 255; b += color & 255;
                        ++count;
                    }
                }
                if (count == 0) { line[x] = 0; continue; }
                // Preserve the GLB's filtered edge at the exact hotspot. Only
                // the six-pixel neighbourhood fades differently from the slider.
                int alpha=baseAlpha;
                if(tipY>=0 && alpha<256 && Math.Abs(y-tipY)<6)
                {
                    int dx=x-size/2,dy=y-tipY,d2=dx*dx+dy*dy;
                    if(d2<36)alpha+=(int)MathF.Round((256-alpha)*Math.Min(32,36-d2)/32f);
                }
                int denom = n * 256;
                line[x] = (uint)(
                    (count * 255 * alpha + bias) / denom << 24 |
                    (r * alpha + bias) / denom << 16 |
                    (g * alpha + bias) / denom << 8 |
                    (b * alpha + bias) / denom);
            }
        }
        Image.UnlockBits(bits);
        return Image;
    }

    // Each sample is either clear or opaque, including the mouth and occlusion mask.
    // Resolve R/B and A/G as pairs of 16-bit sums with exactly the same rounding.
    private unsafe void ResolveSamples(BitmapData bits, int size, int baseAlpha, int tipY)
    {
        const uint mask = 0x00ff00ff, half = 0x00020002;
        for (int y = 0; y < size; ++y)
        {
            uint* line = (uint*)(bits.Scan0 + bits.Stride * y);
            if (aa == 1)
            {
                pixels.AsSpan(y * stride, size).CopyTo(new Span<int>(line, size));
                continue;
            }
            int row = 2 * y * stride;
            for (int x = 0; x < size; ++x)
            {
                int i = row + x * 2;
                uint a = (uint)pixels[i], b = (uint)pixels[i+1];
                uint c = (uint)pixels[i+stride], d = (uint)pixels[i+stride+1];
                if ((a|b|c|d) == 0) { line[x] = 0; continue; }
                uint rb = (a&mask) + (b&mask) + (c&mask) + (d&mask);
                uint ag = ((a>>8)&mask) + ((b>>8)&mask) + ((c>>8)&mask) + ((d>>8)&mask);
                if(baseAlpha==256)
                {
                    line[x] = (((rb + half) >> 2) & mask) | ((((ag + half) >> 2) & mask) << 8);
                    continue;
                }
                int alpha=baseAlpha;
                if(tipY>=0 && Math.Abs(y-tipY)<6)
                {
                    int dx=x-size/2,dy=y-tipY,d2=dx*dx+dy*dy;
                    if(d2<36)alpha+=(int)MathF.Round((256-alpha)*Math.Min(32,36-d2)/32f);
                }
                uint Scale(uint channel) => (channel*(uint)alpha+512)>>10;
                line[x]=(Scale(ag>>16)<<24)|(Scale(rb>>16)<<16)|(Scale(ag&65535)<<8)|Scale(rb&65535);
            }
        }
    }

    public void Dispose() => output?.Dispose();
}
