using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Numerics;
using static System.MathF;
namespace DoroCursor;

internal sealed class Painter:IDisposable
{
    readonly PetCanvas actors=new();
    readonly Renderer renderer=new(){Studio=true};
    readonly Bitmap plate=new(1280,800,PixelFormat.Format32bppPArgb);
    readonly Bitmap canvas=new(1280,800,PixelFormat.Format32bppPArgb);
    readonly Dictionary<int,Font> fonts=new();
    static Color C(int c,int alpha=255)=>Color.FromArgb(alpha,c>>16,(c>>8)&255,c&255);
    const int Ink=0x473347,Rose=0xb34068,Mute=0x785e71;
    static Graphics Setup(Bitmap b){
        var g=Graphics.FromImage(b);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        return g;
    }
    void Label(Graphics g,string text,float x,float y,int size,int color=Ink,bool bold=false,bool center=false)
    {
        int k=bold?-size:size;
        if(!fonts.TryGetValue(k,out var font))fonts[k]=font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
        using var ink=new SolidBrush(C(color));
        using var fmt=new StringFormat(StringFormat.GenericTypographic){Alignment=center?StringAlignment.Center:StringAlignment.Near,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap};
        g.DrawString(text,font,ink,x,y,fmt);
    }
    static GraphicsPath Pill(float x,float y,float w,float h,float r)
    {
        var p=new GraphicsPath();
        r*=2;
        p.AddArc(x,y,r,r,180,90);p.AddArc(x+w-r,y,r,r,270,90);
        p.AddArc(x+w-r,y+h-r,r,r,0,90);p.AddArc(x,y+h-r,r,r,90,90);p.CloseFigure();return p;
    }
    static void Rect(Graphics g,float x,float y,float w,float h,float r,int color,int a=255){
        using var b=new SolidBrush(C(color,a));using var p=Pill(x,y,w,h,r);g.FillPath(b,p);
    }
    static void Glow(Graphics g,float x,float y,float w,float h,int color,int a){
        using var path=new GraphicsPath();
        path.AddEllipse(x-w/2,y-h/2,w,h);
        using var b=new PathGradientBrush(path){CenterColor=C(color,a),SurroundColors=[C(color,0)],CenterPoint=new(x,y)};
        g.FillPath(b,path);
    }
    static void Star(Graphics g,float x,float y,float r,int color,int a=255){
        using var b=new SolidBrush(C(color,a));using var p=new GraphicsPath();
        for(int i=0;i<4;i++){
            var origin=new PointF(x+r*Cos(i*PI/2),y+r*Sin(i*PI/2));
            var end=new PointF(x+r*Cos((i+1)*PI/2),y+r*Sin((i+1)*PI/2));
            p.AddBezier(origin,new(x+(origin.X-x)*.26f,y+(origin.Y-y)*.26f),new(x+(end.X-x)*.26f,y+(end.Y-y)*.26f),end);
        }
        g.FillPath(b,p);
    }
    public Painter()
    {
        using var g=Setup(plate);
        using var wash=new LinearGradientBrush(new Point(0,0),new Point(1280,800),C(0xfff0e0),C(0xf4deec));
        g.FillRectangle(wash,0,0,1280,800);
        Glow(g,632,348,1240,890,0xfffcf5,248);
        Glow(g,215,600,725,650,0xf7c5ce,134);
        Glow(g,1132,202,552,460,0xfff8e7,177);
        using var dot=new SolidBrush(C(0xffffff,134));
        for(int i=0;i<35;i++)for(int j=0;j<16;j++){
            int x=i*38+19*(j%2),y=86+38*j;
            if((x-640)*(x-640)+2*(y-362)*(y-362)>242000)g.FillEllipse(dot,x,y,4,4);
        }
        Star(g,222,234,17,0xf5a858,150);Star(g,240,210,7,0xfffcf4);
        Star(g,1067,452,19,0xffffff,238);Star(g,1093,475,8,0xd992b7,175);
        Star(g,202,527,11,0xffffff);Star(g,985,181,11,0xe99bb1,138);
        Rect(g,0,-25,1280,105,23,0xfffcfa,235);
        Rect(g,0,667,1280,163,25,0xfffcfa,244);
        Rect(g,46,695,7,76,3.5f,0xda7196);
        using var fruit=new LinearGradientBrush(new Point(40,20),new Point(66,65),C(0xffcd68),C(0xf17b30));
        g.FillEllipse(fruit,43,26,35,32);
        g.FillEllipse(Brushes.White,50,32,7,5);
        using var leaf=new SolidBrush(C(0x74a569));
        g.FillPie(leaf,58,15,18,13,1,184);
        Label(g,"Doro",91,40,30,Ink,true);
        Label(g,"小手奇遇",183,41,23,Rose,true);
        using var pen=new Pen(C(0xe7d3d8),2);
        g.DrawLine(pen,311,26,311,54);
    }
    void Glove(Graphics g,Frame f,Shot s,float z)
    {
        Renderer.PaintAt(g,renderer.Finger.Buffer.Image,renderer.Finger.Centre);
        if(s.Input.Left||s.Input.Right){
            using var pen=new Pen(C(s.Input.Right?0x9663bc:0xd65181),3.3f*z){StartCap=LineCap.Round,EndCap=LineCap.Round};
            for(int k=-1;k<=1;k++){
                float a=k*.78f;
                Vector2 ray=new(Sin(a),-Cos(a));
                var start=f.Orange+ray*(z*15);
                var end=f.Orange+ray*(z*24);
                g.DrawLine(pen,start.X,start.Y,end.X,end.Y);
            }
        }
    }
    void Scene(Graphics g,Shot s,float z,Vector2 center)
    {
        Vector2 CameraPoint(Vector2 p)=>new Vector2(640,373)+(p-center)*z;
        var wrist=CameraPoint(s.Wrist);
        if(s.Input.Special){
            Vector2 p=CameraPoint(s.Input.Tip);
            using var ib=new Pen(C(Ink),4){StartCap=LineCap.Round,EndCap=LineCap.Round};
            g.DrawLine(ib,p.X,p.Y-19,p.X,p.Y+19);
            foreach(int d in new[]{-1,1})g.DrawLine(ib,p.X-8,p.Y+d*19,p.X+8,p.Y+d*19);
            Label(g,"文字输入区域",640,426,24,Mute,false,true);
            return;
        }
        var f=s.Model with {Doro=CameraPoint(s.Model.Doro),Orange=CameraPoint(s.Input.Tip),DoroHeight=(int)Round(178*z),OrangeWidth=(int)Round(60*z)};
        var q=f.Doro;
        float h=f.DoroHeight;
        float lift=s.Air*z;
        float mix=s.Hanging;
        float shadowY=float.Lerp(q.Y+.484f*h+lift,wrist.Y+1.14f*h,mix);
        shadowY=Min(652,shadowY);
        float fade=Max(0,1-.61f*mix-.64f*float.Clamp(lift/h,0,1));
        Glow(g,q.X,shadowY,h*1.35f,h*.226f,0x945472,(int)(77*fade));
        Glow(g,q.X,shadowY,h*.81f,h*.098f,0x814662,(int)(77*fade));
        if(!s.Input.Hand) {
            Glow(g,f.Orange.X,f.Orange.Y+h*.18f,h*.36f,h*.066f,0xbc674b,82);

        }
        bool front=s.Hanging<.75f;
        if(s.Input.Hand)renderer.DrawFinger(f,s.FingerYaw,s.Input.Left);
        if(s.Input.Hand&&!front)Glove(g,f,s,z);
        var actor=actors.Actor(renderer,s with {Model=f,Wrist=wrist,Air=lift});
        Renderer.PaintAt(g,actor,q);
        if(s.Input.Hand && front)Glove(g,f,s,z);
        if(!s.Input.Hand)Renderer.PaintAt(g,renderer.Orange(f),f.Orange);
    }
    static string Title(Shot s)
    {
        if(s.Cue==Cue.Hold){
            if(s.Scramble)return "差点掉了！蹬腿爬回来";
            if(s.Input.Right)return "右键照常使用";
            if(s.Input.Left)return s.Speed>.65f?"抓紧，跟着拖动":"按下左键，收紧双爪";
            if(s.Clicks!=0)return $"松开回弹 · 第 {s.Clicks} 次";
            if(s.Idle>0)return new[]{"","晃晃后腿","闭眼蹭蹭手腕","抬头看一眼","爬上去，又滑下来"}[s.Idle];
            if(s.Wrist.Y>471)return "换个方向挂着";
            if(s.Speed>4)return "惯性甩动";
            if(s.Speed>.42f||Abs(s.AngleRate)>.68f)return "跟着小手摇摆";
            return "抱住啦";
        }
        if(s.Cue==Cue.Drop&&s.Landing>=2)
            return s.Model.StunAge is >=.4f and <1.49f ? "转晕了……" :
                s.Model.StunAge>=1.49f||s.Elapsed>1.75f?"眨眨眼，站稳了！":"甩飞了，闭眼！";
        return s.Cue switch{
            Cue.Orange=>"跟着欧润吉",Cue.Wait=>"橘子变成小手了",Cue.Approach=>"先追上小手",Cue.Brake=>"急刹车",
            Cue.Search=>(s.Search/s.Duration) switch{
                <.24f=>"愣一下，歪头看",<.55f=>"左看看，右看看",<.75f=>"低下头闻两下",<.91f=>"伸爪摸摸空气",_=>"盯住小手"},
            Cue.Follow=>s.Pass>0?"追上去，再扑一次":s.Search>=s.Duration?"追上再试探":"暂停寻找，先跟上",
            Cue.Probe=>"小心地碰两下",Cue.Load=>"压低身体，扭扭屁股",Cue.Leap=>"飞扑！",
            Cue.Miss=>"扑空了……",Cue.Cheer=>s.Landing>=2?"发现你啦！":"原来你在这里！",Cue.OrangeLoad=>"发现橘子，重新瞄准",
            Cue.OrangeLeap=>s.Pass>0?"收爪，顺势落地":"顺势扑向橘子",Cue.Drop=>new[]{"一屁股坐下","脚尖落地，滑一步","弹起，翻滚，摇摇头","四脚朝天，蹬蹬腿"}[s.Landing],
            Cue.Retake=>"转身，追上去！",Cue.Repounce=>s.Input.Hand?"反扑，抱住手腕！":"收爪，顺势落地",
            Cue.Return=>"站稳，继续追橘子",Cue.Hidden=>"Doro 和橘子暂时隐藏",_=>""};
    }
    public Bitmap Draw(Shot s,Chapter ch,int index,int total,float progress,bool free=false)
    {
        using var g=Setup(canvas);
        g.DrawImageUnscaled(plate,0,0);
        Label(g,free?"自由试玩":ch.Title,342,40,26,Ink,true);
        if(!free){
            Rect(g,1065,20,169,42,21,0xf8e6ed);
            Label(g,$"第 {index+1:00} 幕   /   {total:00}",1149,40,19,Rose,true,true);
            if(progress>.002f)Rect(g,0,77,1280*Min(progress,1),3,1.4f,0xe096ae);
        }else Label(g,"实时互动",1134,40,21,Rose,true,true);
        var save=g.Save();g.SetClip(new Rectangle(0,80,1280,587));
        Scene(g,s,free?1:s.Lens,free?new(640,373):new(s.PanX,s.Pan));
        g.Restore(save);
        Label(g,Title(s),76,712,31,Ink,true);
        Label(g,free?"小手每 20 秒转一圈。试试连点、左右甩动，按住空格变回橘子。":ch.Hint,76,755,21,Mute);
        string input=s.Input.Special?"文本指针":!s.Input.Hand?"橘子光标":s.Input.Left?"左键按住":s.Input.Right?"右键按住":s.Speed>3.9f?"快速移动":s.Speed>.24f?"移动小手":"小手停留";
        bool orange=!s.Input.Hand;
        Rect(g,1042,704,190,56,28,orange?0xffeed8:0xfbe7ef);
        Rect(g,1067,726,12,12,6,orange?0xf1993b:0xd4618b);
        Label(g,input,1150,731,22,orange?0x994f1f:Rose,true,true);
        return canvas;
    }
    public void Dispose(){actors.Dispose();renderer.Dispose();canvas.Dispose();plate.Dispose();foreach(var f in fonts.Values)f.Dispose();}
}
