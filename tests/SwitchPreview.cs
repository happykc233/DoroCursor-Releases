using System.Drawing.Imaging;
using static DoroCursor.WindowQA;

namespace DoroCursor;

internal static partial class HandTests
{
    // Replay the last pixels submitted to each private window at its current
    // position. A cached orange can move many times without a new bitmap.
    static void SwitchPreview(string dir,DesktopSession session,Target target,DesktopLayer pet,DesktopLayer tip)
    {
        var folder=Directory.CreateDirectory(Path.Combine(dir,"preview")).FullName;
        using var csv=new StreamWriter(Path.Combine(folder,"layers.csv"));
        csv.WriteLine("frame60,x,y,kind,tipAlpha,tipWindow,petWindow,installs");
        using var image=new Bitmap(288,162,PixelFormat.Format24bppRgb);
        using var right=new SolidBrush(Color.FromArgb(250,231,240));
        Bitmap? body=null,icon=null;
        pet.Presented=(b,_)=>{body?.Dispose();body=(Bitmap)b.Clone();};
        tip.Presented=(b,_)=>{icon?.Dispose();icon=(Bitmap)b.Clone();};
        int before=target.Installs,edges=0;
        var prefs=new CursorPreferences(48,16,100);
        try
        {
            for(int i=-24;i<0;i++)
                session.Sample(Shape("Arrow",new(283,210)),new(0,0,760,500),i/60d,false,false,false,false,prefs);
            for(int i=0;i<150;i++)
            {
                int x=144-(int)Math.Round(61*Math.Cos(Math.Tau*i/75));
                var pt=new Point(200+x,210);
                bool hand=x>=144;
                string role=hand?"Hand":"Arrow";
                session.Sample(Shape(role,pt),new(0,0,760,500),i/60d,false,false,false,false,prefs);
                if(i>0 && session.Current.Previous!=session.Current.Kind)edges++;
                target.CheckMasks();
                Check(target.Installs==before+2 && session.Current.Kind.ToString()==role,"Slot changed on sweep");
                Check(tip.Visible && pet.Visible && IsWindowVisible(tip.Handle) && IsWindowVisible(pet.Handle),
                    "Lost a layer during a brief sweep");
                Check(BetaNative.GetWindowRect(tip.Handle,out var t),"Tip window location");
                Check(BetaNative.GetWindowRect(pet.Handle,out var p),"Body window location");
                int alpha=icon!.GetPixel(pt.X-t.Left,pt.Y-t.Top).A;
                Check(alpha>0,"Hole at moving hotspot");
                using(var g=Graphics.FromImage(image))
                {
                    g.Clear(Color.FromArgb(253,245,230));
                    g.FillRectangle(right,144,0,144,162);
                    g.DrawImageUnscaled(body!,p.Left-200,p.Top-121);
                    g.DrawImageUnscaled(icon,t.Left-200,t.Top-121);
                }
                image.Save(Path.Combine(folder,$"switch-{i:D4}.png"),ImageFormat.Png);
                csv.WriteLine($"{i},{pt.X},{pt.Y},{role},{alpha},{tip.Visible},{pet.Visible},{target.Installs-before}");
            }
            Check(edges==4,"Sweep missed a boundary");
            for(int i=0;i<120;i++)
            {
                bool hand=i%2==0;
                session.Sample(Shape(hand?"Hand":"Arrow",new(hand?344:343,210)),new(0,0,760,500),
                    2.5+i/120d,false,false,false,false,prefs);
                Check(session.Current.Previous!=session.Current.Kind && tip.Visible && pet.Visible &&
                    target.Installs==before+2,"Slot, cursor or pet lost on fast crossings");
            }
            Console.WriteLine("PASS 150 sweep samples with visible hotspot and 120 rapid switches, one installation per role");
        }
        finally
        {
            pet.Presented=tip.Presented=null;
            session.Stop();
            icon?.Dispose();
            body?.Dispose();
        }
        Check(!target.Changed && !target.Armed,"Sweep left modified slots");
    }
}
