using System.Numerics;

namespace DoroCursor;

/// <summary>Continuous body and limb animation. The caller owns pointer input, contact anchoring and screen travel.</summary>
internal static class Stunt
{
    static float Unit(float x)=>Math.Clamp(x,0,1);
    static float Ease(float t) { t=Unit(t); return t*t*(3-2*t); }
    static float Between(float t,float a,float b)=>Ease((t-a)/(b-a));
    static float Wave(float turns)=>MathF.Sin(turns*MathF.Tau);
    static float Arch(float t)=>4*Unit(t)*(1-Unit(t));

    public static Pose Hold(Pose pose,float tension,float swingAge,float seconds)
    {
        float pull=Unit(tension);
        float strain=pull*pull;
        float jitter=Wave(9.3f*seconds)+.42f*Wave(13.7f*seconds+.16f);
        float step=Wave(4.1f*seconds);
        // The mouth stays on the fruit. Pivoting the rear around it lifts all four feet after a reversal.
        float flight=Arch(swingAge/.238f);
        float land=Between(swingAge,.208f,.245f)*(1-Between(swingAge,.245f,.323f));
        float hop=flight*(.55f+.45f*pull);
        float brace=pull*(1-flight);
        float shake=strain*jitter;
        var drag=new Vector4(-.124f,-.124f,.083f,.083f)*brace;
        drag+=new Vector4(.023f,-.023f,0,0)*(step*brace);
        Vector4 lift=new(.023f*MathF.Max(0,step),.023f*MathF.Max(0,-step),0,0);
        return pose with {
            Lean=pose.Lean-.196f*brace+.021f*shake,
            HeadPitch=pose.HeadPitch-.14f*brace+.085f*hop,
            HeadYaw=pose.HeadYaw+.030f*shake,
            Bob=pose.Bob-.009f*brace-.029f*land,
            Bank=.052f*shake+.17f*hop*Wave(2.2f*swingAge+.05f),
            FoldPaws=true,
            Flip=.34f*hop,
            Heave=.15f*hop,
            Plant=(1-flight)*Between(pull,0,.21f),
            Swing=pose.Swing+drag,
            Splay=new Vector4(-.042f,.042f,-.024f,.024f)*brace,
            Kick=new Vector4(.36f,.52f,.25f,.39f)*hop,
            Lift=pose.Lift+lift*brace+new Vector4(.044f,.022f,.057f,.033f)*hop
        };
    }

    // Pass the same saved pose throughout one release. Its Variant is sampled only once by the gesture controller.
    public static Pose Release(Pose pose,int level,float age,float power)
    {
        float end=level==3?2f:level==2?.68f:.32f;
        if(age<=0)return pose;
        if(age>=end)return new Pose(Yaw:pose.Yaw);
        power=Unit(power);
        float seed=Unit(pose.Variant);
        float side=seed<.5f?-1:1;
        float weight=1-Between(age,.004f,.090f);
        Pose p=level switch
        {
            3=>Fall(pose.Yaw,age,seed,side,power),
            2=>Stumble(pose.Yaw,age,seed,side,power),
            _=>new Pose(Yaw:pose.Yaw,Lean:.078f*Wave(age/.29f)*(1-age/.32f),
                HeadPitch:.109f*Wave(age/.315f)*(1-age/.32f),Plant:1)
        };
        p=p with {Variant=seed};
        if(weight<=0)return p;
        return p with {
            FoldPaws=true,
            HeadYaw=float.Lerp(p.HeadYaw,pose.HeadYaw,weight),
            HeadRoll=float.Lerp(p.HeadRoll,pose.HeadRoll,weight),
            SpineTurn=pose.SpineTurn*weight, HipTurn=pose.HipTurn*weight,
            WallSquash=pose.WallSquash*weight,
            HeadPitch=float.Lerp(p.HeadPitch,pose.HeadPitch,weight),
            Jaw=pose.Jaw*weight, Reach=pose.Reach*weight, Breath=pose.Breath*weight,
            Lean=float.Lerp(p.Lean,pose.Lean,weight),
            Bob=float.Lerp(p.Bob,pose.Bob,weight),
            Bank=float.Lerp(p.Bank,pose.Bank,weight),
            Heave=float.Lerp(p.Heave,pose.Heave,weight),
            Flip=float.Lerp(p.Flip,pose.Flip,weight),
            Plant=float.Lerp(p.Plant,pose.Plant,weight),
            Swing=Vector4.Lerp(p.Swing,pose.Swing,weight),
            Splay=Vector4.Lerp(p.Splay,pose.Splay,weight),
            Kick=Vector4.Lerp(p.Kick,pose.Kick,weight),
            Lift=Vector4.Lerp(p.Lift,pose.Lift,weight)
        };
    }

    static Pose Stumble(float yaw,float t,float seed,float side,float power)
    {
        float u=Unit((t-.08f)/.5f);
        float weight=Between(t,.05f,.143f)*(1-Between(t,.454f,.651f));
        float phase=1.82f*(u+.22f*u*(1-u));
        float step=Wave(phase)*side;
        float reach=(.076f+.074f*power)*weight;
        float left=MathF.Max(0,step), right=MathF.Max(0,-step);
        return new Pose(Yaw:yaw,HeadYaw:.19f*step*weight,
            HeadPitch:.12f*Wave(phase+.21f)*weight,
            Lean:(-.17f+.19f*u+.065f*Wave(phase*2))*weight,
            Bank:(.145f+.045f*seed)*step*weight,
            Bob:.029f*weight*Wave(phase*2-.135f),Plant:1,
            Swing:new Vector4(1,-1,-1,1)*(reach*Wave(phase+.25f)*side),
            Splay:new Vector4(-.058f,.058f,-.046f,.046f)*weight,
            Lift:new Vector4(left,right,right,left)*(.068f*weight));
    }

    static Pose Fall(float yaw,float t,float seed,float side,float power)
    {
        float flight=Unit((t-.08f)/.35f);
        float spin=.65f*flight+.35f*Ease(flight);
        float rise=Between(t,1.45f,1.78f);
        float down=spin*(1-rise);
        float squash=Flight.Compression(t,power);
        float landing=(1-Between(t,.43f,.74f))*Between(t,.308f,.43f);
        float struggle=Between(t,.39f,.487f)*(1-Between(t,1.10f,1.42f));
        float phase=(t-.43f)*(4.65f+.55f*seed)+seed;
        float roll=Arch((t-1.45f)/.33f);
        float tuck=Arch(flight);
        float shake=Unit((t-1.78f)/.22f);
        float wiggle=Wave(shake*1.42f)*MathF.Sin(MathF.PI*shake);
        float rock=Wave(.53f*phase)*struggle;
        float angle=-2.557f+.042f*(2*seed-1);
        float bearing=MathF.IEEERemainder(yaw,MathF.Tau);
        float toward=MathF.Abs(bearing)<.20f ? 1f : MathF.Sign(bearing);
        float reveal=1-Between(MathF.Abs(bearing),.0f,2.36f);
        float aim=toward<0 ? 1.93f : 1.28f;
        Vector4 kick=new(Wave(phase),Wave(phase*1.06f+.47f),
            Wave(phase*.88f+.18f),Wave(phase*.96f+.62f));
        return new Pose(Yaw:yaw,
            Flip:angle*down-.124f*landing+.061f*rock,
            Twist:(aim*reveal*toward+.16f*(seed-.5f))*down+.26f*side*roll,
            Bank:side*(.077f*down+.38f*roll+.065f*landing)+.116f*rock,
            HeadPitch:-.944f*down-.112f*tuck+.068f*rock+.060f*MathF.Abs(wiggle),
            HeadYaw:.15f*rock-.29f*reveal*toward*down+.49f*wiggle*side,
            Heave:.040f*roll, FoldPaws:true, LandSquash:squash,
            Kick:new Vector4(.58f,.69f,-.53f,-.64f)*(tuck+.7f*roll)
                 +kick*((.51f+.07f*power)*struggle),
            Splay:new Vector4(-.028f,.028f,-.028f,.028f)*(down+.56f*tuck),
            Lift:new Vector4(.008f*down+.027f*tuck)-kick*(.018f*struggle));
    }
}
