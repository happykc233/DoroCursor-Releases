using System.Diagnostics;
using System.Drawing.Imaging;
using System.Numerics;
using static DoroCursor.WindowQA;
namespace DoroCursor;

internal static class CadenceTests
{
    public static int CheckRates(string folder)=>InstanceTests.OnPrivateDesktop((_,_)=>{
        using var report=new StreamWriter(Path.Combine(folder,"refresh.txt")){AutoFlush=true};
        Check(FrameRates.Frequency(60000,1001,59) is >59.93 and <59.95 &&
            FrameRates.Frequency(0,0,144)==144 && FrameRates.Frequency(1,1,1)==60,"Invalid display fallback");
        foreach(var screen in Screen.AllScreens){
            double hz=FrameRates.Display(screen.DeviceName);
            Check(hz is >=10 and <=1000,"Display rate out of range");
            Check(FrameRates.Target(0,screen.DeviceName)==hz && FrameRates.Target(-1,screen.DeviceName)==hz,"Auto and invalid rate");
            foreach(var cap in FrameRates.Options.Skip(1))
                Check(FrameRates.Target(cap,screen.DeviceName)==cap,"Manual selection");
            report.WriteLine($"{screen.DeviceName} {screen.Bounds.Width}x{screen.Bounds.Height} {hz:F4} Hz");
        }
        for(int i=0;i<36;i++){
            var demo=new ActionDemo(i);
            Check(demo.Preview(0)==demo.Sample(0),"Initial pose "+i);
            for(int j=0;j<100;j++){
                double t=demo.Duration*j/100;
                var f=demo.Hand is HandGallery h?PreviewMotion.Hand(h,t).Model:demo.Preview(t);
                Check(float.IsFinite(f.Doro.X+f.Doro.Y+f.Pose.Yaw),"Invalid subframe");
            }
        }
        var clip=new HandGallery(0);
        int between=0;
        for(int k=0;k<clip.Frames.Count-1;k++){
            var x=clip.Frames[k];var y=clip.Frames[k+1];
            var z=PreviewMotion.Hand(clip,(k+.5)/HandGallery.Rate);
            if(x.Pointer.Kind!=y.Pointer.Kind)Check(z==x,"Early cursor transition in preview");
            if(z.Model!=x.Model && z.Model!=y.Model)between++;
        }
        Check(between>300,"Missing intermediate poses");
        report.WriteLine($"PASS 36 actions, interpolated {between} half ticks, no early hand change");
        using(var normal=new Renderer{Studio=true,Portrait=true})
        using(var fast=new Renderer{Studio=true,Portrait=true,ParallelBody=true})
        using(var one=new PetCanvas())
        using(var two=new PetCanvas()){
            byte[] Paint(Renderer r,PetCanvas c,HandGallery h,double t){
                using var bitmap=new Bitmap(350,410,PixelFormat.Format32bppPArgb);
                using(var g=Graphics.FromImage(bitmap))
                    h.Paint(g,r,c,new(0,0,350,410),PreviewMotion.Hand(h,t),shadow:true);
                using var data=new MemoryStream();
                bitmap.Save(data,ImageFormat.Png);
                return data.ToArray();
            }
            foreach(var h in new[]{clip,new HandGallery(4)})
                for(int i=0;i<12;i++){
                    double t=h.Duration*(i+.33)/12;
                    Check(Paint(normal,one,h,t).AsSpan().SequenceEqual(Paint(fast,two,h,t)),"Gallery image mismatch");
                }
            report.WriteLine($"PASS 24 identical gallery frames, parallel enabled {fast.ParallelBody}");
        }
        using(var normal=new Renderer())
        using(var fast=new Renderer{ParallelBody=true})
        using(var one=new PetCanvas())
        using(var two=new PetCanvas()){
            byte[] Body(Renderer r,PetCanvas c,HandGalleryFrame f){
                if(f.Pointer.Kind==PointerKind.Hand)r.DrawFinger(f.Model,f.Pointer.Yaw,false);
                var body=f.Scene is Shot s?c.Actor(r,s):c.Render(r,Presentation.ForDisplay(f.Model));
                using var data=new MemoryStream();
                body.Save(data,ImageFormat.Png);
                return data.ToArray();
            }
            for(int i=0;i<32;i++){
                var f=clip.Frames[i*clip.Frames.Count/32];
                Check(Body(normal,one,f).AsSpan().SequenceEqual(Body(fast,two,f)),"Desktop image mismatch");
            }
            report.WriteLine($"PASS 32 identical desktop poses, parallel enabled {fast.ParallelBody}");
        }
        var budget=new DrawBudget();
        Check(!budget.UseWorkers(144,new(),false,0),"Default worker policy");
        budget.Observe(144,0,.006,false);
        budget.Observe(144,.007,.013,false);
        Check(budget.UseWorkers(144,new(),false,.015) && !budget.UseWorkers(144,new(),false,3) &&
            budget.UseWorkers(144,new(),true,3) && budget.UseWorkers(144,new(130),false,3) &&
            budget.UseWorkers(165,new(),false,3) && !budget.UseWorkers(60,new(),true,3),"Adaptive worker policy");
        report.WriteLine("PASS adaptive workers for high load, high rates, larger pets, exhibition and recovery");
        using var pulse=new FramePulse();
        int count=0,rate=30;
        pulse.Target=()=>rate;
        pulse.Tick+=()=>{if(++count==3)rate=144;if(count==14)pulse.Stop();};
        pulse.Start();
        var clock=Stopwatch.StartNew();
        while(pulse.Enabled && clock.ElapsedMilliseconds<2000){Application.DoEvents();Thread.Sleep(1);}
        Check(!pulse.Enabled && count==14,"Pulse startup or rate change failed");
        Thread.Sleep(30);Application.DoEvents();
        Check(count==14,"Late frame after stop");
        report.WriteLine($"PASS 30 -> 144, stop and drain, high precision {pulse.Precise}");
    });

    // Compare the previous timer and the live scheduler on one private UI
    // thread. Use the same input functions of elapsed time, models and surface.
    public static int Run(string folder)=>InstanceTests.OnPrivateDesktop((_,_)=>{
        GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
        using var report=new StreamWriter(Path.Combine(folder,"cadence.csv")){AutoFlush=true};
        using var detail=new StreamWriter(Path.Combine(folder,"samples.csv"));
        using var process=Process.GetCurrentProcess();
        using var renderer=new Renderer();
        using var studio=new Renderer{Studio=true,Portrait=true};
        using var canvas=new PetCanvas();
        using var surface=new Bitmap(480,420,PixelFormat.Format32bppPArgb);
        using var g=Graphics.FromImage(surface);
        string display=Screen.AllScreens[0].DeviceName;
        using var notes=new StreamWriter(Path.Combine(folder,"method.txt"));
        notes.WriteLine($"CPU logical processors {Environment.ProcessorCount}; {display} {FrameRates.Display(display):F4} Hz.");
        notes.WriteLine("Synthetic input; model and offscreen draw only. 1280x800, 90/30 px, seed 20. Gallery #1, 350x410. CPU = process seconds / elapsed / logical processors. Working set snapshot includes reused caches.");
        notes.WriteLine("Legacy: WinForms Timer 12ms desktop/25ms gallery. Auto: display cadence. Serial: auto without parallel drawing. Other settings: FPS targets. 10 warmups, same wall-time inputs per case. Timestamps measured at draw completion.");
        report.WriteLine("mode,setting,hz,precise,frames,seconds,fps,medianMs,p95Ms,worstMs,over25Ms,drawMeanMs,cpuPercent,workingMiB,privateMiB");
        detail.WriteLine("mode,setting,frame,seconds,gapMs,drawMs");
        var clip=new HandGallery(0);
        foreach(string mode in new[]{"orange","search","hold","gallery"})
        foreach(int cap in new[]{-1,60,-2,0,120,240})
        {
            bool gallery=mode=="gallery",hand=mode!="orange";
            bool legacy=cap==-1;
            var setting=legacy?"old":cap==-2?"serial":cap==0?"auto":cap.ToString();
            double target=legacy?1000d/(gallery?25:12):FrameRates.Target(cap,display);
            var budget=new DrawBudget();
            studio.ParallelBody=cap>=0 && target>60;
            var track=new PointerTrack();
            var timeline=new HandTimeline(20);
            var prefs=new CursorPreferences(90,30,70);
            var bounds=new Rectangle(0,0,1280,800);
            var centre=new Vector2(640,360);
            var kind=hand?PointerKind.Hand:PointerKind.Arrow;
            int lead=mode=="hold"?1200:150;
            if(!gallery)for(int i=-lead;i<0;i++)
                timeline.Step(track.Record(new(centre,bounds,(1500+i)/120d,false),kind,90,30),prefs);
            using var old=new System.Windows.Forms.Timer{Interval=gallery?25:12};
            using var pulse=new FramePulse{Target=()=>FrameRates.Target(cap,display)};
            using var stop=new System.Windows.Forms.Timer{Interval=18000};
            using var context=new ApplicationContext();
            var watch=new Stopwatch();
            var times=new List<double>(600);
            var costs=new List<double>(600);
            TimeSpan cpuStart=default,cpuEnd=default;
            double last=0,origin=0;
            int warm=10;
            Exception? error=null;
            void Finish(){old.Stop();pulse.Stop();stop.Stop();context.ExitThread();}
            void Draw()
            {
                try{
                    double a=watch.Elapsed.TotalSeconds;
                    double t=warm>0?(10-warm)/120d:a-origin;
                    g.Clear(Color.Transparent);
                    if(gallery)
                    {
                        var frame=legacy?clip.Sample(t):PreviewMotion.Hand(clip,t);
                        clip.Paint(g,studio,canvas,new(0,0,350,410),frame,shadow:true);
                    }
                    else
                    {
                        renderer.ParallelBody=cap>=0 && budget.UseWorkers(target,prefs,false,a);
                        var p=centre+new Vector2(MathF.Round(8*MathF.Sin((float)t*3)),MathF.Round(4*MathF.Sin((float)t*6)));
                        var pointer=track.Record(new(p,bounds,12.5+(warm>0?t:t+.1),false),kind,90,30);
                        var f=timeline.Step(pointer,prefs);
                        var offset=new Vector2(240,170)-centre;
                        if(hand){
                            var finger=renderer.DrawFinger(f,pointer.Yaw,false);
                            var actor=canvas.Actor(renderer,timeline.Scene!.Value);
                            Renderer.PaintAt(g,finger,renderer.Finger.Centre+offset);
                            Renderer.PaintAt(g,actor,f.Doro+offset);
                        }else{
                            Renderer.PaintAt(g,canvas.Render(renderer,Presentation.ForDisplay(f)),f.Doro+offset);
                            Renderer.PaintAt(g,renderer.Orange(f),f.Orange+offset);
                        }
                    }
                    g.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
                    double end=watch.Elapsed.TotalSeconds;
                    if(!gallery && cap>=0)budget.Observe(target,a,end,renderer.ParallelBody);
                    if(warm>0){
                        if(--warm==0){cpuStart=process.TotalProcessorTime;origin=last=end;}
                        return;
                    }
                    times.Add((end-last)*1000);
                    costs.Add((end-a)*1000);
                    last=end;
                    if(end-origin>=(gallery?clip.Duration:mode=="search"?1.35:1.80)){
                        cpuEnd=process.TotalProcessorTime;
                        Finish();
                    }
                }catch(Exception ex){error=ex;Finish();}
            }
            stop.Tick+=(_,_)=>{error=new TimeoutException("No paints");Finish();};
            old.Tick+=(_,_)=>Draw();
            pulse.Tick+=Draw;
            watch.Start();stop.Start();
            if(legacy)old.Start();else pulse.Start();
            Application.Run(context);
            if(error!=null)throw error;
            process.Refresh();
            var sorted=times.Order().ToArray();
            var seconds=times.Sum()/1000;
            var cpu=100*(cpuEnd-cpuStart).TotalSeconds/seconds/Environment.ProcessorCount;
            var row=FormattableString.Invariant($"{mode},{setting},{target:F3},{pulse.Precise},{times.Count},{seconds:F3},{times.Count/seconds:F2},{sorted[times.Count/2]:F2},{sorted[(int)(times.Count*.95)]:F2},{sorted[^1]:F2},{times.Count(ms=>ms>25)},{costs.Average():F2},{cpu:F2},{process.WorkingSet64/1048576d:F2},{process.PrivateMemorySize64/1048576d:F2}");
            report.WriteLine(row);Console.WriteLine(row);
            double elapsed=0;
            for(int i=0;i<times.Count;i++){
                elapsed+=times[i]/1000;
                detail.WriteLine(FormattableString.Invariant($"{mode},{setting},{i},{elapsed:F6},{times[i]:F4},{costs[i]:F4}"));
            }
        }
        using var w=new SettingsWindow(renderer,()=>true,new DesktopSettings(_=>{},new ReleaseStoreTests.Memory().Open()),WorkAreas[2]){ShowInTaskbar=false};
        w.LayoutScreen(WorkAreas[2],96);
        w.ShowActions(true);
        w.SelectAction(HandGallery.First);
        w.Show();
        Check(w.Visible && w.TimerRunning,"Exhibition did not play");
        notes.WriteLine($"Settings form {w.ClientSize.Width}x{w.ClientSize.Height}. Private desktop, real WinForms Paint starts, no desktop cursor. One loop per rate, frame completion / presentation not measured.");
        using var live=new StreamWriter(Path.Combine(folder,"window.csv")){AutoFlush=true};
        live.WriteLine("setting,frames,seconds,fps,medianMs,p95Ms,worstMs,over25Ms,cpuPercent,workingMiB,privateMiB");
        using var playback=new ApplicationContext();
        using var timeout=new System.Windows.Forms.Timer{Interval=20000};
        timeout.Tick+=(_,_)=>playback.ExitThread();
        var rates=new Queue<int>([60,0,120,-1]);
        using var cursor=new FramePulse{Target=()=>FrameRates.Target(0,display)};
        var replay=Stopwatch.StartNew();
        int cursorFrames=0;
        cursor.Tick+=()=>{
            renderer.ParallelBody=cursor.Target()>90;
            var f=clip.Sample(replay.Elapsed.TotalSeconds);
            g.Clear(Color.Transparent);
            if(f.Pointer.Kind==PointerKind.Hand)
                Renderer.PaintAt(g,renderer.DrawFinger(f.Model,f.Pointer.Yaw,false),new(240,140));
            else
                Renderer.PaintAt(g,renderer.Orange(f.Model),new(240,140));
            var body=f.Scene is Shot s?canvas.Actor(renderer,s):canvas.Render(renderer,Presentation.ForDisplay(f.Model));
            Renderer.PaintAt(g,body,new(180,230));
            g.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
            cursorFrames++;
        };
        bool finished=false;
        void StartLoop(){
            int cap=rates.Dequeue();
            w.Commit(SettingsField.FrameRate,Math.Max(0,cap));
            if(cap<0){replay.Restart();cursor.Start();}
            w.Replay();
            var times=new List<double>();
            var watch=Stopwatch.StartNew();
            int warm=10;
            TimeSpan start=default,end=default;
            double last=0,origin=0;
            bool complete=false;
            void Observe(object? sender,PaintEventArgs e){
                if(complete || !e.ClipRectangle.IntersectsWith(w.LeftPane))return;
                var t=watch.Elapsed.TotalSeconds;
                if(warm>0){
                    if(--warm==0){start=process.TotalProcessorTime;origin=last=t;cursorFrames=0;}
                    return;
                }
                times.Add((t-last)*1000);
                last=t;
                if(t-origin>=clip.Duration){
                    end=process.TotalProcessorTime;
                    complete=true;
                    cursor.Stop();
                    w.BeginInvoke((Action)Record);
                }
            }
            w.Paint+=Observe;
            timeout.Start();
            void Record(){
                timeout.Stop();
                w.Paint-=Observe;
                Check(complete && times.Count>10,"Exhibition stopped painting");
                process.Refresh();
                var sorted=times.Order().ToArray();
                double elapsed=times.Sum()/1000;
                double cpu=100*(end-start).TotalSeconds/elapsed/Environment.ProcessorCount;
                if(cap<0)notes.WriteLine($"auto+cursor: simultaneous second offscreen 96/32 px replay, {cursorFrames/elapsed:F2} draws/s; Paint count is for settings only, CPU is both.");
                string setting=cap<0?"auto+cursor":cap==0?"auto":cap.ToString();
                var row=FormattableString.Invariant($"{setting},{times.Count},{elapsed:F3},{times.Count/elapsed:F2},{sorted[times.Count/2]:F2},{sorted[(int)(times.Count*.95)]:F2},{sorted[^1]:F2},{times.Count(ms=>ms>25)},{cpu:F2},{process.WorkingSet64/1048576d:F2},{process.PrivateMemorySize64/1048576d:F2}");
                live.WriteLine(row);
                Console.WriteLine("window,"+row);
                if(rates.Count>0)StartLoop();
                else {
                    w.TogglePlayback();
                    Check(!w.TimerRunning,"Paused gallery still ticking");
                    w.TogglePlayback();
                    Check(w.TimerRunning,"Resume failed");
                    w.Hide();
                    Check(!w.TimerRunning,"Hidden gallery still ticking");
                    notes.WriteLine("PASS pause, resume and hidden timer stop.");
                    finished=true;
                    playback.ExitThread();
                }
            }
        }
        StartLoop();
        Application.Run(playback);
        Check(finished,"Exhibition timed out");
    });
}
