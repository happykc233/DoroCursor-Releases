using System.Diagnostics;
namespace DoroCursor;

// Manual pause is a user choice. Neither an unlock nor a power notification may undo it.
internal sealed class DesktopState
{
    bool locked,suspended,exited;
    public bool Paused {get;private set;}
    internal bool ForcePanels {get;private set;}
    public bool Active=>!locked && !suspended && !Paused && !exited;
    public void Command(int id)
    {
        switch(id)
        {
            case DesktopTray.Pause: Paused=!Paused; break;
            case DesktopTray.PanelMode: ForcePanels=!ForcePanels; break;
            case DesktopTray.Lock: locked=true; break;
            case DesktopTray.Quit: exited=true; break;
            case DesktopTray.Unlock: locked=false; break;
            case DesktopTray.Sleep: suspended=true; break;
            case DesktopTray.Wake: suspended=false; break;
        }
    }
}

internal static class Desktop
{
    internal static bool LayeredOrange(Frame f) =>
        f.GripAge>=0 || f.Stretch!=1;

    // Only the first process constructs a renderer, settings store and cursor guard.
    // A second process sends the settings command and exits without reading input.
    internal static Mutex? TryStart(string name,bool beta=false,Action? conflict=null,bool silent=false)
    {
        var mutex=new Mutex(false,name,out bool first);
        if(first)return mutex;
        mutex.Dispose();
        if(!silent && !DesktopTray.Reopen(beta))conflict?.Invoke();
        return null;
    }

    internal static int Run(bool autorun,bool beta=false)
    {
        using var instance=TryStart(@"Local\DoroCursor.Desktop.1",beta,()=>
            MessageBox.Show("已有其他版本正在运行或启动中。请稍后重试，或先从托盘退出该版本。",beta?"Doro 小手测试版":"Doro 与欧润吉"),silent:autorun);
        if(instance==null)return 0;

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        using var renderer = new Renderer();
        renderer.PrepareHand();
        using var cursor = new DesktopCursor();
        using var layer = new DesktopLayer();
        using var dragOrange = new DesktopLayer("DoroCursor.DropIndicator");
        using var overlays=new OverlayWatch(layer,dragOrange);
        var session=new DesktopSession(new(renderer,cursor.Lease,layer,dragOrange,overlays));
        using var timer=new FramePulse();
        string monitor="";
        var budget=new DrawBudget();
        var clock=Stopwatch.StartNew();
        double nextWatch=0;
        PointerFeed? mouse=null;
        using var app=new DesktopLoop(renderer,session,beta,Sampling,()=>mouse?.Down??false,Application.ExitThread,
            storeFactory:beta?BetaSettings.ForDesktop:null);
        timer.Target=()=>FrameRates.Target(app.Settings.Preferences.FrameRate,monitor);

        void Update(DesktopLoop desktop,PointerFeed.Notice edge=default,bool moveOnly=false)
        {
            session.Update(()=>
            {
                double now=clock.Elapsed.TotalSeconds;
                if(now>=nextWatch) { cursor.EnsureProtection(); nextWatch=now+.35; }
                var current=DesktopCursor.Read();
                bool left=edge.Primary??mouse!.Down;
                if(moveOnly && session.MoveOnly(current,desktop.Settings.OwnsPointer(current.Position,left)))return;
                var screen=Screen.FromPoint(current.Position);
                monitor=screen.DeviceName;
                double hz=timer.Target();
                renderer.ParallelBody=budget.UseWorkers(hz,desktop.Settings.Preferences,desktop.Settings.TimerRunning,now);
                desktop.Sample(current,screen.Bounds,now,left,
                    edge.Secondary??mouse!.Right,mouse!.OtherButton,edge.Wheel,edge.Horizontal);
                budget.Observe(hz,now,clock.Elapsed.TotalSeconds,renderer.ParallelBody);
            });
        }
        void Sampling(DesktopLoop desktop,bool on)
        {
            if(on)
            {
                mouse??=new PointerFeed(edge=>{if(mouse!=null)Update(desktop,edge);},
                    ()=>{if(mouse!=null)Update(desktop,moveOnly:true);});
                nextWatch=0;
                Update(desktop);
                timer.Start();
            }
            else
            {
                timer.Stop();
                mouse?.Dispose();
                mouse=null;
            }
        }
        using var tray=new DesktopTray(renderer.Orange(new Frame(default,default,default,Opacity:1)),
            app.Command,()=>session.State.Paused,settingsEnabled:true,beta:beta,panelMode:()=>session.State.ForcePanels);
        app.StatusChanged=tray.RefreshStatus;
        timer.Tick+=()=>Update(app);
        app.Start(autorun);
        Application.Run();
        return 0;
    }
}

// The private test and the desktop share commands, settings, hit testing and
// display logic. Only the Windows input, tray host and cursor slots differ.
internal sealed class DesktopLoop : IDisposable
{
    readonly DesktopSession session;
    readonly Action<DesktopLoop,bool> sampling;
    readonly Func<bool> held;
    readonly Action quit;
    internal readonly SettingsWindow Settings;
    internal readonly BetaTarget? Target;
    internal Action? StatusChanged;
    bool offeredTarget;

    internal DesktopLoop(Renderer renderer,DesktopSession session,bool beta,Action<DesktopLoop,bool> sampling,
        Func<bool> held,Action quit,Rectangle? work=null,Func<Action<int>,ISettingsStore>? storeFactory=null)
    {
        this.session=session;
        this.sampling=sampling;
        this.held=held;
        this.quit=quit;
        if(beta)session.Command(DesktopTray.Pause,false);
        ISettingsStore store=storeFactory?.Invoke(Command)??(beta
            ? new BetaSettings(Command) : new DesktopSettings(Command,new WindowsSettings()));
        Settings=new SettingsWindow(renderer,()=>session.State.Paused,store,work);
        if(beta)
        {
            Target=new BetaTarget();
            Target.SetPaused(true);
            Target.ToggleRequested+=()=>Command(DesktopTray.Pause);
        }
    }

    internal void Start(bool autorun)
    {
        if(autorun && Target!=null && session.State.Paused){
            // The verified, explicitly enabled login entry starts in the tray.
            // No test window or settings page on login or a subsequent resume.
            offeredTarget=true;
            session.Command(DesktopTray.Pause,held());
            Target.SetPaused(false);
            Settings.RefreshBeta();
            StatusChanged?.Invoke();
        }
        if(session.State.Active)sampling(this,true);
        if(!autorun)Settings.Open();
    }

    internal void Sample(DesktopCursor.Current current,Rectangle screen,double now,bool left,bool right,
        bool other,int wheel=0,int horizontal=0)
    {
        if(!session.State.Active)return;
        session.Sample(current,screen,now,left,right,other,Settings.OwnsPointer(current.Position,left),
            Settings.Preferences,wheel,horizontal);
    }

    internal void Command(int id)
    {
        if(id==DesktopTray.Settings){Settings.Open();return;}
        if(id==DesktopTray.TestHand){Target?.Open();return;}
        var state=session.State;
        bool wasActive=state.Active;
        session.Command(id,held());
        if(state.Active!=wasActive)sampling(this,state.Active);
        if(id==DesktopTray.Pause)
        {
            Settings.RefreshDesktop();
            StatusChanged?.Invoke();
            if(Target!=null)
            {
                Target.SetPaused(state.Paused);
                if(state.Active&&!offeredTarget)
                {
                    offeredTarget=true;
                    Target.Open();
                }
            }
        }
        if(id==DesktopTray.Quit)quit();
    }

    public void Dispose()
    {
        try { sampling(this,false); session.Stop(); }
        finally { Target?.Dispose(); Settings.Dispose(); }
    }
}

// Align tiny breathing changes to subpixel steps, preserving the exact pose for all hit tests.
internal static class Presentation
{
    internal static Frame ForDisplay(Frame frame)
    {
        var pose=frame.Pose;
        // Sleep breathing is a 4.6s cycle. Redraw at 20 Hz during quiet intervals;
        // the pointer, effects and every gesture still run at the full sampling rate.
        if(pose.Sleep is {Act:SleepAct.Asleep,Dream:0,Tap:0,Roll:0 or 1})
        {
            var s=pose.Sleep;
            pose=pose with {Breath=0,Sleep=s with {Time=MathF.Round(s.Time*20)/20}};
            frame=frame with {Pose=pose};
        }
        if(pose.Sleep.Act==SleepAct.Focus)
        {
            pose=pose with {Sleep=pose.Sleep with {Time=0}};
            frame=frame with {Pose=pose};
        }
        if(pose.Breath==0 || pose.Jaw!=0 || frame.Squash!=0) return frame;
        float units=frame.DoroHeight*6;
        return frame with {Pose=pose with {Breath=MathF.Round(pose.Breath*units)/units}};
    }
}
