using System.Numerics;
using System.Drawing.Drawing2D;
using System.Diagnostics;

namespace DoroCursor;

// Coordinates on the tabletop are measured in physical pixels, before
// applying the common zoom. +X goes right and +Z points toward the viewer.
internal sealed class SceneShowcase : SceneCamera
{
    internal const float Elevation=.234f;
    internal bool Actual {get;private set;}
    internal float Fraction=>Joint.Smooth(0,1,blend);
    float blend,savedAngle,savedZoom=1,realAngle,fit=1,targetFit=1;
    bool initialized;

    internal void Toggle()
    {
        if(!Actual&&blend==0){savedAngle=Yaw;savedZoom=Zoom;realAngle=0;}
        if(Actual)realAngle=Yaw;
        Actual=!Actual;
        Restore(Actual?realAngle:savedAngle,Actual?1:savedZoom);
    }
    internal float Time {get;private set;}
    internal float TrialTime {get;private set;}=-1;
    internal int Trials {get;private set;}
    float delay=-1,run,pursuit,fruitRun;
    Gait trot=new();
    Pose stride;

    internal void Change(int index)
    {
        Interrupt();
        if(index is not (3 or SettingsField.Reset))return;
        delay=index==3?.25f:-1;
        TrialTime=-1;
        run=pursuit=fruitRun=0;
        stride=default;
    }

    internal void Advance(float seconds,bool adjusting,int speed)
    {
        blend=Math.Clamp(blend+(Actual?1:-1)*seconds/.30f,0,1);
        if(adjusting)Interrupt();
        Step(seconds,!adjusting&&!Actual&&blend==0);
        fit=float.Lerp(fit,targetFit,1-MathF.Exp(-seconds/.085f));
        if(Math.Abs(fit-targetFit)<.0005f)fit=targetFit;
        Time+=seconds;
        if(delay>=0)
        {
            if(adjusting)delay=.25f;
            else if((delay-=seconds)<0)
            {
                Trials++;
                TrialTime=0;
                trot=new();
            }
        }
        if(TrialTime<0)return;
        TrialTime+=seconds;
        float t=TrialTime;
        float old=pursuit;
        // A short sidestep by the orange, then one bounded pursuit. The
        // existing gait integrates the actual travel at the final speed.
        float chase=(t-.20f)*speed/100;
        fruitRun=Joint.Smooth(0,.28f,t)-Joint.Smooth(.65f,.99f,chase);
        pursuit=Joint.Smooth(0,.61f,chase)-Joint.Smooth(.66f,1.09f,chase);
        run=SleepMotion.Pulse(chase,-.09f,.1f,.52f,.66f);
        stride=trot.Apply(default,new(Math.Max(0,pursuit-old)*39,0),seconds,104,280,false,run>0);
        if(chase>=1.09f)TrialTime=-1;
    }

    Pose StandingPose(float elevation)
    {
        float t=Time;
        float look=SleepMotion.Pulse(t%8.8f,2.25f,2.94f,4.16f,4.81f)*(1-run);
        float blink=SleepMotion.Pulse(t%3.63f,1.53f,1.62f,1.66f,1.78f);
        float pitch=(elevation-MathF.PI/4)*.61f;
        return new Pose(.31f+.59f*run,.06f+.31f*look,HeadRoll:-.13f*look,
            HeadPitch:pitch-.21f*look+stride.HeadPitch*run,
            Breath:.014f*MathF.Sin(t*2.45f),Bob:stride.Bob*run,Lean:stride.Lean*run,
            Swing:stride.Swing*run,Lift:stride.Lift*run,
            Sleep:new(SleepAct.Focus,Blink:blink));
    }

    internal SceneFrame Place(Rectangle stage,CursorPreferences p,Renderer renderer)
    {
        float basis=Math.Min(stage.Width/133f,stage.Height*.735f/90);
        // Use a common scale and allow slack up to the edge. A deliberate
        // close-up keeps its own distance while the size sliders change.
        if(Zoom<=1||Actual)
        {
            float limit=Math.Min(stage.Width/Math.Max(1.30f*p.Height,1.06f*p.Height+.99f*p.Width),
                stage.Height*.76f/p.Height);
            targetFit=Math.Min(1,limit/basis);
        }
        if(!initialized||Time==0){fit=targetFit;initialized=true;}
        float amount=Fraction;
        float zoom=Actual?savedZoom:Zoom;
        float magnification=float.Lerp(basis*fit*zoom,1,amount);
        int d=Math.Max(1,(int)MathF.Round(p.Height*magnification));
        int w=Math.Max(1,(int)MathF.Round(p.Width*magnification));
        float pitch=float.Lerp(Elevation,MathF.PI/4,amount);
        float origin=Actual?savedAngle:Yaw;
        float angle=origin+MathF.IEEERemainder((Actual?Yaw:realAngle)-origin,MathF.Tau)*amount;
        var (sin,cos)=MathF.SinCos(angle);
        var (rise,reach)=MathF.SinCos(pitch);
        Vector2 Orbit(float x,float z)=>new(x*cos+z*sin,z*cos-x*sin);
        var body=Orbit(-.43f*w-.055f*d+pursuit*.135f*d,-.05f*d+.055f*d*pursuit);
        var orange=Orbit(.50f*d+.04f*w+.08f*d*fruitRun,.15f*d+.026f*d*fruitRun);
        float focus=stage.Bottom+Math.Max(0,zoom-1)*p.Height*basis*fit*.65f;
        float realFloor=stage.Y+stage.Height*.545f+p.Height*.23f;
        float ground=float.Lerp(focus,realFloor,amount);
        Vector2 Floor(Vector2 pos)=>new(stage.X+stage.Width*.5f+pos.X,ground+pos.Y*rise);
        var paws=Floor(body);
        var contact=Floor(orange);
        var center=paws+new Vector2(0,renderer.Center.Y*d/renderer.FrontHeight);
        var fruit=contact-new Vector2(0,.465f*w*reach);
        var f=p.Apply(new(center,fruit,StandingPose(pitch),d,w,p.Opacity/100f));
        return new(f,paws,contact,angle,pitch,orange.Y<body.Y,amount==1);
    }
}

internal readonly record struct SceneFrame(Frame Models,Vector2 Paws,Vector2 Contact,float Angle,float Pitch,bool Behind,bool Native);

internal sealed partial class SettingsWindow
{
    readonly SceneShowcase scene=new();
    readonly Stopwatch previewClock=new();
    readonly System.Windows.Forms.Timer sceneTimer=new(){Interval=30};
    internal bool SceneRunning=>sceneTimer.Enabled;
    internal SceneShowcase Showcase=>scene;
    Renderer Studio=>previewRenderer??=new Renderer {Studio=true,Portrait=true};
    internal SceneFrame DisplayFrame=>scene.Place(Stage,Preferences,Studio);
    internal Point PreviewOrangeCenter=>Point.Round(new PointF(DisplayFrame.Models.Orange));

    void SetupScene()
    {
        Controls.Add(ScaleButton=new SceneScaleButton(this));
        long refreshDue=0;
        sceneTimer.Tick+=(_,_)=>{
            if(!sceneTimer.Enabled)return;
            if(RatePicker!=null && Environment.TickCount64>=refreshDue){
                refreshDue=Environment.TickCount64+1000;
                if(FrameRates.ForWindow(Handle)!=RatePicker.Hertz)UpdateRate();
            }
            float dt=(float)previewClock.Elapsed.TotalSeconds;
            previewClock.Restart();
            bool fading=scene.Fraction!=(scene.Actual?1:0);
            scene.Advance(dt,fields.Any(field=>field.Adjusting),Preferences.Speed);
            // The plinth's soft outer shadow extends just below the drag
            // area. Clear its full footprint on every transition frame.
            Invalidate(fading?LeftPane:SceneArea);
        };
        Deactivate+=(_,_)=>EndOrbit();
    }
    void UpdateScenePlayback()
    {
        bool active=Visible&&WindowState!=FormWindowState.Minimized&&!ActionsVisible;
        if(!Visible||WindowState==FormWindowState.Minimized)EndOrbit();
        UpdateActionMotion();
        if(active==sceneTimer.Enabled)return;
        if(active)previewClock.Restart();
        else previewClock.Reset();
        sceneTimer.Enabled=active;
    }

    partial void PreferenceChanged(int index)=>scene.Change(index);

    void PaintGeneral(Graphics g)
    {
        var sceneState=g.Save();
        g.SetClip(SceneArea,CombineMode.Intersect);
        PaintFigures(g,DisplayFrame,Studio);
        if(scene.Fraction>0)PaintRegistration(g);
        g.Restore(sceneState);
        PaintGeneralLabels(g);
    }

    internal static void PaintFigures(Graphics g,SceneFrame view,Renderer source)
    {
        var f=view.Models;
        var a=view.Paws;var b=view.Contact;
        float d=f.DoroHeight,w=f.OrangeWidth;
        Shadow(g,a.X,a.Y,d*.86f,d*.165f,85*f.DoroOpacity);
        Shadow(g,b.X,b.Y,w*1.22f,w*.29f,88*f.Opacity);
        Shadow(g,b.X,b.Y,w*.65f,w*.115f,133*f.Opacity);
        // The four soft contacts rotate with the paws, not the bitmap bounds.
        var rig=Matrix4x4.CreateRotationY(f.Pose.Yaw+view.Angle);
        for(int i=0;i<4;i++)
        {
            var foot=Vector3.Transform(new Vector3((i%2==0?-1:1)*(i<2?.18f:.165f),0,
                (i<2?-.226f:.219f)+f.Pose.Swing[i]),rig)*(d/source.FrontHeight);
            float weight=1-Math.Clamp(f.Pose.Lift[i]*17,0,1);
            Shadow(g,a.X+foot.X,a.Y+foot.Z*MathF.Sin(view.Pitch),d*.215f,d*.06f,119*f.DoroOpacity*weight);
        }
        PaintSceneMeshes(g,view,source);
    }

    internal static void PaintSceneMeshes(Graphics g,SceneFrame view,Renderer source)
    {
        var f=view.Models;
        float d=f.DoroHeight,w=f.OrangeWidth;
        source.SetView(view.Angle,view.Pitch);
        // Quantize buffers, not the visible size. Slider motion reuses the
        // existing allocations and cannot resize the desktop's raster.
        int resolution=view.Native?f.DoroHeight:Math.Clamp((f.DoroHeight+95)/96*96,288,576);
        var body=source.Doro(f with {DoroHeight=resolution});
        int fruitWidth=Math.Min(f.OrangeWidth,256);
        var fruit=source.Orange(f with {OrangeWidth=fruitWidth});
        float size=body.Width*d/resolution;
        g.InterpolationMode=InterpolationMode.HighQualityBilinear;
        void DrawFruit()
        {
            if(fruitWidth==f.OrangeWidth)Renderer.PaintAt(g,fruit,f.Orange);
            else
            {
                float width=fruit.Width*w/fruitWidth;
                g.DrawImage(fruit,f.Orange.X-width/2,f.Orange.Y-width/2,width,width);
            }
        }
        if(view.Behind)DrawFruit();
        if(view.Native)Renderer.PaintAt(g,body,f.Doro);
        else g.DrawImage(body,f.Doro.X-size/2,f.Doro.Y-size/2,size,size);
        if(!view.Behind)DrawFruit();
    }

    void DisposeScene()
    {
        sceneTimer.Dispose();
        DisposeHands();
    }
}
