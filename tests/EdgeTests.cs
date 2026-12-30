using System.Numerics;
using System.Globalization;
using System.Text;
namespace DoroCursor;

/// <summary>Check the live mesh, not only the predicted bounding rectangle. Replay without touching the system pointer.</summary>
internal static class EdgeTests
{
    public static int Run(string folder)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        using var renderer = new Renderer();
        var mesh = new Mesh("doro");
        var weights=Array.ConvertAll(mesh.Vertices,v=>new Joint(v.Point));
        Rectangle area=new(0,0,1920,1080);
        var table=new StringBuilder("height,width,x,y,direction,reach,outsidePx,gapPx\n");
        var summary=new StringBuilder();
        int count=0,outside=0;
        foreach(var (h,w) in new[]{(90,30),(180,16),(48,64),(48,16)})
        {
            int edgeHits=0,cornerHits=0;
            for (int edge=0;edge<4;edge++)
            foreach(float where in new[]{0f,.02f,.10f,.33f,.50f,.75f,.90f,.98f,1f})
            for(int k=0;k<8;k++)
            {
                Vector2 target = edge<2 ? new(1919*where,edge*1079):new((edge-2)*1919,1079*where);
                var from = Vector2.Clamp(target+500*new Vector2(MathF.Sin(k*MathF.Tau/8),MathF.Cos(k*MathF.Tau/8)),Vector2.Zero,new(1919,1079));
                var chase=new Chase();
                chase.Step(new(from,area,0,false),h,w);
                Frame f=default;
                for(int i=1;i<=165;i++) f=chase.Step(new(target,area,i/120d,false),h,w);
                var rig=new Skeleton(f.Pose);
                float over=0;
                for(int i=0;i<mesh.Vertices.Length;i++)
                {
                    rig.Skin(mesh.Vertices[i],weights[i],out var point,out _);
                    var p=f.Doro+(Camera.Project(point)-renderer.Center)*(h/renderer.FrontHeight);
                    over=MathF.Max(over,MathF.Max(MathF.Max(-p.X,-p.Y),MathF.Max(p.X-1919,p.Y-1079)));
                }
                count++;
                if(over>.001f) outside++;
                if(f.Orange!=target || Vector2.Distance(renderer.Mouth(f),Bite.Lips(f))>.001f)
                    throw new InvalidDataException("模型锚点和运动坐标不一致");
                table.AppendLine($"{h},{w},{target.X:F1},{target.Y:F1},{k*45},{Bite.Reaches(f)},{over:F4},{Vector2.Distance(Bite.Lips(f),target):F2}");
            }
            foreach(var x in new[]{0,960,1919})
            foreach(var y in new[]{0,540,1079})
            {
                if(x==960 && y==540) continue;
                var c=new Chase();
                c.Step(new(new(960,540),area,0,false),h,w);
                Frame f=default;
                for(int i=1;i<=180;i++) f=c.Step(new(new(x,y),area,i/120d,false),h,w);
                if(Bite.Reaches(f))
                {
                    var click=new Bite();
                    click.Step(new(f.Orange,area,2,true),f);
                    click.Step(new(f.Orange,area,2.1,false),f);
                    var close=click.Step(new(f.Orange,area,2.22,false),f);
                    Vector2 lips=renderer.Mouth(close)-f.Orange;
                    var sprite=renderer.Orange(close);
                    int i=sprite.Width/2+(int)MathF.Round(lips.X),j=sprite.Height/2+(int)MathF.Round(lips.Y);
                    if(i<0||i>=sprite.Width||j<0||j>=sprite.Height||sprite.GetPixel(i,j).A==0)
                        throw new InvalidDataException($"咬中时嘴与果肉没有接触 {h}/{w} {x},{y}");
                    if(x==960 || y==540) edgeHits++;
                    else cornerHits++;
                }
            }
            summary.AppendLine($"{h}/{w}: contact mid-edges={edgeHits}/4, exact corners={cornerHits}/4");
        }
        summary.AppendLine($"screen containment={count-outside}/{count}");
        File.WriteAllText(Path.Combine(folder,"edge.csv"),table.ToString());
        File.WriteAllText(Path.Combine(folder,"edge.txt"),summary.ToString());
        if(outside>0) throw new InvalidDataException("边缘身体被裁切");
        return 0;
    }
}
