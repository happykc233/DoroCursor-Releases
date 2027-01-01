using System.Diagnostics;
using static DoroCursor.WindowQA;
namespace DoroCursor;

// Standalone check only. Reuse the same private class and cursor lease as BetaLoopTests.
// There is no global cursor, input hook, tray, configuration write or screen capture.
internal static partial class HandTests
{
    internal static int LayerBench(string folder,int cap)=>InstanceTests.OnPrivateDesktop((_,name)=>{
        Check(cap is -2 or -1 or 0 or 60 or 120,"Unexpected rate");
        using var renderer=new Renderer();
        var ready=Stopwatch.StartNew();
        if(cap>=0)renderer.PrepareHand();
        ready.Stop();
        using var window=new Target();
        using var pet=new DesktopLayer("Bench.Tests.Pet");
        using var fruit=new DesktopLayer("Bench.Tests.Fruit");
        var session=new DesktopSession(new(renderer,window.Cursor,pet,fruit),20);
        using var pulse=new FramePulse();
        using var old=new System.Windows.Forms.Timer{Interval=12};
        using var limit=new System.Windows.Forms.Timer{Interval=20000};
        using var context=new ApplicationContext();
        using var proc=Process.GetCurrentProcess();
        string display=Screen.AllScreens[0].DeviceName;
        pulse.Target=()=>FrameRates.Target(Math.Max(0,cap),display);
        using var app=new DesktopLoop(renderer,session,false,(_,on)=>{
            if(!on){pulse.Stop();old.Stop();}
            else if(cap==-1)old.Start();
            else pulse.Start();
        },()=>false,context.ExitThread,WorkAreas[2],command=>new DesktopSettings(command,new ReleaseStoreTests.Memory().Open()));
        if(cap>0)app.Settings.Commit(SettingsField.FrameRate,cap);
        var watch=new Stopwatch();
        var budget=new DrawBudget();
        int workerFrames=0;
        var gaps=new List<double>();
        int hands=0,grips=0;
        double firstHandMs=0;
        double first=0,last=0;
        TimeSpan start=default;
        bool done=false;
        using var log=new StreamWriter(Path.Combine(folder,"result.csv")){AutoFlush=true};
        log.WriteLine("setting,seconds,frames,fps,medianMs,p95Ms,worstMs,over25Ms,cpuPercent,workingMiB,privateMiB,handFrames,holdFrames,preloadMs,firstHandGapMs");
        void Draw(){
            var t=watch.Elapsed.TotalSeconds;
            var p=t<4?new Point((int)(430-230*Math.Cos(Math.PI*t)),(int)(300+100*Math.Sin(Math.PI*t))):new Point(200,300);
            display=Screen.FromPoint(p).DeviceName;
            double hz=pulse.Target();
            renderer.ParallelBody=cap!=-1 && budget.UseWorkers(hz,app.Settings.Preferences,app.Settings.TimerRunning,t);
            var current=Shape(t<4?"Arrow":"Hand",p);
            session.Update(()=>app.Sample(current,new(0,0,1280,800),t,false,false,false));
            double now=watch.Elapsed.TotalSeconds;
            budget.Observe(hz,t,now,renderer.ParallelBody);
            if(renderer.ParallelBody)workerFrames++;
            Check(window.Armed && window.Changed && fruit.Visible,"No layer");
            if(t<1 || first==0){
                if(t>=1){first=last=now;start=proc.TotalProcessorTime;}
                return;
            }
            if(session.Current.Kind==PointerKind.Hand && hands++==0)firstHandMs=(now-last)*1000;
            if(session.Scene?.Cue==Cue.Hold)grips++;
            gaps.Add((now-last)*1000);
            last=now;
            double duration=now-first;
            if(duration<12)return;
            double cpu=100*(proc.TotalProcessorTime-start).TotalSeconds/duration/Environment.ProcessorCount;
            proc.Refresh();
            var ordered=gaps.Order().ToArray();
            string setting=cap==-2?"cold":cap<0?"old":cap==0?"auto":cap.ToString();
            var row=FormattableString.Invariant($"{setting},{duration:F3},{gaps.Count},{gaps.Count/duration:F2},{ordered[gaps.Count/2]:F2},{ordered[(int)(gaps.Count*.95)]:F2},{ordered[^1]:F2},{gaps.Count(x=>x>25)},{cpu:F2},{proc.WorkingSet64/1048576d:F2},{proc.PrivateMemorySize64/1048576d:F2},{hands},{grips},{ready.Elapsed.TotalMilliseconds:F2},{firstHandMs:F2}");
            log.WriteLine(row);
            Console.WriteLine(row);
            Console.WriteLine($"Parallel frames (including warmup) {workerFrames}");
            done=true;
            app.Command(DesktopTray.Quit);
        }
        pulse.Tick+=Draw;
        old.Tick+=(_,_)=>Draw();
        limit.Tick+=(_,_)=>app.Command(DesktopTray.Quit);
        limit.Start();
        watch.Start();
        app.Start(true);
        Application.Run(context);
        Check(done && hands>0 && grips>0 && !window.Changed && !window.Armed && !fruit.Visible && !pet.Visible,"Replay or recovery failed");
        Console.WriteLine("PASS isolated layers and local cursor recovery, "+name);
    });
}
