using System.Numerics;

namespace DoroCursor;

// A virtual desktop sampled at 120 Hz. Static tail extended through the last return step.
// All lengths are desktop pixels, positive angular speed is clockwise on screen.
sealed class PendulumRoute
{
    public const int Rate=120,Height=140,Width=44;
    public static readonly Rectangle Screen=new(0,0,1920,1080);
    public readonly List<(Vector2 P,bool Left)> Samples=[];
    public readonly int Id,Orbit;
    public int Stop=-1,Turn=-1,Up=-1,Pause=-1,Resume=-1;
    public readonly float Radius;
    readonly Vector2 center;
    Vector2 Mouse=>Samples[^1].P;
    float angle=-MathF.PI/2;

    void Add(Vector2 pos,bool down=true) =>
        Samples.Add((new(MathF.Round(pos.X),MathF.Round(pos.Y)),down));
    void Hold(int ticks,bool down=true) {for(int i=0;i<ticks;i++) Add(Mouse,down);}

    PendulumRoute(int id,float radius,float cx=960)
    {
        Id=id; Radius=radius; center=new(cx,540);
        Vector2 top=center-new Vector2(0,radius);
        Vector2 start=top-new Vector2(206,0);
        for(int i=0;i<24;i++)Add(start,false);
        Add(start);
        Add(start+new Vector2(6,0));
        Hold(58);
        for(int i=1;i<=24;i++)Add(top-new Vector2(200*(1-i/24f),0));
        Orbit=Samples.Count;
    }

    PendulumRoute Arc(int ticks,float from,float to)
    {
        for(int i=1;i<=ticks;i++)
        {
            angle+=float.Lerp(from,to,(i-.5f)/ticks)/Rate;
            Add(center+Radius*new Vector2(MathF.Cos(angle),MathF.Sin(angle)));
        }
        return this;
    }
    PendulumRoute Rest(int ticks) { Stop=Samples.Count-1; Hold(ticks); return this; }
    PendulumRoute Reverse()
    {
        Turn=Samples.Count;
        return Arc(28,-5,-10).Arc(154,-10,-10).Rest(194);
    }
    PendulumRoute Pump()
    {
        Pause=Samples.Count-1; Hold(45); Resume=Samples.Count;
        return Arc(32,7,12).Arc(100,12,12).Rest(198);
    }
    PendulumRoute Swing()
    {
        for(int i=1;i<=252;i++)
        {
            float phase=i*MathF.Tau/84;
            Add(center+new Vector2(98*MathF.Sin(phase),0));
        }
        return Rest(222);
    }
    PendulumRoute Release()
    {
        Up=Samples.Count;
        Hold(480,false);
        return this;
    }

    public static PendulumRoute[] All() => [
        new PendulumRoute(1,45).Arc(84,2,3).Arc(96,3,12).Arc(176,12,12).Rest(225),
        new PendulumRoute(2,90).Arc(42,4,10).Arc(130,10,10).Reverse(),
        new PendulumRoute(3,0).Swing(),
        new PendulumRoute(4,78).Arc(44,4,10).Arc(122,10,10).Pump(),
        new PendulumRoute(5,60,1680).Arc(52,5,11).Arc(158,11,11).Rest(194),
        new PendulumRoute(6,92).Arc(50,4,10).Arc(186,10,10).Rest(26).Release()
    ];
}
