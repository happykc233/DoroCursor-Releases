using System.Numerics;
namespace DoroCursor;

// A round starts after the last interaction has settled. A hidden cursor pauses the
// animation clock, never the physical input clock. Random draws are independent of FPS.
internal sealed class IdleTimeline(int? seed)
{
    readonly Random random=seed is int value?new Random(value):new Random();
    public bool Active { get; private set; }
    public SleepCycle? Cycle { get; private set; }
    public double Started { get; private set; }
    double hiddenAt,nextBlink,paused;
    public float Breath(double now)=>.014f*(float)Math.Sin((now-paused)*Math.Tau/2.7);
    Clip question,first,second;
    // Keep the established focus replay identical, including blink timings.
    readonly Random actions=seed is int s?new Random(s ^ 0x54A831):new Random();

    readonly record struct Clip(SleepAct Act,double Start,double Duration)
    {
        public double End=>Start+Duration;
        public bool Contains(double time)=>time>=Start && time<End;
        public SleepPose Pose(double time)=>new(Act,(float)((time-Start)/Duration),(float)time);
    }

    double Range(double min,double max)=>min+random.NextDouble()*(max-min);

    public void Begin(double now)
    {
        Active=true;
        Started=now;
        paused=0;
        var duration=Range(4,6);
        question=new(SleepAct.Question,Range(10,30-duration),duration);
        nextBlink=Range(2,4);
        // Draw two positions on the free portion of the 30s window. Insert the
        // clip lengths and a neutral pause afterwards, so even extreme draws fit.
        bool yawnFirst=actions.Next(2)==0;
        double a=4.8+1.6*actions.NextDouble(),b=4.8+1.6*actions.NextDouble();
        double space=30-a-b-1.5;
        double x=actions.NextDouble()*space,y=actions.NextDouble()*space;
        first=new(yawnFirst?SleepAct.Yawn:SleepAct.Stretch,30+Math.Min(x,y),a);
        second=new(yawnFirst?SleepAct.Stretch:SleepAct.Yawn,31.5+a+Math.Max(x,y),b);
    }

    public void Stop()
    {
        Active=false;
        Cycle=null;
    }
    public SleepCycle? CheckSleep(double now,Vector2 previous,Vector2 current)
    {
        if(Active && now-Started>=90)
            Cycle??=new SleepCycle(now-Started==90?current:previous,actions);
        return Cycle;
    }
    public void Hide(double now)=>hiddenAt=now;
    public void Show(double now)
    {
        if(!Active)return;
        Started+=now-hiddenAt;
        paused+=now-hiddenAt;
    }

    public SleepPose Sample(double now)
    {
        double t=now-Started;
        if(Cycle!=null) return Cycle.Sample(t);
        if(t>=80) return new Clip(SleepAct.Eyelids,80,10).Pose(t);
        if(t>=70) return new Clip(SleepAct.Lie,70,10).Pose(t);
        if(t>=60) return new Clip(SleepAct.Nod,60,10).Pose(t);
        if(first.Contains(t)) return first.Pose(t);
        if(second.Contains(t)) return second.Pose(t);
        while(nextBlink+.22<=t) nextBlink+=Range(3,6);
        if(question.Contains(t)) return question.Pose(t);
        double blink=Math.Clamp((t-nextBlink)/.22,0,1);
        var closed=(float)(.5-.5*Math.Cos(blink*Math.Tau));
        return new(SleepAct.Focus,Time:(float)t,Blink:closed);
    }
}
