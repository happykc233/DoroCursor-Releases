using System.Globalization;
using System.Numerics;
using System.Text;
using System.Drawing.Imaging;

namespace DoroCursor;

internal static class ChaseTests
{
    public static int Run(string folder)
    {
        Directory.CreateDirectory(folder);
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var log = new StringBuilder();
        var traces = new StringBuilder("speed,t,x,y,orangeX,orangeY,speedPxPerSec,chasing,yaw\n");
        var bounds = new Rectangle(0,0,1920,1080);
        var center = new Vector2(bounds.Left + bounds.Width/2, bounds.Top + bounds.Height/2);
        using var renderer = new Renderer();

        void Check(bool ok,string message)
        {
            if (!ok) throw new InvalidDataException(message);
        }

        log.AppendLine($"desktop={bounds}, generated trajectory 120 Hz");
        int i=0;
        var follower = new Chase();
        Frame Advance(Vector2 point, int h=90, int w=30)
        {
            var sample = new PointerSample(point,bounds,i++/120d,false);
            var frame = follower.Step(sample,h,w);
            Check(frame.Orange==sample.Position, "Orange position drifted");
            Check(Vector2.Distance(follower.Mouth,renderer.Mouth(frame))<.001f, "Mouth anchor mismatch");
            return frame;
        }

        var idle = Advance(center);
        float maxHead=0,maxBreath=0;
        foreach(var delta in new[]{new Vector2(15,0),new(0,29),new(0,-30),new(18,24),new(0,-30),Vector2.Zero}) {
            for(int n=0;n<48;++n) {
                var f=Advance(center+delta);
                Check(!follower.Chasing && f.Doro==idle.Doro && f.Pose.Yaw==idle.Pose.Yaw, "Dead zone moved");
                maxHead=MathF.Max(maxHead,MathF.Abs(f.Pose.HeadYaw));
                maxBreath=MathF.Max(maxBreath,MathF.Abs(f.Pose.Breath));
            }
        }
        Check(maxHead>.05f && maxBreath>.003f,"Idle motion absent");
        log.AppendLine($"idle 15/29/30/18+24/return px: fixed body {idle.Doro}, maxHead={maxHead:F4}rad, maxBreath={maxBreath:F5}");
        Advance(center+new Vector2(30.01f,0));
        Check(follower.Chasing,"30.01 must start");
        for(i++;i<500;) Advance(center+new Vector2(30.01f,0));
        Check(!follower.Chasing && follower.RestOrange==center+new Vector2(30.01f,0),"Re-anchor failed");
        Advance(center+new Vector2(60.01f,0));
        Check(!follower.Chasing,"New origin is wrong");
        log.AppendLine($"30.01 starts, new anchor={follower.RestOrange}, subsequent 30 px stays still");

        using var artwork = new Bitmap(1000,600);
        using var gfx = Graphics.FromImage(artwork);
        gfx.Clear(Color.FromArgb(255,243,236));
        using var caption = new Font("Microsoft YaHei UI",12);
        using var ink = new SolidBrush(Color.FromArgb(86,51,64));

        double[] durations = new double[3];
        int trial=0;
        foreach(float multiplier in new[]{.5f,1f,1.5f}) {
            var c = new Chase();
            var start = new Vector2(bounds.Left,center.Y);
            var end = new Vector2(bounds.Right-1,center.Y);
            var first=c.Step(new(start,bounds,0,false), speed: multiplier);
            bool arrived=false;
            for(int k=1;k<480;k++) {
                double now=k/120d;
                var f=c.Step(new(end,bounds,now,false), speed:multiplier);
                traces.AppendLine($"{multiplier},{now:F6},{f.Doro.X:F4},{f.Doro.Y:F4},{end.X},{end.Y},{c.ActualSpeed:F4},{c.Chasing},{f.Pose.Yaw:F4}");
                Check(f.Orange==end, "Crossing orange delayed");
                if(!c.Chasing) {
                    log.AppendLine($"left=>right {bounds.Width}px, x{multiplier} start={first.Doro} end={f.Doro} settled={now:F4}s");
                    durations[trial++]=now;
                    arrived=true;
                    break;
                }
            }
            Check(arrived,"Failed to settle");
        }
        Check(durations[0]>durations[1] && durations[1]>durations[2] && Math.Abs(durations[1]-1)<.16,"Timing failed");

        Vector2[] loop={new(0,0),new(.5f,0),new(1,0),new(1,.5f),new(1,1),new(.5f,1),new(0,1),new(0,.5f)};
        foreach(var (height,width) in new[]{(90,30),(48,64),(180,16),(48,16)}) {
            int count=0;
            for(int k=0;k<loop.Length;++k) {
                var dest = new Vector2(bounds.Left,bounds.Top)+loop[k]*new Vector2(bounds.Width-1,bounds.Height-1);
                var c=new Chase();
                c.Step(new(center,bounds,0,false),height,width);
                Frame f=default;
                for(int n=1;n<=180;n++) f=c.Step(new(dest,bounds,n/120d,false),height,width);
                Check(!c.Chasing && dest==f.Orange, "Edge not reached");
                var bitmap=renderer.Doro(f);
                var originX=(int)MathF.Round(f.Doro.X)-bitmap.Width/2;
                var originY=(int)MathF.Round(f.Doro.Y)-bitmap.Height/2;
                for(int y=0;y<bitmap.Height;y++)
                    for(int x=0;x<bitmap.Width;x++)
                        if(!bounds.Contains(x+originX,y+originY) && bitmap.GetPixel(x,y).A>0)
                            throw new InvalidDataException($"Doro clipped at {dest}, size {height}/{width} body={f.Doro}, pixel={x+originX},{y+originY}, angle={f.Pose.Yaw}");
                count++;
            }
            log.AppendLine($"ink contained on all {count} edges/corners at {height}/{width}px");
        }

        for(int k=0;k<8;k++) {
            var c=new Chase();
            var dir = new Vector2(MathF.Sin(k*MathF.Tau/8),MathF.Cos(k*MathF.Tau/8));
            var source=center-dir*350;
            var first=c.Step(new(source,bounds,0,false));
            Frame f=default;
            for(int n=1;n<=180;n++) f=c.Step(new(center,bounds,n/120d,false));
            Check(Vector2.Dot(Vector2.Normalize(center-f.Doro),dir)>.8f && !c.Chasing, "Approach side was switched");
            float gap=Vector2.Distance(c.Mouth,center);
            Check(Math.Abs(gap-Chase.RestDistance(f.Pose.Yaw,90,30))<1.1,"Mouth gap out of bounds");
            log.AppendLine($"direction={k*45}°, yaw={f.Pose.Yaw:F4}, from={first.Doro} to={f.Doro}, gap={gap:F2}px");
            var offset = new Vector2(125+k%4*250,140+k/4*300)-(f.Doro+f.Orange)*.5f;
            renderer.Paint(gfx,f with { Doro=f.Doro+offset, Orange=f.Orange+offset });
            gfx.DrawString($"{k*45}°",caption,ink,105+k%4*250,243+k/4*300);
        }
        artwork.Save(Path.Combine(folder,"approach.png"),ImageFormat.Png);
        File.WriteAllText(Path.Combine(folder,"chase.txt"),log.ToString());
        File.WriteAllText(Path.Combine(folder,"crossing.csv"),traces.ToString());
        return 0;
    }
}
