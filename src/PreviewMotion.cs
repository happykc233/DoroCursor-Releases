using System.Numerics;
namespace DoroCursor;

// Only recorded exhibition poses are interpolated. Never invent a change of
// cursor shape, click, sleep action or attachment before its recorded tick.
internal static class PreviewMotion
{
    static float Turn(float a,float b,float t)=>a+MathF.IEEERemainder(b-a,MathF.Tau)*t;
    internal static Frame Between(Frame a,Frame b,float t)
    {
        if(t<=.000001f || a.Pose.Sleep.Act!=b.Pose.Sleep.Act ||
            (a.GripAge>=0)!=(b.GripAge>=0) || (a.ReleaseAge>=0)!=(b.ReleaseAge>=0))return a;
        float L(float x,float y)=>float.Lerp(x,y,t);
        float Age(float x,float y)=>x<0 || y<x?x:L(x,y);
        var p=a.Pose;var q=b.Pose;
        var l=p.Sleep;var r=q.Sleep;
        var sleep=l with {
            T=L(l.T,r.T),Time=L(l.Time,r.Time),Blink=L(l.Blink,r.Blink),Roll=L(l.Roll,r.Roll),
            Zzz=L(l.Zzz,r.Zzz),Dream=L(l.Dream,r.Dream),Reaction=L(l.Reaction,r.Reaction)
        };
        var pose=p with {
            Yaw=Turn(p.Yaw,q.Yaw,t),HeadYaw=L(p.HeadYaw,q.HeadYaw),HeadPitch=L(p.HeadPitch,q.HeadPitch),
            HeadRoll=L(p.HeadRoll,q.HeadRoll),Bob=L(p.Bob,q.Bob),Bank=L(p.Bank,q.Bank),
            Lean=L(p.Lean,q.Lean),Jaw=L(p.Jaw,q.Jaw),Breath=L(p.Breath,q.Breath),
            Flip=Turn(p.Flip,q.Flip,t),Twist=Turn(p.Twist,q.Twist,t),Heave=L(p.Heave,q.Heave),
            Plant=L(p.Plant,q.Plant),LandSquash=L(p.LandSquash,q.LandSquash),AirTurn=Turn(p.AirTurn,q.AirTurn,t),
            SpineTurn=L(p.SpineTurn,q.SpineTurn),HipTurn=L(p.HipTurn,q.HipTurn),WallSquash=L(p.WallSquash,q.WallSquash),
            Reach=Vector3.Lerp(p.Reach,q.Reach,t),Swing=Vector4.Lerp(p.Swing,q.Swing,t),
            Lift=Vector4.Lerp(p.Lift,q.Lift,t),Kick=Vector4.Lerp(p.Kick,q.Kick,t),Splay=Vector4.Lerp(p.Splay,q.Splay,t),
            Sleep=sleep
        };
        return a with {
            Pose=pose,Doro=Vector2.Lerp(a.Doro,b.Doro,t),Orange=Vector2.Lerp(a.Orange,b.Orange,t),
            Stretch=L(a.Stretch,b.Stretch),Squash=L(a.Squash,b.Squash),Axis=Turn(a.Axis,b.Axis,t),
            HeartAge=Age(a.HeartAge,b.HeartAge),PrevHeartAge=Age(a.PrevHeartAge,b.PrevHeartAge),
            GripAge=Age(a.GripAge,b.GripAge),StunAge=Age(a.StunAge,b.StunAge),SitAge=Age(a.SitAge,b.SitAge),
            ReleaseAge=Age(a.ReleaseAge,b.ReleaseAge),Bend=L(a.Bend,b.Bend)
        };
    }

    internal static HandGalleryFrame Hand(HandGallery clip,double seconds)
    {
        double at=(Math.Max(0,seconds)%clip.Duration)*HandGallery.Rate;
        int i=Math.Min((int)at,clip.Frames.Count-1);
        var a=clip.Frames[i];
        float t=(float)(at-i);
        if(i==clip.Frames.Count-1 || t<=.000001f)return a;
        var b=clip.Frames[i+1];
        if(a.Pointer.Kind!=b.Pointer.Kind || a.Scene?.Cue!=b.Scene?.Cue)return a;
        var model=Between(a.Model,b.Model,t);
        if(a.Scene is not Shot x || b.Scene is not Shot y)return a with {Model=model};
        float L(float u,float v)=>float.Lerp(u,v,t);
        var wrist=Vector2.Lerp(x.Wrist,y.Wrist,t);
        var u=x.Grip;var v=y.Grip;
        var grip=new GripPose(Turn(u.Angle,v.Angle,t),L(u.Stretch,v.Stretch),L(u.Grip,v.Grip),
            L(u.Slip,v.Slip),L(u.Kick,v.Kick),L(u.Rub,v.Rub),L(u.Look,v.Look),L(u.Climb,v.Climb),
            L(u.Legs,v.Legs),L(u.Blink,v.Blink),L(u.Hair,v.Hair));
        float yaw=Turn(a.Pointer.Yaw,b.Pointer.Yaw,t);
        var scene=x with {Model=model,Grip=grip,Wrist=wrist,BodyYaw=Turn(x.BodyYaw,y.BodyYaw,t),FingerYaw=yaw,
            Input=x.Input with {Tip=model.Orange},Clock=L(x.Clock,y.Clock),Elapsed=L(x.Elapsed,y.Elapsed),
            Hanging=L(x.Hanging,y.Hanging),Air=L(x.Air,y.Air),Mark=L(x.Mark,y.Mark)};
        return new(model,scene,a.Pointer with {Yaw=yaw,Wrist=a.Pointer.Wrist.HasValue?wrist:null,
            Input=a.Pointer.Input with {Position=model.Orange}});
    }
}
