using System.Numerics;
using static DoroCursor.WindowQA;
namespace DoroCursor;
internal sealed partial class Renderer
{
    internal Vector4 SampleEnvelope(Frame frame)
    {
        var rig=new Skeleton(frame.Pose);
        var lo=new Vector2(float.PositiveInfinity);
        var hi=-lo;
        void Include(Vector2 v)
        {
            lo=Vector2.Min(lo,v);hi=Vector2.Max(hi,v);
        }
        for(int i=0;i<pet.Vertices.Length;i+=117)
        {
            rig.Skin(pet.Vertices[i],weights[i],out var p,out _);
            Include(frame.Doro+(Camera.Project(Vector3.Transform(p,bodyRaster.View))-Center)*frame.DoroHeight/FrontHeight);
        }
        int size=frame.OrangeWidth;
        bool extended=frame.Stretch!=1||frame.GripAge>=0;
        var origin=(fruit.Min+fruit.Max)*.5f;
        Vector2 axis=new(MathF.Cos(frame.Axis),MathF.Sin(frame.Axis));
        float shift=PendulumRig.Hotspot(frame.Stretch,size)*fruitWidth/size;
        for(int i=0;i<fruit.Vertices.Length;i+=59)
        {
            var p=fruit.Vertices[i].Point;var n=fruit.Vertices[i].Normal;
            if(extended)Pull(ref p,ref n,origin,axis,frame.Stretch,false,frame.Bend,shift);
            Include(frame.Orange+(Camera.Project(Vector3.Transform(p,fruitRaster.View))-origin)*size/fruitWidth);
        }
        return new(lo.X,lo.Y,hi.X,hi.Y);
    }
}
internal static partial class SceneTests
{
    static void OrbitRange(SettingsWindow w,string folder,TextWriter report)
    {
        using var r=new Renderer{Studio=true};
        w.ShowActions(true);
        w.LayoutScreen(WorkAreas[0],96);
        using var file=new StreamWriter(Path.Combine(folder,"clearance.csv")){AutoFlush=true};
        file.WriteLine("item,angles,min_left_px,min_top_px,min_right_px,min_bottom_px");
        int observations=0;
        for(int i=0;i<24;i++)
        {
            w.SelectAction(i);
            var demo=new ActionDemo(i);
            Vector4 clearance=new(900);
            string where="";
            for(int a=-12;a<=12;a++)
            {
                float yaw=a*MathF.Tau/24;
                w.ActionCamera.Yaw=yaw;
                var c=w.Composition(ActionGuide.For(i),1);
                var area=w.SceneArea;
                Vector4 min=new(900);
                for(double time=0;time<demo.Duration;time+=i==23?.25:i<12?.04:.1)
                {
                    observations++;
                    var source=demo.Sample(time);
                    var s=ActionView.Project(r,source,yaw);
                    var b=r.SampleEnvelope(s.Models);
                    var m=new Vector4(b.X*c.Scale+c.X,b.Y*c.Scale+c.Y-area.Y,area.Right-c.X-b.Z*c.Scale,area.Bottom-c.Y-b.W*c.Scale);
                    if(m.X<0||m.Y<0||m.Z<0||m.W<0)where=$"at {yaw} t={time:F2} in {m}";
                    min=Vector4.Min(min,m);
                }
                clearance=Vector4.Min(clearance,min);
            }
            file.WriteLine($"{i+1},25,{clearance.X:F2},{clearance.Y:F2},{clearance.Z:F2},{clearance.W:F2}");
            Check(where.Length==0,$"Edge reached on clip {i+1} {where}");
        }
        report.WriteLine($"{observations} projected poses from 24 clips at 25 angles each. Sparse mesh points clear of the 800x560 stage edges.");
    }
}

