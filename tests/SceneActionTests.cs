using System.Numerics;
using System.Drawing.Imaging;
using static DoroCursor.WindowQA;

namespace DoroCursor;

internal static partial class SceneTests
{
    static void TestActions(SettingsWindow w,string folder,TextWriter report)
    {
        using var stage=new Renderer {Studio=true};
        w.ShowActions(true);
        w.SelectAction(23);
        w.SeekPaused(37);
        var camera=w.ActionCamera;
        camera.Drag(.84f,0);camera.Wheel(120);
        float zoom=camera.Zoom;
        camera.Step(11,false);
        Check(!w.Playing&&w.PlaybackSeconds==37&&camera.Yaw==.84f&&camera.Zoom==zoom,"Paused inspection changed");
        w.ShowActions(false);w.ShowActions(true);
        Check(!w.Playing&&w.PlaybackSeconds==37&&camera.Yaw==.84f&&camera.Zoom==zoom,"Paused return jumped");
        w.TogglePlayback();
        Check(w.Playing&&w.PlaybackSeconds==37&&!w.TimerRunning,"Hidden resume");
        w.Replay();
        Check(w.Playing&&w.PlaybackSeconds==0&&camera.Yaw==.84f&&camera.Zoom==zoom,"Replay changed camera");
        w.SelectAction(23);
        Check(camera.Yaw==.84f&&camera.Zoom==zoom,"Same item reset camera");
        foreach(int index in new[]{6,12,22})
        {
            camera.Select(index,true);camera.Step(.06f,false);
        }
        var stop=camera.Guide;
        camera.Drag(.15f,.9);
        var pose=camera.Yaw;
        camera.Step(9,false);
        Check(camera.Guide==stop&&camera.Yaw==pose,"Interruption lost pan or angle");
        camera.Select(22,true);camera.Step(.31f,false);
        Check(camera.Guide==ActionGuide.For(22)&&camera.Yaw==0&&camera.Zoom==1,"Did not settle on last selection");
        report.WriteLine("Pause at 37s, hidden resume, same-item replay, manual hold, interrupted and completed fast selection passed");
        var longClip=new ActionDemo(23);
        Check(longClip.Sample(37).Pose.Sleep.Time==37&&longClip.Sample(90).Pose.Sleep.Act==SleepAct.Asleep&&
            longClip.Duration>=90.5,"Full sleep no longer at normal speed");
        var taps=new ActionDemo(21);
        var counts=Enumerable.Range(0,220).Select(t=>taps.Sample(t/60d).Pose.Sleep.Tap).Where(n=>n>0).Distinct();
        Check(counts.SequenceEqual([1,2,3,4]),"Missing tap sequence");
        report.WriteLine($"Sleep clip {longClip.Duration:F2}s including real-time 90s + ending; tapping 1-4 before grumpy wake passed");
        w.LayoutScreen(WorkAreas[0],96);
        foreach(var (index,moment) in new[]{(3,.64),(5,1.15),(6,1.87),(12,2.45),(22,1.20)})
        {
            w.SelectAction(index);
            w.SeekPaused(moment);
            Sheet(w,3,6,Path.Combine(folder,$"view-{index+1:00}.png"),j=>camera.Yaw=j*MathF.Tau/6);
        }
        w.LayoutScreen(WorkAreas[2],96);
        camera.Restore();
        foreach(var (index,moment) in new[]{(3,.64),(12,2.45)})
        {
            w.SelectAction(index);w.SeekPaused(moment);
            using var snapshot=Capture(w);
            snapshot.Save(Path.Combine(folder,$"stage-{index+1:00}.png"),ImageFormat.Png);
        }
        Framing(w,stage,folder,report);
        OrbitRange(w,folder,report);
    }
    static void Framing(SettingsWindow w,Renderer renderer,string folder,TextWriter report)
    {
        using var rows=new StreamWriter(Path.Combine(folder,"views.csv")){AutoFlush=true};
        rows.WriteLine("item,duration,observations,gripping,tip_error,min_left,min_top,min_right,min_bottom");
        float maxError=0;
        int samples=0;
        var hit=new ActionDemo(3).Sample(.64);
        Check(hit.Squash>0&&hit.HeartAge is >=0 and <.65f,"Expected actual contact and active hearts");
        float shallowest=float.MaxValue;
        for(int i=0;i<24;i++)
        {
            var view=ActionView.Project(renderer,hit,i*MathF.Tau/24);
            var delta=view.Models.Orange-view.Lips;
            float overlap=Bite.Radius(hit,Vector2.Normalize(delta),hit.Squash)-delta.Length();
            shallowest=Math.Min(shallowest,overlap);
            Check(overlap>0,"Lost contact during heart burst");
        }
        report.WriteLine($"Heart at 0.64s: squeeze {hit.Squash:F3}, minimum lip overlap at 24 angles {shallowest:F2}px");
        for(int index=0;index<24;index++)
        {
            var demo=new ActionDemo(index);
            var guide=ActionGuide.For(index);
            var margin=new Vector4(float.PositiveInfinity);
            int frames=0,holds=0;
            float error=0;
            for(int tick=0;tick/120d<demo.Duration;tick++)
            {
                var source=demo.Sample(tick/120d);
                if(source.GripAge>=0)
                {
                    foreach(float angle in new[]{0f,MathF.PI*.5f,MathF.PI,MathF.PI*1.5f})
                    {
                        var view=ActionView.Project(renderer,source,angle);
                        var f=view.Models;
                        var axis=new Vector2(MathF.Cos(f.Axis),MathF.Sin(f.Axis));
                        float length=f.OrangeWidth*Math.Max(.16f,.5f*f.Stretch-.088f)+PendulumRig.Hotspot(f.Stretch,f.OrangeWidth);
                        var tip=f.Orange-axis*length;
                        error=Math.Max(error,Vector2.Distance(tip,view.Lips));
                        Check(f.CenterDot&&f.Stretch==source.Stretch&&f.Pose==source.Pose,"Changed grip geometry");
                        holds++;
                    }
                }
                if(tick%(index==23?30:10)!=0)continue;
                frames++;
                var original=ActionView.Project(renderer,source,0);
                Check(original.Models==source&&original.Symbols==source,"Changed recommended animation");
                var b=renderer.Doro(source);var r=renderer.Orange(source);
                var body=Extent(b);
                var fruit=Extent(r);
                body.Offset((int)MathF.Round(source.Doro.X)-b.Width/2,(int)MathF.Round(source.Doro.Y)-b.Height/2);
                fruit.Offset((int)MathF.Round(source.Orange.X)-r.Width/2,(int)MathF.Round(source.Orange.Y)-r.Height/2);
                var occupied=Rectangle.Union(body,fruit);
                margin=Vector4.Min(margin,new(occupied.Left-guide.Left,occupied.Top-guide.Top,guide.Right-occupied.Right,guide.Bottom-occupied.Bottom));
            }
            rows.WriteLine($"{index+1},{demo.Duration:F3},{frames},{holds},{error:F4},{margin.X},{margin.Y},{margin.Z},{margin.W}");
            Check(margin.X>=0&&margin.Y>=0&&margin.Z>=0&&margin.W>=0,"Recommended framing "+index);
            Check(error<.02f,"Detached fruit tip "+index);
            maxError=Math.Max(maxError,error);
            samples+=holds;
        }
        report.WriteLine($"Grip checks {samples} including the sides and rear: max distance {maxError:F4} px");
    }
}
