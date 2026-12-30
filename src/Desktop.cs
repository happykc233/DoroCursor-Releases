using System.Diagnostics;
namespace DoroCursor;

// Manual pause is a user choice. Neither an unlock nor a power notification may undo it.
internal sealed class DesktopState
{
    bool locked,suspended;
    public bool Paused {get;private set;}
    public bool Active=>!locked && !suspended && !Paused;
    public void Command(int id)
    {
        switch(id)
        {
            case DesktopTray.Pause: Paused=!Paused; break;
            case DesktopTray.Lock: locked=true; break;
            case DesktopTray.Unlock: locked=false; break;
            case DesktopTray.Sleep: suspended=true; break;
            case DesktopTray.Wake: suspended=false; break;
        }
    }
}

internal static class Desktop
{
    internal static bool LayeredOrange(Frame f,bool drop) =>
        drop || f.GripAge>=0 || f.Stretch!=1;

    // Only the first process constructs a renderer, settings store and cursor guard.
    // A second process sends the settings command and exits without reading input.
    internal static Mutex? TryStart(string name)
    {
        var mutex=new Mutex(false,name,out bool first);
        if(first)return mutex;
        mutex.Dispose();
        DesktopTray.Reopen();
        return null;
    }

    internal static int Run(bool autorun)
    {
        using var instance=TryStart(@"Local\DoroCursor.Desktop.1");
        if(instance==null)return 0;

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        using var renderer = new Renderer();
        using var cursor = new DesktopCursor();
        using var layer = new DesktopLayer();
        using var dragOrange = new DesktopLayer("DoroCursor.DropIndicator");
        var drag = new DesktopDragCursor();
        void HideBoth() { layer.Hide(); dragOrange.Hide(); }
        using var timer = new System.Windows.Forms.Timer { Interval=12 };
        var clock=Stopwatch.StartNew();
        bool quitting=false;
        var state=new DesktopState();
        using var settings=new SettingsWindow(renderer,()=>state.Paused);
        var interaction=new Interaction();
        var windowGate=new WindowPointerGate();
        bool lastLeft=false;
        double nextWatch=0;
        PointerFeed? source=null;
        using var mouse=new PointerFeed(left=>
        {
            if(source!=null && lastLeft!=left && state.Active && !quitting) Update(left);
        });
        source=mouse;
        void Update(bool? edge=null)
        {
            if(!state.Active || quitting) return;
            double now=clock.Elapsed.TotalSeconds;
            if(now>=nextWatch) { cursor.EnsureProtection(); nextWatch=now+.35; }
            var current=DesktopCursor.Read();
            bool left=edge ?? source!.Down;
            lastLeft=left;
            bool dropIndicator=drag.UseOverlay(current,left,now);
            bool visible=(current.Flags & 1)!=0 && (current.Handle==DesktopCursor.Arrow || dropIndicator);
            var p=current.Position;
            var input=new PointerSample(new(p.X,p.Y),Screen.FromPoint(p).Bounds,now,
                left,source!.Right,visible,source.OtherButton);
            var prefs=settings.Preferences;
            bool wasYielding=windowGate.Yielding;
            input=windowGate.Filter(input,settings.OwnsPointer(p,left),interaction,prefs.Height,prefs.Width);
            visible=input.Visible;
            if(!wasYielding && windowGate.Yielding)cursor.Restore();
            var frame=prefs.Apply(interaction.Step(input,prefs.Height,prefs.Width,prefs.Speed/100f,prefs.Opacity/100f));
            bool overlay=visible && LayeredOrange(frame,dropIndicator);
            if(!visible) HideBoth();
            else
            {
                layer.Draw(renderer,Presentation.ForDisplay(frame));
                if(overlay)
                {
                    // Long fruit may exceed the OS cursor size. Keep a single full image in
                    // the click-through layer. Never replace an application's OLE drag glyph.
                    dragOrange.Draw(renderer,frame,true);
                    if(!dropIndicator) cursor.UseLayer();
                }
                else
                {
                    cursor.Show(renderer,frame);
                    dragOrange.Hide();
                }
            }
        }
        void Command(int id)
        {
            switch (id)
            {
                case DesktopTray.Settings: settings.Open(); break;
                case DesktopTray.Pause:
                case DesktopTray.Lock:
                case DesktopTray.Unlock:
                case DesktopTray.Sleep:
                case DesktopTray.Wake:
                    bool wasActive=state.Active;
                    state.Command(id);
                    if(id==DesktopTray.Pause) settings.Invalidate();
                    if(wasActive==state.Active || quitting) break;
                    interaction.Cancel(mouse.Down);
                    if(!state.Active)
                    {
                        timer.Stop();
                        drag.Reset();
                        HideBoth();
                        cursor.Restore();
                    }
                    else { Update(); timer.Start(); }
                    break;
                case DesktopTray.Quit:
                    quitting=true;
                    timer.Stop();
                    interaction.Cancel();
                    HideBoth();
                    cursor.Restore();
                    Application.ExitThread();
                    break;
            }
        }
        using var tray=new DesktopTray(renderer.Orange(new Frame(default,default,default,Opacity:1)),
            Command,()=>state.Paused,settingsEnabled:true);
        timer.Tick+=(_,_)=>Update();
        try
        {
            Update();
            if(state.Active) timer.Start();
            if(!autorun) settings.Open();
            Application.Run();
        }
        finally
        {
            timer.Stop();
            HideBoth();
            cursor.Restore();
        }
        return 0;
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
