using System.Drawing.Imaging;
using System.Security.Cryptography;
using static DoroCursor.WindowQA;

namespace DoroCursor;

internal static partial class HandTests
{
    // Hash only our own submitted pixels, never capture the real desktop.
    static unsafe string PixelsOf(Bitmap image)
    {
        var data=image.LockBits(new(Point.Empty,image.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        try {
            Check(data.Stride==image.Width*4,"Unexpected stride");
            return Convert.ToHexString(SHA256.HashData(new ReadOnlySpan<byte>((void*)data.Scan0,data.Stride*data.Height)));
        } finally { image.UnlockBits(data); }
    }

    internal static int Quality(string folder)=>InstanceTests.OnPrivateDesktop((_,_)=>{
        using var log=new StreamWriter(Path.Combine(folder,"pixels.csv"));
        log.WriteLine("group,index,petLocationAndPixels,tipLocationAndPixels");
        using var renderer=new Renderer{ParallelBody=true};
        using var window=new Target();
        using var pet=new DesktopLayer("Quality.Pet");
        using var tip=new DesktopLayer("Quality.Fruit");
        var session=new DesktopSession(new(renderer,window.Cursor,pet,tip),20);
        var prefs=new CursorPreferences();
        string body="",hand="";
        pet.Presented=(image,p)=>{
            Check(pet.MatchesUpload(image),"Body upload mismatch");
            body=$"{p.X}/{p.Y}/{image.Width}/{PixelsOf(image)}";
        };
        tip.Presented=(image,p)=>{
            Check(tip.MatchesUpload(image),"Cursor upload mismatch");
            hand=$"{p.X}/{p.Y}/{image.Width}/{PixelsOf(image)}";
        };
        for(int i=0;i<1728;i++){
            double t=i/144d;
            var point=t<3?new Point((int)(430-230*Math.Cos(Math.PI*t)),(int)(300+100*Math.Sin(Math.PI*t))):new Point(200,300);
            var shape=Shape(t<3?"Arrow":"Hand",point);
            session.Sample(shape,new(0,0,1280,800),t,false,false,false,false,prefs);
            Check(window.Armed&&tip.Visible,"Expected cursor");
            log.WriteLine($"desktop,{i},{(pet.Visible?body:"hidden")},{hand}");
        }
        Console.WriteLine($"DIB builds {pet.SurfaceBuilds} body / {tip.SurfaceBuilds} cursor");
        Check(pet.SurfaceBuilds is >0 and <200 && tip.SurfaceBuilds is >0 and <200,"Unexpected DIB churn");
        session.Stop();
        Check(!window.Armed&&!window.Changed,"Cursor lease");
        using var studio=new Renderer{Studio=true,Portrait=true,ParallelBody=true};
        using var canvas=new PetCanvas();
        using var bitmap=new Bitmap(350,410,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(bitmap)){
            for(int index=0;index<12;index++){
                var clip=new HandGallery(index);
                for(int j=0;j<16;j++){
                    g.Clear(Color.Transparent);
                    var sample=PreviewMotion.Hand(clip,clip.Duration*(j+.31)/16);
                    clip.Paint(g,studio,canvas,new(0,0,350,410),sample,(j-8)*.035f,shadow:true);
                    g.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
                    log.WriteLine($"studio{index},{j},{PixelsOf(bitmap)},");
                }
            }
        }
        using var w=new SettingsWindow(renderer,()=>true,new BetaSettings(_=>{}),WorkAreas[2]);
        w.LayoutScreen(WorkAreas[2],96);
        w.ShowActions(true);
        for(int index=0;index<36;index++){
            w.SelectAction(index);
            w.SeekPaused(w.CurrentDemo!.Duration*.586);
            using var picture=Capture(w);
            log.WriteLine($"settings,{index},{PixelsOf(picture)},");
        }
        using var before=Capture(w);
        w.Gallery.ReleaseImages();
        using var after=Capture(w);
        Check(PixelsOf(before)==PixelsOf(after),"Reopened gallery changed");
        Console.WriteLine("PASS 1728 desktop timestamps at 144 Hz, 192 rotating hand poses, 36 paused settings views");
    });
}
