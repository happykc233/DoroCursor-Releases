using System.Numerics;

namespace DoroCursor;

// Poses only. The caller owns elapsed time, pause/resume, the wrist target,
// release velocity, travel, contact shadows and the question / alert glyphs.
internal static class HandAct
{
    // The player's clock and all input thresholds remain at real time.
    public const float ProbeTime=1.25f, LoadTime=.80f, LeapTime=.425f;
    public const float MissTime=1.05f, RecoveryRate=.76f, IdleRate=.78f;
    public const float SearchMin=2.40f, SearchRange=1.20f;
    public static float LandTime(int kind)=>kind switch { 0=>1.10f,1=>.62f,2=>1.55f,_=>2f };
    static float U(float t)=>Math.Clamp(t,0f,1f);
    static float S(float a,float b,float t)=>Joint.Smooth(a,b,t);
    static float P(float x,float a,float b,float c,float d)=>SleepMotion.Pulse(x,a,b,c,d);
    static float B(float x,float a,float b,float c)=>P(x,a,b,b,c);
    static float Sin(float cycles)=>MathF.Sin(MathF.Tau*cycles);
    static float Side(float yaw)=>MathF.Sin(yaw)<-.001f?-1:1;
    static SleepPose Eyes(float close)=>close>0?new(SleepAct.Focus,Blink:U(close)):default;

    public static Pose Brake(float yaw,float u)
    {
        var p=new Gait().Apply(new Pose(Yaw:yaw),default,0,1,1,true,true);
        return p with { HeadRoll=Side(yaw)*.062f*Sin(.5f*u),
            LandSquash=.065f*B(u,.1f,.75f,1), Plant=1,
            HeadPitch=p.HeadPitch+.13f*S(.53f,1,u) };
    }

    public static Pose Search(Pose gait,float yaw,float u,float t,float moving)
    {
        u=U(u); moving=U(moving);
        float side=Side(yaw);
        float surprise=P(u,0,.045f,.09f,.18f);
        float tilt=P(u,.09f,.225f,.244f,.34f);
        float left=P(u,.246f,.353f,.392f,.494f);
        float right=P(u,.394f,.495f,.542f,.621f);
        float nose=P(u,.547f,.608f,.724f,.789f);
        float sniff=B(u,.61f,.638f,.661f)+B(u,.673f,.699f,.727f);
        float paw=P(u,.733f,.789f,.875f,.936f);
        float pat=B(u,.766f,.802f,.832f)+B(u,.838f,.864f,.898f);
        float focus=S(.875f,.967f,u);
        float peek=moving*(.5f+.5f*Sin(1.07f*t));
        float look=-.39f-.57f*left+.59f*right+.13f*Sin((u-.557f)*8)*nose+.29f*focus;
        float turn=side*look*(1-.53f*peek)*S(0,.085f,u);
        float pawLift=paw*.072f+pat*.025f;
        Vector4 near=side>0 ? Vector4.UnitX:Vector4.UnitY;
        var p=gait with {
            Yaw=yaw+side*(-.17f*left+.20f*right+.083f*Sin((u-.61f)*6)*nose),
            HeadYaw=turn,
            HeadRoll=side*(.35f*tilt-.14f*left+.185f*right+.111f*paw-.09f*focus),
            HeadPitch=.055f+.102f*surprise+.09f*tilt-.425f*nose+.06f*sniff-.07f*paw+.135f*focus,
            Lean=gait.Lean-.126f*surprise+.162f*nose-.079f*paw,
            Bob=gait.Bob+.022f*surprise-.056f*nose+.019f*sniff,
            Breath=.014f*Sin(t*.58f)+.015f*sniff,
            HipTurn=-.09f*turn, SpineTurn=.088f*turn,
            Bank=side*(-.043f*left+.044f*right-.079f*paw),
            Swing=gait.Swing+near*(.053f*paw+.094f*pat),
            Lift=gait.Lift+near*pawLift, Kick=near*(-1.15f*paw+.43f*pat),
            FoldPaws=true, Plant=0, Sleep=Eyes(P(u,.012f,.036f,.055f,.097f))
        };
        // Keep the original purple eyes and omega smile. The blink, head tilt
        // and floating glyph convey curiosity without the alarm expression.
        return p;
    }

    internal static bool ProbeStar(Shot s)=>s.Input.Hand && s.Cue==Cue.Probe && !s.SuppressProbeStar && StarWindow(s.Elapsed);
    internal static bool StarWindow(float elapsed)
    {
        float t=elapsed/ProbeTime;
        return MathF.Abs(t-.39f)<.052f || MathF.Abs(t-.78f)<.052f;
    }
    public static Pose Probe(float yaw,float u,bool soft=false)
    {
        u=U(u);
        float side=Side(yaw);
        Vector4 paw=side>0 ? Vector4.UnitX:Vector4.UnitY;
        float tip=P(u,.112f,.306f,.856f,.962f);
        float tap=P(u,.17f,.362f,.412f,.532f)+P(u,.598f,.753f,.806f,.965f);
        float recoil=B(u,.40f,.539f,.65f);
        var p=new Pose(Yaw:yaw,HeadYaw:side*(-.10f-.36f*tip+.184f*tap),
            HeadRoll:side*(-.09f-.205f*tip+.13f*tap+.124f*recoil), HeadPitch:.19f-.194f*tip+.13f*recoil,
            Lean:.045f*tap-.114f*recoil, Bank:-.085f*side*tip,
            Swing:paw*(.037f*tip+.155f*tap),Lift:paw*(.065f*tip+.108f*tap),
            Kick:paw*(-.935f*tip-.80f*tap),FoldPaws:true,
            Splay:-paw*(.010f*tap*side), Breath:.01f*Sin(u));
        if(soft)p=p with {
            Swing=paw*(.032f*tip+.033f*tap),Lift=paw*(.065f*tip+.085f*tap),
            Kick=paw*(-.935f*tip-.42f*tap)
        };
        return p with {Sleep=Eyes(.82f*P(u,.495f,.54f,.562f,.61f))};
    }

    public static Pose Load(float yaw,float u)
    {
        u=U(u);
        float lower=S(0,.34f,u), wiggle=P(u,.121f,.275f,.773f,.952f)*Sin((u-.121f)*2.405f);
        float spring=B(u,.76f,.932f,1);
        float side=Side(yaw);
        return new Pose(Yaw:yaw,HeadYaw:side*(-.1f-.056f*lower),HeadPitch:.19f-.206f*lower,
            HeadRoll:side*(-.09f+.055f*lower)+.053f*wiggle, Bob:-.065f*lower-.016f*spring,
            Lean:.263f*lower, HipTurn:.39f*wiggle,SpineTurn:.064f*wiggle,
            Bank:-.034f*wiggle,Plant:1,FoldPaws:true,LandSquash:.065f*lower,
            Swing:new Vector4(.112f,.112f,-.025f,-.025f)*lower,
            Splay:new Vector4(-.043f,.043f,-.04f,.04f)*lower, Sleep:Eyes(.61f*P(u,.42f,.675f,.877f,1)));
    }

    public static Pose Leap(float yaw,float u)
    {
        u=U(u);
        float launch=S(0,.248f,u),reach=S(.104f,.563f,u);
        var p=Load(yaw,1);
        return p with {
            Lean=p.Lean*(1-launch),Flip=-.306f*launch+.232f*reach,
            Bob=p.Bob*(1-launch),HeadPitch=-.023f+.092f*launch-.16f*reach,
            HeadYaw=p.HeadYaw*(1-launch),HeadRoll=p.HeadRoll*(1-launch),
            Plant=1-launch,LandSquash=p.LandSquash*(1-launch),
            Kick=new Vector4(-1.12f,-1.09f,1.05f,.86f)*launch,
            Swing=Vector4.Lerp(p.Swing,new Vector4(.12f,.143f,-.08f,-.069f),launch),
            Splay=Vector4.Lerp(p.Splay,new Vector4(-.09f,.09f,-.046f,.046f),launch),
            Lift=new Vector4(.074f,.059f,.021f,.012f)*launch};
    }

    public static Pose Miss(float yaw,float t)
    {
        t=Math.Clamp(t,0,MissTime);
        float down=P(t,0,.105f,.826f,MissTime);
        float bump=B(t,.01f,.10f,.20f);
        float shake=P(t,.144f,.217f,.448f,.61f);
        float kick=Sin((t-.17f)*4.7f)*shake;
        float look=P(t,.502f,.626f,.818f,MissTime);
        float close=P(t,.607f,.651f,.68f,.726f)+P(t,.756f,.787f,.819f,.871f);
        var hit=new Pose(Yaw:yaw,HeadYaw:-Side(yaw)*(.043f*down+.426f*look),
            HeadPitch:-.149f*down+.208f*look, HeadRoll:Side(yaw)*(.074f*look+.083f*kick),
            Lean:.196f*down, Bob:-.091f*down-.018f*bump,
            Bank:.026f*kick, FoldPaws:true, LandSquash:.146f*bump+.04f*down,
            Swing:new Vector4(.08f,.08f,-.035f,-.035f)*down,
            Splay:new Vector4(-.07f,.07f,-.039f,.039f)*down,
            Kick:new Vector4(-1.23f*down,-1.23f*down,1.15f*down+.57f*kick,1.15f*down-.57f*kick),
            Lift:new Vector4(.022f*down,.022f*down,.070f*shake+.045f*kick,.070f*shake-.045f*kick),
            Sleep:Eyes(close));
        float f=S(0,.10f,t);
        if(f>=1)return hit;
        var air=Leap(yaw,1);
        return hit with { Lean=hit.Lean*f,Flip=air.Flip*(1-f),Lift=Vector4.Lerp(air.Lift,hit.Lift,f),
            Kick=Vector4.Lerp(air.Kick,hit.Kick,f),Swing=Vector4.Lerp(air.Swing,hit.Swing,f),
            Splay=Vector4.Lerp(air.Splay,hit.Splay,f),HeadPitch=float.Lerp(air.HeadPitch,hit.HeadPitch,f) };
    }

    public static Pose Joy(float yaw,float u)
    {
        float load=B(u,.02f,.135f,.231f),hop=P(u,.159f,.308f,.61f,.765f);
        float hit=B(u,.679f,.775f,.931f);
        return new Pose(Yaw:yaw,HeadPitch:.196f*hop-.065f*hit,HeadRoll:.089f*Side(yaw)*hop,
            Bob:-.042f*(load+hit),LandSquash:.063f*load+.088f*hit,
            Flip:-.093f*hop, FoldPaws:true,
            Kick:new Vector4(-.832f,-.712f,.497f,.555f)*hop,
            Splay:new Vector4(-.06f,.06f,-.04f,.04f)*hop,
            Sleep:Eyes(P(u,.689f,.74f,.779f,.844f)));
    }

    public static Pose Land(int kind,float yaw,float t)
    {
        t=Math.Max(t,0);
        if(t>=LandTime(kind)) return new Pose(Yaw:yaw);
        if(kind==0)
        {
            // Use the original sitting rig but cancel the winding and stun effects.
            float sitAge=.66f+.259f*S(0,.238f,t)+.61f*S(.24f,.76f,t)+1.271f*S(.76f,1.1f,t);
            var p=OrbitPose.Sit(yaw,sitAge,0);
            float impact=B(t,.175f,.239f,.324f)+.27f*B(t,.344f,.395f,.45f);
            return p with { Yaw=yaw,Bank=0,HeadRoll=.066f*B(t,.43f,.617f,.9f)*Side(yaw),
                LandSquash=.129f*impact,
                Sleep=Eyes(P(t,.433f,.477f,.517f,.558f)+P(t,.58f,.633f,.672f,.732f)) };
        }
        if(kind==1)
        {
            float floatTime=1-S(.17f,.34f,t);
            float plant=P(t,.142f,.254f,.339f,.554f);
            return new Pose(Yaw:yaw,HeadPitch:-.075f*plant,Lean:.197f*plant,
                Flip:-.19f*floatTime,Plant:plant,FoldPaws:true,LandSquash:.102f*B(t,.24f,.303f,.401f),
                Kick:new Vector4(-.64f,-.60f,.79f,.70f)*floatTime,
                Swing:new Vector4(.076f,.068f,-.038f,-.038f)*plant,
                Splay:new Vector4(-.044f,.047f,-.035f,.023f)*floatTime);
        }
        bool bellyUp=kind==3;
        float side=Side(yaw);
        // Sample the old bounce / flail / head-shake with a retimed impact.
        float ph=bellyUp
            ? (t<.435f ? t : t<1.10f ? float.Lerp(.435f,.76f,(t-.435f)/.665f)
                :t<1.56f ? float.Lerp(.76f,1.45f,(t-1.1f)/.46f) :float.Lerp(1.45f,2,(t-1.56f)/.44f))
            : (t<.44f ? t : t<1.041f ? float.Lerp(.44f,1.45f,(t-.44f)/.601f)
                :t<1.23f ? float.Lerp(1.45f,1.78f,(t-1.041f)/.189f) :float.Lerp(1.78f,2,(t-1.23f)/.32f));
        var fall=Stunt.Release(new Pose(Yaw:yaw,Variant:side>0?.73f:.27f),3,ph,1);
        if(bellyUp)
        {
            // Keep the original belly-up impact and double kick, without
            // adding aerial rotations or extra rolls after a fast release.
            float effort=P(t,1.084f,1.154f,1.477f,1.561f);
            float feet=effort*Sin((t-1.1f)*4.34f);
            return fall with {
                LandSquash=Flight.Compression(t,1),
                Kick=fall.Kick*(1-effort)+new Vector4(.18f,-.11f,.63f,-.63f)*feet };
        }
        // A forepaw-first landing, then a complete forward tumble with a
        // single roll. Retain the familiar recovery head-shake from Stunt.
        float tumble=S(.541f,1.168f,t);
        float tuck=B(t,.52f,.832f,1.15f);
        float air=P(t,0,.215f,.359f,.526f);
        return fall with {
            Flip=.21f*air+MathF.Tau*tumble,
            Twist=fall.Twist*.078f,
            HeadPitch=-.54f*tuck-.09f*air,
            Bank=.071f*side*tuck,
            HeadYaw=fall.HeadYaw*(.14f+.86f*S(1.09f,1.21f,t)),
            Kick=fall.Kick*.39f+new Vector4(-.51f,-.57f,.75f,.72f)*air,
            LandSquash=Flight.Compression(t,1)+.055f*B(t,1.089f,1.155f,1.26f)
        };
    }
}
