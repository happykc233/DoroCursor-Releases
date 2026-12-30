using System.Diagnostics;
using System.Drawing.Imaging;
using System.Globalization;


using System.Text;
using static DoroCursor.WindowQA;

namespace DoroCursor;

// Run on an unshown form with a private, in-memory store. No operating system
// cursor replacement, actual input injection or interaction with a desktop pet.
internal static partial class SceneTests
{
    sealed class Memory : ISettingsStore
    {
        CursorPreferences value=new();
        public CursorPreferences Read()=>value;
        public void Write(CursorPreferences current,CursorPreferences previous)=>value=current;
    }

    internal static int Run(string folder)
    {
        Directory.CreateDirectory(folder);
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        using var report=new StreamWriter(Path.Combine(folder,"scene.txt")){AutoFlush=true};
        using var desktop=new Renderer();
        using var window=new SettingsWindow(desktop,()=>false,new Memory(),WorkAreas[2]);
        window.LayoutScreen(WorkAreas[2],96);
        Check(!window.SceneRunning&&!window.TimerRunning&&!window.Visible,"Unexpected hidden refresh");
        Check(window.CanOrbit(new Point(170,180))&&!window.CanOrbit(new Point(420,180))&&
            !window.CanOrbit(new Point(0,240))&&!window.CanOrbit(new Point(155,40))&&
            !window.CanOrbit(new Point(125,642)),"Unexpected drag surface");
        using(var view=Capture(window))view.Save(Path.Combine(folder,"studio.png"),ImageFormat.Png);
        Angles(window,folder,report);
        CompareLights(window,folder,report);
        Race(window,folder,report);
        TestCamera(window,desktop,folder,report);
        TestActions(window,folder,report);
        return 0;
    }

    static Bitmap Pane(SettingsWindow window)
    {
        var area=window.SceneArea;
        var image=new Bitmap(area.Width,area.Height);
        using var g=Graphics.FromImage(image);
        g.TranslateTransform(-area.X,-area.Y);
        window.PaintContents(g);
        return image;
    }
    static void Sheet(SettingsWindow w,int columns,int count,string file,Action<int> sample)
    {
        var a=w.SceneArea;
        using var image=new Bitmap(a.Width*columns,a.Height*((count+columns-1)/columns));
        using var g=Graphics.FromImage(image);
        for(int i=0;i<count;i++)
        {
            sample(i);
            using var pane=Pane(w);
            g.DrawImageUnscaled(pane,i%columns*a.Width,i/columns*a.Height);
        }
        image.Save(file,ImageFormat.Png);
    }

    static void Angles(SettingsWindow w,string folder,TextWriter report)
    {
        var initial=w.DisplayFrame;
        int[] degrees=[0,90,135,180,270,360];
        Sheet(w,3,degrees.Length,Path.Combine(folder,"orbit.png"),i=>{
            w.Showcase.Yaw=degrees[i]%360*MathF.PI/180;
            var f=w.DisplayFrame;
            report.WriteLine($"{degrees[i],3}deg Doro={f.Models.Doro} Orange={f.Models.Orange} fruitBehind={f.Behind}");
            Check(f.Models.Pose==initial.Models.Pose,"Camera changed pose");
            if(i==1)Check(f.Behind,"No rear occlusion");
            if(i==4)Check(!f.Behind,"No front occlusion");
        });
        Check(initial==w.DisplayFrame,"Full turn did not return to original frame");
    }

    static void CompareLights(SettingsWindow w,string folder,TextWriter report)
    {
        using var plain=new Renderer {Studio=true,UseStageLighting=false};
        using var lit=new Renderer {Studio=true};
        var a=w.SceneArea;
        using var image=new Bitmap(a.Width*2,a.Height);
        var baseFrame=w.DisplayFrame;
        using(var g=Graphics.FromImage(image))
        {
            g.Clear(SettingsArt.StageBase);
            g.TranslateTransform(0,-a.Top);
            SettingsWindow.PaintFigures(g,baseFrame,plain);
            g.TranslateTransform(a.Width,0);
            SettingsWindow.PaintFigures(g,baseFrame,lit);
        }
        image.Save(Path.Combine(folder,"key-rim.png"),ImageFormat.Png);
        using var sample=new Bitmap(a.Width,a.Height);
        using var paint=Graphics.FromImage(sample);
        paint.TranslateTransform(0,-a.Top);
        var elapsed=new[]{new List<double>(),new List<double>()};
        for(int i=-4;i<36;i++)
        {
            var frame=baseFrame with {Angle=i*MathF.Tau/36};
            for(int j=0;j<2;j++)
            {
                int k=(j+i)&1;
                paint.Clear(SettingsArt.StageBase);
                var tick=Stopwatch.GetTimestamp();
                SettingsWindow.PaintFigures(paint,frame,k==0?plain:lit);
                if(i>=0)elapsed[k].Add(Stopwatch.GetElapsedTime(tick).TotalMilliseconds);
            }
        }
        for(int i=0;i<2;i++)
        {
            elapsed[i].Sort();
            report.WriteLine($"{(i==0?"original":"studio")} 36 rotating poses at {baseFrame.Models.DoroHeight}/{baseFrame.Models.OrangeWidth} screen px: mean {elapsed[i].Average():F2} ms median {elapsed[i][18]:F2} ms p95 {elapsed[i][34]:F2} ms");
        }
    }

    static void Race(SettingsWindow w,string folder,TextWriter report)
    {
        var showcase=w.Showcase;
        int runs=0;
        using var log=new StreamWriter(Path.Combine(folder,"race.csv"));
        log.WriteLine("speed,time,pet_x,fruit_x,phase,bob");
        foreach(int speed in new[]{50,105,150})
        {
            w.Commit(3,75);
            showcase.Advance(.10f,true,75);
            w.Commit(3,speed);
            showcase.Advance(.5f,true,speed);
            Check(showcase.Trials==runs,"Started while adjusting");
            showcase.Advance(.22f,false,speed);
            Check(showcase.Trials==runs,"No debounce");
            for(int i=0;i<=90;i++)
            {
                showcase.Advance(1f/30,false,speed);
                var f=w.DisplayFrame.Models;
                log.WriteLine($"{speed},{i/30f:F3},{f.Doro.X:F2},{f.Orange.X:F2},{showcase.TrialTime:F3},{f.Pose.Bob:F4}");
                Check(f.Pose.Sleep.Act==SleepAct.Focus,"Idle scene entered a sleep cycle");
            }
            Check(showcase.Trials==++runs&&showcase.TrialTime<0,"Unexpected extra, missing or unfinished pursuit");
        }
        report.WriteLine("Delayed final-value pursuit passed for 0.50, 1.05 and 1.50 x");
        w.Commit(SettingsField.Reset,1);
    }
}
