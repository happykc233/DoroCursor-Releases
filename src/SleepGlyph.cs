using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using static DoroCursor.Face;
namespace DoroCursor;

// Orthographic view of a round, extruded stroke. Bake its front-most surface,
// normal lighting and small Fresnel rim once, at a larger scale than display.
internal static class SleepGlyph
{
    static readonly Lazy<Bitmap> Question=new(()=>Sculpt(QuestionPath()));
    static readonly Lazy<Bitmap> Alert=new(()=>Sculpt([new(0,-.382f),new(0,.103f)],alert:true));
    static readonly Lazy<Bitmap> Zed=new(()=>Sculpt(
        [new(-.294f,-.378f),new(.306f,-.378f),new(-.306f,.378f),new(.294f,.378f)],true));
    internal static bool Visible(in Frame f)
    {
        var s=f.Pose.Sleep;
        return s.Act==SleepAct.Question && s.T is >.432f and <.842f ||
            s.Act==SleepAct.Asleep && s.Zzz is >0 and <1 ||
            s.Act==SleepAct.Startle && s.T is >.028f and <.786f;
    }

    internal static void Draw(Graphics g,in Frame f)
    {
        var s=f.Pose.Sleep;
        if(s.Act==SleepAct.Asleep)
        {
            Drift(g,f,s.Zzz);
            return;
        }
        float t=s.T;
        float h=f.DoroHeight;
        if(s.Act==SleepAct.Startle)
        {
            float pop=SleepMotion.Pulse(t,.028f,.148f,.622f,.786f);
            float height=MathF.Max(17,.294f*h);
            var origin=f.Doro+Chase.HeadOffset(f.Pose,f.DoroHeight);
            var target=Place(f,origin,origin+new Vector2(-.035f,-.738f)*h,height);
            Stamp(g,Alert.Value,target,height*pop*(1+.157f*Smooth(.33f,.13f,t)),7-17*Smooth(.13f,.43f,t));
            return;
        }
        float enter=Smooth(.432f,.492f,t),leave=Smooth(.842f,.776f,t);
        float scale=enter*leave+.145f*SleepMotion.Pulse(t,.454f,.495f,.499f,.545f);
        if(scale<.04f)return;
        float drift=MathF.Sin((t-.453f)*MathF.Tau*5.1f);
        float size=MathF.Max(.24f*h,15f);
        var head=f.Doro+Chase.HeadOffset(f.Pose,f.DoroHeight);
        var start=head+h*new Vector2(-.035f,-.786f+.028f*drift+.096f*(1-enter));
        var p=Place(f,head,start,size);
        Stamp(g,Question.Value,p,size*scale,-4+6*drift);
    }

    static void Drift(Graphics g,in Frame f,float t)
    {
        float h=f.DoroHeight;
        var head=f.Doro+Chase.HeadOffset(f.Pose,f.DoroHeight);
        float side=MathF.Sin(f.Pose.Yaw)<0?-1:1;
        if(!f.FxBounds.IsEmpty)
        {
            if(head.X-f.FxBounds.Left<.83f*h) side=1;
            else if(f.FxBounds.Right-head.X<.83f*h) side=-1;
        }
        float wave=MathF.Sin(t*MathF.Tau);
        var start=head+new Vector2(side*(.31f+.26f*t+.018f*wave),-.605f-.38f*t)*h;
        var group=Place(f,head,start,.61f*h);
        for(int i=0;i<3;i++)
        {
            float u=(t-.084f*i)/.832f;
            if(u<=0 || u>=1)continue;
            float size=MathF.Max(h*.196f,13f)*(1-.12f*i)*Smooth(0,.238f,u);
            if(size<.85f)continue;
            var p=group+new Vector2(.177f*side,-.170f)*(1-i)*h;
            Stamp(g,Zed.Value,p,size,side*(-9+5*MathF.Sin(7*u)),Smooth(1,.497f,u));
        }
    }

    static Vector2 Place(in Frame f,Vector2 head,Vector2 p,float size)
    {
        var margin=new Vector2(.63f*size+1.5f);
        Vector2 limit=new(f.DoroHeight*1.54f);
        var lo=f.Doro-limit;
        var hi=f.Doro+limit;
        if(!f.FxBounds.IsEmpty)
        {
            lo=Vector2.Max(lo,new(f.FxBounds.Left,f.FxBounds.Top));
            hi=Vector2.Min(hi,new(f.FxBounds.Right-1,f.FxBounds.Bottom-1));
        }
        lo+=margin;
        hi-=margin;
        float h=f.DoroHeight;
        if(p.Y<lo.Y && head.Y-lo.Y<.62f*h)
        {
            float side=head.X-lo.X>hi.X-head.X ? -1 : 1;
            p.X=head.X+side*h*.657f;
        }
        p=Vector2.Clamp(p,lo,hi);
        float radius=.64f*size+.55f*f.OrangeWidth+1;
        if(Vector2.DistanceSquared(f.Orange,p)<radius*radius)
        {
            float side=p.X-lo.X>hi.X-p.X ? -1 : 1;
            p.X=f.Orange.X+side*radius;
            p=Vector2.Clamp(p,lo,hi);
        }
        return p;
    }

    static void Stamp(Graphics g,Bitmap image,Vector2 p,float size,float angle,float opacity=1)
    {
        var state=g.Save();
        try
        {
            g.TranslateTransform(p.X,p.Y);
            g.RotateTransform(angle);
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            float extent=size*.623f;
            if(opacity>=1)g.DrawImage(image,new RectangleF(-extent,-extent,2*extent,2*extent));
            else
            {
                using var alpha=new ImageAttributes();
                alpha.SetColorMatrix(new ColorMatrix {Matrix33=opacity});
                g.DrawImage(image,new PointF[]{new(-extent,-extent),new(extent,-extent),new(-extent,extent)},
                    new RectangleF(0,0,image.Width,image.Height),GraphicsUnit.Pixel,alpha);
            }
        }
        finally { g.Restore(state); }
    }

    static Vector2[] QuestionPath()
    {
        var path=new List<Vector2>();
        void Cubic(Vector2 a,Vector2 b,Vector2 c,Vector2 d)
        {
            for(int i=0;i<16;i++)
            {
                float t=i/16f,u=1-t;
                path.Add(u*u*u*a+3*u*u*t*b+3*u*t*t*c+t*t*t*d);
            }
        }
        Cubic(new(-.21f,-.257f),new(-.148f,-.478f),new(.209f,-.446f),new(.209f,-.223f));
        Cubic(new(.209f,-.223f),new(.209f,-.005f),new(0,-.058f),new(0,.115f));
        path.Add(new(0,.115f));
        return path.ToArray();
    }

    static Bitmap Sculpt(Vector2[] path,bool zed=false,bool alert=false)
    {
        const int n=144;
        var image=new Bitmap(n,n,PixelFormat.Format32bppPArgb);
        var half=Vector3.Normalize(new Vector3(-.34f,-.46f,1));
        for(int y=0;y<n;y++)
        for(int x=0;x<n;x++)
        {
            var p=(new Vector2(x+.5f,y+.5f)/n-new Vector2(.5f))*1.246f;
            var delta=zed?new Vector2(2):p-new Vector2(0,.40f);
            for(int i=1;i<path.Length;i++)
            {
                var edge=path[i]-path[i-1];
                var v=p-path[i-1];
                var d=v-edge*Math.Clamp(Vector2.Dot(v,edge)/edge.LengthSquared(),0,1);
                if(d.LengthSquared()<delta.LengthSquared())delta=d;
            }
            var r=delta.Length();
            float radius=alert?.092f+.061f*Smooth(.118f,-.439f,p.Y):.098f;
            if(r>=radius+.052f)continue;
            if(r>radius)
            {
                image.SetPixel(x,y,Color.FromArgb(235,255,250,255));
                continue;
            }
            var normal=new Vector3(delta/radius,MathF.Sqrt(1-r*r/(radius*radius)));
            var glint=MathF.Pow(MathF.Max(0,Vector3.Dot(half,normal)),18);
            int light=(int)(11+20*normal.Z+81*glint+14*MathF.Pow(1-normal.Z,3));
            image.SetPixel(x,y,alert?
                Color.FromArgb(Math.Min(255,184+light),Math.Min(255,6+light),Math.Min(255,36+light)):
                zed?
                Color.FromArgb(59+light,52+light,Math.Min(255,136+light+(int)(25*normal.Z))):
                Color.FromArgb(light+2,light,light+9));
        }
        return image;
    }
}
