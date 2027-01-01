using System.Drawing.Drawing2D;
using System.Numerics;
using static System.MathF;
namespace DoroCursor;

internal sealed partial class Renderer
{
    FingerRenderer? finger;
    internal FingerRenderer Finger=>finger??=new();
    // Decode the texture and prepare the default hand surface before enabling
    // desktop sampling. No cursor is installed or shown by this offscreen draw.
    internal void PrepareHand()=>DrawFinger(new(default,default,default),0,false);
    internal Bitmap DrawFinger(Frame f,float yaw,bool pressed)=>
        Finger.Draw(f with {DoroHeight=HandAnchors.Size(f.OrangeWidth)},yaw,FrontHeight,pressed,opacity:f.Opacity,protectTip:true);
}

internal sealed partial class PetCanvas
{
    static Color C(int c,int alpha=255)=>Color.FromArgb(alpha,c>>16,(c>>8)&255,c&255);
    static void Star(Graphics g,float x,float y,float r,int color,int a=255){
        using var b=new SolidBrush(C(color,a));using var p=new GraphicsPath();
        for(int i=0;i<4;i++){
            var origin=new PointF(x+r*Cos(i*PI/2),y+r*Sin(i*PI/2));
            var end=new PointF(x+r*Cos((i+1)*PI/2),y+r*Sin((i+1)*PI/2));
            p.AddBezier(origin,new(x+(origin.X-x)*.26f,y+(origin.Y-y)*.26f),new(x+(end.X-x)*.26f,y+(end.Y-y)*.26f),end);
        }
        g.FillPath(b,p);
    }
    internal Bitmap Actor(Renderer renderer,Shot s,float view=0)
    {
        var f=s.Model;
        bool tap=HandAct.ProbeStar(s);
        float peek=s.Cue switch {
            Cue.Probe=>Joint.Smooth(0,.24f,s.Elapsed),
            Cue.Load or Cue.OrangeLoad=>1-Joint.Smooth(0,.27f,s.Elapsed), _=>0};
        bool mark=Abs(s.Mark)>.01f;
        bool custom=peek>0||s.Hanging>0;
        if(!custom&&!tap&&!mark)return Render(renderer,f);
        var solid=mark||tap||s.Scramble?f with {DoroOpacity=1}:f;
        var pet=custom ? renderer.Puppet(solid,s.Grip,s.Hanging,s.Clock,peek:peek,turn:s.BodyYaw,
            hand:s.Input.Hand && s.Hanging>=.75f?renderer.Finger:null,softPaw:s.Curious):renderer.Doro(solid);
        if(!mark&&!tap&&!s.Scramble)return pet;
        int h=f.DoroHeight,half=(int)Ceiling(h*1.56f);
        if(paint==null || paint.Width!=half*2+1)
        {
            paint?.Dispose();
            paint=new(half*2+1,half*2+1,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        }
        using(var g=Graphics.FromImage(paint))
        {
            g.Clear(Color.Transparent);
            g.DrawImageUnscaled(pet,half-pet.Width/2,half-pet.Height/2);
            g.TranslateTransform(half-f.Doro.X,half-f.Doro.Y);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            if(tap){
                float side=Sign(f.Pose.Yaw);
                var offset=view==0?Vector2.Zero:Camera.Project(Vector3.Transform(new Vector3(-side*.152f,0,0),
                    Matrix4x4.CreateRotationY(view))+new Vector3(side*.152f,0,0))*h;
                Star(g,s.Wrist.X-side*h*.152f+offset.X,s.Wrist.Y-h*.056f+offset.Y,h*.05f,0xffac37);
            }
            if(s.Scramble)
                for(int k=0;k<3;k++)
                    Star(g,f.Doro.X+h*(.55f+.088f*k),f.Doro.Y+h*(.35f-.19f*k),h/178f*(6+3*Sin(20*s.Clock+2*k)),0xffb045);
            if(mark){
                var glyph=s.Mark>0?new SleepPose(SleepAct.Question,T:s.Mark<.998f?.432f+.063f*s.Mark:.598f+.038f*Sin(s.Clock*5f)):
                    new SleepPose(SleepAct.Startle,T:-s.Mark<.998f?.03f-.12f*s.Mark:.32f);
                var at=f.Doro+new Vector2(-.15f*Sign(f.Pose.Yaw),-.087f+.109f*peek)*h;
                if(s.Curious && s.Mark>0 && s.Cue is Cue.Approach or Cue.Follow)at.Y+=.026f*h*Sin(s.Clock*6.4f);
                SleepGlyph.Draw(g,f with {Doro=at,Pose=f.Pose with {Sleep=glyph}});
            }
        }
        if(f.DoroOpacity<1)Fade(paint,f.DoroOpacity);
        return paint;
    }
}
