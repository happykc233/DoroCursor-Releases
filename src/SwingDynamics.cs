using System;
using System.Drawing;
using System.Numerics;
namespace DoroCursor;

// One instance per wrist catch. All forces and click slop are measured relative to
// the rendered pet height. The demo and the interactive preview use 120 Hz input.
internal sealed class SwingDynamics
{
    public float Angle, AngularVelocity, Stretch=1, Grip, Slip, Kick, Rub, Look, Climb, LegSwing, Blink, Hair;
    public int Idle, Taps;
    public bool Scrambling;
    public float Speed => velocity.Length();
    internal Vector2 VelocityH=>velocity;

    readonly Random random;
    readonly int[] bag = {1,2,3,4};
    readonly double[] taps = new double[5];
    int nextIdle=4, bottomSide, priorIdle;
    Vector2 last, velocity, press;
    double now, pressedAt, stillAt, idleAt, blinkAt, nextAt, lastUp=-100, scrambleAt=-100;
    bool held, dragged;
    float kickPhase, stretchVelocity;
    public const float MaxSwing=1.36f; // ~78 degrees away from borders
    static float Follow(float current,float goal,float dt,float time)=>
        current+(goal-current)*(1-MathF.Exp(-dt/time));
    static float Clamp(float x)=>Math.Clamp(x,0,1);
    static float Ease(float x) { x=Clamp(x);return x*x*(3-2*x); }
    static float Pulse(float t,float start,float finish,float ramp)=>
        Ease((t-start)/ramp)*Ease((finish-t)/ramp);

    readonly float pixel;
    public SwingDynamics(Vector2 tip,int seed,bool preHeld=false,float pixel=1)
    {
        // A down event outside the grip cannot become a tap on release.
        held=dragged=preHeld;
        this.pixel=pixel;
        // A short weight transfer on catch. The paw contact point stays fixed.
        stretchVelocity=5.6f;
        last=tip;
        random=new Random(seed);
        nextAt=3+3*random.NextDouble();
        blinkAt=.8+random.NextDouble();
    }

    public void Step(float dt, Vector2 wrist, bool left, RectangleF area, float h, Vector2 input, Vector2? physicalTip=null)
    {
        if(dt<=0 || h<=0)return;
        now+=dt;
        // Turning the 3D hand moves the wrist relative to the finger. Only
        // actual mouse travel contributes to drag and inertia.
        Vector2 delta=input-last;
        last=input;
        Vector2 before=velocity;
        velocity=Vector2.Lerp(before,delta/(h*dt),1-MathF.Exp(-dt/.037f));
        Vector2 acceleration=(velocity-before)/dt;
        bool tap=physicalTip.HasValue?Clicks(left,physicalTip.Value,h/pixel,1):Clicks(left,input,h,pixel);
        Swing(dt,wrist,area,h,acceleration);
        Poses(dt,left,tap,delta.Length()/h,acceleration);
    }

    // Zero is straight down. Only sideways input excites the pendulum.
    // The upright hand and body still turn together about the vertical axis.
    void Swing(float dt,Vector2 w,RectangleF area,float h,Vector2 acceleration)
    {
        float wind=-1.19f*MathF.Tanh(velocity.X/4.3f)-.16f*MathF.Tanh(acceleration.X/42);
        float goal=Inward(w,area,h,wind);
        float clearance=MathF.Min(MathF.Min(w.X-area.Left,area.Right-w.X),
                                  MathF.Min(w.Y-area.Top,area.Bottom-w.Y))/h;
        float near=Ease((1.45f-clearance)/.70f);
        float omega=AngularVelocity;
        // Screen edges can require a steeper resting pose. Always return via
        // the bottom of the arc, even when switching from one corner to the other.
        float limit=MathF.Max(MaxSwing,MathF.Abs(goal));
        float outward=Angle*omega>0 ? Ease((MathF.Abs(Angle)-limit+.26f)/.26f) : 0;
        float damping=4.4f+6.4f*Ease(Speed/.92f)+near*8+outward*24;
        float force=(106+near*60)*(goal-Angle)-damping*omega;
        AngularVelocity=Math.Clamp(omega+force*dt,-14.35f,14.35f);
        float next=Angle+(omega+AngularVelocity)*.5f*dt;
        // A shrinking edge allowance must not snap the body to the new limit.
        float bound=MathF.Max(limit,MathF.Abs(Angle));
        Angle=Math.Clamp(next,-bound,bound);
        if(Angle!=next && Angle*AngularVelocity>0)AngularVelocity=0;
    }

    public static float CatchAngle(Vector2 w, RectangleF area, float h)
    {
        float bottom=(area.Bottom-w.Y)/h;
        if(bottom>=1.277f)return 0;
        float side=w.X<=area.Left+area.Width*.5f?1:-1;
        return side*MathF.Acos(Math.Clamp((bottom-.613f)/.664f,-.75f,1));
    }

    float Inward(Vector2 w, RectangleF area, float h, float wind,bool resting=false)
    {
        // Anticipate rather than snap to an edge. Remember which shoulder is
        // inward while traversing the bottom, to avoid flipping at mid-screen.
        Vector2 p=resting?w:w+Vector2.Clamp(.09f*h*velocity,new(-.37f*h),new(.37f*h));
        // Do not lean to one side on a tight, fast circle in the centre.
        // Predict the bottom edge only as the wrist actually approaches it.
        if(p.Y>w.Y)p.Y=float.Lerp(w.Y,p.Y,Ease((1.31f-(area.Bottom-w.Y)/h)/.30f));
        float left=(p.X-area.Left)/h, right=(area.Right-p.X)/h, down=(area.Bottom-p.Y)/h;
        if(down>=1.31f) bottomSide=0;
        else if(bottomSide==0) bottomSide=left<=right?1:-1;
        if(bottomSide!=0 && left<1.30f) bottomSide=1;
        if(bottomSide!=0 && right<1.30f) bottomSide=-1;
        float min=MathF.Asin(Math.Clamp((.52f-left)/.68f,-1,.85f));
        float max=-MathF.Asin(Math.Clamp((.52f-right)/.68f,-1,.85f));
        float goal=Math.Clamp(wind,MathF.Min(min,max),MathF.Max(min,max));
        if(bottomSide!=0)
        {
            float limit=MathF.Acos(Math.Clamp((down-.613f)/.664f,-.75f,1));
            goal=bottomSide>0?MathF.Max(goal,limit):MathF.Min(goal,-limit);
        }
        return goal;
    }

    // A pet leaning inwards to clear a border can be completely still.
    public float ResidualSwing(Vector2 w,RectangleF area,float h)
        =>MathF.Abs(Angle-Inward(w,area,h,0,true));

    bool Clicks(bool left,Vector2 tip,float h,float unit)
    {
        if(left&&!held) { press=tip; pressedAt=now; dragged=false; }
        if(held && Vector2.Distance(press,tip)>MathF.Max(.055f*h,4*unit))dragged=true;
        if(!Scrambling)
            while(Taps>0 && now-taps[0]>3.000001)
            {
                --Taps;
                Array.Copy(taps,1,taps,0,Taps);
            }
        bool tap=!left && held && !dragged && now-pressedAt<=.420001 && !Scrambling;
        if(!left&&held)lastUp=now;
        held=left;
        if(tap)
        {
            taps[Taps++]=now;
            if(Taps==5) { scrambleAt=now; Scrambling=true; }
        }
        if(Scrambling && (now-scrambleAt)*HandAct.RecoveryRate>=.86) { Scrambling=false; Taps=0; }
        return tap;
    }

    int PickIdle()
    {
        if(nextIdle==4)
        {
            random.Shuffle(bag);
            if(bag[0]==priorIdle) (bag[0],bag[1])=(bag[1],bag[0]);
            nextIdle=0;
        }
        return priorIdle=bag[nextIdle++];
    }

    void Poses(float dt, bool left,bool tap,float travel,Vector2 a)
    {
        float scramble=(float)(now-scrambleAt)*HandAct.RecoveryRate, up=(float)(now-lastUp);
        bool busy=left || tap || Scrambling || travel>.004f || Speed>.08f || MathF.Abs(AngularVelocity)>.55f;
        if(busy)
        {
            if(Idle!=0) { Idle=0; nextAt=3+3*random.NextDouble(); }
            stillAt=now;
        }
        else if(now-stillAt>=nextAt)
        {
            Idle=PickIdle(); idleAt=stillAt=now; nextAt=3+3*random.NextDouble();
        }
        float t=(float)(now-idleAt)*HandAct.IdleRate;
        if(t>1.68f)Idle=0;
        float startle=Pulse(scramble,0,.85f,.12f);
        float catchGrip=Pulse((float)now,0,.34f,.095f)*.67f;
        float F(float current,float goal,float time=.055f)=>Follow(current,goal,dt,time);
        Rub=F(Rub,Idle==2?Pulse(t,0,1.43f,.22f)*(.68f-.32f*MathF.Cos(10.4f*t)):0);
        Look=F(Look,Idle==3?Pulse(t,0,1.49f,.35f):0);
        float climb=Idle==4?Ease(t/.55f)*(1-Ease((t-.65f)/.94f)):0;
        Climb=F(Climb,MathF.Max(climb,Pulse(scramble,.35f,.82f,.23f)));
        Kick=F(Kick,startle,.035f);
        float lively=Clamp(.084f*Speed+.064f*MathF.Abs(AngularVelocity));
        kickPhase+=dt*(3.35f+7*lively+19*Kick);
        float step=Idle==1?Pulse(t,0,1.65f,.25f)*MathF.Sin(11.6f*t):0;
        LegSwing=F(LegSwing,Math.Clamp(step+(.14f+.53f*lively+.86f*Kick)*MathF.Sin(kickPhase),-1,1),.018f);
        Hair=F(Hair,MathF.Tanh(AngularVelocity*.11f+velocity.X*.14f+.006f*a.X),.064f);
        Grip=F(Grip,MathF.Max(left?1:lively*.8f,MathF.Max(catchGrip,MathF.Max(Kick,.7f*Climb))),.033f);
        float slide=Scrambling?.14f*(1-Ease((scramble-.22f)/.46f)):Taps*.022f;
        Slip=F(Slip,slide,slide>Slip?.042f:.11f);
        float bounce=up<.56f?.081f*MathF.Sin(23*up)*MathF.Exp(-5.1f*up):0;
        float target=1+(left?-.112f:bounce)+lively*.079f-.11f*MathF.Tanh(velocity.Y/4+.014f*a.Y);
        stretchVelocity+=dt*((target-Stretch)*1470-43*stretchVelocity);
        Stretch=Math.Clamp(Stretch+stretchVelocity*dt,.81f,1.22f);
        if(now>blinkAt+.16)blinkAt=now+2.1+1.8*random.NextDouble();
        Blink=MathF.Max(Pulse((float)(now-blinkAt),0,.16f,.071f),Ease((Rub-.10f)/.22f));
    }
}
