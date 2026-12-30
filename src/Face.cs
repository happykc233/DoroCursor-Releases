using System.Numerics;
using System.Runtime.CompilerServices;
namespace DoroCursor;

// Evaluate expression colours in the original mesh's rest coordinates, before
// lighting. Every covered sample therefore uses the real triangle, UV and depth.
internal sealed partial class Raster
{
    Face expression;
    partial void BeginExpression(Frame f,ref float puff,ref float close)
    {
        expression=new Face(f);
        puff=expression.Puff;
        close=expression.Close;
    }
    partial void ShadeSkin(int index,float u,float v,ref int rgb,ref float light)
    {
        if(!expression.Active || index<0) return;
        var i=model.Indices;
        var vertices=model.Vertices;
        Vector3 a=vertices[i[index]].Point;
        if(a.Z<.315f || a.Y<.295f || a.Y>.69f || MathF.Abs(a.X)>.32f) return;
        var p=a+(vertices[i[index+1]].Point-a)*u+(vertices[i[index+2]].Point-a)*v;
        rgb=expression.Paint(p,rgb,ref light);
    }
}

internal readonly struct Face
{
    internal const int Ink=0x36172e;
    readonly SleepMotion sleep;
    readonly float joy,pull,force,grip,stun;
    internal bool Active {get;}
    internal float Close {get;}
    readonly Vector3 lamp;
    internal float Puff=>.632f*sleep.Pout+pull*Smooth(.10f,.64f,force);
    static float Happy(float t)=>t<0?0:1-Smooth(.40f,.545f,t);

    public Face(Frame f)
    {
        joy=Math.Max(Happy(f.HeartAge),Happy(f.PrevHeartAge));
        grip=f.GripAge;
        stun=f.StunAge is >=0 and <2 ? f.StunAge : -1;
        if(f.SitAge>=0) (stun,joy)=OrbitPose.Eyes(f.SitAge);
        bool held=grip>=0;
        force=held ? Math.Clamp((f.Stretch-1)/4.6f,0,1) : f.ReleaseForce;
        if(stun>=0)
        {
            joy=0;
            force=Math.Max(.45f,force);
            pull=1-Smooth(.00f,.08f,stun);
        }
        else
        {
            float strong=Smooth(.10f,.57f,force);
            float stage=Smooth(float.Lerp(.217f,.032f,strong),float.Lerp(.395f,.095f,strong),held?grip:f.GripDuration);
            pull=stage*(held?1:1-Smooth(0,.112f,f.ReleaseAge));
            if(!held && f.ReleaseAge>=0 && stage>.5f) joy=0;
        }
        if(f.Pose.Sleep.Act!=SleepAct.None) sleep=new SleepMotion(f.Pose);
        Active=joy>0 || pull>0 || stun>=0 || sleep.LidL>0 || sleep.LidR>0 || sleep.Yawn>0 || sleep.Alarm>0 || sleep.Pout>0 || sleep.Frown>0;
        if(!Active) return;
        Close=stun>=0 ? 1-Smooth(1.88f,2,stun) : Smooth(0,.33f,MathF.Max(joy,pull));
        Close=MathF.Max(Close,Smooth(0,.28f,MathF.Max(sleep.Alarm,MathF.Max(sleep.LidL,sleep.LidR))));
        // The source mesh has shallow raised rims around the painted irises.
        // Reconstruct broad skin normals under the eyelids in the head's local basis.
        var rig=new Skeleton(f.Pose);
        Vector3 sun=new(-.46f,.82f,.34f);
        lamp=new(Vector3.Dot(sun,rig.HeadNormal(Vector3.UnitX)),
            Vector3.Dot(sun,rig.HeadNormal(Vector3.UnitY)),
            Vector3.Dot(sun,rig.HeadNormal(Vector3.UnitZ)));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static float Smooth(float a,float b,float x)
    {
        float t=Math.Clamp((x-a)/(b-a),0,1);
        return t*t*(3-2*t);
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static float Stroke(float distance,float halfWidth)=>1-Smooth(halfWidth-.054f,halfWidth+.054f,distance);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int Mix(int a,int b,float weight)
    {
        if(weight<=0)return a;
        if(weight>=1)return b;
        int t=(int)(256*weight),s=256-t;
        int rb=unchecked((a&0xff00ff)*s+(b&0xff00ff)*t);
        int g=(a&0xff00)*s+(b&0xff00)*t;
        return ((rb>>8)&0xff00ff)|((g>>8)&0xff00);
    }

    // Sampled from the uncovered bridge, chin and blush in the original atlas.
    // Share the same gradient across the lids, cheeks and corners of the mouth.
    internal static int Skin(float px,float py)
    {
        int skin=Mix(0xedeaec,0xeadce1,Smooth(.438f,.57f,py));
        float u=(MathF.Abs(px)-.188f)*9.3f,v=(py-.429f+.068f*px)*10.2f;
        return Mix(skin,0xf1bfc9,.90f*Smooth(1.21f,.015f,u*u+v*v));
    }

    // The two original eyes are painted at different heights, and include asymmetric upper lashes.
    internal static int Clean(int rgb,float x,float y,int side)
    {
        float height=side<0?1.14f:1.30f;
        float mask=1-Smooth(1.23f,1.58f,MathF.Sqrt(x*x+y*y/(height*height)));
        if(y>.35f)mask=MathF.Max(mask,Smooth(.35f,.53f,y)*(1-Smooth(1.095f,1.34f,MathF.Abs(x)))*(1-Smooth(1.16f,1.5f,y)));
        int skin=Skin(((side<0?.123f:.137f)+.061f*x)*side,(side<0?.530f:.503f)+.061f*y);
        return Mix(rgb,skin,mask);
    }

    internal int Paint(Vector3 p,int rgb,ref float light)
    {
        float ax=MathF.Abs(p.X);
        if(p.Z<.352f || p.Y is <.319f or >.642f || ax>.272f) return rgb;
        // Do not repaint bangs, side locks or the original W-shaped mouth.
        int r=rgb>>16,g=(rgb>>8)&255,b=rgb&255;
        if(r>175 && r-b>22 && b-g>16 && g<192) return rgb;
        // One continuous surface across the entire cheek. Do not let an eye's
        // paint mask dictate how the nose or the skin under the lashes is lit.
        float dx=MathF.Max(0,ax-.118f)*6.5f,dy=(p.Y-.499f+.080f*p.X)*7.04f;
        float blend=Close*Smooth(1,.385f,dx*dx+dy*dy)*Smooth(.352f,.404f,p.Z);
        float slope=(p.Y-.4f)*3.05f-.33f*Smooth(.423f,.361f,p.Y);
        var normal=Vector3.Normalize(new Vector3((p.X+.002f)*2.3f,slope,1));
        float skinLight=.81f+.24f*Math.Max(-.48f,Vector3.Dot(normal,lamp));
        light=float.Lerp(light,skinLight,blend);
        if(p.Z>.431f && p.Y is >.319f and <.469f && ax<.087f &&
            (sleep.Yawn>0 || sleep.Chew>0 || sleep.Pout>0))
        {
            int painted=Eyes(p,rgb);
            return SleepFace.Mouth(sleep,p,painted,ref light);
        }
        return Eyes(p,rgb);
    }

    int Eyes(Vector3 p,int rgb)
    {
        float ax=MathF.Abs(p.X);
        if(p.Y is <.357f or >.629f || ax>.255f) return rgb;
        int g=(rgb>>8)&255;
        float mx=(p.X+.012f)/.070f,my=(p.Y-.432f)/.037f;
        float lip=Smooth(2.10f,.86f,mx*mx+my*my);
        float ink=lip*(1-Smooth(124,216,g));
        if(p.X is >-.071f and <.055f && p.Y<.461f && g<130)return rgb;
        int side=p.X<0?-1:1;
        float x=(ax-(side<0?.123f:.137f))/.061f;
        float y=(p.Y-(side<0?.530f:.503f))/.061f;
        float mask=(1-ink)*
            Smooth(.352f,.382f,p.Z)*Smooth(.629f,.605f,p.Y)*
            Smooth(.357f,.387f,p.Y)*Smooth(.255f,.22f,ax)*MathF.Max(lip,Smooth(.013f,.053f,ax));
        if(mask<=0)return rgb;
        int source=rgb;
        rgb=Mix(rgb,Skin(p.X,p.Y),lip*Close);
        int result;
        if(sleep.LidL>0 || sleep.LidR>0 || sleep.Alarm>0 || sleep.Frown>0) result=SleepFace.Shade(sleep,rgb,x,y,side);
        else if(pull>=1) result=PullFace.Shade(rgb,x,y,side,force,MathF.Max(0,grip));
        else
        {
            result=stun>=0 ? DizzyFace.Shade(rgb,x,y,side,stun) :
                joy>0 ? Smile(rgb,x,y,side,grip>=0 && pull>0?1:joy) : rgb;
            if(pull>0)
            {
                int pulling=PullFace.Shade(rgb,x,y,side,force,MathF.Max(0,grip));
                // Blink between drawings. Only one iris can ever appear within a lid.
                float aperture=MathF.Abs(2*pull-1);
                float arc=.18f-.54f*MathF.Min(.64f,x*x);
                float d=MathF.Abs(y-arc);
                int visible=pull>.5f?pulling:result;
                int clean=Clean(rgb,x,y,side);
                float rim=Stroke(MathF.Sqrt(d*d+MathF.Pow(MathF.Max(0,MathF.Abs(x)-.76f),2)),.148f);
                int closed=Mix(clean,Ink,rim);
                int blink=Mix(closed,visible,Smooth(0,.19f,aperture)*Smooth(d-.10f,d+.10f,aperture*1.95f));
                float exterior=Smooth(1.01f,1.26f,MathF.Abs(x))*Smooth(-.48f,-1.38f,y);
                result=Mix(blink,Mix(result,pulling,pull),exterior);
            }
        }
        return Mix(source,result,mask);
    }

    static int Smile(int rgb,float x,float y,int side,float joy)
    {
        int c=Clean(rgb,x,y,side);
        float cheeka=(x-.58f)/.90f, cheekb=(y+1.09f)/.53f;
        c=Mix(c,0xff94ae,.71f*joy*(1-Smooth(.05f,1.04f,cheeka*cheeka+cheekb*cheekb)));
        float open=1-joy;
        float span=.76f+.64f*open;
        float xx=Math.Clamp(x,-span,span);
        float arc=(.20f-.59f*xx*xx-.047f*xx)*joy;
        float radius=1.52f*open*MathF.Sqrt(MathF.Max(0,1-xx*xx/(span*span)));
        float top=arc+radius;
        float lower=arc-radius;
        float reveal=Smooth(-.053f,.053f,MathF.Min(y-lower,top-y))*Smooth(0,.11f,open);
        if(open>.88f) reveal=MathF.Max(reveal,Smooth(.88f,1,open));
        c=Mix(c,rgb,reveal);
        float dy=y-top;
        float dist=MathF.Sqrt((x-xx)*(x-xx)+dy*dy/(1+1.39f*xx*xx));
        float bottom=MathF.Sqrt((x-xx)*(x-xx)+(y-lower)*(y-lower));
        float taper=1-Smooth(.32f,.58f,open)*Smooth(.73f,.94f,MathF.Abs(x));
        c=Mix(c,Ink,Stroke(bottom,.065f)*taper*Smooth(.08f,.22f,open)*(1-Smooth(.46f,.69f,open)));
        return Mix(c,Ink,Stroke(dist,.168f-.044f*MathF.Abs(xx))*taper*(1-Smooth(.44f,.66f,open)));
    }
}
