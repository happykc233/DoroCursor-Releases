using System.Numerics;
using System.Drawing.Drawing2D;

namespace DoroCursor;

internal readonly record struct HandGalleryFrame(Frame Model,Shot? Scene,PointerFrame Pointer);

// Only the pointer route is scripted. The same desktop timeline decides when
// to brake, search, leap or switch targets. Cropping time never changes a tick.
internal sealed class HandGallery
{
    internal const int Rate=120,First=24;
    const int H=96,W=32;
    internal IReadOnlyList<HandGalleryFrame> Frames {get;}
    internal double Duration=>Frames.Count/(double)Rate;
    internal double PosterSeconds {get;}
    readonly Vector2 centre,span;
    internal Vector2 Centre=>centre;
    internal Vector2 Span=>span;

    internal HandGallery(int index)
    {
        if((uint)index>=12)throw new ArgumentOutOfRangeException(nameof(index));
        var timeline=new HandTimeline(20);
        var track=new PointerTrack();
        var prefs=new CursorPreferences(H,W,100);
        var all=new List<HandGalleryFrame>();
        Rectangle desktop=new(0,0,1280,800);
        var start=new Vector2(index==2?163:472,410);
        var tip=new Vector2(index==2?1115:770,375);
        bool hand=false;
        int changed=-1,back=-1,moved=-1;
        Cue? trigger=index switch {6=>Cue.Approach,7 or 10=>Cue.Search,8=>Cue.Probe,9=>Cue.Load,_=>null};
        for(int tick=0;tick<Rate*17;tick++)
        {
            if(tick==76)hand=true;
            Vector2 p=Vector2.Round(Vector2.Lerp(start,tip,Math.Clamp((tick-52)/24f,0,1)));
            var prior=timeline.Scene;
            if(trigger!=null && changed<0 && prior is Shot s && s.Cue==trigger &&
                s.Elapsed>=(index switch {6=>.12f,8=>.45f,9=>.23f,_=>.64f}))
            {
                changed=tick;
                hand=false;
            }
            if(index==10 && back<0 && prior is {Cue:Cue.Cheer,Elapsed:>=.33f})
            {
                back=tick;
                hand=true;
            }
            if(index==3 && moved<0 && prior is {Cue:Cue.Search,Elapsed:>=.55f})moved=tick;
            if(moved>=0)p+=Vector2.Round(new Vector2(100,20)*Math.Min(1,(tick-moved)/21f));
            if(index==11 && tick>=76)
            {
                int t=tick-76;
                hand=t>=252 || t%84<65;
                p+=Vector2.Round(new Vector2(-152,28)*Math.Min(1,t/252f));
            }
            var pointer=track.Record(new(p,desktop,tick/(double)Rate,false),hand?PointerKind.Hand:PointerKind.Arrow,H,W);
            var model=timeline.Step(pointer,prefs);
            all.Add(new(model,timeline.Scene,pointer));
            if(index==11 && tick>=76+Rate*4)break;
            if(index is >=6 and <=9 && changed>=0 && tick-changed>Rate*2.6)break;
            if(timeline.Scene is {Cue:Cue.Hold,Elapsed:>=1.25f})break;
        }

        int At(Cue cue)=>all.FindIndex(x=>x.Scene?.Cue==cue);
        int focus=index switch
        {
            0=>At(Cue.Hold),1=>At(Cue.Brake),2=>At(Cue.Approach),3=>At(Cue.Search),
            4=>At(Cue.Probe),5=>At(Cue.Load),10=>back,11=>76,_=>changed
        };
        if(focus<0)focus=76;
        int from=index switch {0 or 11=>0,1=>focus-48,>=6 and <=10=>focus-115,_=>focus-24};
        from=Math.Max(0,from);
        int to=index switch {1=>focus+164,2=>At(Cue.Search)+39,3=>At(Cue.Probe)+15,4=>At(Cue.Load)+23,_=>all.Count};
        if(to<=focus)to=focus+Rate*2;
        var clip=all.GetRange(from,Math.Min(all.Count,to)-from);
        Frames=clip;
        int poster=index switch
        {
            0=>focus+92,1=>focus+60,2=>At(Cue.Search)-48,3=>focus+156,4=>focus+58,
            5=>At(Cue.Leap)+19,6 or 7=>At(Cue.Cheer)+46,8=>focus+5,9=>At(Cue.OrangeLeap)+24,
            10=>focus+5,11=>focus+130,_=>focus
        };
        PosterSeconds=(Math.Clamp(poster<0?focus:poster,from,from+clip.Count-1)-from)/(double)Rate;
        Vector2 lo=new(float.MaxValue),hi=new(float.MinValue);
        foreach(var a in clip)
        {
            var f=a.Model;
            var extra=Math.Abs(a.Scene?.Mark??0)>.01f?1.46f:.86f;
            lo=Vector2.Min(lo,Vector2.Min(f.Doro-new Vector2(.81f,extra)*H,f.Orange-new Vector2(.33f)*H));
            hi=Vector2.Max(hi,Vector2.Max(f.Doro+new Vector2(.81f,.85f)*H,f.Orange+new Vector2(.33f,.67f)*H));
        }
        centre=(lo+hi)*.5f;
        span=hi-lo;
    }

    internal HandGalleryFrame Sample(double seconds)=>
        Frames[Math.Min(Frames.Count-1,(int)((Math.Max(0,seconds)%Duration)*Rate+1e-8))];

    static (Bitmap,Bitmap) Pair(Renderer renderer,PetCanvas canvas,Frame f,Shot? scene,float angle,float turn,bool left)
    {
        Bitmap pointer=null!,actor=null!;
        Parallel.Invoke(
            ()=>actor=scene is Shot s?canvas.Actor(renderer,s,angle):canvas.Render(renderer,f),
            ()=>pointer=renderer.DrawFinger(f,turn,left));
        return (pointer,actor);
    }

    internal void Paint(Graphics g,Renderer renderer,PetCanvas canvas,RectangleF area,
        HandGalleryFrame frame,float yaw=0,float zoom=1,bool shadow=false)
    {
        var f=frame.Model;
        var scene=frame.Scene;
        bool hand=frame.Pointer.Kind==PointerKind.Hand;
        float turn=frame.Pointer.Yaw+yaw;
        float angle=yaw;
        if(scene is {Hanging:>0} hanging)
        {
            // The suspended puppet is skinned in eye space. Rotate both meshes
            // around their common wrist instead of applying the camera twice.
            angle=0;
            var wrist=f.Orange+HandAnchors.Offset(turn,HandAnchors.Size(W));
            if(hand)f=f with {Doro=f.Doro+wrist-hanging.Wrist};
            scene=hanging with {Model=f,Wrist=wrist,BodyYaw=hanging.BodyYaw+yaw};
        }
        else if(hand && yaw!=0 && scene is {Cue:Cue.Probe or Cue.Load} tap)
        {
            // Rotate the two contact points as one scene. Without this,
            // rotating the exhibition moves the tapping paw off the cuff.
            float blend=tap.Cue==Cue.Probe?Joint.Smooth(0,.24f,tap.Elapsed):1-Joint.Smooth(0,.27f,tap.Elapsed);
            var wrist=f.Orange+HandAnchors.Offset(turn,HandAnchors.Size(W));
            var axis=new Vector3(tap.Wrist.X-f.Doro.X,0,.47f*H);
            var rotation=Matrix4x4.CreateRotationY(yaw);
            var drift=Camera.Project(Vector3.Transform(axis,rotation)-axis);
            var shift=(drift-(wrist-tap.Wrist))*(.5f*blend);
            f=f with {Doro=f.Doro-shift,Orange=f.Orange+shift};
            scene=tap with {Wrist=wrist+shift,Model=f};
        }
        if(renderer.Studio)renderer.SetView(angle,MathF.PI/4);
        float margin=H*.43f*Joint.Smooth(0,.85f,MathF.Abs(MathF.Sin(yaw/2)));
        float scale=Math.Min(area.Width/(span.X+margin),area.Height/(span.Y+margin))*zoom;
        if(shadow)
        {
            float x=area.Left+area.Width/2+(f.Doro.X-centre.X)*scale;
            float y=area.Top+area.Height/2+(f.Doro.Y-centre.Y)*scale;
            float h=f.DoroHeight*scale;
            float floor=Math.Min(area.Bottom-h*.12f,y+h*.57f+(scene?.Air??0)*scale);
            var saved=g.Save();
            g.SetClip(area,CombineMode.Intersect);
            SettingsWindow.Shadow(g,x,floor,h*.94f,h*.16f,76);
            g.Restore(saved);
        }
        int density=scale>=2.4f?3:scale>=1.12f?2:1;
        if(density>1)
        {
            f=f with {Doro=f.Doro*density,Orange=f.Orange*density,DoroHeight=H*density,OrangeWidth=W*density,
                FxBounds=new(0,0,1280*density,800*density)};
            if(scene is Shot original)scene=original with {Model=f,Wrist=original.Wrist*density,Air=original.Air*density,
                Input=original.Input with {Tip=f.Orange}};
        }
        Bitmap pointer,actor;
        // Once she grips the cuff the actor needs the finger's depth buffer.
        // Otherwise the two meshes can be rendered independently.
        if(renderer.ParallelBody && hand && scene is not {Hanging:>=.75f})
            (pointer,actor)=Pair(renderer,canvas,f,scene,angle,turn,frame.Pointer.Input.Left);
        else
        {
            pointer=hand?renderer.DrawFinger(f,turn,frame.Pointer.Input.Left):renderer.Orange(f);
            actor=scene is Shot s?canvas.Actor(renderer,s,angle):canvas.Render(renderer,f);
        }
        var state=g.Save();
        g.SetClip(area,CombineMode.Intersect);
        g.TranslateTransform(area.Left+area.Width/2,area.Top+area.Height/2);
        g.ScaleTransform(scale/density,scale/density);
        g.TranslateTransform(-centre.X*density,-centre.Y*density);
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        void Put(Bitmap b,Vector2 point)=>g.DrawImage(b,MathF.Round(point.X)-b.Width/2,MathF.Round(point.Y)-b.Height/2,b.Width,b.Height);
        bool grip=hand && scene is {Hanging:>=.75f};
        if(grip)Put(pointer,renderer.Finger.Centre);
        Put(actor,f.Doro);
        if(!grip)Put(pointer,hand?renderer.Finger.Centre:f.Orange);
        g.Restore(state);
    }
}
