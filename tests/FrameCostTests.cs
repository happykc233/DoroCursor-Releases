using System.Diagnostics;
using System.Drawing.Imaging;
using System.Numerics;

namespace DoroCursor;

// CPU/offscreen comparison. Does not sample or replace the system cursor,
// allocate a desktop layer, open a window or measure input-to-photon latency.
internal static class FrameCostTests
{
    const int Rate=120, Warm=16, Count=80, Epoch=1500;
    static readonly Vector2 Centre=new(640,360);
    static readonly Rectangle Bounds=new(0,0,1280,800);
    static readonly CursorPreferences Prefs=new(Height:90,Width:30,Opacity:70);
    static Vector2 Position(int i)=>Centre+new Vector2(
        MathF.Round(11*MathF.Sin(MathF.Tau*i/Count)),MathF.Round(6*MathF.Sin(2*MathF.Tau*i/Count)));
    static double Ms(long ticks)=>1000d*ticks/Stopwatch.Frequency;
    static double Percentile(double[] values,double rank)=>values.Order().ElementAt((int)Math.Ceiling(rank*values.Length)-1);

    public static int Run(string folder)
    {
        using var report=new StreamWriter(Path.Combine(folder,"frame-cost.txt")){AutoFlush=true};
        using var csv=new StreamWriter(Path.Combine(folder,"frame-cost.csv"));
        using var process=Process.GetCurrentProcess();
        using var renderer=new Renderer();
        using var canvas=new PetCanvas();
        using var surface=new Bitmap(480,420,PixelFormat.Format32bppPArgb);
        using var g=Graphics.FromImage(surface);
        void Say(string line){report.WriteLine(line);Console.WriteLine(line);}
        Say($"{Environment.OSVersion} | {System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture} | .NET {Environment.Version} | CPUs {Environment.ProcessorCount} | timer {Stopwatch.Frequency} Hz");
        Say($"Synthetic physical pixels, seed 20, 1280x800, H=90 width=30 opacity=70%, {Rate} Hz. Same {Warm} warm-up + {Count} timed samples per mode.");
        Say("Model = sample creation, tracking and timeline. Frame = model + actual GLB rendering and composition into a 480x420 bitmap. No wait, desktop, display or real input latency.");
        Say("Memory in MiB, before/after snapshots of this shared process with reused models and caches. Allocations count only managed bytes on this thread in timed frames.");
        csv.WriteLine("mode,tick120,timeSec,xPx,yPx,cue,modelMs,paintMs,frameMs,allocatedBytes");
        foreach(Cue mode in new[]{Cue.Orange,Cue.Search,Cue.Hold})
        {
            var track=new PointerTrack();
            var timeline=new HandTimeline(20);
            bool hand=mode!=Cue.Orange;
            var kind=hand?PointerKind.Hand:PointerKind.Arrow;
            var modelMs=new double[Count];
            var frameMs=new double[Count];
            var bytes=new long[Count];
            // Enter each state naturally before starting the identical timed trace.
            int lead=mode==Cue.Hold?1200:150;
            string Memory()
            {
                process.Refresh();
                return FormattableString.Invariant($"working {process.WorkingSet64/1048576d:F2}, private {process.PrivateMemorySize64/1048576d:F2}, managed {GC.GetTotalMemory(false)/1048576d:F2}");
            }
            string start="";
            for(int i=-Warm-lead;i<Count;i++)
            {
                if(i==0)start=Memory();
                var position=i< -Warm?Centre:Position(i);
                double time=(Epoch+i)/(double)Rate;
                long initial=GC.GetAllocatedBytesForCurrentThread();
                long a=Stopwatch.GetTimestamp();
                var pointer=track.Record(new(position,Bounds,time,false),kind,Prefs.Height,Prefs.Width);
                var frame=timeline.Step(pointer,Prefs);
                long b=Stopwatch.GetTimestamp();
                if(i< -Warm)continue;
                var scene=timeline.Scene;
                g.Clear(Color.Transparent);
                var offset=new Vector2(240,170)-Centre;
                if(hand){
                    var finger=renderer.DrawFinger(frame,pointer.Yaw,false);
                    var actor=canvas.Actor(renderer,scene!.Value);
                    Renderer.PaintAt(g,finger,renderer.Finger.Centre+offset);
                    Renderer.PaintAt(g,actor,frame.Doro+offset);
                }else{
                    Renderer.PaintAt(g,canvas.Render(renderer,Presentation.ForDisplay(frame)),frame.Doro+offset);
                    Renderer.PaintAt(g,renderer.Orange(frame),frame.Orange+offset);
                }
                g.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
                long c=Stopwatch.GetTimestamp();
                if(frame.Orange!=position || (scene?.Cue??Cue.Orange)!=mode)
                    throw new InvalidDataException($"10 {mode} stage or input mismatch at {i}: {scene?.Cue}");
                if(i<0)continue;
                bytes[i]=GC.GetAllocatedBytesForCurrentThread()-initial;
                modelMs[i]=Ms(b-a);
                frameMs[i]=Ms(c-a);
            }
            string end=Memory();
            Say(FormattableString.Invariant($"{mode} frame ms mean {frameMs.Average():F4} p50 {Percentile(frameMs,.50):F4} p95 {Percentile(frameMs,.95):F4} max {frameMs.Max():F4} | sample to model ms mean {modelMs.Average():F6} p95 {Percentile(modelMs,.95):F6} | allocation {bytes.Average():F1} B/frame"));
            Say($"{mode} before {start} | after {end}");
            for(int i=0;i<Count;i++){
                var p=Position(i);
                csv.WriteLine(FormattableString.Invariant($"{kind},{Epoch+i},{(Epoch+i)/(double)Rate:F6},{p.X},{p.Y},{mode},{modelMs[i]:F6},{frameMs[i]-modelMs[i]:F6},{frameMs[i]:F6},{bytes[i]}"));
            }
        }
        return 0;
    }
}
