namespace DoroCursor;

internal sealed class DesktopOutput(Renderer renderer,CursorLease cursor,DesktopLayer pet,DesktopLayer fruit,OverlayWatch? panels=null)
{
    internal bool PetVisible=>pet.Visible;
    internal bool FruitVisible=>fruit.Visible;

    internal bool Native=>cursor.InPanel;
    internal bool TargetChanged(Point point)=>panels?.TargetChanged(point)==true;
    (int Width,int Height,float Opacity,bool Dot) last;
    // Pre-roll samples can precede zero. Until a real failure every time is valid.
    internal double RetryAt {get;private set;}=double.NegativeInfinity;

    internal bool PresentPanel(Frame frame, PointerFrame sample,Shot? scene,bool force)
    {
        if(panels==null)return false;
        double now=sample.Input.Time;
        if(!force && !panels.Native(Point.Round(new PointF(sample.Tip.X,sample.Tip.Y)),
            Point.Round(new PointF(frame.Doro.X,frame.Doro.Y)),now,
            sample.Kind==PointerKind.Hand && scene is {Hanging:>=.75f}))return false;

        // The fallback is a pair of stable role images. The desktop model
        // still advances, but never issue a system-wide replacement per frame.
        var key=(frame.OrangeWidth,frame.DoroHeight,frame.Opacity,frame.CenterDot);
        if(cursor.InPanel && key==last)return true;
        try
        {
            var sprites=panels.Sprite;
            using var orange=(Bitmap)sprites.Companion(renderer,frame,false).Clone();
            var finger=sprites.Companion(renderer,frame,true);
            cursor.Panel(orange,finger,sample.Kind==PointerKind.Hand);
        }
        catch(System.ComponentModel.Win32Exception)
        {
            // If the platform rejects an oversized HCURSOR, restore BOTH
            // slots (including a possible half-install) before any retry.
            RetryAt=now+2;
            Hide();
            return false;
        }
        last=key;
        pet.Hide();
        fruit.Hide();
        return true;
    }

    // Both cursor roles, including the joined grip pose, use one uninterrupted
    // surface. Swapping the selected Windows role cannot erase or duplicate it.
    internal void AlignTip(Point tip)=>fruit.AlignTip(tip);

    internal void Hide()
    {
        try { panels?.Reset(); pet.Hide(); fruit.Hide(); }
        finally { cursor.Restore(); }
    }

    internal void Hand(Frame frame, PointerFrame sample,Shot? scene)
    {
        var image=renderer.DrawFinger(frame,sample.Yaw,sample.Input.Left);
        if(scene is {Hanging:>=.75f} hanging)
        {
            fruit.DrawGrip(renderer,hanging,image);
            pet.Hide();
        }
        else
        {
            fruit.Draw(renderer,frame,true,image,renderer.Finger.Centre);
            if(scene is Shot s)pet.DrawActor(renderer,s);
            else pet.Draw(renderer,Presentation.ForDisplay(frame));
        }
        cursor.UseHandLayer();
    }

    internal void Arrow(Frame frame, Shot? scene=null)
    {
        if(scene is Shot s)pet.DrawActor(renderer,s);
        else pet.Draw(renderer,Presentation.ForDisplay(frame));
        fruit.Draw(renderer,frame,true);
        cursor.UseLayer();
    }
}

internal sealed class DesktopSession(DesktopOutput output,int? seed=null)
{
    internal DesktopState State {get;}=new();
    readonly HandTimeline timeline=new(seed);
    internal Interaction Motion=>timeline.Motion;
    internal Shot? Scene=>timeline.Scene;
    readonly PointerTrack track=new();
    WindowPointerGate gate=new();
    double overlayUntil;
    internal PointerFrame Current {get;private set;}
    internal Frame Model {get;private set;}

    internal void Sample(DesktopCursor.Current cursor,Rectangle screen,double time,bool left,bool right,
        bool other,bool overSettings,CursorPreferences prefs,int wheel=0,int horizontal=0,bool overlay=false)
    {
        if(!State.Active)return;
        var point=cursor.Position;
        // Only a failed native install needs to yield, never simply opening a panel.
        overlay|=time<output.RetryAt;
        if(overlay)overlayUntil=time+.12;
        if(overlay || Current.Kind==PointerKind.Overlay)
        {
            // Return both slots immediately, keep sampling, and never convert
            // the end of a panel drag into a bite or a high-speed release.
            if(Current.Kind!=PointerKind.Overlay)Stop(left);
            if(overlay || time<overlayUntil || left || right || other)
            {
                var hidden=new PointerSample(new(point.X,point.Y),screen,time,left,right,false,other);
                Current=track.Record(hidden,PointerKind.Overlay,prefs.Height,prefs.Width,wheel,horizontal);
                return;
            }
            track.Reset();
            timeline.Reset(false);
        }
        var kind=PointerKinds.Read(cursor);
        var input=new PointerSample(new(point.X,point.Y),screen,time,left,right,kind.ShowsPet(),other);
        input=gate.Filter(input,overSettings,Motion,prefs.Height,prefs.Width);
        if(gate.Yielding)kind=PointerKind.Settings;
        Current=track.Record(input,kind,prefs.Height,prefs.Width,wheel,horizontal);
        if(!input.Visible)output.Hide();
        Model=timeline.Step(Current,prefs);
        if(input.Visible)
        {
            if(output.PresentPanel(Model,Current,Scene,State.ForcePanels))return;
            if(time<output.RetryAt)
            {
                Stop(left);
                overlayUntil=output.RetryAt;
                Current=track.Record(input with {Visible=false},PointerKind.Overlay,prefs.Height,prefs.Width);
                return;
            }
        }
        if(kind==PointerKind.Arrow)output.Arrow(Model,Scene);
        else if(kind==PointerKind.Hand)output.Hand(Model,Current,Scene);
    }

    // A pure movement can update the visible tip without advancing physics.
    // Shape / display changes still need a real sample, including the last
    // segment of a flick. No button, wheel or speed history is touched here.
    internal bool MoveOnly(DesktopCursor.Current cursor,bool overSettings,bool overlay=false)
    {
        if(!State.Active)return true;
        if(overlay || Current.Kind==PointerKind.Overlay)return false;
        var kind=overSettings?PointerKind.Settings:PointerKinds.Read(cursor);
        if(kind!=Current.Kind)return false;
        if(!kind.ShowsPet())return true;
        if(!Current.Input.Bounds.Contains(cursor.Position) || (!State.ForcePanels && output.TargetChanged(cursor.Position)))return false;
        if(!output.Native)output.AlignTip(cursor.Position);
        return true;
    }

    internal void Command(int id,bool held)
    {
        bool wasActive=State.Active;
        State.Command(id);
        if(!State.Active)Stop(held);
        else if(!wasActive)timeline.Reset(held);
    }

    internal void Stop(bool held=false)
    {
        gate=new();
        track.Reset();
        Current=default;
        Model=default;
        try { timeline.Reset(held); }
        finally { output.Hide(); }
    }

    internal void Update(Action paint)
    {
        if(!State.Active)return;
        try { paint(); }
        catch { Stop(); throw; }
    }
}
