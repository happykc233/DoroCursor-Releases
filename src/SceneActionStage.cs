using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Numerics;
namespace DoroCursor;

internal sealed partial class Renderer
{
    // Lowest point of the posed mesh in current screen pixels, after the
    // same view and edge correction used to rasterize the model.
    internal float SoleOffset
    {
        get
        {
            float y=float.MinValue;
            foreach(ref readonly var v in bodyRaster.Screen.AsSpan())y=Math.Max(y,v.Point.Y);
            return (y+.5f)/bodyRaster.Samples-bodyRaster.Side*.5f;
        }
    }
}

internal readonly record struct TraceProjection(float X,float Y,float Scale)
{
    internal Vector2 Project(Vector2 point)=>new(X+point.X*Scale,Y+point.Y*Scale);
}

internal sealed partial class SettingsWindow
{
    internal SceneActionCamera ActionCamera {get;}=new();
    readonly System.Windows.Forms.Timer motionTimer=new(){Interval=20};
    readonly Stopwatch motionClock=new();
    internal bool MotionRunning=>motionTimer.Enabled;

    void UpdateActionMotion()
    {
        bool run=Visible&&WindowState!=FormWindowState.Minimized&&ActionsVisible&&
            !ActionCamera.Held&&ActionCamera.Moving;
        if(motionTimer.Enabled==run)return;
        if(run)motionClock.Restart();else motionClock.Reset();
        motionTimer.Enabled=run;
    }
    void StepActionCamera()
    {
        if(!motionTimer.Enabled)return;
        ActionCamera.Step((float)motionClock.Elapsed.TotalSeconds,false);
        motionClock.Restart();
        UpdateActionMotion();
        Invalidate(SceneArea);
    }
    internal TraceProjection Composition(ActionGuide guide,float zoom)
    {
        float floor=Stage.Bottom;
        float maxWidth=(LeftPane.Width-P(25))/(guide.Right-guide.Left);
        float above=(floor-LeftPane.Top-P(13))/(guide.Floor-guide.Top);
        float below=(SceneArea.Bottom-floor-P(1))/Math.Max(1,guide.Bottom-guide.Floor);
        float scale=Math.Min(maxWidth,Math.Min(above,below));
        // A side view can be substantially wider than the default portrait.
        // Reserve its clearance from the angle, never from the current frame.
        float turn=Joint.Smooth(0,.65f,Math.Abs(ActionCamera.Yaw));
        float reach=SelectedAction switch {11=>560,7=>490,0 or 1 or 5 or 6 or 9 or 10=>464,_=>406};
        float orbitScale=Math.Min((LeftPane.Width-P(20))/reach,
            (SceneArea.Height-P(14))/(SelectedAction<12?460:424f));
        float factor=Math.Min(scale,orbitScale);
        float x=LeftPane.Width*.5f-guide.Center*scale*zoom;
        float y=floor-guide.Floor*scale+(1-zoom)*(guide.Floor+guide.Top)*.5f*scale;
        float orbitX=LeftPane.Width*.5f-180*factor*zoom;
        float orbitY=SceneArea.Y+SceneArea.Height*.5f-(SelectedAction<12?221:202)*factor*zoom;
        return new(float.Lerp(x,orbitX,turn),float.Lerp(y,orbitY,turn),float.Lerp(scale,factor,turn)*zoom);
    }

    internal void PaintTrace(Graphics g,Frame recorded)
    {
        var stage=g.Save();
        g.SetClip(SceneArea,CombineMode.Intersect);
        var actor=ActionView.Project(Studio,recorded,ActionCamera.Yaw);
        var f=actor.Models;
        var projection=Composition(ActionCamera.Guide,ActionCamera.Zoom);
        float scale=projection.Scale;
        // Re-rasterize the original mesh at a higher density on large
        // displays. Keep the logical action trace, effect and marker sizes.
        // An upward pull needs both models on the same depth grid.
        bool sharedDepth=(f.GripAge>=0||f.ReleaseAge is >=0 and <.1f)&&
            MathF.Sin(f.Axis)<-.001f;
        int density=sharedDepth?1:scale>=2.8f?3:scale>=1.7f?2:1;
        var edge=f.FxBounds;
        var body=Studio.Doro(density==1?f:f with
        {
            DoroHeight=f.DoroHeight*density,Doro=f.Doro*density,
            FxBounds=new(edge.X*density,edge.Y*density,edge.Width*density,edge.Height*density)
        });
        float feet=Studio.SoleOffset/density;
        int fruitDensity=f.Stretch!=1||f.GripAge>=0?1:density;
        var orange=Studio.Orange(fruitDensity==1?f:f with {OrangeWidth=f.OrangeWidth*fruitDensity,CenterDot=false});
        Vector2 a=projection.Project(f.Doro),b=projection.Project(f.Orange);
        float d=f.DoroHeight*scale,w=f.OrangeWidth*scale;
        float Ground(float contact)=>Math.Clamp(contact,Stage.Bottom-Stage.Width*.125f,Stage.Bottom+Stage.Width*.125f);
        float y=Ground(a.Y+feet*scale);
        float lift=Math.Clamp((y-a.Y-feet*scale)/d,0,1);
        Shadow(g,a.X,y-d*.028f,d*.95f,d*.19f,89-48*lift);
        if(lift<.08f)Shadow(g,a.X,y-d*.012f,d*.62f,d*.091f,88*(1-lift/.08f));
        float fruitY=Ground(b.Y+w*.445f);
        Shadow(g,b.X,fruitY,w*1.23f,w*.35f,79);
        g.TranslateTransform(projection.X,projection.Y);
        g.ScaleTransform(scale,scale);
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        void Draw(Bitmap image,Vector2 at,int samples)
        {
            float span=image.Width/(float)samples;
            float half=(image.Width/2)/(float)samples;
            g.DrawImage(image,at.X-half,at.Y-half,span,span);
        }
        void Fruit()
        {
            Draw(orange,f.Orange,fruitDensity);
            if(fruitDensity==1||!f.CenterDot)return;
            // Keep the logical white marker from OrangeDot even though
            // the mesh has more samples. Draw it on the same depth layer.
            float size=Math.Clamp((f.OrangeWidth-16)/48f,0,1);
            float white=1.3f+1.7f*size,rim=white+.85f+.15f*size;
            using var edge=new SolidBrush(Color.FromArgb(224,70,42,40));
            g.FillEllipse(edge,f.Orange.X-rim,f.Orange.Y-rim,2*rim,2*rim);
            g.FillEllipse(Brushes.White,f.Orange.X-white,f.Orange.Y-white,2*white,2*white);
        }
        if(actor.Behind)Fruit();
        Draw(body,f.Doro,density);
        Effects.Draw(g,actor.Symbols);
        if(!actor.Behind)Fruit();
        g.Restore(stage);
    }
}
