using static DoroCursor.Face;
namespace DoroCursor;

internal static class SleepFace
{
    internal static int Mouth(in SleepMotion motion,System.Numerics.Vector3 p,int rgb,ref float light)
    {
        float open=motion.Yawn+motion.Chew;
        float x=p.X+.009f,y=p.Y-.431f+.002f*x;
        // Feather the edge of the original smile. Draw inside that patch,
        // in rest-space, so the tongue follows the cheek and its depth.
        float skin=Smooth(.078f,.065f,MathF.Abs(x))*Smooth(.036f,.029f,y)*Smooth(-.092f,-.062f,y);
        float z=MathF.Min(1,MathF.Abs(x)/.0285f-1);
        float smile=-.010f+.019f*z*z-.084f*x;
        if(motion.Pout>0)
        {
            float mood=Smooth(0,.67f,motion.Pout);
            float w=float.Lerp(.056f,.042f,mood);
            var dx=Math.Clamp(x,-w,w);
            float arch=float.Lerp(smile,.0032f-.018f*(dx/w)*(dx/w),mood);
            float curve=MathF.Sqrt((x-dx)*(x-dx)+(y-arch)*(y-arch));
            float lower=MathF.Sqrt(x*x+(y+.021f)*(y+.021f)*5.4f);
            int lip=Mix(Skin(p.X,p.Y),0xe899ae,mood*Smooth(.033f,.016f,lower));
            lip=Mix(lip,Ink,Smooth(.0102f,.004f,curve));
            return Mix(rgb,lip,Smooth(0,.114f,motion.Pout)*skin);
        }
        float amount=Smooth(0,.061f,open);
        int clean=Mix(rgb,Skin(p.X,p.Y),skin*amount);
        float morph=Smooth(0,.165f,open);
        float u=x/float.Lerp(.060f,.039f+.014f*open,morph);
        float v=(y-float.Lerp(smile,-.009f-.010f*open,morph))/(.006f+.049f*open);
        float radius=u*u+v*v;
        float cover=Smooth(1.23f,.90f,radius);
        int inside=Mix(0x6d2848,0xb83c64,Smooth(.62f,-.33f,v));
        float tongue=Smooth(-.078f,.078f,-v-.117f-.751f*u*u);
        float shine=Smooth(.13f,.011f,(u+.24f)*(u+.24f)+(v+.32f)*(v+.32f)*2.8f);
        int pink=Mix(Mix(0xe55e91,0xffacc3,Smooth(-.84f,-.46f,v)),0xffdae1,shine*.65f);
        inside=Mix(inside,pink,tongue);
        int shape=Mix(inside,Ink,Smooth(.538f,.798f,radius));
        light=float.Lerp(light,.983f,cover*amount);
        return Mix(clean,shape,cover*amount);
    }

    internal static int Shade(in SleepMotion m,int rgb,float x,float y,int side)
    {
        float lid=side<0 ? m.LidL : m.LidR;
        if(m.Alarm>.5f)
        {
            int big=DizzyFace.Shade(rgb,.888f*x,.879f*y,side,.129f);
            if(lid<=0)return big;
            rgb=big;
        }
        if(lid<=0 && m.Frown<=0)return rgb;
        float open=1-lid;
        float w=.83f+.41f*open;
        float u=Math.Clamp(x,-w,w);
        float arc=float.Lerp(-.197f+.355f*u*u,.162f-.401f*u*u,m.Squint);
        float upper=arc+open*(1.64f-.67f*u*u);
        float lower=arc-open*(1.66f-.36f*u*u);
        float reveal=Smooth(0,.20f,open)*Smooth(-.054f,.054f,MathF.Min(upper-y,y-lower));
        reveal=MathF.Max(reveal,Smooth(.63f,1,open));
        int c=Mix(Clean(rgb,x,y,side),rgb,reveal);
        if(m.Joy>0)
        {
            float blush=(x-.58f)*(x-.58f)+3.6f*(y+1.13f)*(y+1.13f);
            c=Mix(c,0xff7799,m.Joy*.7f*Smooth(1.04f,.016f,blush));
        }
        if(m.Gaze!=0 && open>.08f)
        {
            // The nose stays on the paws while the tiny specular glint
            // follows a nearby orange. Limit it to the exposed iris.
            float dx=x-side*m.Gaze*.69f+.19f,dy=y-.076f;
            float glint=Smooth(.082f,.019f,dx*dx+dy*dy)*reveal;
            c=Mix(c,0xfff6ff,glint*Smooth(0,.22f,MathF.Abs(m.Gaze)));
        }
        if(m.Frown>0)
        {
            float blush=(x-.58f)*(x-.58f)+3.7f*(y+1.1f)*(y+1.1f);
            float visibleSkin=1-reveal*(1-Smooth(90,204,(rgb>>8)&255));
            c=Mix(c,0xff7c90,.662f*m.Frown*Smooth(.879f,.039f,blush)*visibleSkin);
        }
        if(m.AngledEyes>0)
        {
            // x points outwards on either cheek. Fold both lids from a common
            // inner tip, giving a single pair of round-ended strokes per eye.
            float amount=m.AngledEyes;
            float tip=float.Lerp(-.83f,-.68f,amount);
            float length=float.Lerp(1.66f,1.36f,amount);
            float height=.56f*amount;
            // The source's left eye sits slightly higher. Balance the two
            // inner tips on the cheek, without cancelling head tilt or yaw.
            float centre=(side<0?-.26f:.207f)-.122f*x;
            float a=x-tip,b=MathF.Abs(y-float.Lerp(arc,centre,amount));
            float t=Math.Clamp((a*length+b*height)/(length*length+height*height),0,1);
            a-=length*t;
            b-=height*t;
            float thickness=float.Lerp(.142f-.021f*u,.144f,amount);
            return Mix(c,Ink,Stroke(MathF.Sqrt(a*a+b*b),thickness));
        }
        float d=y-upper;
        float curve=MathF.Sqrt((x-u)*(x-u)+d*d/(1+.48f*u*u));
        float edge=y-lower;
        c=Mix(c,Ink,Stroke(MathF.Sqrt((x-u)*(x-u)+edge*edge),.063f)*Smooth(.15f,.24f,open)*Smooth(.6f,.40f,open));
        return Mix(c,Ink,Stroke(curve,.142f-.021f*u)*Smooth(.085f,.47f,lid));
    }
}
