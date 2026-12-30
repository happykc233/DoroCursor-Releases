using System.Numerics;
using static DoroCursor.Joint;

namespace DoroCursor;

// All channels are sampled from the controller clock. Replaying a frame or
// resuming after the cursor was hidden cannot advance the pose.
internal readonly struct SleepMotion
{
    internal readonly float LidL, LidR, Tilt, Paw, Pitch, Hair;
    internal readonly int Side;
    internal readonly float Yawn,Shake,Inhale,Arch,Squint;
    internal readonly float Roll,Belly,PulseBreath,Chew,Joy,Twitch,Lag;
    internal readonly float Rub,Scrub,Frown,Pout,Alarm,Jump,Impact,AngledEyes;
    internal readonly float Sit,Lie,Extend,Nod,Bun,Heavy,Gaze,Back;
    internal static float Pulse(float t,float a,float b,float c,float d)=>
        Smooth(a,b,t)*Smooth(d,c,t);

    public SleepMotion(in Pose p)
    {
        var s=p.Sleep;
        float t=s.T;
        Side=MathF.Sin(p.Yaw)<-.001f ? 1 : -1;
        LidL=LidR=s.Blink;
        if(s.Act==SleepAct.Question)
        {
            LidL=LidR=Pulse(t,.006f,.023f,.032f,.055f)+Pulse(t,.071f,.090f,.101f,.135f);
            float tilt=Pulse(t,.139f,.323f,.875f,.997f);
            float breathe=MathF.Sin(s.Time*2.35f);
            Tilt=-Side*(tilt*(.304f+.018f*breathe)+.032f*Pulse(t,.27f,.313f,.318f,.376f));
            Pitch=(.077f+.015f*breathe)*tilt;
            Paw=Pulse(t,.295f,.436f,.813f,.939f);
            Hair=Side*(.026f*Pulse(t,.166f,.258f,.275f,.385f)-.012f*Pulse(t,.282f,.375f,.381f,.455f)
                -.024f*Pulse(t,.863f,.929f,.938f,1));
        }
        else if(s.Act==SleepAct.Yawn)
        {
            float inhale=Pulse(t,.151f,.366f,.457f,.696f);
            float shake=Smooth(.668f,.725f,t)*Smooth(.991f,.914f,t);
            Yawn=Pulse(t,.237f,.485f,.563f,.742f);
            Inhale=inhale;
            Squint=Pulse(t,.275f,.477f,.631f,.819f);
            LidL=LidR=.51f*Pulse(t,.01f,.189f,.22f,.397f)
                +.185f*Pulse(t,.071f,.121f,.13f,.182f);
            LidL=LidR=LidL+(1-LidL)*Pulse(t,.212f,.425f,.611f,.822f);
            Shake=.201f*shake*MathF.Sin((t-.672f)*MathF.Tau*6.23f);
            Pitch=.231f*inhale+.092f*Yawn;
            Tilt=-.088f*inhale+.43f*Shake;
            Hair=-.035f*shake*MathF.Sin((t-.692f)*MathF.Tau*6.23f);
            Bun=.021f*shake*MathF.Cos((t-.683f)*MathF.Tau*6.23f);
        }
        else if(s.Act==SleepAct.Stretch)
        {
            Extend=Pulse(t,.018f,.294f,.804f,.992f);
            Lie=Pulse(t,.19f,.496f,.738f,.94f);
            Arch=Pulse(t,.316f,.531f,.698f,.868f);
            Bun=.019f*Arch*MathF.Cos((t-.526f)*MathF.Tau*24.6f);
            Pitch=-.307f*Lie+.023f*Arch*MathF.Sin(t*MathF.Tau*20.7f);
            Tilt=.041f*Arch;
            LidL=LidR=Pulse(t,.259f,.434f,.678f,.871f);
            Squint=Lie;
            Back=.089f*Smooth(.35f,.90f,MathF.Cos(p.Yaw))*Extend;
        }
        else if(s.Act==SleepAct.Nod)
        {
            float dip=Pulse(t,.579f,.642f,.646f,.697f);
            float sag=Pulse(t,.04f,.60f,.64f,.704f);
            float up=Pulse(t,.66f,.704f,.708f,.79f);
            LidL=LidR=Math.Max(Pulse(t,.084f,.15f,.162f,.223f),
                Math.Max(Pulse(t,.288f,.373f,.409f,.476f),Pulse(t,.455f,.604f,.648f,.688f)));
            Nod=.22f*sag+.31f*dip-.183f*up;
            Pitch=-Nod;
            Tilt=-.071f*sag+.04f*up;
            Hair=.021f*Pulse(t,.625f,.677f,.685f,.764f);
            Bun=.022f*(dip-up);
        }
        else if(s.Act is SleepAct.Rub or SleepAct.Grumpy or SleepAct.Startle)
        {
            if(s.Act==SleepAct.Rub)
            {
                // Forepaw sweeps over the cheek twice, then both paws reach
                // forward as the spine arches for a final sleepy stretch.
                float rise=Smooth(.109f,.269f,t);
                float lengthen=Pulse(t,.483f,.645f,.73f,.926f);
                Rub=Pulse(t,.157f,.262f,.433f,.539f);
                Scrub=Rub*MathF.Sin((t-.236f)*MathF.Tau*10.7f);
                Arch=.85f*lengthen;
                Sit=Smooth(.688f,.504f,t);
                Extend=(1-.565f*Rub)*Smooth(.975f,.731f,t);
                Lie=1-.727f*rise+.727f*lengthen-.273f*Smooth(.727f,.948f,t);
                float closed=1-.414f*Smooth(.019f,.139f,t)-.586f*Smooth(.78f,.949f,t);
                closed=float.Lerp(closed,1,lengthen);
                LidL=Side<0?float.Lerp(closed,1,Rub):closed;
                LidR=Side>0?float.Lerp(closed,1,Rub):closed;
                Squint=.46f*lengthen;
                Pitch=-.298f*Lie+.056f*Rub;
                Tilt=Side*(-.109f*Rub+.022f*Scrub);
                Hair=.014f*Scrub;
                Bun=.024f*lengthen*MathF.Sin(t*94);
            }
            else if(s.Act==SleepAct.Grumpy)
            {
                float protest=Pulse(t,.269f,.341f,.491f,.591f);
                Frown=Pulse(t,.126f,.28f,.896f,.995f);
                Pout=Pulse(t,.451f,.605f,.833f,.99f);
                Sit=Smooth(.85f,.605f,t);
                Extend=Smooth(.86f,.517f,t);
                Lie=1-.405f*Smooth(.073f,.27f,t)-.595f*Smooth(.551f,.832f,t);
                // The two folds relax together before either iris is exposed.
                AngledEyes=Smooth(.93f,.88f,t);
                LidL=LidR=Smooth(.997f,.93f,t);
                Shake=.347f*protest*MathF.Sin((t-.266f)*MathF.Tau*6.08f);
                Pitch=-.298f*Lie-.127f*Frown;
                Tilt=-Side*.157f*Pulse(t,.079f,.179f,.241f,.356f)+Shake*.27f;
                Hair=-.045f*protest*MathF.Sin((t-.293f)*MathF.Tau*6.08f);
                Bun=.031f*protest*MathF.Cos((t-.297f)*MathF.Tau*6.08f);
            }
            else
            {
                // Analytic ballistic ascent and descent with a short secondary bounce.
                float flight=Math.Clamp((t-.075f)/.549f,0,1);
                float bounce=Math.Clamp((t-.686f)/.195f,0,1);
                Jump=1.47f*flight*(1-flight)+.181f*bounce*(1-bounce);
                Impact=.182f*Pulse(t,.579f,.646f,.658f,.757f)+.049f*Pulse(t,.858f,.89f,.899f,.974f);
                Alarm=Pulse(t,.001f,.094f,.642f,.889f);
                LidL=LidR=Smooth(.077f,0,t)+Pulse(t,.673f,.751f,.771f,.859f);
                Chew=.493f*Alarm;
                Lie=Sit=Extend=Smooth(.195f,.044f,t);
                Pitch=-.298f*Lie+.174f*Alarm;
                Hair=-.031f*Jump;
                Bun=-.043f*Pulse(t,.033f,.177f,.225f,.436f)+.055f*Pulse(t,.416f,.60f,.643f,.71f)
                    -.027f*Pulse(t,.644f,.721f,.741f,.811f);
            }
            Heavy=Smooth(.178f,0,t);
            PulseBreath=Heavy*MathF.Sin((s.Time-90)*(MathF.Tau/4.6f));
            Hair+=.009f*PulseBreath;
            Bun+=.013f*PulseBreath;
            Back=.082f*Smooth(.35f,.90f,MathF.Cos(p.Yaw))*Extend;
        }
        else if(s.Act is SleepAct.Lie or SleepAct.Eyelids or SleepAct.Asleep or SleepAct.Unroll)
        {
            float descent=s.Act==SleepAct.Lie?t:1;
            float blink=s.Act==SleepAct.Eyelids?t:s.Act is SleepAct.Asleep or SleepAct.Unroll ? 1:0;
            Sit=Smooth(.025f,.342f,descent);
            Extend=Smooth(.328f,.625f,descent);
            Lie=Smooth(.508f,.80f,descent);
            float lag=Smooth(.73f,.789f,descent)*Smooth(1,.837f,descent);
            Bun=.032f*lag*MathF.Sin((descent-.803f)*40);
            Hair=.027f*lag*MathF.Sin((descent-.787f)*42);
            Pitch=-.298f*Lie+.093f*Sit*(1-Lie);
            LidL=LidR=.11f*Sit+.24f*Lie+.65f*Smooth(.016f,.229f,blink)-
                .555f*Pulse(blink,.235f,.335f,.348f,.529f)-
                .327f*Pulse(blink,.532f,.624f,.643f,.875f);
            Gaze=p.HeadYaw*Lie;
            Heavy=Smooth(.035f,.79f,blink);
            PulseBreath=Heavy*MathF.Sin((s.Time-90)*(MathF.Tau/4.6f));
            Roll=s.Roll;
            Belly=Smooth(.10f,.91f,Roll);
            Lag=4*Roll*(1-Roll);
            Pitch-=.852f*Belly;
            Tilt=.147f*Lag-.089f*Belly;
            Hair+=.009f*PulseBreath+.032f*Lag;
            Bun+=.013f*PulseBreath-.018f*Lag;
            // A tap changes only the current expression. Keep roll, breathing
            // and the sleeping anchor even when the fourth tap shakes her head.
            if(s.Tap is 1 or 2)
            {
                float d=s.Reaction;
                Chew=.428f*Pulse(d,.009f,.086f,.118f,.199f)
                    +.349f*Pulse(d,.208f,.273f,.303f,.369f);
                Joy=Pulse(d,.326f,.466f,.702f,.984f);
                Squint=.916f*Joy;
                Pitch+=.031f*Chew+.026f*Joy;
                Tilt+=.044f*Joy;
            }
            else if(s.Tap is 3 or 4)
            {
                float d=s.Reaction;
                float protest=Pulse(d,.029f,.184f,.721f,.989f);
                Frown=(s.Tap==3?.827f:1)*protest;
                AngledEyes=Pulse(d,0,.075f,.818f,1);
                if(s.Tap==4)
                {
                    float no=Pulse(d,.015f,.148f,.546f,.762f);
                    Shake=.165f*no*MathF.Sin((d-.046f)*MathF.Tau*2.755f);
                    Hair-=.035f*no*MathF.Sin((d-.092f)*MathF.Tau*2.755f);
                    Bun+=.028f*no*MathF.Cos((d-.105f)*MathF.Tau*2.755f);
                    Tilt+=.478f*Shake;
                    Pout=.627f*protest;
                }
            }
            else if(s.Dream>0)
            {
                float d=s.Dream;
                Chew=.361f*Pulse(d,.061f,.184f,.213f,.317f)+.281f*Pulse(d,.32f,.448f,.473f,.605f);
                Joy=s.Smile ? Pulse(d,.507f,.699f,.810f,.984f) : 0;
                Squint=Joy;
                Twitch=Pulse(d,.062f,.130f,.151f,.230f)+.79f*Pulse(d,.241f,.30f,.314f,.41f);
            }
            Back=.082f*Smooth(.35f,.90f,MathF.Cos(p.Yaw))*Extend;
        }
    }

    internal Pose Apply(in Pose p) => p with
    {
        HeadRoll=p.HeadRoll+Tilt, HeadPitch=p.HeadPitch*(1-Lie)+Pitch,
        HeadYaw=p.HeadYaw*(1-.62f*Paw)*(1-Lie)+Shake,
        Breath=.052f*Inhale+(1-Heavy)*p.Breath+.019f*PulseBreath,
        Bank=p.Bank+Roll*(MathF.PI-.137f),
        Heave=p.Heave-.202f*Belly+.013f*Lag+Jump,
        LandSquash=p.LandSquash+Impact,
        Splay=p.Splay+new Vector4(-.192f,.192f,-.147f,.147f)*Jump,
        Swing=p.Swing+new Vector4(.177f,.158f,-.141f,-.116f)*Jump
    };
}

internal readonly struct SleepSkin
{
    readonly SleepMotion motion;
    readonly Matrix4x4 paw;
    readonly Vector3 anchor;
    readonly (float Sin,float Cos) frontAngle,rearAngle;
    internal SleepSkin(in SleepMotion motion, in Matrix4x4 head)
    {
        this.motion=motion;
        if(motion.Extend>0)frontAngle=MathF.SinCos(-1.51f*motion.Extend+1.88f*motion.Belly);
        if(motion.Sit>0)rearAngle=MathF.SinCos(1.07f*motion.Sit-.667f*motion.Belly);
        if(motion.Rub>0)
        {
            Vector3 eye=new(motion.Side*.128f,motion.Side<0?.520f:.497f,motion.Side<0?.445f:.459f);
            var target=Vector3.Transform(eye-Skeleton.Neck,head)+Skeleton.Neck;
            target.Y-=.284f*motion.Lie-.044f;
            target.Z-=.032f*motion.Lie+.102f*motion.Lie+motion.Back-.067f;
            target.X+=motion.Side*(.005f+.039f*motion.Scrub);
            target.Y+=motion.Scrub*.024f;
            anchor=target;
            paw=Matrix4x4.CreateRotationX(-2.835f)*Matrix4x4.CreateRotationZ(motion.Side*.302f);
        }
        if(motion.Paw>0)
        {
            var chin=Vector3.Transform(new Vector3(motion.Side*.068f,.363f,.487f)-Skeleton.Neck,head)+Skeleton.Neck;
            float t=motion.Paw;
            paw=Matrix4x4.CreateRotationX(-2.94f*t)*Matrix4x4.CreateRotationZ(motion.Side*.35f*t);
            anchor=Vector3.Lerp(new(.164f*motion.Side,.058f,.219f),
                chin+new Vector3(motion.Side*.033f,.004f,.044f),t)
                +new Vector3(.016f*motion.Side,.030f,.106f)*(4*t*(1-t));
        }
    }

    internal void Rest(ref Vector3 p,ref Vector3 n,in Vertex v,in Joint w)
    {
        if(motion.Nod!=0)p.Y-=w.Head*.114f*motion.Nod;
        if(motion.Sit==0 && motion.Extend==0)return;
        float lie=motion.Lie,reach=motion.Extend,sit=motion.Sit;
        float rear=Smooth(.171f,-.238f,v.Point.Z);
        float fold=float.Lerp(lie,sit,rear)*(1-.795f*motion.Belly);
        // Use rest coordinates for the joint weights. Feet remain short,
        // and the broad curve of the rump sits first, before the shoulders.
        float foot=w.Leg;
        p.Y-=fold*(1-w.Head)*(.066f+.28f*v.Point.Y)*(1-.89f*foot);
        p.Y-=lie*w.Head*.285f;
        if(motion.Arch>0)
        {
            p.Y+=motion.Arch*(.098f+motion.Bun*.68f)*rear*(1-foot);
            p.Y-=motion.Arch*w.Head*Smooth(.188f,.304f,MathF.Abs(v.Point.X))*.035f;
            p.Z+=motion.Arch*(.070f*w.Head+.058f*foot-.070f*rear);
        }
        p.Z-=lie*(.032f+.108f*w.Head)+motion.Back;
        if(motion.Heavy>0)Breathe(ref p,in v,in w);
        if(foot>0)
        {
            float side=w.Paw%2==0?-1:1;
            bool front=w.Paw<2;
            float weight=front?reach:sit;
            if(weight==0)return;
            var (sin,cos)=front?frontAngle:rearAngle;
            float z0=front?.219f:-.229f;
            float y=v.Point.Y-.067f,z=v.Point.Z-z0;
            float bend=Smooth(.227f,.113f,v.Point.Y)*Smooth(.048f,.137f,MathF.Abs(v.Point.Z))
                *Smooth(.038f,.099f,MathF.Abs(v.Point.X));
            p.Y+=bend*((cos-1)*y-sin*z+(front?.025f:.013f)*weight);
            p.Z+=bend*(sin*y+(cos-1)*z+(front?.202f:-.063f)*weight);
            p.X+=bend*side*(front?-.071f:.024f)*weight;
            float ny=n.Y,nz=n.Z;
            n.Y+=bend*((cos-1)*ny-sin*nz);
            n.Z+=bend*(sin*ny+(cos-1)*nz);
            if(motion.Rub>0 && front && side==motion.Side)
            {
                var local=v.Point-new Vector3(.164f*side,.051f,.219f);
                local.Y*=1.14f;
                float amount=bend*motion.Rub;
                p=Vector3.Lerp(p,Vector3.Transform(local,paw)+anchor,amount);
                p.Z+=.482f*amount*(1-motion.Rub);
                n=Vector3.Normalize(Vector3.Lerp(n,Vector3.TransformNormal(v.Normal,paw),amount));
            }
        }
    }

    void Breathe(ref Vector3 p,in Vertex v,in Joint w)
    {
        float belly=motion.Belly;
        float breath=motion.PulseBreath;
        float chest=(1-w.Head)*(1-w.Leg);
        p.X+=breath*chest*.063f*v.Point.X;
        p.Y+=breath*(chest*.011f*(1-2*belly)+.006f*w.Head);
        if(belly>0)
        {
            float lockTip=w.Head*Smooth(.158f,.244f,MathF.Abs(v.Point.X))*Smooth(.574f,.264f,v.Point.Y);
            p.Z+=belly*.095f*lockTip;
            p.Y+=belly*.087f*lockTip;
            p.Z+=belly*(.061f*w.Head+.12f*v.Point.Z*(1-w.Head));
            p.Y-=belly*((w.Paw<2?.065f:.033f)*w.Leg+.061f*chest*Smooth(.259f,.095f,v.Point.Y));
            p.X+=belly*w.Leg*MathF.CopySign(w.Paw<2?.110f:.055f,v.Point.X);
            p.Z-=belly*w.Leg*(v.Point.Z>0?.388f:-.031f);
        }
        if(motion.Twitch>0)
        {
            float twitch=w.Leg*motion.Twitch;
            p.Z+=twitch*(w.Paw is 0 or 3 ? .046f : -.026f);
            p.Y+=twitch*(w.Paw==0?.042f:.022f)*(1-2*belly);
            p.X+=twitch*MathF.CopySign(.016f,v.Point.X);
        }
    }

    internal void Apply(ref Vector3 p,ref Vector3 normal,in Joint w)
    {
        // Only when a new lip replaces the smile, smooth the original
        // recessed W along the chin. Otherwise retain its exact painted edge.
        if((motion.Chew>0 || motion.Yawn>0 || motion.Pout>0) && p.Z>.436f && p.Y is >.36f and <.49f && MathF.Abs(p.X)<.105f)
        {
            float x=p.X+.016f,y=p.Y-.408f;
            float surface=.5f-.78f*x*x-3.21f*y*y;
            float blend=Smooth(.089f,.059f,MathF.Abs(p.X+.009f))*
                Smooth(.487f,.451f,p.Y)*Smooth(.367f,.401f,p.Y)*Smooth(.44f,.48f,p.Z);
            p.Z=float.Lerp(p.Z,surface,blend*Smooth(0,.079f,motion.Chew+motion.Yawn+motion.Pout));
        }
        if(motion.Paw>0 && w.Leg>0 && w.Paw==(motion.Side<0?0:1))
        {
            float f=Smooth(.228f,.106f,p.Y)*Smooth(.085f,.168f,p.Z)*Smooth(.023f,.091f,MathF.Abs(p.X));
            var local=p-new Vector3(.164f*motion.Side,.058f,.219f);
            float wrist=motion.Paw*Smooth(.039f,.008f,p.Y);
            local.X=local.X*(1-.23f*wrist)+motion.Side*(.043f*motion.Paw*Smooth(.031f,.125f,p.Y)-.009f*wrist);
            local.Z*=1-.17f*wrist;
            local.Z-=.045f*motion.Paw*Smooth(.034f,.124f,p.Y);
            p=Vector3.Lerp(p,Vector3.Transform(local,paw)+anchor,f);
            normal=Vector3.Normalize(Vector3.Lerp(normal,Vector3.TransformNormal(normal,paw),f));
        }
        else if(w.Head>0 && (motion.Hair!=0 || motion.Bun!=0))
        {
            float f=Smooth(.207f,.311f,MathF.Abs(p.X))*Smooth(.735f,.262f,p.Y);
            p.X+=motion.Hair*f;
            float bun=Smooth(.217f,.415f,p.X)*Smooth(.372f,.633f,p.Y);
            p.Y+=motion.Bun*(bun+f)-motion.Hair*MathF.Sign(p.X)*f*.68f;
            p.X+=motion.Hair*bun;
        }
    }
}
