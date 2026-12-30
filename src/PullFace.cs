using static DoroCursor.Face;
namespace DoroCursor;

/// <summary>Coordinates stay on the original cheek, with +x pointing outward for either eye.</summary>
internal static class PullFace
{
    static float Sq(float x) => x*x;
    static float Dist(float x,float y) => MathF.Sqrt(x*x+y*y);

    // Distance to a line segment. Round caps keep the tiny folds soft when seen at a grazing angle.
    static float Line(float x,float y,float ax,float ay,float bx,float by)
    {
        float dx=bx-ax,dy=by-ay;
        x-=ax;y-=ay;
        float t=Math.Clamp((x*dx+y*dy)/(dx*dx+dy*dy),0,1);
        return Dist(x-t*dx,y-t*dy);
    }

    internal static int Shade(int rgb,float x,float y,int side,float force,float age)
    {
        int c=Clean(rgb,x,y,side);
        float shut=Smooth(.155f,.27f,force);
        float tight=Smooth(.408f,.57f,force);
        float warmth=Smooth(.22f,.84f,force);
        // Follow the tilt of the original eyes, without shifting any geometry or the lip anchor.
        y+=.084f*x*side;
        float cheek=y+1.08f-.13f*side;
        float glow=Smooth(1,0,Sq((x-.17f)*.56f)+Sq((cheek-.39f)*.57f));
        c=Mix(c,0xff8390,glow*(.15f*shut+.39f*warmth));
        float pink=Smooth(1,0,Sq((x-.30f)*.98f)+Sq(cheek*1.60f));
        c=Mix(c,0xff667e,pink*(.17f+.21f*shut+.25f*warmth));
        if(y<-1.43f||y>1.20f||MathF.Abs(x)>1.14f) return c;
        if(shut<1)
        {
            // Interpolate a single pair of lids, so no half-transparent circle lingers behind the folds.
            float u=x+float.Lerp(.060f,.015f,shut);
            float v=y+float.Lerp(.166f-.043f*x,.046f,shut);
            float radius=float.Lerp(.754f,.655f,shut);
            float q=Math.Clamp(u/radius,-1,1);
            float arc=MathF.Sqrt(1-q*q);
            float h=float.Lerp(.723f*arc,.29f*(q+1),shut);
            float slope=float.Lerp(-.96f*q/MathF.Max(.49f,arc),.44f,shut);
            float edge=Dist(u-q*radius,(MathF.Abs(v)-h)/MathF.Sqrt(1+slope*slope));
            float circle=Dist(u,1.043f*v)-.754f;
            float d=float.Lerp(MathF.Abs(circle),edge,shut);
            float shine=1-Smooth(.168f,.254f,Dist(u+.145f,v-.235f));
            int iris=Mix(0x7943af,0xd7affc,Smooth(.012f,-.12f,v));
            iris=Mix(iris,0xfff6ff,shine);
            float aperture=Smooth(.033f,-.03f,MathF.Abs(v)-h)*Smooth(.77f,.32f,shut)*Smooth(radius,radius-.06f,MathF.Abs(u));
            c=Mix(c,iris,aperture);
            c=Mix(c,Ink,Stroke(d,float.Lerp(.10f,.155f,shut)));
            float brow=Line(x,y+.27f*x*x,-.50f,.658f,.51f,.932f);
            c=Mix(c,Ink,Stroke(brow,.116f-.026f*x)*Smooth(.67f,.2f,shut));
        }
        else
        {
            float y0=-.046f+.17f*tight;
            float d=Line(x,MathF.Abs(y-y0),-.67f,0,.64f,.58f-.05f*tight);
            float fold=Line(x,y,-.59f,-.76f,.60f,-.76f);
            float cover=Stroke(d,.155f+.024f*tight);
            cover=MathF.Max(cover,Stroke(fold,.134f)*tight);
            c=Mix(c,Ink,cover);
        }
        return c;
    }
}

