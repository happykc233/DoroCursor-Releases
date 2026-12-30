using System.Drawing.Drawing2D;
using System.Numerics;
namespace DoroCursor;

/// <summary>Drawn on the same transparent surface as Doro. No independent clock, windows or input.</summary>
internal static partial class Effects
{
    enum Shape { Heart, Drop, Star }

    static float Ease(float x)
    {
        x=Math.Clamp(x,0,1);
        return x*x*(3-2*x);
    }

    public static void Draw(Graphics g, Frame f)
    {
        if(SleepGlyph.Visible(f)) SleepGlyph.Draw(g,f);
        bool hearts=f.HeartAge is >=0 and <.65f;
        bool sweat=f.GripAge>=.21f;
        bool stars=f.StunAge is >=.43f and <2f;
        if(!hearts && !sweat && !stars && !OrbitPose.ShowStars(f.SitAge)) return;
        var state=g.Save();
        try
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            var head=f.Doro+Chase.HeadOffset(f.Pose,f.DoroHeight);
            if(sweat) Sweat(g,f,head);
            if(hearts)
            {
                // A new bite gets its full burst. Only the immediately preceding burst can overlap.
                if(f.PrevHeartAge>=0 && f.HeartAge<.13f)
                    Hearts(g,f,head,f.PrevHeartAge,1-Ease(f.HeartAge/.13f));
                Hearts(g,f,head,f.HeartAge,1);
            }
            if(stars) Stars(g,f,head);
            if(OrbitPose.ShowStars(f.SitAge)) OrbitStars(g,f,head);
        }
        finally { g.Restore(state); }
    }

    static void Hearts(Graphics g,Frame f,Vector2 head,float age,float opacity)
    {
        float h=f.DoroHeight;
        float facing=MathF.Sin(f.Pose.Yaw);
        float side=facing<-.12f ? 1 : -1;
        float aperture=1;
        if(!f.FxBounds.IsEmpty)
        {
            // Open the fan towards the desktop interior when close to a corner.
            if(head.X-f.FxBounds.Left<h) side=1;
            else if(f.FxBounds.Right-head.X<h) side=-1;
            aperture=Ease((head.Y-f.FxBounds.Top-.2f*h)/(.81f*h));
        }
        for(int i=0;i<3;i++)
        {
            float t=(age-.055f*i)/.54f;
            if(t<0 || t>=1) continue;
            float show=Ease(t/.105f);
            float size=1+.12f*MathF.Sin(5.5f*t)-.18f*Ease((t-.68f)/.32f);
            float r=MathF.Max(5.4f,.088f*h)*size*(.58f+.42f*show)*(i==0?1:i==1?.72f:.81f);
            float u=i==0?.36f:i==1?.09f:.64f;
            float v=i==0?.54f:i==1?.515f:.215f;
            if(i==1) v+=.13f*MathF.Max(0,facing); // Clear the higher hair bun.
            u+=t*(i==1?.03f:.17f)+.04f*MathF.Sin(6*t+i*1.4f);
            v+=t*(i==2?.42f:.49f);
            u+=(1-aperture)*(.40f+.16f*t);
            v=v*aperture+(1-aperture)*(i==1?.06f:i==0?-.16f:-.39f);
            var p=head+new Vector2(side*u,-v)*h;
            Stamp(g,f,Shape.Heart,p,r,side*(i==1?-9:15)+6*MathF.Sin(5*t+i),opacity*(1-Ease((t-.60f)/.40f)));
        }
    }

    static void Sweat(Graphics g,Frame f,Vector2 head)
    {
        float h=f.DoroHeight,force=Math.Clamp((f.Stretch-1)/4.6f,0,1);
        // Add extra launches on a common timeline. Varying the drag force never restarts the arc.
        for(int side=-1;side<=1;side+=2)
        for(int i=0;i<3;i++)
        {
            float age=f.GripAge-.21f-i*.20f-(side==1?.095f:0);
            if(age<0) continue;
            float t=age%.60f/.36f;
            if(t>=1) continue;
            float load=i==0?1:Ease((force-(i==1?.12f:.57f))/.27f);
            float alpha=load*Ease(t/.125f)*(1-Ease((t-.64f)/.36f));
            float r=MathF.Max(4.7f,h*.064f)*(.84f+.22f*force)*(i==1?.82f:1);
            float throwX=.28f+.25f*force, rise=.40f+.21f*force-.11f*i;
            var p=head+new Vector2(side*(.415f+throwX*t),-.31f-rise*t+.58f*t*t)*h;
            float turn=MathF.Atan2(side*throwX,rise-1.16f*t)*180/MathF.PI;
            // During a sustained spin the drops coast away from the turning head.
            if(f.Pose.AirTurn!=0)
            {
                var axis=new Vector2(MathF.Cos(f.Axis),MathF.Sin(f.Axis));
                Vector2 tangent=new(axis.Y,-axis.X);
                Vector2 trail=(-.52f*tangent*f.Pose.AirTurn-.23f*axis*MathF.Abs(f.Pose.AirTurn));
                p+=h*t*trail;
                turn=MathF.Atan2(side*throwX+trail.X,rise-1.16f*t-trail.Y)*180/MathF.PI;
            }
            Stamp(g,f,Shape.Drop,p,r,turn,alpha);
        }
    }

    static void Stars(Graphics g, Frame f,Vector2 head)
    {
        float h=f.DoroHeight,age=f.StunAge-.43f;
        float seed=f.Pose.Variant;
        float fly=Ease((f.StunAge-1.78f)/.22f);
        float show=Ease(age/.115f);
        for(int i=0;i<3;i++)
        {
            float angle=MathF.Tau*(age*(1.16f+.14f*seed)+i/3f+.3f*seed);
            float depth=MathF.Sin(angle);
            float x=(.455f+.39f*fly)*MathF.Cos(angle);
            float y=-.54f+(.18f+.16f*fly)*depth-.22f*fly;
            float radius=MathF.Max(5.7f,.094f*h)*(.98f+.11f*depth)*(.63f+.37f*show);
            Stamp(g,f,Shape.Star,head+new Vector2(x,y)*h,radius,angle*31,show*(1-fly));
        }
    }

    static void Stamp(Graphics g,Frame f,Shape kind,Vector2 p,float r,float degrees,float alpha)
    {
        if(alpha<.012f) return;
        // Reserve space for the rim in the fixed-size layered window, even for tiny pet settings.
        Vector2 half=new(1.55f*f.DoroHeight);
        Vector2 lo=f.Doro-half,hi=f.Doro+half;
        if(!f.FxBounds.IsEmpty)
        {
            lo=Vector2.Max(lo,new Vector2(f.FxBounds.Left,f.FxBounds.Top));
            hi=Vector2.Min(hi,new Vector2(f.FxBounds.Right-1,f.FxBounds.Bottom-1));
        }
        Vector2 pad=new(r*1.12f+2);
        if(lo.X+2*pad.X>hi.X || lo.Y+2*pad.Y>hi.Y) return;
        p=Vector2.Clamp(p,lo+pad,hi-pad);
        // Keep the click point readable even during a sudden U-turn.
        float exclusion=r+MathF.Max(3f,.2f*r)+.3f*f.OrangeWidth;
        var away=p-f.Orange;
        if(away.LengthSquared()<exclusion*exclusion)
        {
            if(away.LengthSquared()<.001f) away=Vector2.UnitY;
            p=Vector2.Clamp(f.Orange+Vector2.Normalize(away)*exclusion,lo+pad,hi-pad);
            if(Vector2.DistanceSquared(p,f.Orange)<(r+3)*(r+3))
            {
                // A corner can clamp the projected point back into the fruit. Use its inward side.
                Vector2 toward=(lo+hi)*.5f-f.Orange;
                if(toward.LengthSquared()<.001f) return;
                p=Vector2.Clamp(f.Orange+Vector2.Normalize(toward)*exclusion,lo+pad,hi-pad);
                if(Vector2.DistanceSquared(p,f.Orange)<(r+3)*(r+3)) return;
            }
        }
        var saved=g.Save();
        g.TranslateTransform(p.X,p.Y);
        g.RotateTransform(degrees);
        g.ScaleTransform(r,r);
        using var path=new GraphicsPath();
        Trace(path,kind);
        int a=(int)(alpha*255+.5f);
        var (top,bottom,edge)=kind switch
        {
            Shape.Heart=>(0xff9ebe,0xf51f61,0xd9235e),
            Shape.Drop=>(0x9df8ff,0x1aafff,0x1786d9),
            _=>(0xfff995,0xffb20d,0xe7890b)
        };
        static Color Tint(int rgb,int a) => Color.FromArgb(a,rgb>>16,rgb>>8 & 255,rgb & 255);
        using var rim=new Pen(Tint(0xfffcff,a*9/10),MathF.Max(.28f,2.75f/r)) {LineJoin=LineJoin.Round};
        using var ink=new Pen(Tint(edge,a),MathF.Max(.105f,1.15f/r)) {LineJoin=LineJoin.Round};
        using var fill=new LinearGradientBrush(new PointF(-.21f,-1),new PointF(.21f,1),Tint(top,a),Tint(bottom,a));
        g.DrawPath(rim,path);
        g.DrawPath(ink,path);
        g.FillPath(fill,path);
        using var glint=new SolidBrush(Tint(0xffffff,a));
        var shine=kind switch
        {
            Shape.Heart=>new RectangleF(-.65f,-.57f,.355f,.31f),
            Shape.Drop=>new RectangleF(-.39f,-.66f,.245f,.34f),
            _=>new RectangleF(-.34f,-.365f,.30f,.25f)
        };
        g.FillEllipse(glint,shine);
        g.Restore(saved);
    }

    static void Trace(GraphicsPath path,Shape kind)
    {
        if(kind==Shape.Heart)
        {
            path.AddBezier(0,-.52f,-.51f,-1.32f,-1.29f,-.52f,-.80f,.17f);
            path.AddBezier(-.80f,.17f,-.56f,.50f,-.13f,.85f,0,.88f);
            path.AddBezier(0,.88f,.13f,.85f,.56f,.5f,.80f,.17f);
            path.AddBezier(.80f,.17f,1.29f,-.52f,.51f,-1.32f,0,-.52f);
        }
        else if(kind==Shape.Drop)
        {
            path.AddBezier(0,1,-.14f,.68f,-.59f,.10f,-.59f,-.32f);
            path.AddBezier(-.59f,-.32f,-.59f,-1.14f,.59f,-1.14f,.59f,-.32f);
            path.AddBezier(.59f,-.32f,.59f,.10f,.14f,.68f,0,1);
        }
        else
        {
            // Round the five tips and the hollows so they survive at 10 pixels wide.
            Span<Vector2> points=stackalloc Vector2[10];
            for(int i=0;i<10;i++)
            {
                float theta=i*MathF.PI/5;
                points[i]=new Vector2(MathF.Sin(theta),-MathF.Cos(theta))*(i%2==0?1.10f:.54f);
            }
            for(int i=0;i<10;i++)
            {
                var b=points[i];
                var a=Vector2.Lerp(b,points[(i+9)%10],.24f);
                var c=Vector2.Lerp(b,points[(i+1)%10],.24f);
                path.AddBezier(a.X,a.Y,b.X,b.Y,b.X,b.Y,c.X,c.Y);
            }
        }
        path.CloseFigure();
    }
}
