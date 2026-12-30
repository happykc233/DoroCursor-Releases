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
    internal Matrix4x4 View=Matrix4x4.Identity;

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
        if(Studio)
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
    public void Draw()
    {
        int[] list = model.Indices;
        for (int i = 0; i < list.Length; i += 3)
            Triangle(in Screen[list[i]], in Screen[list[i+1]], in Screen[list[i+2]],index:i);
    }

    public void Triangle(in ScreenVertex a, in ScreenVertex b, in ScreenVertex c, int solid = 0,int index=-1)
    {
        float ax = a.Point.X, ay = a.Point.Y;
        Vector3 ab = b.Point - a.Point, ac = c.Point - a.Point;
        // glTF vertices wind anticlockwise. The screen Y axis goes down.
        float area = ab.Y * ac.X - ab.X * ac.Y;
        if (area <= .000001f) return;
        int x0 = Math.Max(0, (int)MathF.Ceiling(MathF.Min(ax,MathF.Min(b.Point.X,c.Point.X))));
        int x1 = Math.Min(stride - 1, (int)MathF.Floor(MathF.Max(ax,MathF.Max(b.Point.X,c.Point.X))));
        int y0 = Math.Max(0, (int)MathF.Ceiling(MathF.Min(ay,MathF.Min(b.Point.Y,c.Point.Y))));
        int y1 = Math.Min(stride - 1, (int)MathF.Floor(MathF.Max(ay,MathF.Max(b.Point.Y,c.Point.Y))));
        if (x0 > x1 || y0 > y1) return;
        float inv = 1 / area;
        for (int y = y0; y <= y1; ++y)
        {
            int i = y * stride + x0;
            for (int x = x0; x <= x1; ++x, ++i)
            {
                float u = (y - ay) * ac.X - (x - ax) * ac.Y;
                float v = (x - ax) * ab.Y - (y - ay) * ab.X;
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
    public unsafe Bitmap Finish(float opacity)
    {
        int size = Side;
        int n = aa * aa;
        int bias = n * 128;
        int alpha = (int)Math.Clamp(MathF.Round(256 * opacity), 0, 256);
        var bits = Image.LockBits(new(0,0,size,size), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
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

    public void Dispose() => output?.Dispose();
}
