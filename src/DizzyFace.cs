namespace DoroCursor;

// All marks live on the original face surface, before lighting and depth testing.
// Age follows Stunt.Fall, measured in seconds from release.
internal static class DizzyFace
{
    static float Length(float x,float y) => MathF.Sqrt(x*x+y*y);

    internal static int Shade(int rgb,float x,float y,int side,float age)
    {
        if (!(age>=0 && age<2)) return rgb;
        int skin=Face.Clean(rgb,x,y,side);
        if(MathF.Abs(x)>1.20f || MathF.Abs(y)>1.21f)
            return Face.Mix(skin,rgb,Face.Smooth(1.88f,2,age));

        // Use a brief squash at each change instead of overlaying two pupils.
        float close=age<.4f ? Face.Smooth(.326f,.4f,age) :
            age<1 ? 1-Face.Smooth(.4f,.48f,age) :
            age<1.49f ? Face.Smooth(1.39f,1.49f,age) :
            1-Face.Smooth(1.49f,1.61f,age);
        float v=y/(1-.83f*close);
        int painted;
        if(age<.4f) painted=RoundEye(skin,x,v,side,age);
        else if(age<1.49f) painted=Spiral(skin,x,v,age);
        else painted=SleepyEye(skin,x,v,side,age);

        if(close>0)
        {
            float lid=Length(MathF.Max(0,MathF.Abs(x)-.72f),y-.065f*x*x);
            painted=Face.Mix(painted,Face.Mix(skin,Face.Ink,Face.Stroke(lid,.126f)),Face.Smooth(.51f,.96f,close));
        }
        return Face.Mix(painted,rgb,Face.Smooth(1.88f,2,age));
    }

    static int Iris(float x,float y,int side)
    {
        int color=Face.Mix(0x552088,0xa75ce4,Face.Smooth(.13f,.76f,.5f-y));
        color=Face.Mix(color,0xf5c7fa,Face.Smooth(.08f,.21f,-y));
        return Face.Mix(color,0xfff6ff,Face.Stroke(Length(x+.19f*side,y-.27f),.175f));
    }

    static int RoundEye(int skin,float x,float y,int side,float age)
    {
        float d=Length(x,y*1.03f);
        float r=.906f+.075f*MathF.Sin(MathF.PI*Face.Smooth(.053f,.195f,age));
        int c=Face.Mix(skin,Face.Ink,Face.Stroke(d,r));
        c=Face.Mix(c,0xfffaff,Face.Stroke(d,r-.155f));
        x+=.04f;
        float iris=Length(x,y-.008f);
        c=Face.Mix(c,0x52225c,Face.Stroke(iris,.551f));
        return Face.Mix(c,Iris(x,y,side),Face.Stroke(iris,.483f));
    }

    static int Spiral(int skin,float x,float y,float age)
    {
        // A loose curl stays readable when one eye is only seven pixels across.
        const float span=1.4f, pitch=.64f, radius=span*pitch;
        float turn=(age-.43f)*.77f+.12f;
        var (s,c)=MathF.SinCos((turn+span)*MathF.Tau);
        x+=.105f*c; y+=.105f*s;
        float r=Length(x,y);
        float t=MathF.Atan2(y,x)/MathF.Tau-turn;
        t-=MathF.Floor(t);
        float d=MathF.Min(MathF.Abs(r-t*pitch),r);
        if(t+1<=span) d=MathF.Min(d,MathF.Abs(r-(t+1)*pitch));
        // Rounded end caps keep the rotating tips from popping in and out.
        d=MathF.Min(d,Length(x-radius*c,y-radius*s));
        int purple=Face.Mix(0x552471,0x8c42c2,Face.Smooth(.08f,.95f,r));
        return Face.Mix(skin,purple,Face.Stroke(d,.145f));
    }

    static int SleepyEye(int skin,float x,float y,int side,float age)
    {
        float open=Face.Smooth(1.815f,1.966f,age);
        float lid=.025f-.10f*x-.069f*x*x+.75f*open;
        float d=Length(x,y+.012f);
        float cut=MathF.Max(d-.84f,y-lid);
        int c=Face.Mix(skin,Face.Ink,Face.Stroke(MathF.Max(0,cut),.075f));
        c=Face.Mix(c,Iris(x,y+.19f*(1-open),side),Face.Stroke(MathF.Max(0,cut+.17f),.08f));
        float glint=Face.Stroke(Length(x+.215f*side,y+.317f),.117f);
        c=Face.Mix(c,0xfffaff,.94f*(1-open)*glint);
        float length=.836f-.29f*open;
        float lash=Length(MathF.Max(0,MathF.Abs(x)-length),y-lid);
        return Face.Mix(c,Face.Ink,Face.Stroke(lash,.114f));
    }
}
