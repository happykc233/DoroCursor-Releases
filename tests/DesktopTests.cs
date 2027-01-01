using System.Numerics;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace DoroCursor;

internal static class DesktopTests
{
    public static int Run(string folder)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        var report=new StringBuilder();
        var bounds=new Rectangle(0,0,1920,1080);
        static void Check(bool value,string message)
        {
            if(!value) throw new InvalidDataException(message);
        }
        var hints=new DesktopDragCursor();
        var normal=new DesktopCursor.Current {Flags=1,Handle=DesktopCursor.Arrow,Position=new(40,80)};
        var move=new DesktopCursor.Current {Flags=1,Handle=new nint(-42),Position=new(100,80)};
        var text=new DesktopCursor.Current {Flags=1,Handle=DesktopCursor.LoadCursor(0,32513),Position=new(130,80)};
        Check(!hints.UseOverlay(normal,true,0) && hints.UseOverlay(move,true,.1) &&
            hints.UseOverlay(move,false,.2) && hints.UseOverlay(move,false,.216) &&
            !hints.UseOverlay(move,false,.31), "Late drop glyph interrupted release");
        hints.Reset();
        hints.UseOverlay(normal,true,.40);
        hints.UseOverlay(move,true,.50);
        Check(!hints.UseOverlay(text,false,.51) && !hints.UseOverlay(move,false,.52),
            "I-beam must not use the drop overlay");
        report.AppendLine("Historical 2.1.3 control only: OLE late cursor up preserved for matching glyph, <=90 ms. I-beam wins.");
        foreach(bool early in new[]{false,true})
        {
            var motion=new Interaction();
            var p=new Vector2(260,540);
            motion.Step(new(p,bounds,0,false));
            motion.Step(new(p,bounds,.04,true));
            Frame held=default;
            for(int i=0;i<=19;i++) held=motion.Step(new(p+new Vector2(16,0),bounds,.06+i/120d,true));
            Check(motion.Attached,"No hold");
            var hidden=motion.Step(new(new(565,540),bounds,.24,true,false,false));
            Check(!motion.Attached && hidden.Squash==0,"Did not release when entering text");
            motion.Step(new(new(880,550),bounds,.45,!early,false,false));
            var target=new Vector2(1590,445);
            var back=motion.Step(new(target,bounds,.80,!early));
            Check(!motion.Attached && back.Squash==0 && back.Doro==held.Doro,$"Hold resumed instantly: early={early} hold={motion.Attached}, body={back.Doro}, old={held.Doro}");
            int caught=-1;
            var prev=back;
            for(int i=1;i<=210;i++)
            {
                var f=motion.Step(new(target,bounds,.8+i/120d,!early && i<156));
                if(caught<0 && motion.Attached) caught=i;
                if(caught<0) Check(Vector2.Distance(f.Doro,prev.Doro)<=16.01f,"Re-entry teleported");
                if(early) Check(f.Squash==0,"Hidden release caused a later bite");
                prev=f;
            }
            Check(early ? caught<0 : caught>50 && caught<156,"Did not follow re-entry rule");
            Check(!motion.Attached && !motion.Dragging && motion.Click.Hits+motion.Click.Misses==0,"Drag generated a click");
            report.AppendLine($"hiddenRelease={early}, hold on return=False, first body jump={Vector2.Distance(held.Doro,back.Doro):F2}px, recaptureFrame={caught}, extraClicks=0");
        }
        var guard=new Interaction();
        guard.Step(new(new(520,520),bounds,0,false));
        guard.Step(new(new(520,520),bounds,.01,true));
        guard.Step(new(new(540,520),bounds,.05,true));
        guard.Cancel(true);
        guard.Step(new(new(920,520),bounds,.5,true));
        guard.Step(new(new(900,520),bounds,.6,false));
        Check(!guard.Attached && !guard.Dragging && guard.Click.Hits+guard.Click.Misses==0,"Paused drag reappeared");
        report.AppendLine("Paused gesture cleared, no stale click.");

        using var renderer=new Renderer();
        Span<double> frames=stackalloc double[360];
        foreach(bool optimized in new[]{false,true})
        {
            var sim=new Interaction();
            int draws=0;
            Bitmap? last=null;
            Pose lastPose=default;
            double sum=0;
            for(int i=-12;i<frames.Length;i++)
            {
                float x=i<210 ? 800 : 800+MathF.Sin((i-210)/12f)*680;
                var st=Stopwatch.GetTimestamp();
                var f=sim.Step(new(new(x,520),bounds,(i+12)/60.0,false));
                f=optimized?Presentation.ForDisplay(f):f;
                var b=renderer.Doro(f);
                renderer.Orange(f);
                var ms=Stopwatch.GetElapsedTime(st).TotalMilliseconds;
                if(i<0) continue;
                if(last==null || f.Pose!=lastPose) draws++;
                last=b;
                lastPose=f.Pose;
                sum+=frames[i]=ms;
            }
            frames.Sort();
            report.AppendLine($"same 360 frames (210 idle, 150 chasing), optimized={optimized} draws={draws}, avg={sum/frames.Length:F3}ms p95={frames[341]:F3}ms WS={Environment.WorkingSet/1048576d:F2}MiB");
        }
        var loop=new Interaction();
        double max=0,longest=1;
        var start=Stopwatch.GetTimestamp();
        for(int i=0;i<60*60*120;i++)
        {
            var sample=new PointerSample(new(960+900*MathF.Sin(i*.014f),520+420*MathF.Cos(i*.006f)),bounds,i/120d,
                i%953<523,false,i%2107>45);
            var f=loop.Step(sample,90,30);
            if(f.Orange!=sample.Position || !float.IsFinite(f.Doro.X+f.Doro.Y+f.Squash+f.Pose.Yaw+f.Pose.Flip+f.Stretch+f.Axis)
                || f.Stretch is <.57f or >5.6001f)
                throw new InvalidDataException("Long-run drift or invalid position");
            max=Math.Max(max,f.Squash);
            longest=Math.Max(longest,f.Stretch);
        }
        report.AppendLine($"432000 state updates (=60 min simulated, no desktop input) in {Stopwatch.GetElapsedTime(start).TotalSeconds:F3}s, max click compression={max:F4}, max drag stretch={longest:F4}x, no nonfinite poses or drift.");
        File.WriteAllText(Path.Combine(folder,"desktop-tests.txt"),report.ToString());
        return 0;
    }

}
