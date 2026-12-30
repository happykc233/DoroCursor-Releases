using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using static DoroCursor.WindowQA;

namespace DoroCursor;

internal static partial class SceneTests
{
    static readonly (int height,int width)[] Sizes=[(48,16),(90,30),(180,64),(180,16),(48,64)];
    static void TestCamera(SettingsWindow w,Renderer desktop,string folder,TextWriter report)
    {
        using(var log=new StreamWriter(Path.Combine(folder,"gestures.csv")))
        {
            log.WriteLine("gesture,elapsed_seconds,yaw,velocity,auto");
            float Release(float interval,string gesture)
            {
                var camera=new SceneCamera();
                camera.Grab(0);
                for(int n=1;n<=4;n++)camera.Drag(.12f,interval*n);
                camera.Drop(interval*4+.01);
                float speed=camera.Velocity;
                for(int j=0;j<=15;j++)
                {
                    log.WriteLine($"{gesture},{j*.06f:F3},{camera.Yaw:F5},{camera.Velocity:F5},{camera.AutoRotating}");
                    float prior=camera.Velocity;
                    camera.Step(.06f,true);
                    Check(camera.Velocity<=prior,"Rotation accelerated after release");
                }
                Check(camera.Velocity==0,"Persistent inertia");
                return speed;
            }
            Check(Release(.013f,"fast")>Release(.083f,"slow"),"Missing speed-sensitive release");
            var camera=w.Showcase;
            camera.Restore();
            camera.Advance(4.91f,false,100);
            camera.Wheel(120);
            Check(!camera.AutoRotating&&camera.Yaw==0&&camera.Zoom>1,"Wheel failed to reset idle time");
            for(int i=0;i<=250;i++)
            {
                if(i>0)camera.Advance(.1f,false,100);
                log.WriteLine($"idle,{i/10f:F1},{camera.Yaw:F5},{camera.Velocity:F5},{camera.AutoRotating}");
                if(i<50)Check(camera.Yaw==0&&!camera.AutoRotating,"Early turntable");
                if(i>50)Check(camera.AutoRotating,"Idle turntable did not engage");
                Check(MathF.Abs(MathF.IEEERemainder(camera.Yaw-Math.Max(i-50,0)*MathF.Tau/200,MathF.Tau))<.002f,"Wrong turntable rate");
            }
            camera.Grab(1);
            camera.Advance(8,false,100);
            Check(!camera.AutoRotating,"Auto-rotation while holding");
            camera.Drop(9,true);
            camera.Restore();
        }
        report.WriteLine("Fast/slow drag, interrupted idle after 4.91s, turntable at 5s and 20s per revolution passed (production clock stepping)");
        var s=w.Showcase;
        var original=w.DisplayFrame;
        w.Commit(0,96);
        Check(w.DisplayFrame.Models.OrangeWidth==original.Models.OrangeWidth,"Unnecessary zoom-out");
        w.Commit(0,180);
        float before=w.DisplayFrame.Models.OrangeWidth;
        s.Advance(.05f,false,100);
        float half=w.DisplayFrame.Models.OrangeWidth;
        s.Advance(.65f,false,100);
        Check(before>half&&half>w.DisplayFrame.Models.OrangeWidth,"No progressive retreat at edge");
        w.Commit(SettingsField.Reset,1);_=w.DisplayFrame;s.Advance(1,false,100);
        Check(w.DisplayFrame.Models.OrangeWidth==original.Models.OrangeWidth,"Failed to restore distance");
        Sheet(w,2,2,Path.Combine(folder,"zoom.png"),i=>{
            s.Wheel(i==0?-12000:12000);
            float limit=i==0?.7f:2.25f;
            Check(s.Zoom==limit,"Zoom not bounded");
        });
        int nearWidth=w.DisplayFrame.Models.OrangeWidth;
        w.Commit(0,180);_=w.DisplayFrame;s.Advance(.7f,false,100);
        Check(w.DisplayFrame.Models.OrangeWidth==nearWidth,"Manual inspection overruled");
        w.Commit(SettingsField.Reset,1);
        s.Restore();
        s.Drag(.87f,11);
        s.Wheel(120);
        float previousZoom=s.Zoom;
        w.ToggleScale();
        s.Advance(.15f,false,100);
        Check(s.Fraction is >.48f and <.52f,"Actual size transition not gradual");
        s.Advance(.15f,false,100);
        Check(s.Actual&&s.Fraction==1&&s.Zoom==1&&s.Yaw==0,"Actual size did not settle");
        s.Advance(8,false,100);
        Check(s.Yaw==0&&!s.AutoRotating,"Actual size rotated automatically");
        s.Drag(.4f,12);
        Check(w.DisplayFrame.Angle!=0,"Actual size rotation unavailable");
        s.Restore();
        CompareNative(w,desktop,folder,report);
        w.Commit(SettingsField.Reset,1);
        w.ShowActions(true);
        w.ShowActions(false);
        Check(w.ActualSize&&s.Fraction==1&&s.Yaw==0,"Lost actual size on tab change");
        w.ToggleScale();
        s.Advance(.31f,false,100);
        Check(!w.ActualSize&&s.Fraction==0&&s.Yaw==.87f&&s.Zoom==previousZoom,"Lost previous enlarged angle or zoom");
        s.Restore();
        report.WriteLine("0.70x to 2.25x, deliberate close-up lock, automatic retreat and return, 0.30s actual-size transition and page round-trip passed");
    }

    static byte[] Alpha(Bitmap image)
    {
        var d=image.LockBits(new(Point.Empty,image.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        try
        {
            var pixels=new int[image.Width*image.Height];
            Marshal.Copy(d.Scan0,pixels,0,pixels.Length);
            return Array.ConvertAll(pixels,x=>(byte)(x>>>24));
        }
        finally {image.UnlockBits(d);}
    }
    static Rectangle Extent(Bitmap image)
    {
        int l=image.Width,r=-1,t=image.Height,b=-1;
        var alpha=Alpha(image);
        for(int i=0;i<alpha.Length;i++)if(alpha[i]>8)
        {
            int x=i%image.Width,y=i/image.Width;
            l=Math.Min(x,l);r=Math.Max(x,r);
            t=Math.Min(y,t);b=Math.Max(y,b);
        }
        return Rectangle.FromLTRB(l,t,r+1,b+1);
    }
    static void CompareNative(SettingsWindow w,Renderer desktop,string folder,TextWriter report)
    {
        using var studio=new Renderer{Studio=true,Portrait=true};
        using var table=new StreamWriter(Path.Combine(folder,"physical.csv"));
        table.WriteLine("simulated_dpi,work_area,pet_size,fruit_size,pet_desktop_w,pet_desktop_h,pet_preview_w,pet_preview_h,fruit_desktop_w,fruit_desktop_h,fruit_preview_w,fruit_preview_h,composite_alpha_differences");
        int checks=0;
        foreach(int dpi in new[]{96,120,144,192})
        foreach(var area in new[]{WorkAreas[0],WorkAreas[3]})
        {
            w.LayoutScreen(area,dpi);
            foreach(var (h,v) in Sizes)
            {
                w.Commit(0,h);w.Commit(1,v);
                var view=w.DisplayFrame;
                var f=view.Models;
                Check(view.Native&&view.Pitch==MathF.PI/4&&f.DoroHeight==h&&f.OrangeWidth==v,"Applied extra DPI scaling");
                // Use the production compositing path with only the models,
                // omitting the pedestal, shadow, reticle and background.
                var origin=new System.Numerics.Vector2(w.LeftPane.Width/2,w.SceneArea.Y+w.SceneArea.Height/2);
                var at=new System.Numerics.Vector2(210,210)-origin;
                Frame model=f with {Doro=f.Doro+at,Orange=f.Orange+at};
                using var a=new Bitmap(420,420);
                using var b=new Bitmap(420,420);
                using(var g=Graphics.FromImage(a))desktop.Paint(g,model);
                using(var g=Graphics.FromImage(b))SettingsWindow.PaintSceneMeshes(g,view with {Models=model},studio);
                int changes=Alpha(a).Zip(Alpha(b),(x,y)=>x!=y).Count(x=>x);
                var p=Extent(desktop.Doro(f));var q=Extent(studio.Doro(f));
                var r=Extent(desktop.Orange(f));var s=Extent(studio.Orange(f));
                table.WriteLine($"{dpi},{area.Width}x{area.Height},{h},{v},{p.Width},{p.Height},{q.Width},{q.Height},{r.Width},{r.Height},{s.Width},{s.Height},{changes}");
                Check(changes==0&&p==q&&r==s,"Physical silhouettes differ");
                if(dpi==96&&(h==90||h==180&&v==64))
                {
                    using var viewShot=Capture(w);
                    viewShot.Save(Path.Combine(folder,$"actual-{area.Width}-{h}.png"),ImageFormat.Png);
                }
                checks++;
            }
        }
        report.WriteLine($"{checks} simulated DPI and work-area combinations: unscaled production renderer composite alpha matched the desktop renderer at every pixel");
        w.LayoutScreen(WorkAreas[2],96);
    }
}
