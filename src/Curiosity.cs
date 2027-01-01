using System.Numerics;
using static System.MathF;

namespace DoroCursor;

// The recorded 0.1.5 film keeps its original opening. Live input and the
// interactive gallery share this opening, then rejoin the same paw/flight rig.
internal sealed partial class HandEngine
{
    internal bool Curious;
    Vector2 carriedVelocity;
    Pose searchEntry;
    float momentum,stableFruit,stableHand;
    float trip,cruise,pauseFor,pauseAge,nextStop,adjustAfter;
    int stops;
    bool switching;
    bool CanHesitate=>State is Cue.Brake or Cue.Approach or Cue.Search or Cue.Probe or Cue.Load
        || State==Cue.Follow && !skipSearch;

    void StartCuriosity()
    {
        Duration=2.1f;
        switching=false;
        stableFruit=stableHand=adjustAfter=0;
        momentum=S((carriedVelocity.Length()/H-1.5f)/4);
        incoming=Dir(carriedVelocity)*(.165f*H*momentum);
        carriedVelocity=running=default;
        move=0;
        Set(Cue.Brake);
    }

    // Only the pet hesitates. The pointer, click point and button edges are
    // always those of the current sample, even during rapid link crossings.
    bool Switching(InputPoint ip)
    {
        if(!ip.Hand)
        {
            stableFruit=switching && !Current.Input.Hand?stableFruit+stepTime:0;
            switching=true;
            stableHand=0;
            if(stableFruit>=.30f-.00001f || ip.Left){
                // A fresh orange press returns the jaw and drag to Interaction immediately.
                var reaction=ip.Left?Cue.Orange:State switch {
                    Cue.Brake => Cue.Orange,
                    Cue.Probe or Cue.Load => Cue.OrangeLoad,
                    Cue.Follow when SearchTime>=Duration => Cue.OrangeLoad,
                    _ => Cue.Cheer
                };
                switching=false;
                Set(reaction);
                return true;
            }
        }
        else if(switching){
            stableHand=Current.Input.Hand?stableHand+stepTime:0;
            if(stableHand>=.30f-.00001f)switching=false;
        }
        if(!switching)return false;
        gate=0;
        if(State==Cue.Brake){
            T=Min(T,.60f);
            BrakeAndLook();
        }else{
            T=Max(0,T-stepTime);
            mark=Current.Mark;
        }
        return true;
    }

    void BrakeAndLook()
    {
        Body=source+incoming*(1-Pow(1-Min(T/.20f,1),2));
        pose=CuriousAct.Start(Face,T,momentum);
        mark=S((T-.1f)/.2f);
    }

    void PlanWalk(float distance,bool following)
    {
        trip=Max(.1f,distance);
        cruise=Max(1.35f,trip/(following?1.65f:1.92f));
        pauseAge=pauseFor=0;
        stops=following || trip<2.8f ? 0 : trip>=Max(5,Area.Width/H*.52f)?dice.Next(1,3):dice.Next(2);
        nextStop=trip*(stops==2?.68f:.49f);
        move=0;
    }

    void CautiousStep(Vector2 w,Vector2 target,float distance,float speed)
    {
        if(speed>7 && Current.Speed<=7 && distance>2 && Now>=adjustAfter && T>.15f){
            PlanWalk(distance,true);
            pauseFor=.17f;
            adjustAfter=Now+.85f;
        }
        if(stops>0 && distance<nextStop && pauseAge>=pauseFor){
            stops--;
            nextStop=.31f*trip;
            pauseAge=0;
            pauseFor=.30f+.20f*dice.NextSingle();
        }
        pauseAge+=stepTime;
        bool waiting=pauseAge<pauseFor;
        float watch=waiting?S(pauseAge/.075f)*S((pauseFor-pauseAge)/.075f):0;
        float yaw=Camera.Facing(w-Body);
        float turn=IEEERemainder(yaw-Face,Tau);
        Face=IEEERemainder(Face+float.Clamp(turn,-stepTime*6,stepTime*6),Tau);
        float end=Min(1.55f,trip*.35f);
        float pace=Max(cruise,distance/1.85f)*Pace;
        float rate=Min(distance*9,float.Lerp(Min(.87f,pace),pace,S(distance/end)));
        rate*=S(T/.16f)*S((pauseAge-pauseFor)/.12f);
        var travel=distance>.035f?Limit(target-Body,H*rate*stepTime):default;
        Body+=travel;
        move=float.Lerp(move,float.Clamp(travel.Length()/(Max(stepTime,.00001f)*H*.72f),0,1),1-Exp(-stepTime*24));
        // Limit the stride tempo on wide monitors. Feet keep their phase
        // when the hand moves again after a glance.
        var steps=Limit(travel,H*stepTime*2.75f);
        var basis=gait.Apply(new Pose(Yaw:Face),steps,stepTime,H,16*H,false,steps.LengthSquared()>.00001f);
        pose=CuriousAct.Creep(basis,Face,T,gait.Phase,move,watch,turn);
        mark=1;
    }

    bool ActCurious(InputPoint ip,Vector2 w,Vector2 target,float distance,float speed)
    {
        if(rememberHand || !CanHesitate)return false;
        if(Switching(ip))return true;
        gate=Slow(speed)?gate+stepTime:0;
        switch(State)
        {
            case Cue.Brake:
                Aim(w);
                BrakeAndLook();
                if(T>=.60f-.00001f){
                    if(distance<.155f && gate>=.30f-.00001f)Set(Cue.Search);
                    else {PlanWalk(distance,false);Set(Cue.Approach);}
                }
                return true;
            case Cue.Approach:
            case Cue.Follow:
                CautiousStep(w,target,distance,speed);
                if(distance<.086f && gate>=.30f-.00001f){
                    running=default;
                    move=0;
                    near=true;
                    if(SearchTime>=Duration){Set(Cue.Probe);T=rest;rest=0;}
                    else Set(Cue.Search);
                }
                return true;
            case Cue.Search:
                Aim(w);
                mark=1;
                if(distance>.27f && speed>2.3f || distance>.76f){
                    PlanWalk(distance,true);
                    if(distance>2 && speed>7)pauseFor=.17f;
                    Set(Cue.Follow);
                    return true;
                }
                if(distance>.19f)near=false;
                if(distance<.035f)near=true;
                Walk(near?Body:target,1.28f,true);
                SearchTime=Min(Duration,SearchTime+stepTime);
                pose=CuriousAct.Find(pose,Face,SearchTime,Now,move);
                if(T<.16f)pose=CuriousAct.Blend(searchEntry,pose,T/.16f);
                if(SearchTime>=Duration-.00001f){SearchTime=Duration;Set(Cue.Probe);}
                return true;
            case Cue.Probe:
                if(distance>.62f || distance>.22f&&speed>2.8f)PlanWalk(distance,true);
                return false;
            default:
                return false;
        }
    }
}
