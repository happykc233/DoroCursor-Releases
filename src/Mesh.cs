using System.Drawing.Imaging;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;

namespace DoroCursor;

[StructLayout(LayoutKind.Sequential)]
internal struct Vertex
{
    public Vector3 Point, Normal;
    public Vector2 UV;
}

/// <summary>Single primitive in glTF coordinates. A copy of the photographic colour atlas travels in the same resource.</summary>
internal sealed class Mesh
{
    public readonly Vertex[] Vertices;
    public readonly int[] Indices;
    public readonly int[] Colors;
    public readonly int Width, Height;
    public readonly Vector2 Min, Max;

    public Mesh(string name)
    {
        using Stream input = Assembly.GetExecutingAssembly().GetManifestResourceStream(name + ".bin")
            ?? throw new InvalidDataException("模型资源格式有误");
        using var reader = new BinaryReader(input);
        int count = reader.ReadInt32(), indices = reader.ReadInt32(), texture = reader.ReadInt32();
        if (count is < 3 or > 2_500_000 || indices is < 3 or > 12_000_000 || indices % 3 != 0 ||
            texture < 1 || 12L + count * 32 + 4 * indices + texture != input.Length)
            throw new InvalidDataException("模型资源格式有误");
        Vertices = new Vertex[count];
        Indices = new int[indices];
        input.ReadExactly(MemoryMarshal.AsBytes(Vertices.AsSpan()));
        input.ReadExactly(MemoryMarshal.AsBytes(Indices.AsSpan()));
        if(Indices.Any(i=>(uint)i>=(uint)count)) throw new InvalidDataException("模型资源格式有误");
        using var file = new MemoryStream(reader.ReadBytes(texture), writable: false);
        using var map = new Bitmap(file);
        Width = map.Width;
        Height = map.Height;
        if(Width<2 || Height<2) throw new InvalidDataException("模型资源格式有误");
        var data = map.LockBits(new(0, 0, Width, Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        Colors = new int[Width * Height];
        for (int row = 0; row < Height; row++)
            Marshal.Copy(data.Scan0 + row * data.Stride, Colors, row * Width, Width);
        map.UnlockBits(data);

        Vector2 min = new(float.MaxValue), max = new(float.MinValue);
        foreach (ref Vertex v in Vertices.AsSpan())
        {
            v.UV = Vector2.Clamp(v.UV * new Vector2(Width, Height) - new Vector2(.5f),
                Vector2.Zero, new Vector2(Width - 1.001f, Height - 1.001f));
            Vector2 projected = Camera.Project(v.Point);
            min = Vector2.Min(min, projected);
            max = Vector2.Max(max, projected);
        }
        Min = min;
        Max = max;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static int Mix(int a, int b, int t)
    {
        const uint mask = 0xff00ff;
        uint s = (uint)t, r = 256 - s;
        uint rb = (((uint)a & mask) * r + ((uint)b & mask) * s) >> 8 & mask;
        uint g = (((uint)a & 0xff00) * r + ((uint)b & 0xff00) * s) >> 8 & 0xff00;
        return (int)(rb | g);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int Sample(float u, float v)
    {
        int x = (int)u, y = (int)v, i = x + y * Width;
        int t = (int)((u - x) * 256);
        return Mix(Mix(Colors[i], Colors[i + 1], t),
                   Mix(Colors[i + Width], Colors[i + Width + 1], t),
                   (int)((v - y) * 256));
    }
}
