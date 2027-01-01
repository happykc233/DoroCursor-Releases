using System.Drawing.Drawing2D;

namespace DoroCursor;

internal sealed partial class SettingsWindow
{
    Bitmap? backdrop,flatBackdrop;
    Rectangle cachedStage;
    Rectangle Stage
    {
        get
        {
            int top=LeftPane.Top+P(17);
            int floor=ActionsVisible?actionTitle.Top-P(35)-Math.Min((int)(LeftPane.Width*.17f),P(90)):
                LeftPane.Bottom-Math.Clamp(LeftPane.Height/3,P(176),P(223));
            int width=Math.Min((int)(LeftPane.Width*.86f),(int)((floor-top)*1.10f));
            if(!ActionsVisible)
            {
                floor=Math.Min(floor,LeftPane.Bottom-P(140)-(int)(width*.185f));
                width=Math.Min(width,(int)((floor-top)*1.10f));
            }
            return new((LeftPane.Width-width)/2,top,width,floor-top);
        }
    }

    // The arch is static between resizes. The preview and playback clock
    // are painted separately from this background, with the original meshes.
    void PaintBackdrop(Graphics target)
    {
        if(backdrop==null||backdrop.Size!=LeftPane.Size||cachedStage!=Stage)
        {
            backdrop?.Dispose();
            flatBackdrop?.Dispose();flatBackdrop=null;
            backdrop=new Bitmap(LeftPane.Width,LeftPane.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            cachedStage=Stage;
            using var g=Graphics.FromImage(backdrop);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TranslateTransform(0,-LeftPane.Top);
            DrawArch(g,Stage);
        }
        if(!ActionsVisible&&scene.Fraction>0)
        {
            if(flatBackdrop==null)
            {
                flatBackdrop=new Bitmap(LeftPane.Width,LeftPane.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using var g=Graphics.FromImage(flatBackdrop);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.TranslateTransform(0,-LeftPane.Top);
                DrawArch(g,Stage,false);
            }
            target.DrawImageUnscaled(flatBackdrop,LeftPane.Location);
            if(scene.Fraction<1)
            {
                using var alpha=new System.Drawing.Imaging.ImageAttributes();
                alpha.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix {Matrix33=1-scene.Fraction});
                target.DrawImage(backdrop,LeftPane,0,0,backdrop.Width,backdrop.Height,GraphicsUnit.Pixel,alpha);
            }
            return;
        }
        target.DrawImageUnscaled(backdrop,LeftPane.Location);
    }

    internal static void Shadow(Graphics g,float x,float y,float w,float h,float strength)
    {
        using var shadow=new GraphicsPath();
        shadow.AddEllipse(x-w/2,y-h/2,w,h);
        using var shade=new PathGradientBrush(shadow)
        {
            CenterColor=Color.FromArgb((int)strength,151,67,53),SurroundColors=[Color.FromArgb(0,151,67,53)]
        };
        g.FillPath(shade,shadow);
    }

    void DrawArch(Graphics g,Rectangle area,bool plinth=true)
    {
        g.Clear(SettingsArt.StageBase);
        float x=area.Left,y=area.Top,w=area.Width,b=area.Bottom;
        using var wall=new LinearGradientBrush(LeftPane,Color.FromArgb(255,236,220),Color.FromArgb(250,178,196),61f)
        {
            InterpolationColors=new ColorBlend
            {
                Colors=[Color.FromArgb(254,200,205),Color.FromArgb(255,239,224),Color.FromArgb(255,208,218),Color.FromArgb(250,182,198)],
                Positions=[0,.12f,.26f,1]
            }
        };
        g.FillRectangle(wall,LeftPane.X,LeftPane.Y,LeftPane.Width,b-LeftPane.Top);
        using var arch=new GraphicsPath();
        arch.AddArc(x,y,w,w,180,180);
        arch.AddLine(x+w,y+w*.5f,x+w,b);
        arch.AddLine(x+w,b,x,b);
        arch.CloseFigure();
        using var trim=new Pen(Color.FromArgb(110,255,255,247),w*.018f);
        g.DrawPath(trim,arch);
        using var inside=new LinearGradientBrush(area,Color.FromArgb(221,149,159),Color.FromArgb(255,203,214),71f)
        {
            InterpolationColors=new ColorBlend
            {
                Colors=[Color.FromArgb(213,135,151),Color.FromArgb(255,207,203),Color.FromArgb(254,196,211),Color.FromArgb(243,174,184)],
                Positions=[0,.35f,.73f,1]
            }
        };
        g.FillPath(inside,arch);
        var state=g.Save();
        g.SetClip(arch);
        for(int i=1;i<=9;i++)
        {
            using var shadow=new Pen(Color.FromArgb(9,169,74,92),w*i*.009f);
            g.DrawPath(shadow,arch);
        }
        g.Restore(state);
        using var floor=new LinearGradientBrush(new PointF(0,b),new PointF(0,b+w*.23f),
            Color.FromArgb(255,196,203),SettingsArt.StageBase);
        g.FillRectangle(floor,0,b,LeftPane.Width,w*.23f);
        if(!plinth)return;
        Spark(g,x+w*.17f,y+area.Height*.32f,w*.041f);
        Spark(g,x+w*.89f,y+area.Height*.64f,w*.033f);

        Shadow(g,x+w/2,b+w*.11f,w*1.16f,w*.18f,85);
        using var pedestal=new LinearGradientBrush(area,Color.FromArgb(246,140,160),Color.FromArgb(253,158,174),0f)
        {
            InterpolationColors=new ColorBlend
            {
                Colors=[Color.FromArgb(232,120,147),Color.FromArgb(255,162,175),Color.FromArgb(251,146,171),Color.FromArgb(255,177,186)],
                Positions=[0,.17f,.69f,1]
            }
        };
        float thickness=w*(ActionsVisible?.345f:.203f);
        for(int i=6;i>=0;--i)
            g.FillEllipse(i<2?Brushes.MistyRose:pedestal,x,b-thickness/2+w*i*(ActionsVisible?.007f:.013f),w,thickness);
        using var cream=new LinearGradientBrush(area,Color.FromArgb(255,221,207),Color.FromArgb(255,246,239),10f);
        g.FillEllipse(cream,x,b-thickness/2,w,thickness);
        using var rim=new Pen(Color.FromArgb(217,255,249,237),UiScale*1.6f);
        g.DrawEllipse(rim,x,b-thickness/2,w,thickness);
    }

    static void Spark(Graphics g,float x,float y,float s)
    {
        using var star=new GraphicsPath();
        star.AddBezier(x,y-s,x+s*.18f,y-s*.17f,x+s*.18f,y-s*.17f,x+s*.84f,y);
        star.AddBezier(x+s*.84f,y,x+s*.18f,y+s*.17f,x+s*.18f,y+s*.17f,x,y+s);
        star.AddBezier(x,y+s,x-s*.18f,y+s*.17f,x-s*.18f,y+s*.17f,x-s*.84f,y);
        star.AddBezier(x-s*.84f,y,x-s*.18f,y-s*.17f,x-s*.18f,y-s*.17f,x,y-s);
        using var glow=new LinearGradientBrush(new PointF(x,y-s),new PointF(x,y+s),
            Color.FromArgb(255,227,123),Color.FromArgb(255,135,45));
        g.FillPath(glow,star);
        g.DrawPath(Pens.LemonChiffon,star);
    }
}
