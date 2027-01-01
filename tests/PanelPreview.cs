using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using static DoroCursor.WindowQA;

namespace DoroCursor;

internal static partial class HandTests
{
    // Replay the actual submitted windows next to both actual fallback handles.
    // Only the panel background is illustrative. Each side gets the same input.
    static void PanelPreview(string folder)
    {
        var frames=Directory.CreateDirectory(Path.Combine(folder,"preview")).FullName;
        using var renderer=new Renderer();
        using var backupRenderer=new Renderer();
        using var target=new Target();
        using var backup=new Target();
        using var pet=new DesktopLayer("Preview.Pet");
        using var tip=new DesktopLayer("Preview.Tip");
        using var pet2=new DesktopLayer("Preview.OtherPet");
        using var tip2=new DesktopLayer("Preview.OtherTip");
        using var watch=new OverlayWatch(pet,tip);
        using var fixedWatch=new OverlayWatch(pet2,tip2);
        var session=new DesktopSession(new(renderer,target.Cursor,pet,tip,watch),20);
        var compact=new DesktopSession(new(backupRenderer,backup.Cursor,pet2,tip2,fixedWatch),20);
        compact.Command(DesktopTray.PanelMode,false);
        using var panel=new TestPanel(true){StartPosition=FormStartPosition.Manual,FormBorderStyle=FormBorderStyle.None,
            TopMost=true,Bounds=new Rectangle(10,10,630,460),ShowInTaskbar=false};
        panel.Show();
        Application.DoEvents();

        using var background=new Bitmap(736,272,PixelFormat.Format24bppRgb);
        using var frame=new Bitmap(background.Width,background.Height,PixelFormat.Format24bppRgb);
        using(var g=Graphics.FromImage(background))
        {
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.Clear(Color.FromArgb(22,24,31));
            using var title=new Font("Microsoft YaHei UI",16,FontStyle.Bold,GraphicsUnit.Pixel);
            using var small=new Font("Microsoft YaHei UI",13,GraphicsUnit.Pixel);
            using var ink=new SolidBrush(Color.FromArgb(195,202,220));
            using var shade=new SolidBrush(Color.FromArgb(40,44,56));
            using var link=new SolidBrush(Color.FromArgb(58,65,82));
            using var accent=new SolidBrush(Color.FromArgb(255,170,194));
            for(int i=0;i<2;i++)
            {
                int x=12+362*i;
                g.FillEllipse(accent,x+8,20,8,8);
                g.DrawString(i==0?"正常显示 · 独立追赶":"备用显示 · 固定跟随",title,Brushes.White,x+23,12);
                g.FillRectangle(shade,x,48,350,212);
                g.FillRectangle(link,x+175,48,175,212);
                g.DrawString("普通区域",small,ink,x+12,230);
                g.DrawString("链接区域",small,ink,x+187,230);
            }
        }
        Bitmap? body=null,icon=null;
        Point at=default;
        pet.Presented=(image,p)=>{body=image;at=p;};
        tip.Presented=(image,_)=>icon=image;
        var prefs=new CursorPreferences(60,20,Speed:100);
        var screen=new Rectangle(0,0,1920,1080);
        for(int i=-24;i<240;i++)
        {
            double t=Math.Max(i,0)*Math.Tau/120;
            int x=175-(int)Math.Round(84*Math.Cos(t)),y=158+(int)Math.Round(20*Math.Sin(2*t));
            Point p=new(x+120,y+100);
            bool hand=x>=175;
            var sample=Shape(hand?"Hand":"Arrow",p);
            session.Sample(sample,screen,i/60d,false,false,false,false,prefs);
            compact.Sample(sample,screen,i/60d,false,false,false,false,prefs);
            Check(target.Installs==2 && backup.Installs==2 && pet.Visible && tip.Visible &&
                backup.Cursor.InPanel && !pet2.Visible && !tip2.Visible,"Preview mode or role changed");
            Check(session.Model.Doro==compact.Model.Doro && session.Current.Tip==compact.Current.Tip,
                "Fallback changed the simulation");
            if(i<0)continue;
            Check(BetaNative.GetWindowRect(tip.Handle,out var rect),"Preview position");
            using(var g=Graphics.FromImage(frame))
            {
                g.DrawImageUnscaled(background,0,0);
                g.DrawImageUnscaled(body!,12+at.X-120,at.Y-100);
                g.DrawImageUnscaled(icon!,12+rect.Left-120,rect.Top-100);
                nint dc=g.GetHdc();
                try
                {
                    const int h=PanelSprite.Hotspot;
                    Check(DrawIconEx(dc,374+x-h,y-h,backup.Slot(hand),0,0,0,0,3),"Preview companion");
                }
                finally { g.ReleaseHdc(dc); }
            }
            frame.Save(Path.Combine(frames,$"frame-{i:D4}.png"),ImageFormat.Png);
        }
        session.Stop();
        compact.Stop();
        Check(!target.Armed && !backup.Armed && !target.Changed && !backup.Changed,"Preview recovery");
        Console.WriteLine("PASS 240 paired panel frames at 60 Hz, same physical timeline, no slot renewals");
    }
}
