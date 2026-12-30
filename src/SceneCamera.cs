namespace DoroCursor;

// Angles are in radians, positive when dragging right. A camera advances
// only from its own visible page clock. Gesture samples use monotonic seconds.
internal class SceneCamera
{
    internal float Yaw;
    internal float Zoom {get;private set;}=1;
    internal float Velocity {get;private set;}
    internal bool Held {get;private set;}
    internal bool AutoRotating {get;private set;}
    internal bool Moving=>Velocity!=0||returnTime>0;
    internal float Idle {get;private set;}
    internal float Progress=>1-Joint.Smooth(0,.28f,returnTime);
    float startAngle,startZoom,returnTime;
    double lastMove;

    internal virtual void Interrupt()
    {
        AutoRotating=false;
        Idle=Velocity=returnTime=0;
    }
    internal void Grab(double now)
    {
        Interrupt();
        Held=true;
        lastMove=now;
    }
    internal void Drag(float deltaRadians,double now)
    {
        float dt=(float)(now-lastMove);
        if(deltaRadians==0)return;
        if(!Held)Interrupt();
        else
        {
            float speed=Math.Clamp(deltaRadians/Math.Max(.008f,dt),-10,10);
            Velocity=dt>.14f?speed:float.Lerp(Velocity,speed,1-MathF.Exp(-Math.Max(dt,.01f)/.044f));
        }
        Yaw=MathF.IEEERemainder(Yaw+deltaRadians,MathF.Tau);
        lastMove=now;
    }
    internal void Drop(double now,bool cancelled=false)
    {
        if(cancelled||now-lastMove>.09||MathF.Abs(Velocity)<.06f)Velocity=0;
        Held=false;
        Idle=0;
    }
    internal void Wheel(int delta)
    {
        Interrupt();
        Zoom=Math.Clamp(Zoom*MathF.Pow(1.135f,Math.Clamp(delta/120f,-20,20)),.7f,2.25f);
    }
    internal void Restore(float angle=0,float zoom=1,bool smooth=false)
    {
        Interrupt();
        if(smooth)
        {
            startAngle=Yaw;startZoom=Zoom;
            returnTime=.28f;
        }
        else {Yaw=angle;Zoom=zoom;}
    }
    internal void Step(float dt,bool allowAutomatic)
    {
        if(Held)return;
        if(returnTime>0)
        {
            returnTime=Math.Max(0,returnTime-dt);
            float t=Joint.Smooth(0,.28f,returnTime);
            Yaw=startAngle*t;
            Zoom=float.Lerp(1,startZoom,t);
            return;
        }
        if(Velocity!=0)
        {
            const float coast=.155f;
            float damp=MathF.Exp(-dt/coast);
            Yaw=MathF.IEEERemainder(Yaw+Velocity*coast*(1-damp),MathF.Tau);
            Velocity*=damp;
            if(MathF.Abs(Velocity)<.036f)Velocity=0;
        }
        if(!allowAutomatic)return;
        Idle+=dt;
        if(Idle<5)return;
        AutoRotating=true;
        Yaw=MathF.IEEERemainder(Yaw+MathF.Tau/20*Math.Min(dt,Idle-5),MathF.Tau);
    }
}
