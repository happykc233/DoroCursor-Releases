using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.InteropServices;
using static DoroCursor.WindowQA;

namespace DoroCursor;

internal static class PanelSpriteTests
{
    [DllImport("user32.dll")]
    static extern bool DrawIconEx(nint dc,int x,int y,nint icon,int width,int height,uint step,nint brush,int flags);

    // Inspect a private HCURSOR and paint it into memory only. No cursor installation.
    internal static int Run(string folder)=>InstanceTests.OnPrivateDesktop((_,_)=>
    {
        using var renderer=new Renderer();
        using var sprite=new PanelSprite();
        using var log=new StreamWriter(Path.Combine(folder,"panel-sprite.csv")){AutoFlush=true};
        log.WriteLine("case,height,width,deltaX,deltaY,limit,side,nativeWidth,nativeHeight,hotX,hotY,tipAlpha,nativeTipRed,nativeOrangePixels,nativePinkPixels,margin");
        Bitmap? first=null;
        void Inspect(string label,Frame f,Bitmap? hand=null,Shot? shot=null)
        {
            var image=sprite.Draw(renderer,f,shot,hand);
            first??=image;
            int side=image.Width,r=side/2;
            Check(ReferenceEquals(image,first) && side==image.Height && side==128 && r==64 &&
                image.PixelFormat==PixelFormat.Format32bppPArgb,label+" bounded reusable surface");
            using var blank=new PanelSprite();
            var fresh=blank.Draw(renderer,f,shot,hand);
            image.Save(Path.Combine(folder,"panel-"+label+".png"),ImageFormat.Png);
            if(label=="hand-16")PanelPixelTests.Compare(folder,image);
            nint cursor=PanelCursor.Make(image);
            try
            {
                Check(DesktopCursor.GetIconInfo(cursor,out var info),label+" read cursor");
                try
                {
                    Check(info.Icon==0 && info.Color!=0 && info.Mask!=0,label+" cursor planes");
                    using var color=Image.FromHbitmap(info.Color);
                    using var native=new Bitmap(side,side,PixelFormat.Format24bppRgb);
                    using(var g=Graphics.FromImage(native))
                    {
                        g.Clear(Color.Black);
                        nint dc=g.GetHdc();
                        try { Check(DrawIconEx(dc,r-info.HotX,r-info.HotY,cursor,0,0,0,0,3),label+" native draw"); }
                        finally { g.ReleaseHdc(dc); }
                    }
                    int orange=0,pink=0,margin=r;
                    for(int y=0;y<side;y++)
                    for(int x=0;x<side;x++)
                    {
                        var c=native.GetPixel(x,y);
                        Check(image.GetPixel(x,y)==fresh.GetPixel(x,y),"Previous frame leaked");
                        if(c.R>c.G+20 && c.G>c.B+10)orange++;
                        if(c.R>c.G+15 && c.B>c.G+6)pink++;
                        if(c.R>8 || c.G>8 || c.B>8)margin=Math.Min(margin,Math.Min(Math.Min(x,y),side-1-Math.Max(x,y)));
                    }
                    int alpha=image.GetPixel(r,r).A,red=native.GetPixel(r,r).R;
                    var delta=f.Doro-f.Orange;
                    log.WriteLine(FormattableString.Invariant($"{label},{f.DoroHeight},{f.OrangeWidth},{delta.X:F2},{delta.Y:F2},128,{side},{color.Width},{color.Height},{info.HotX},{info.HotY},{alpha},{red},{orange},{pink},{margin}"));
                    Check(color.Width==side && color.Height==side && info.HotX==r && info.HotY==r,label+" native hotspot");
                    Check(alpha>0 && red>0 && orange>12 && pink>20 && margin>0,label+" clipped or invisible");
                }
                finally
                {
                    if(info.Mask!=0)DesktopCursor.DeleteObject(info.Mask);
                    if(info.Color!=0)DesktopCursor.DeleteObject(info.Color);
                }
            }
            finally { DesktopCursor.DestroyIcon(cursor); }
        }

        Vector2 tip=new(-480,320);
        foreach(var (h,w) in new[]{(48,16),(90,30),(180,64)})
        {
            var frame=new Frame(tip+new Vector2(-h*.89f,h*.12f),tip,new Pose(Yaw:1.14f),h,w);
            Inspect("orange-"+w,frame);
            Inspect("hand-"+w,frame,renderer.DrawFinger(frame,.35f,false));

            var prefs=new CursorPreferences(Height:h,Width:w);
            var track=new PointerTrack();
            var timeline=new HandTimeline(20);
            Rectangle bounds=new(-1200,-100,1440,1000);
            for(int i=0;i<1280;i++)
            {
                var sample=track.Record(new(tip,bounds,i/120d,false),PointerKind.Hand,h,w);
                timeline.Step(sample,prefs);
                if(timeline.Scene is {Cue:Cue.Hold,Elapsed:>.85f})break;
            }
            var s=timeline.Scene??throw new InvalidDataException("No hand scene");
            Check(s.Cue==Cue.Hold && s.Hanging>=.999f,"Grip setup");
            Inspect("grip-"+w,s.Model,renderer.DrawFinger(s.Model,s.FingerYaw,false),s);
        }
        var far=new Frame(tip+new Vector2(16000,-9000),tip,default,180,16);
        Inspect("far-orange",far);
        far=far with {Doro=tip+new Vector2(-3000,12000)};
        Inspect("far-hand",far,renderer.DrawFinger(far,MathF.PI,true));
    });
}
