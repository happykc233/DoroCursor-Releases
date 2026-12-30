using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
namespace DoroCursor;

// Sparse collision points are derived only from the embedded rounded mesh.
// No second texture, renderer or user files are needed to simulate a grip.
internal static class CollisionHull
{
    static readonly (Vertex vertex,Joint joint)[] points=Load();

    static (Vertex,Joint)[] Load()
    {
        using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("doro.bin")!;
        using var reader=new BinaryReader(stream);
        var vertices=new Vertex[reader.ReadInt32()];
        stream.Position=12;
        stream.ReadExactly(MemoryMarshal.AsBytes(vertices.AsSpan()));
        return vertices.Where((v,i)=>i%5==0).Select(v=>(v,new Joint(v.Point))).ToArray();
    }

    public static Vector2 Correction(Frame f,Rectangle bounds)
    {
        var rig=new Skeleton(f.Pose);
        var origin=Camera.Project(rig.OnHead(Skeleton.Lips));
        var min=new Vector2(float.MaxValue);
        var max=new Vector2(float.MinValue);
        foreach(ref readonly var sample in points.AsSpan())
        {
            rig.Skin(sample.vertex,sample.joint,out var point,out _);
            var projected=Camera.Project(point);
            min=Vector2.Min(min,projected);
            max=Vector2.Max(max,projected);
        }
        float scale=f.DoroHeight/.77625453f;
        var lips=Bite.Lips(f);
        var topLeft=lips+(min-origin)*scale;
        var bottomRight=lips+(max-origin)*scale;
        float pad=1+f.DoroHeight*.012f;
        return Vector2.Max(new Vector2(bounds.Left+pad,bounds.Top+pad)-topLeft,Vector2.Zero)
            +Vector2.Min(new Vector2(bounds.Right-1-pad,bounds.Bottom-1-pad)-bottomRight,Vector2.Zero);
    }
}
