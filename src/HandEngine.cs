using System.Numerics;
using static System.MathF;
namespace DoroCursor;
internal enum Cue { Orange, Wait, Approach, Brake, Search, Follow, Probe, Load, Leap, Miss, Cheer, OrangeLoad, OrangeLeap, Hold, Drop, Retake, Repounce, Touchdown, Return, Hidden }
internal readonly record struct InputPoint(Vector2 Tip, bool Hand=true, bool Left=false,bool Special=false,bool Right=false);
internal readonly record struct Shot(Frame Model, GripPose Grip, float Hanging, Vector2 Wrist, InputPoint Input, float Air,
    float Mark, Cue Cue, float Elapsed, float Clock, float Search, float Duration,int Landing,int Idle,int Clicks,bool Scramble,float Speed,float AngleRate,int Pass,float Lens=1,float Pan=373,float PanX=640,float FingerYaw=0,float BodyYaw=0,bool SuppressProbeStar=false,bool Curious=false);
internal sealed partial class HandEngine
{
    public const int H=178;
    public const int TicksPerSecond=120;
    public const float Dt=1f/TicksPerSecond;
    public static readonly RectangleF Arena=new(20,78,1240,590);
    public static readonly Vector2 Palm=HandAnchors.Offset(0,H);
    Vector2 CurrentPalm=>HandAnchors.Offset(fingerYaw,H)*HandScale;
    int fingerTick=-1;
    float fingerYaw,bodyYaw;
    public static readonly Vector2 Home=new(659,373);
    public Cue State{get;private set;}=Cue.Orange;
    public float T,SearchTime,Duration,Now;
    public int LandKind=-1,Attempts=0;
    public Vector2 Body,LastTip;
    public float Face=.91f;
    public Shot Current;
    readonly Random dice;
    readonly int seed;
    bool near,skipSearch,ready;
    int side=1, handCount;
    float gate,move,rest;
    readonly Gait gait=new();
    Vector2 running;
    Vector2 lastBody,velocity,incoming,source,priorWrist;
    GripPose grip=new(0,1);
    Pose pose;
    float air,blend,mark,remaining;
    static float S(float x)=>Joint.Smooth(0,1,x);
    static float Arc(float x)=>4*x*(1-x);
    static Vector2 Limit(Vector2 v,float l)=>v.Length()>l?Vector2.Normalize(v)*l:v;
    static Vector2 Dir(Vector2 v)=>v.LengthSquared()>.0001f?Vector2.Normalize(v):Vector2.UnitX;
    public static bool Slow(float speedH)=>speedH<.94f;
    internal RectangleF Area=Arena;
    internal float HandScale=1, Pace=1;
    internal int PhysicalHeight=H;
    Vector2 motion;
    float fallTime;
    internal Vector2 Safe(Vector2 p)
    {
        var a=Area;
        static float Fit(float v,float min,float max)=>min<=max?float.Clamp(v,min,max):(min+max)*.5f;
        return new(Fit(p.X,a.Left+133,a.Right-133),Fit(p.Y,a.Top+160,a.Bottom-131));
    }
    public HandEngine(int seed=20,Vector2? start=null)
    {
        dice=new Random(seed);
        this.seed=seed;
        Duration=HandAct.SearchMin+HandAct.SearchRange*dice.NextSingle();
        Body=lastBody=start??new Vector2(471,309);
        pose=new Pose(Yaw:Face);
    }
    Vector2 Target(Vector2 w)
    {
        if(w.X<Area.Left+190)side=-1;
        if(w.X>Area.Right-190)side=1;
        // Leave the finger visible while searching. Step in and reach from the side to tap the cuff.
        bool probe=State is Cue.Probe or Cue.Load or Cue.Leap || (State==Cue.Follow && SearchTime>=Duration);
        float reach=Curious?.728f:.763f;
        return Safe(w+new Vector2(-side*(probe?reach:1.045f)*H,-(probe?.29f:.162f)*H));
    }
    void Set(Cue s)
    {
        if(State==Cue.Probe && s==Cue.Follow)
            suppressProbeStar=HandAct.ProbeStar(Current)||suppressProbeStar;
        else if(s!=Cue.Probe)suppressProbeStar=false;
        if(Curious && s==Cue.Search)searchEntry=pose;
        State=s;T=0;source=Body;
        if(s==Cue.Retake)push=0;
        if(s==Cue.Leap){Attempts++;failed=false;remaining=0;}
        if(s is not (Cue.Orange or Cue.Wait or Cue.Approach or Cue.Follow or Cue.Search))running=default;
    }
    Vector2 flightEnd,aim;
    public SwingDynamics? Swing;
    public float HoldTime;
    int catchCount;
    bool primaryHeld;
    bool failed,hasMissed;
    float jumpLock;
    bool suppressProbeStar;
    public void ForceCatch(Vector2 w)
    {
        rememberHand=false;
        LastTip=w-CurrentPalm;
        Swing=new(LastTip,seed+catchCount++,primaryHeld,H/(float)PhysicalHeight){Angle=SwingDynamics.CatchAngle(w,Area,H)};
        HoldTime=0;
        grip=new GripPose(Swing.Angle,1);
        Body=w+grip.Offset*H;
        priorWrist=w;velocity=default;ready=true;
        Set(Cue.Hold);
    }
    float stepTime=Dt;
    void Aim(Vector2 dest)
    {
        float a=CopySign(1.10f,Abs(dest.X-Body.X)>H*.035f?dest.X-Body.X:side);
        Face=IEEERemainder(Face+float.Clamp(IEEERemainder(a-Face,Tau)*.125f,-stepTime*6.5f,stepTime*6.5f),Tau);
    }
    void Walk(Vector2 dest,float speed,bool easing=false)
    {
        // Integrate gait phase from real ground travel. Avoid recomputing phase
        // from absolute time when changing from a trot to a sprint.
        Vector2 diff=dest-Body;
        float limit=H*speed*.725f*Pace;
        if(easing)limit=Min(limit,9f*diff.Length());
        var wanted=Dir(diff)*limit;
        running+=Limit(wanted-running,H*stepTime*19f);
        Vector2 travel=Limit(running*stepTime,diff.Length());
        if(diff.LengthSquared()<.05f)travel=running=default;
        Body+=travel;
        move=float.Lerp(move,float.Clamp(travel.Length()/(Max(stepTime,.00001f)*H*3.05f),0,1),.16f);
        var basis=new Pose(Yaw:Face,Breath:.009f*Sin(Now*3.12f));
        var step=gait.Apply(basis,travel,stepTime,H,850,false,travel.LengthSquared()>.00001f);
        pose=OrbitPose.Settle(basis,step,.125f*S(move/.23f));
    }
    void BeginHand(Vector2 w)
    {
        side=Body.X<w.X?1:-1;
        gate=SearchTime=remaining=0; near=false;skipSearch=false;hasMissed=false;
        rest=0;LandKind=-1;
        if(handCount++>0)Duration=HandAct.SearchMin+HandAct.SearchRange*dice.NextSingle();
        if(Curious)StartCuriosity();
        else Set(Cue.Wait);
    }
    internal static int Grade(float speed,float rate,float wrap)=>
        speed>=9.25f?3:speed>=5 || Abs(rate)>=6?2:speed>.25f||wrap>.10f||Abs(rate)>.50f?1:0;
    void Interrupt(Vector2 tip)
    {
        if(State==Cue.Hold)
        {
            var sw=Swing!;
            float rate=sw.AngularVelocity;
            float wrap=sw.ResidualSwing(priorWrist,Area,H);
            // A final flick and a pointer change can arrive in the same sample.
            // Measure only real fingertip travel. Preserve the previous flick if
            // the pointer simply changes shape at the same position.
            var travel=tip-LastTip;
            var impulse=travel==Vector2.Zero ? sw.VelocityH*H :
                Vector2.Lerp(sw.VelocityH*H,travel/stepTime,1-Exp(-stepTime/.037f));
            float speed=impulse.Length()/H;
            // Keep the established throw direction. Grading uses one and
            // the same inertial clock for partial and full-frame movements.
            var release=travel==Vector2.Zero?velocity:Vector2.Lerp(velocity,travel/stepTime,1-Exp(-stepTime/.037f));
            // A hard flick can still cause the belly-up landing. No winding state.
            LandKind=Grade(speed,rate,wrap);
            Vector2 v=release+new Vector2(Cos(grip.Angle),-Sin(grip.Angle))*rate*H*grip.Distance;

            float len=LandKind switch{0=>0,1=>.38f,2=>1.31f,_=>1.71f};
            if(LandKind==1)len*=S(v.Length()/(H*1.1f));
            motion=Dir(v)*H*len;
            motion.Y*=.50f;
            motion.Y+=LandKind switch {0=>H*.29f,1=>H*.22f,_=>H*.29f};
            motion=Safe(Body+motion)-Body;
            fallTime=LandKind switch {0=>.22f,1=>.27f,_=>.43f};
            if(Abs(v.X)>20)Face=CopySign(.62f,v.X);
            rememberHand=LandKind>=2;
            if(rememberHand)SearchTime=0;
            Set(Cue.Drop);
        }
        else if(State==Cue.Leap){
            hasMissed=true;remaining=blend;State=Cue.OrangeLeap;
        }
        else if(State==Cue.Miss) {hasMissed=true;}
        else if(State is Cue.Load or Cue.Probe || SearchTime>1.50001f){
            Set(Cue.OrangeLoad);
        }
        else if(SearchTime>=.5f-.0001f)Set(Cue.Cheer);
        else Set(Cue.Orange);
    }
    public Shot Tick(InputPoint ip)=>Advance(ip,Dt,null);
    public Shot Advance(InputPoint ip,float step,float? yaw,Vector2? physicalTip=null)
    {
        float Dt=stepTime=step;
        Now+=Dt;T+=Dt;
        primaryHeld=ip.Left;
        if(ip.Hand&&!ip.Special){
            fingerTick=(fingerTick+1)%(20*TicksPerSecond);
            fingerYaw=yaw??Tau*fingerTick/(20*TicksPerSecond);
        }else fingerTick=-1;
        Vector2 tip=ip.Tip,w=tip+CurrentPalm;
        if(!ready){LastTip=tip;priorWrist=w;ready=true;}
        float lastBlend=blend;
        if(ip.Special)
        {
            rememberHand=false;remaining=0;Swing=null;State=Cue.Hidden;SearchTime=0;
            LastTip=tip;
            return Current=new(new Frame(Body,tip,pose,H,H/3),grip,0,w,ip,0,0,State,0,Now,0,Duration,-1,0,0,false,0,0,0);
        }
        if(State==Cue.Hidden){Body=Safe(Body);velocity=default;Set(Cue.Orange);}
        if(!ip.Hand && !rememberHand && !(Curious && CanHesitate) && State is Cue.Wait or Cue.Approach or Cue.Brake or Cue.Search or Cue.Follow or Cue.Probe or Cue.Load or Cue.Leap or Cue.Hold or Cue.Miss)
            Interrupt(tip);
        // Finish a strong-release discovery hop on the ground. If the hand
        // reappeared while airborne, go straight to that wrist when settled.
        bool discovering=State==Cue.Cheer && (rememberHand || Curious);
        if(ip.Hand && !discovering && State is Cue.Orange or Cue.Return or Cue.Cheer or Cue.OrangeLoad){
            if(rememberHand)Set(Cue.Retake);
            else BeginHand(w);
        }
        velocity=Vector2.Lerp(velocity,Limit((tip-LastTip)/Max(.00001f,Dt),15*H),1-Pow(.76f,Dt*TicksPerSecond));
        float speed=velocity.Length()/H;
        lastBody=Body;
        var target=Target(w);
        float distance=Vector2.Distance(Body,target)/H;
        float u=0,stun=-1;
        mark=blend=air=0;
        if(!Curious || !ActCurious(ip,w,target,distance,speed)) switch(State)
        {
            case Cue.Orange:
            case Cue.Return:
                blend=remaining=float.Max(0,remaining-Dt*8);
                Aim(tip);
                float pace=State==Cue.Return?float.Lerp(1.15f,4.3f,S((T-.26f)/.55f)):4.3f;
                Walk(Safe(tip-new Vector2(Math.Sign(Face)*.96f*H,.05f*H)),pace,true);
                if(State==Cue.Return && T>1.0f) Set(Cue.Orange);
                break;
            case Cue.Wait:
                Aim(w);
                gate=Slow(speed)?gate+Dt:0;
                near=distance<.29f;
                Walk(near&&Slow(speed)?Body:target,4.0f,true);
                if(gate>=.30f-.00001f){
                    if(!near)Set(Cue.Approach);
                    else if(move>.29f){incoming=Dir(Body-lastBody)*H*.13f;Set(Cue.Brake);}
                    else Set(Cue.Search);
                }
                break;
            case Cue.Approach:
                Aim(w);
                var from=Body;
                Walk(target,4.15f);
                if(distance<.155f){
                    incoming=Dir(Body-from)*H*float.Min(.165f,distance);
                    if(move>.43f)Set(Cue.Brake);else Set(Cue.Search);
                }
                break;
            case Cue.Brake:
                Body=Safe(source+incoming*(1-Pow(1-float.Min(1,T/.26f),2)));
                pose=HandAct.Brake(Face,T/.30f);
                if(T>=.30f-.00001f)Set(Cue.Search);
                break;
            case Cue.Follow:
                Aim(w);Walk(target,4.2f);mark=skipSearch?0:1;
                if(distance<.16f && speed<1.6f){
                    if(skipSearch)Set(Cue.Load);
                    else if(SearchTime>=Duration){Set(Cue.Probe);T=rest;rest=0;}
                    else Set(Cue.Search);
                }
                break;
            case Cue.Search:
                Aim(w);
                if(distance>.27f && speed>2.3f || distance>.76f){Set(Cue.Follow);mark=1;break;}
                if(distance>.19f && (w-priorWrist).LengthSquared()>.00001f)near=false;
                if(distance<.035f)near=true;
                Walk(near?Body:target,1.28f,true);
                SearchTime=float.Min(Duration,SearchTime+Dt);
                u=SearchTime/Duration;
                pose=HandAct.Search(pose,Face,u,Now,move);
                if(near)pose=pose with {HeadYaw=pose.HeadYaw+float.Clamp((w.X-Body.X)/H-side,-.19f,.19f),
                    HeadPitch=pose.HeadPitch+float.Clamp(.16f-(w.Y-Body.Y)/H,-.17f,.17f)};
                mark=S(u/.10f);
                if(SearchTime>=Duration)Set(Cue.Probe);
                break;
            case Cue.Cheer:
                Aim(tip);
                u=float.Min(T/.84f,1);
                mark=-1+S((u-.68f)/.32f);
                air=.29f*H*Arc(float.Clamp((u-.2f)/.52f,0,1));
                Body=source-new Vector2(0,air);
                pose=HandAct.Joy(Face,u);
                if(T>=.84f){
                    if(rememberHand)Set(ip.Hand?Cue.Retake:Cue.Return);
                    else if(Curious && ip.Hand){BeginHand(w);T=.30f;}
                    else Set(Curious?Cue.Return:Cue.Orange);
                }
                break;
            case Cue.Probe:
                Aim(w);mark=1;
                if(distance>.62f || distance>.22f&&speed>2.8f){rest=T;Set(Cue.Follow);break;}
                Body=Vector2.Lerp(Body,target,.086f*S(T/.136f));
                pose=HandAct.Probe(Face,float.Clamp(T/HandAct.ProbeTime,0,1),Curious);
                if(T>=HandAct.ProbeTime-.00001f)Set(Cue.Load);
                break;
            case Cue.Load:
            case Cue.OrangeLoad:
                bool fruit=State==Cue.OrangeLoad;
                if(!fruit&&distance<.28f)Body=Vector2.Lerp(Body,target-new Vector2(side*H*.21f,0),.073f*S(T/.127f));
                Aim(fruit?tip:w);
                // At the bottom edge a wide finger may put its wrist below
                // the screen. Chase the nearest reachable takeoff spot only.
                if(!fruit && distance>.28f && (w-Body).Length()>H*1.75f){skipSearch=true;Set(Cue.Follow);break;}
                if(!fruit&&distance>.42f){
                    float goal=Camera.Facing(w-Body);
                    Face+=float.Clamp(IEEERemainder(goal-Face,Tau),-Dt*9,Dt*9);
                }
                pose=HandAct.Load(Face,float.Min(1,T/HandAct.LoadTime));mark=-1;
                if(T>=HandAct.LoadTime-.00001f){
                    aim=fruit?tip:w;
                    flightEnd=fruit?Safe(aim+new Vector2(-Math.Sign(Face)*.67f*H,0)):aim+new Vector2(0,.55f*H);
                    jumpLock=Math.Sign(Face);
                    hasMissed=false;
                    Set(fruit?Cue.OrangeLeap:Cue.Leap);
                }
                break;
            case Cue.Leap:
            case Cue.OrangeLeap:
                bool fruitJump=State==Cue.OrangeLeap;
                u=float.Min(1,T/HandAct.LeapTime);
                if(!fruitJump&&!failed&&((w-aim).Length()>.62f*H || speed>4.15f&&(w-aim).Length()>.22f*H)){
                    failed=true;remaining=lastBlend;
                }
                if(failed||fruitJump)blend=remaining=float.Max(0,remaining-Dt*8);
                if(!fruitJump&&!failed){
                    grip=new GripPose(SwingDynamics.CatchAngle(w,Area,H),1);
                    flightEnd=w+grip.Offset*H;
                }
                if(failed)flightEnd=Safe(flightEnd);
                air=.59f*H*Arc(u)*(1.22f-.46f*u);
                float travel=u*(1.22f-.22f*u);
                Body=Vector2.Lerp(source,flightEnd,travel)-Vector2.UnitY*air;
                pose=HandAct.Leap(Face,u);
                if(!fruitJump&&!failed)blend=S((u-.37f)/.63f);
                mark=-1+S(u/.48f);
                if(T>=HandAct.LeapTime-.00001f){
                    if(fruitJump){Body=Safe(Body);Set(Cue.Return);}
                    else if(failed)Set(Cue.Miss);
                    else ForceCatch(w);
                }
                break;
            case Cue.Miss:
                blend=remaining=float.Max(0,remaining-Dt*8);
                Vector2 slide=Safe(source+Vector2.UnitX*jumpLock*H*.39f);
                Body=Vector2.Lerp(source,slide,1-Pow(1-float.Min(1,T*HandAct.RecoveryRate/.38f),2));
                pose=HandAct.Miss(Face,T*HandAct.RecoveryRate);
                if(T*HandAct.RecoveryRate>=HandAct.MissTime){
                    if(rememberHand)Set(ip.Hand?Cue.Retake:Cue.Return);
                    else if(hasMissed||!ip.Hand)Set(Cue.Return);
                    else {skipSearch=true;side=w.X>Body.X?1:-1;Set(Cue.Follow);}
                }
                break;
            case Cue.Hold:
                var sh=Swing!;HoldTime+=Dt;sh.Step(Dt,w,ip.Left,Area,H,tip,physicalTip);
                grip=new GripPose(sh.Angle,sh.Stretch,sh.Grip,sh.Slip,sh.Kick,sh.Rub,sh.Look,sh.Climb,sh.LegSwing,sh.Blink,sh.Hair);
                Body=w+grip.Offset*H;
                pose=new Pose(Sleep:new SleepPose(SleepAct.Focus,Blink:sh.Blink));
                blend=1;break;
            case Cue.Retake:
                if(ip.Hand)CloseIn(ip);else Set(Cue.Return);
                break;
            case Cue.Repounce:
                Pounce(ip);
                break;
            case Cue.Drop:
                var t=(T-(LandKind==0?.15f:0))*HandAct.RecoveryRate;
                if(t<0){blend=1;break;}
                u=float.Clamp(t/fallTime,0,1);
                float horizontal=LandKind>=2?float.Min(1,t/1.23f):float.Min(1,t/(fallTime+.16f));
                horizontal=1-Pow(1-horizontal,LandKind==3?1.53f:2.15f);
                float y=motion.Y*u*u;
                air=(LandKind==0?0:LandKind==1?.12f:.34f)*H*Arc(u)+(LandKind==2?Flight.Hop(t,H,1):0);
                Body=source+new Vector2(motion.X*horizontal,y-air);
                blend=1-S(t/float.Min(.25f,fallTime));
                pose=HandAct.Land(LandKind,Face,t);
                if(LandKind>=2){
                    stun=FlungFace(t);
                    if(t>=HandAct.LandTime(LandKind))Set(ip.Hand?Cue.Retake:Cue.Cheer);
                }
                else if(t>=HandAct.LandTime(LandKind))Set(Cue.Return);
                break;
        }
        LastTip=tip;priorWrist=w;
        var f=new Frame(Body,tip,pose,H,60,1,StunAge:stun,FxBounds:Rectangle.Round(Area));
        var active=State==Cue.Hold?Swing:null;
        // Unwrap a catch across the rear view. A release keeps its last heading
        // even if the pointer becomes a new hand in the middle of the fall.
        if(State!=Cue.Drop){
            bodyYaw=blend<=0 || blend>=1 ? IEEERemainder(fingerYaw,Tau)
                : bodyYaw+IEEERemainder(fingerYaw-bodyYaw,Tau);
        }
        if(State==Cue.Probe && !HandAct.StarWindow(T))suppressProbeStar=false;
        return Current=new(f,grip,blend,w,ip,air,mark,State,T,Now,SearchTime,Duration,LandKind,
            active?.Idle??0,active?.Taps??0,active?.Scrambling??false,speed,active?.AngularVelocity??0,Attempts,FingerYaw:fingerYaw,BodyYaw:bodyYaw,SuppressProbeStar:suppressProbeStar,Curious:Curious);
    }
}
