using System.Numerics;
using System.Drawing.Imaging;
using System.Text;
using System.Diagnostics;
using System.Globalization;
namespace DoroCursor;

internal static class JellyTests
{
    static void Check(bool ok,string reason)
    {
        if(!ok) throw new InvalidDataException(reason);
    }

    static int Thickness(Bitmap image,int dx)
    {
        int h=0;
        for(int y=0;y<image.Height;y++) if(image.GetPixel(image.Width/2+dx,y).A>=24) h++;
        return h;
    }

    internal static int Run(string folder)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        using var r=new Renderer();
        using var board=new Bitmap(1400,554);
        using var g=Graphics.FromImage(board);
        g.Clear(Color.FromArgb(255,248,241));
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var font=new Font("Microsoft YaHei UI",19,FontStyle.Bold,GraphicsUnit.Pixel);
        using var text=new SolidBrush(Color.FromArgb(93,50,47));
        using var line=new Pen(Color.FromArgb(235,203,189));
        var report=new StringBuilder("Same orange mesh, 64px, 70% opacity. Time includes surface, normals, AA and alpha resolve.\n");
        for(int row=0;row<2;row++)
        {
            bool linear=row==0;
            g.DrawString(linear?"均匀拉伸":"软糖拉伸",font,text,28,row*176+29);
            foreach(var (col,length) in new[]{(0,1f),(1,1.42f),(2,2.65f),(3,4f),(4,5.6f)})
            {
                int cx=new[]{110,290,500,785,1160}[col];
                // Project the waist separately from the pointer, which sits in
                // the far lobe. Measure the same two GLB cross sections as rc.8.
                float offset=PendulumRig.Hotspot(length,64);
                var f=new Frame(default,new(cx+offset,115+row*176),default,90,64,Stretch:length,GripAge:1);
                var image=r.Orange(f,linear);
                Renderer.PaintAt(g,image,f.Orange);
                g.DrawString($"{length:0.#} ×",font,text,cx-25,161+row*176);
                int core=Thickness(image,-(int)MathF.Round(offset)),lobe=Thickness(image,(int)MathF.Round(.4f*length*64-offset));
                int y=image.Height/2, left=0,right=0;
                for(int x=0;x<image.Width;x++)
                {
                    if(image.GetPixel(x,y).A>=24)
                    {
                        if(left==0) left=x;
                        right=x;
                    }
                }
                int actual=right-left+1;
                float centered=(right+left+1-image.Width)*.5f+offset;
                report.AppendLine($"{(linear?"linear":"gummy")} x{length:F2} width={actual} neck={core} bulb={lobe} centre error={centered:F2}");
                Check(MathF.Abs(actual-64*length)<4 && MathF.Abs(centered)<=1,"centre or width");
                if(!linear && length>=4) Check(core<.52f*lobe,"Missing narrow waist");
            }
            long start=Stopwatch.GetTimestamp();
            for(int i=0;i<72;++i) r.Orange(new(default,default,default,90,64,Stretch:1+4.6f*i/71,Axis:i*.04f,GripAge:i/60f),linear);
            report.AppendLine($"72 frames x1..5.6, axis changes each frame, avg={Stopwatch.GetElapsedTime(start).TotalMilliseconds/72:F3}ms");
        }
        g.DrawLine(line,35,384,1365,384);
        g.DrawString("实际像素",font,text,28,410);
        for(int i=0;i<3;i++)
        {
            int w=new[]{16,30,64}[i],x=new[]{246,570,1030}[i];
            var f=new Frame(default,new(x+PendulumRig.Hotspot(5.6f,w),452),default,90,w,.7f,Stretch:5.6f,GripAge:.3f,CenterDot:true);
            Renderer.PaintAt(g,r.Orange(f),f.Orange);
            g.DrawString($"{w} px",font,text,x-24,505);
        }
        board.Save(Path.Combine(folder,"jelly.png"),ImageFormat.Png);
        File.WriteAllText(Path.Combine(folder,"jelly.txt"),report.ToString());
        return 0;
    }
}
