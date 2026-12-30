using System.Drawing.Imaging;
using System.Globalization;
using System.Security.Cryptography;

namespace DoroCursor;

internal static class GallerySource
{
    // Studio camera in degrees. Keep the demo's 45-degree camera where
    // contact with the orange matters. Solo crops isolate the expression.
    static readonly (double Seconds,int Yaw,int Pitch,bool Pair)[] Shots=[
        (1.40,0,45,true), (1.60,15,26,false), (1.10,0,28,false), (.77,0,45,true),
        (.41,0,45,true), (1.78,0,45,true), (3.66,0,45,true), (1.13,0,45,true),
        (1.79,0,45,true), (1.73,-15,24,false), (2.09,0,45,false), (3.31,-15,32,false),
        (2.45,0,35,false), (2.66,-20,28,false), (3.40,12,22,false), (5.14,-15,34,false),
        (19.8,0,18,false), (1.6,-27,34,false), (2.21,0,45,true), (4.1,14,24,false),
        (2.6,0,28,false), (4.0,-20,22,false), (1.3,0,36,false), (90,37,20,false)
    ];

    static Bitmap Render(Renderer r,PetCanvas effects,Frame frame,bool both,float yaw,float pitch)
    {
        var image=new Bitmap(ActionDemo.Width,ActionDemo.Height,PixelFormat.Format32bppPArgb);
        using var g=Graphics.FromImage(image);
        r.SetView(yaw*MathF.PI/180,pitch*MathF.PI/180);
        Renderer.PaintAt(g,effects.Render(r,frame),frame.Doro);
        if(both)Renderer.PaintAt(g,r.Orange(frame),frame.Orange);
        return image;
    }

    static string Model(string resource)
    {
        using var stream=typeof(Gallery).Assembly.GetManifestResourceStream(resource)!;
        return Convert.ToHexString(SHA256.HashData(stream));
    }
    internal static void Generate(string folder)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        using var r=new Renderer {Studio=true};
        using var effects=new PetCanvas();
        using var atlas=new Bitmap(Gallery.Size.Width,Gallery.Size.Height,PixelFormat.Format32bppPArgb);
        using var g=Graphics.FromImage(atlas);
        using var log=new StreamWriter(new FileStream(Path.Combine(folder,"frames.csv"),FileMode.CreateNew,FileAccess.Write));
        log.WriteLine("group,item,clip,seconds,duration,x,y,width,height,camera_yaw,camera_pitch,pair,doro_sha256,orange_sha256");
        string models=Model("doro.bin")+","+Model("orange.bin");
        var demo=new ActionDemo();
        for(int i=0;i<Gallery.Count;i++)
        {
            demo.Restart(i);
            var (t,yaw,pitch,pair)=Shots[i];
            if(t<0 || t>=demo.Duration)throw new InvalidDataException("Missing frame "+i);
            using var image=Render(r,effects,demo.Sample(t),pair,yaw,pitch);
            g.DrawImageUnscaled(image,Gallery.Cell(i).Location);
            var crop=Gallery.Crop(image,new Rectangle(Point.Empty,image.Size));
            log.WriteLine($"{i/12+1},{i%12+1:00},{ActionDemo.Items[i].Name},{t:F3},{demo.Duration:F3},"+
                $"{crop.X},{crop.Y},{crop.Width},{crop.Height},{yaw},{pitch},{pair},{models}");
        }
        using var file=new FileStream(Path.Combine(folder,"Gallery.png"),FileMode.CreateNew,FileAccess.Write);
        atlas.Save(file,ImageFormat.Png);
    }
}
