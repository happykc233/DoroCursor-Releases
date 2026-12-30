using System.Drawing.Drawing2D;

namespace DoroCursor;

internal sealed partial class SettingsWindow
{
    internal Rectangle SceneArea=>new(0,LeftPane.Top,LeftPane.Width,
        Stage.Bottom-LeftPane.Top+(int)(Stage.Width*.185f));
    internal bool Orbiting {get;private set;}
    int previousX;
    internal bool CanOrbit(Point at)=>SceneArea.Contains(at)&&HitTest(at)==1&&(ActionsVisible||!ScaleButton.Bounds.Contains(at));
    SceneCamera ActiveCamera=>ActionsVisible?ActionCamera:scene;
    static double GestureTime=>System.Diagnostics.Stopwatch.GetTimestamp()/(double)System.Diagnostics.Stopwatch.Frequency;

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if(!CanOrbit(e.Location)||fields.Any(f=>f.Adjusting)){base.OnMouseWheel(e);return;}
        if(ActionsVisible||!ActualSize)ActiveCamera.Wheel(e.Delta);
        if(e is HandledMouseEventArgs handled)handled.Handled=true;
        Invalidate(SceneArea);
    }
    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if(e.Button!=MouseButtons.Left||!CanOrbit(e.Location))return;
        EndOrbit();
        if(ActionsVisible)ActionCamera.Select(SelectedAction,false);
        else scene.Restore();
        Invalidate(SceneArea);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left||!CanOrbit(e.Location))return;
        Orbiting=true;
        ActiveCamera.Grab(GestureTime);
        previousX=e.X;
        Capture=true;
        UpdateHand(e.Location);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if(Orbiting)
        {
            if((e.Button&MouseButtons.Left)==0)EndOrbit();
            else
            {
                ActiveCamera.Drag((e.X-previousX)*MathF.Tau/SceneArea.Width,GestureTime);
                previousX=e.X;
                Invalidate(SceneArea);
            }
        }
        UpdateHand(e.Location);
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if(e.Button==MouseButtons.Left&&Orbiting)
        {
            EndOrbit(false);
            UpdateHand(e.Location);
        }
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        if(!Capture&&Orbiting)EndOrbit();
        base.OnMouseCaptureChanged(e);
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        if(!Orbiting)Cursor=Cursors.Default;
        base.OnMouseLeave(e);
    }
    void EndOrbit(bool cancelled=true)
    {
        if(!Orbiting)return;
        Orbiting=false;
        ActiveCamera.Drop(GestureTime,cancelled);
        if(ActionsVisible)UpdateActionMotion();
        Capture=false;
        Cursor=Cursors.Default;
    }

    // These are private HCURSORs on the client only. Never replace an OS
    // cursor or modify the desktop's pointer and restoration guard.
    SceneHand? openHand,closedHand;
    void UpdateHand(Point at)
    {
        if(!Orbiting&&!CanOrbit(at)){Cursor=Cursors.Default;return;}
        int side=Math.Clamp(P(28),22,80);
        if(openHand?.Side!=side)
        {
            DisposeHands();
            openHand=new(side,false);
            closedHand=new(side,true);
        }
        Cursor=(Orbiting?closedHand:openHand)!.Shape;
    }

    void DisposeHands()
    {
        Cursor=Cursors.Default;
        openHand?.Dispose();
        closedHand?.Dispose();
    }
}

internal sealed class SceneHand : IDisposable
{
    internal readonly int Side;
    internal readonly Cursor Shape;
    readonly nint native;
    internal SceneHand(int side,bool closed)
    {
        Side=side;
        using var image=new Bitmap(side,side);
        using(var g=Graphics.FromImage(image))
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.ScaleTransform(side/28f,side/28f);
            using var path=new GraphicsPath();
            float low=closed?5:0;
            path.AddBezier(7,15,3,10,1,13,3,16);
            path.AddBezier(3,16,6,20,8,21,10,24);
            path.AddLine(10,24,20,24);
            path.AddBezier(20,24,20,20,24,21,24,10+low);
            for(int i=0;i<4;i++)
            {
                float x=24-i*4.2f,y=low+(i switch {0=>9,1=>6,2=>5,_=>7});
                path.AddLine(x,closed?15:12,x,y);
                path.AddBezier(x,y,x,y-3,x-4.2f,y-3,x-4.2f,y);
                path.AddLine(x-4.2f,y,x-4.2f,closed?15:12);
            }
            path.CloseFigure();
            using var edge=new Pen(Color.FromArgb(57,38,45),1.4f){LineJoin=LineJoin.Round};
            g.FillPath(Brushes.White,path);
            g.DrawPath(edge,path);
            if(closed)g.DrawBezier(edge,7,15,12,15,14,17,9,19);
        }
        native=DesktopCursor.Make(image);
        Shape=new Cursor(native);
    }

    public void Dispose()
    {
        Shape.Dispose();
        DesktopCursor.DestroyIcon(native);
    }
}
