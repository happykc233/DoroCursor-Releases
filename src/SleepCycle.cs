using System.Numerics;

namespace DoroCursor;

// One immutable anchor, three independent streams. Frame rate or jumping straight
// to a clip cannot change the relative order of dream, roll and drifting letters.
internal sealed class SleepCycle
{
    readonly Random letters,dreams,rolls;
    const double FloatDuration=3.5, DreamDuration=2.6, HalfTurn=1.35;
    double zzz,dream,roll,hold;
    bool smile;
    public Vector2 Origin { get; private set; }
    internal void ReturnFromSettings(Vector2 point)=>Origin=point;
    public SleepCycle(Vector2 origin,Random random)
    {
        Origin=origin;
        letters=new(random.Next());
        dreams=new(random.Next());
        rolls=new(random.Next());
        zzz=90.45+letters.NextDouble()*1.6;
        dream=93+dreams.NextDouble()*4;
        smile=dreams.NextDouble()<.65;
        roll=101+rolls.NextDouble()*8;
        hold=4+rolls.NextDouble()*3;
    }

    public static float Ease(double t)
    {
        t=Math.Clamp(t,0,1);
        return (float)(t*t*(3-2*t));
    }

    public SleepAct Wake {get;private set;}
    public float Speed {get;private set;}
    double wakeAt,standAt;
    readonly Queue<double> taps=new();
    public int TapCount=>taps.Count;
    double lastTap=double.NegativeInfinity,clickWake=double.NegativeInfinity;
    int expression;

    public void Expire(double realTime)
    {
        while(taps.TryPeek(out double first) && realTime-first>3.000000001)taps.Dequeue();
    }
    float belly;

    public static double Duration(SleepAct act)=>act switch
    {
        SleepAct.Rub=>4.2,
        SleepAct.Grumpy=>3.6,
        SleepAct.Startle=>.96,
        _=>throw new ArgumentOutOfRangeException(nameof(act))
    };

    void BeginWake(SleepAct act,double t)
    {
        Wake=act;
        belly=Sample(t).Roll;
        wakeAt=t;
        standAt=t+(belly>0?.8*Math.Sqrt(belly):0);
    }

    public SleepPose? Step(double t,PointerSample input,PointerHistory history,int width)
    {
        Expire(input.Time);
        // One sample may contain both button-up and a new position. Likewise, a
        // timer tick and a raw button event can share a timestamp. Movement wins.
        if((Wake==SleepAct.None || input.Time==clickWake) &&
            Vector2.DistanceSquared(input.Position,Origin)>width*width)
        {
            Speed=history.Speed(.05);
            clickWake=double.NegativeInfinity;
            taps.Clear();
            BeginWake(Speed<140?SleepAct.Rub:Speed<900?SleepAct.Grumpy:SleepAct.Startle,t);
        }
        else if(Wake==SleepAct.None && history.ReleasedTap)
        {
            taps.Enqueue(input.Time);
            expression=taps.Count;
            lastTap=t;
            if(expression==5)
            {
                clickWake=input.Time;
                BeginWake(SleepAct.Grumpy,t);
            }
        }
        if(Wake==SleepAct.None)
        {
            var rest=Sample(t);
            double length=expression switch {3=>.90,4=>1.06,_=>1.14};
            double reaction=(t-lastTap)/length;
            return reaction<1 ? rest with {Tap=expression,Reaction=(float)reaction,Dream=0,Smile=false}:rest;
        }
        if(t<standAt)
        {
            float u=(float)((t-wakeAt)/(standAt-wakeAt));
            return new SleepPose(SleepAct.Unroll,u,(float)t,Roll:belly*(1-Ease(u)));
        }
        double progress=(t-standAt)/Duration(Wake);
        return progress<1 ? new SleepPose(Wake,(float)progress,(float)t) : null;
    }

    public SleepPose Sample(double t)
    {
        while(t>=zzz+FloatDuration) zzz+=FloatDuration+2.1+letters.NextDouble()*4.4;
        while(t>=dream+DreamDuration)
        {
            dream+=DreamDuration+5+dreams.NextDouble()*9;
            smile=dreams.NextDouble()<.65;
        }
        while(t>=roll+2*HalfTurn+hold)
        {
            roll+=2*HalfTurn+hold+11+rolls.NextDouble()*17;
            hold=4+rolls.NextDouble()*3;
        }
        float turn=Ease((t-roll)/HalfTurn)*Ease((roll+2*HalfTurn+hold-t)/HalfTurn);
        return new(SleepAct.Asleep,Time:(float)t,Roll:turn,
            Zzz:(float)Math.Max(0,(t-zzz)/FloatDuration),
            Dream:(float)Math.Max(0,(t-dream)/DreamDuration),Smile:t>=dream && smile);
    }
}
