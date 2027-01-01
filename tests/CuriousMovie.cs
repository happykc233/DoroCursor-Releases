using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Numerics;

namespace DoroCursor;

// An offline cut of the same 120 Hz recordings as the action gallery.
// Only the framing, captions and shadows are added for the movie.
internal sealed class CuriousMovie : IDisposable
{
    const int W=1440,H=810,Fps=30,Step=HandGallery.Rate/Fps;
    static readonly (int Index,string Title)[] Shots=[
        (0,"橘子去哪儿了？"), (2,"隔得远，走走停停"), (6,"走到一半，发现橘子"), (8,"伸爪时，橘子回来了"),
        (9,"蓄力时换目标"), (10,"半空中又看见小手"), (11,"连续经过几个链接")
    ];
    static readonly RectangleF Stage=new(58,124,W-116,552);
    const int Ink=0x413046, Rose=0xb23b64;
    readonly Renderer renderer=new(){Studio=true};
    readonly PetCanvas actors=new();
    readonly Bitmap background=new(W,H,PixelFormat.Format32bppPArgb);
    readonly Bitmap canvas=new(W,H,PixelFormat.Format32bppPArgb);
    readonly Dictionary<int,Font> fonts=new();

    static Color C(int rgb,int a=255)=>Color.FromArgb(a,rgb>>16,(rgb>>8)&255,rgb&255);
    static Graphics SetUp(Bitmap image)
    {
        var g=Graphics.FromImage(image);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        return g;
    }
    void Label(Graphics g,string text,int size,int rgb,float x,float y,bool center=false)
    {
        if(!fonts.TryGetValue(size,out var f))
            fonts[size]=f=new Font("Microsoft YaHei UI",Math.Abs(size),size>0?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
        using var brush=new SolidBrush(C(rgb));
        using var fmt=new StringFormat(StringFormat.GenericTypographic){LineAlignment=StringAlignment.Center,
            Alignment=center?StringAlignment.Center:StringAlignment.Near,FormatFlags=StringFormatFlags.NoWrap};
        g.DrawString(text,f,brush,x,y,fmt);
    }
    static void Glow(Graphics g,float x,float y,float w,float h,int rgb,int alpha)
    {
        using var path=new GraphicsPath();
        path.AddEllipse(x-w/2,y-h/2,w,h);
        using var color=new PathGradientBrush(path){CenterPoint=new(x,y),CenterColor=C(rgb,alpha),SurroundColors=[C(rgb,0)]};
        g.FillPath(color,path);
    }
    static void Star(Graphics g,float x,float y,float r,int rgb,int a)
    {
        using var b=new SolidBrush(C(rgb,a));
        using var p=new GraphicsPath();
        for(int i=0;i<4;i++)
        {
            Vector2 from=new(MathF.Cos(i*MathF.PI/2),MathF.Sin(i*MathF.PI/2));
            Vector2 to=new(-from.Y,from.X);
            p.AddBezier(x+r*from.X,y+r*from.Y,x+.22f*r*from.X,y+.22f*r*from.Y,
                x+.22f*r*to.X,y+.22f*r*to.Y,x+r*to.X,y+r*to.Y);
        }
        g.FillPath(b,p);
    }
    static void Track(Graphics g,float x,float y,float w,float width,int rgb)
    {
        using var pen=new Pen(C(rgb),width){StartCap=LineCap.Round,EndCap=LineCap.Round};
        g.DrawLine(pen,x,y,x+w,y);
    }
    void Plate(int chapter)
    {
        using var g=SetUp(background);
        using var wash=new LinearGradientBrush(new Point(0,0),new Point(W,H),C(0xfff6e7),C(0xeee5fc));
        g.FillRectangle(wash,0,0,W,H);
        Glow(g,235,595,1160,965,0xffbaa7,116);
        Glow(g,1235,256,850,870,0xdcc3f1,105);
        Glow(g,710,396,1250,940,0xfffdf5,255);
        using var speck=new SolidBrush(C(0xffffff,155));
        for(int y=0;y<10;y++)for(int x=0;x<8;x++)
        {
            int off=40*x+16*(y%2);
            if((x+y)>9)continue;
            g.FillEllipse(speck,24+off,649-y*39,4,4);
            g.FillEllipse(speck,W-28-off,194+y*39,4,4);
        }
        Star(g,193,272,15,0xf59775,159);
        Star(g,214,249,7,0xffffff,250);
        Star(g,1196,550,17,0xffffff,239);
        Star(g,1224,564,8,0xce83b2,194);
        // A small orange and leaf stay fixed across cuts.
        using var orange=new LinearGradientBrush(new Point(60,36),new Point(76,69),C(0xffba48),C(0xf67835));
        g.FillEllipse(orange,66,40,26,23);
        using var leaf=new SolidBrush(C(0x6a9e6f));
        g.FillPie(leaf,78,31,15,12,0,180);
        g.FillEllipse(Brushes.White,71,45,5,4);
        Label(g,"Doro  ·  小手光标",22,Rose,106,51);
        Label(g,Shots[chapter].Title,44,Ink,64,103);
        Label(g,$"{chapter+1:D2}  /  {Shots.Length:D2}",22,0x77687e,W-116,51,true);
        for(int i=0;i<Shots.Length;i++)Track(g,69+i*186,771,168,6,i<chapter?0xd76483:0xe1ccd5);
    }

    static string Caption(int index,HandGalleryFrame item,int tick)
    {
        var s=item.Scene;
        bool hand=item.Pointer.Kind==PointerKind.Hand;
        if(index==2)return "一路盯着小手，走几步，停下来歪头看一看";
        if(index==11)return tick<148?"快速移过相邻的链接":tick<350?"间隔不到 0.3 秒，Doro 接着观察":"停在链接上，她继续寻找橘子";
        if(index==6)
        {
            if(tick<115)return "趁她还在靠近，移出链接";
            if(s?.Cue is Cue.Cheer or Cue.Approach)return "找到橘子啦！";
            return "落地后，先迈小步再跟上橘子";
        }
        if(index is 8 or 9)
        {
            if(hand)return index==8?"伸出爪子时，移出链接":"蹲低准备起跳时，移出链接";
            return s?.Cue switch
            {
                Cue.OrangeLeap or Cue.Return or null=>"扑向橘子，再落到它身边",
                _=>"瞄准刚刚出现的橘子"
            };
        }
        if(index==10)
        {
            if(tick<115)return "跳起来时，再次移入链接";
            if(s?.Cue is Cue.Cheer or Cue.Brake)return "先落稳，再歪头看看小手";
        }
        return s?.Cue switch
        {
            Cue.Brake or Cue.Wait=>"刹住脚步，眨眨眼，歪头看看",
            Cue.Approach or Cue.Follow=>"放轻脚步，边走边看",
            Cue.Search when s.Value.Elapsed<.8f=>"左看看，右看看",
            Cue.Search when s.Value.Elapsed<1.4f=>"低下头，嗅两下",
            Cue.Search=>"伸爪摸摸，盯住小手",
            Cue.Probe=>"轻轻碰一碰手腕",
            Cue.Load=>"压低身子，准备起跳",
            Cue.Leap or Cue.Hold=>"扑上去，抱紧手腕！",
            Cue.Cheer=>hand?"先落稳，再看小手":"找到橘子啦！",
            _=>index==10?"跳起来时，再次移入链接":"移动橘子，滑进链接后停住"
        };
    }

    void Draw(HandGallery clip,HandGalleryFrame item,int chapter,int tick,float fraction,string caption)
    {
        using var g=SetUp(canvas);
        g.DrawImageUnscaled(background,0,0);
        // A single gentle pan follows the long approach. It stops before
        // the nose and paw gestures, without changing the pointing position.
        float seconds=tick/(float)HandGallery.Rate;
        float pan=Shots[chapter].Index switch
        {
            0=>float.Lerp(192,-254,Joint.Smooth(.23f,2.37f,seconds)),
            6=>float.Lerp(171,-272,Joint.Smooth(0,1.46f,seconds)),
            11=>float.Lerp(144,-74,Joint.Smooth(.21f,1.65f,seconds)),
            _=>0
        };
        var camera=g.Save();
        g.TranslateTransform(pan,0);
        var f=item.Model;
        float z=Math.Min(Stage.Width/clip.Span.X,Stage.Height/clip.Span.Y);
        Vector2 At(Vector2 p)=>new Vector2(Stage.Left+Stage.Width/2,Stage.Top+Stage.Height/2)+(p-clip.Centre)*z;
        var pos=At(f.Doro);
        float h=z*f.DoroHeight,air=z*(item.Scene?.Air??0),mix=item.Scene?.Hanging??0;
        float opacity=MathF.Max(0,1-.91f*mix-.88f*air/h);
        float y=MathF.Min(Stage.Bottom-12,pos.Y+.46f*h+air);
        Glow(g,pos.X,y,1.32f*h,.219f*h,0x955775,(int)(83*opacity));
        Glow(g,pos.X,y,.78f*h,.095f*h,0x874960,(int)(62*opacity));
        bool hand=item.Pointer.Kind==PointerKind.Hand;
        var p=At(f.Orange);
        if(!hand)Glow(g,p.X,p.Y+.18f*h,.36f*h,.067f*h,0xc16042,81);
        clip.Paint(g,renderer,actors,Stage,item);
        g.Restore(camera);
        // The input label changes on the pointer sample, independently
        // of the animation caption, including the brief gaps between links.
        using var dot=new SolidBrush(C(hand?0xc54d77:0xeb862a));
        g.FillEllipse(dot,W-170,96,14,14);
        Label(g,hand?"小手":"橘子",28,hand?Rose:0x9c4418,W-117,103,true);
        Label(g,caption,33,Ink,W/2,715,true);
        Track(g,69+chapter*186,771,Math.Max(.1f,168*fraction),6,0xda587c);
    }

    internal static int Encode(string folder)
    {
        using var painter=new CuriousMovie();
        using var film=new ReplayEncoder(Path.Combine(folder,"curious.mp4"),W,H,Fps);
        using var csv=new StreamWriter(Path.Combine(folder,"curious.csv"));
        using var cuts=new StreamWriter(Path.Combine(folder,"curious-chapters.csv"));
        csv.WriteLine("frame30,seconds,chapter,galleryIndex,tick120,pointer,cue,cueTime,x,y,wristX,wristY,bodyX,bodyY,air,mark,caption");
        cuts.WriteLine("chapter,galleryIndex,firstFrame,seconds,frames,title");
        int n=0;
        for(int i=0;i<Shots.Length;i++)
        {
            var (index,title)=Shots[i];
            var clip=new HandGallery(index);
            painter.Plate(i);
            var frames=clip.Frames;
            int count=(frames.Count+Step-1)/Step;
            cuts.WriteLine(FormattableString.Invariant($"{i+1},{index},{n},{n/(double)Fps:F3},{count},{title}"));
            int poster=Math.Clamp((int)Math.Round(clip.PosterSeconds*Fps),0,count-1);
            for(int k=0;k<count;k++,n++)
            {
                int tick=k*Step;
                var item=frames[tick];
                var text=Caption(index,item,tick);
                painter.Draw(clip,item,i,tick,(k+1f)/count,text);
                if(k==poster)painter.canvas.Save(Path.Combine(folder,$"curious-{i+1:00}.png"),ImageFormat.Png);
                var s=item.Scene;
                var p=item.Pointer;
                var f=item.Model;
                csv.WriteLine(FormattableString.Invariant($"{n},{n/(double)Fps:F4},{i+1},{index},{tick},{p.Kind},{s?.Cue},{s?.Elapsed:F3},{p.Tip.X},{p.Tip.Y},{p.Wrist?.X:F2},{p.Wrist?.Y:F2},{f.Doro.X:F2},{f.Doro.Y:F2},{s?.Air:F2},{s?.Mark:F3},{text}"));
                film.Write(painter.canvas);
            }
            Console.WriteLine($"Curious {i+1}  {title}  {count} frames");
        }
        Console.WriteLine($"Curious finished {n} frames / {n/(float)Fps:F2}s");
        return 0;
    }

    public void Dispose()
    {
        renderer.Dispose();actors.Dispose();background.Dispose();canvas.Dispose();
        foreach(var font in fonts.Values)font.Dispose();
    }
}
