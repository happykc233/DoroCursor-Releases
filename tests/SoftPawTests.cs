using System.Numerics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using static DoroCursor.WindowQA;

namespace DoroCursor;

internal static class SoftPawTests
{
    static int Contact(Renderer renderer,PetCanvas canvas,Shot s)
    {
        // Intersect the two real model silhouettes near the cuff, excluding
        // both the gold star and the question mark from the measurement.
        var f=s.Model with {Doro=s.Model.Doro*2,Orange=s.Model.Orange*2,DoroHeight=192,OrangeWidth=64};
        Vector2 wrist=s.Wrist*2;
        var finger=renderer.DrawFinger(f,s.FingerYaw,false);
        var pet=canvas.Actor(renderer,s with {Model=f,Wrist=wrist,Mark=0,SuppressProbeStar=true});
        static bool Solid(Bitmap image,Vector2 at,int x,int y)
        {
            x+=image.Width/2-(int)MathF.Round(at.X);
            y+=image.Height/2-(int)MathF.Round(at.Y);
            return x>=0 && y>=0 && x<image.Width && y<image.Height && image.GetPixel(x,y).A>100;
        }
        int count=0;
        for(int y=(int)wrist.Y-23;y<=(int)wrist.Y+6;y++)
        for(int x=(int)wrist.X-36;x<=(int)wrist.X+36;x++)
            if(Solid(finger,renderer.Finger.Centre,x,y) && Solid(pet,f.Doro,x,y))count++;
        return count;
    }

    // Recreate the former shoulder offsets at exactly the same hand yaw,
    // physical tip and tick. Only this comparison uses the long reach.
    internal static int Run(string folder)=>Compare(folder,null);
    internal static int Encode(string folder)
    {
        using var movie=new ReplayEncoder(Path.Combine(folder,"paw.mp4"),1024,516,30);
        return Compare(folder,movie);
    }
    static int Compare(string folder,ReplayEncoder? movie)
    {
        var clip=new HandGallery(4);
        using var renderer=new Renderer{Studio=true};
        using var canvas=new PetCanvas();
        using var csv=new StreamWriter(Path.Combine(folder,"paw.csv"));
        csv.WriteLine("tick120,seconds,handYaw,wristX,wristY,oldX,newX,oldSwing,newSwing,oldLift,newLift,star");
        using var sheet=new Bitmap(4*330,2*335,PixelFormat.Format24bppRgb);
        using var g=Graphics.FromImage(sheet);
        g.Clear(Color.FromArgb(255,239,238));
        using var font=new Font("Microsoft YaHei UI",18,FontStyle.Bold,GraphicsUnit.Pixel);
        using var ink=new SolidBrush(Color.FromArgb(89,37,59));
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var pair=new Bitmap(1024,516,PixelFormat.Format32bppPArgb);
        using var large=Graphics.FromImage(pair);
        large.Clear(Color.FromArgb(255,242,235));
        large.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var title=new Font("Microsoft YaHei UI",25,FontStyle.Bold,GraphicsUnit.Pixel);
        int k=0,column=0,stars=0;
        Vector2 old=default;
        bool shining=false;
        foreach(var item in clip.Frames)
        {
            if(item.Scene is not {Cue:Cue.Probe} s)continue;
            var f=item.Model;
            var wrist=s.Wrist;
            var pose=f.Pose;
            float h=f.DoroHeight;
            if(k==0)old=f.Doro;
            else old=Vector2.Lerp(old,wrist-new Vector2(.763f,.29f)*h,.086f*Joint.Smooth(0,.136f,s.Elapsed));
            var legacy=HandAct.Probe(pose.Yaw,s.Elapsed/HandAct.ProbeTime);
            bool star=HandAct.ProbeStar(s);
            if(star && !shining)stars++;
            shining=star;
            csv.WriteLine(FormattableString.Invariant($"{k},{s.Elapsed:F5},{s.FingerYaw:F4},{wrist.X:F4},{wrist.Y:F4},{old.X:F4},{f.Doro.X:F4},{legacy.Swing.X:F4},{pose.Swing.X:F4},{legacy.Lift.X:F4},{pose.Lift.X:F4},{star}"));
            if(movie!=null && k%2==0)
            {
                large.Clear(Color.FromArgb(255,242,235));
                var previous=f with {Pose=legacy,Doro=old};
                clip.Paint(large,renderer,canvas,new(0,36,512,480),
                    item with {Model=previous,Scene=s with {Model=previous,Curious=false}},shadow:true);
                clip.Paint(large,renderer,canvas,new(512,36,512,480),item,shadow:true);
                large.DrawString("原动作",title,ink,207,15);
                large.DrawString("调整后",title,ink,719,15);
                large.DrawLine(Pens.White,512,0,512,516);
                large.DrawString("½ 倍速",font,ink,472,486);
                movie.Write(pair);
            }
            if(k is 34 or 58 or 81 or 117)
            {
                bool touch=k is 58 or 117;
                Check(star==touch && s.Curious && pose.Swing.X<.13f,"paw timing or reach");
                if(touch){
                    float yaw=-pose.Yaw;
                    var mirror=f with {Doro=new(2*wrist.X-f.Doro.X,f.Doro.Y),
                        Pose=HandAct.Probe(yaw,s.Elapsed/HandAct.ProbeTime,true)};
                    int right=Contact(renderer,canvas,s);
                    int left=Contact(renderer,canvas,s with {Model=mirror});
                    Console.WriteLine($"Tap {k} of 150 overlap at cuff, right {right}px, left {left}px at H192");
                    Check(right>0 && left>0,"missed the wrist");
                }
                string name=k switch {34=>"抬爪",58=>"第一次轻碰",81=>"缩爪",_=>"第二次轻碰"};
                for(int row=0;row<2;row++)
                {
                    var model=row==0?f with {Pose=legacy,Doro=old}:f;
                    var sample=row==0?item with {Model=model,Scene=s with {Model=model,Curious=false}}:item;
                    var area=new RectangleF(330*column+2,335*row+32,326,301);
                    clip.Paint(g,renderer,canvas,area,sample);
                    if(k==58)
                    {
                        clip.Paint(large,renderer,canvas,new(512*row,36,512,480),sample,shadow:true);
                        large.DrawString(row==0?"原动作":"调整后",title,ink,512*row+207,15);
                        large.DrawLine(Pens.White,512,0,512,516);
                    }
                    g.DrawString((row==0?"原动作":"调整后")+"   ·   "+name,font,ink,area.Left+20,area.Top-27);
                    using var pen=new Pen(Color.White,3);
                    g.DrawRectangle(pen,area.X-1,area.Y-31,area.Width+2,area.Height+32);
                }
                column++;
            }
            k++;
        }
        Check(stars==2 && column==4 && k==150,"two wrist taps");
        using var views=new Bitmap(4*310,2*306,PixelFormat.Format24bppRgb);
        using var board=Graphics.FromImage(views);
        board.Clear(Color.FromArgb(255,239,238));
        for(int i=0;i<8;i++)clip.Paint(board,renderer,canvas,new(i%4*310,i/4*306,310,306),
            clip.Sample(clip.PosterSeconds),i*MathF.PI/4);
        views.Save(Path.Combine(folder,"angles.png"),ImageFormat.Png);
        if(movie==null)pair.Save(Path.Combine(folder,"compare.png"),ImageFormat.Png);
        sheet.Save(Path.Combine(folder,"paw.png"),ImageFormat.Png);
        return 0;
    }
}
