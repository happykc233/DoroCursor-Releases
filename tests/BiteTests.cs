using System.Drawing.Imaging;
using System.Numerics;
using System.Text;
using System.Globalization;

namespace DoroCursor;

internal static class BiteTests
{
    public static int Run(string folder)
    {
        Directory.CreateDirectory(folder);
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        using var renderer = new Renderer();
        BiteRecoveryTests.Run(folder,renderer);
        var log = new StringBuilder();
        Rectangle area = new(0,0,1920,1080);
        Vector2 target = new(1050,530);
        void Expect(bool pass, string reason)
        {
            if(!pass) throw new InvalidDataException(reason);
        }
        var still = new Chase().Step(new(target,area,0,false));
        var click = new Bite();
        Frame Test(double time, bool down, bool right=false, bool cancel=false)
        {
            var result = click.Step(new(target,area,time,down,right),still,cancel);
            Expect(result.Orange==target,"Orange changed position");
            return result;
        }

        Expect(Test(0,false,true)==still && Test(.04,false)==still,"Right click changed the pose");
        Expect(Test(.09,true).Pose.Jaw==.28f,"Mouse-down did not start the smile");
        Expect(Test(.125,true).Pose.Jaw is >.6f and <.68f,"Smile opened abruptly");
        Expect(Test(.33,true).Pose.Jaw==1 && click.Hits==0,"Holding still started a bite");
        Test(.34,false);
        var contact = Test(.46,false);
        Expect(contact.Pose.Jaw==0 && contact.Squash>.04f,"Missing close and squash");
        var compressed=Test(.485,false);
        var recovering=Test(.54,false);
        Expect(compressed.Squash>0 && recovering.Squash>0 && recovering.Squash<compressed.Squash,
            "Expected a gradual release without stretching beyond resting height");
        Expect(Test(.66,false)==still && Test(.72,false)==still,"Did not settle after a bite");
        Expect(click.Hits==1 && click.Misses==0,"Single click counted twice");
        Test(.76,true);
        Test(.79,true,cancel:true);
        Test(.81,false);
        Expect(click.Hits==1 && click.Misses==0,"Cancelled gesture triggered a click");
        log.AppendLine("Right preserved, hold stays open, one release / one bite, spring back and cancellation passed.");

        // Input is held at a fixed target. Vary only the release time and the selected policy.
        foreach (var policy in new[]{BiteTiming.Press,BiteTiming.Release})
        foreach (bool early in new[]{true,false})
        {
            var chase=new Chase();
            var bite=new Bite(policy);
            var origin = new Vector2(140,530);
            Frame begin=default, released=default, end=default;
            int releaseAt = early ? 6 : 88;
            float peak=0;
            for(int i=0;i<155;++i)
            {
                var sample = new PointerSample(i==0?origin:target,area,i/120d,i>=2 && i<releaseAt);
                var f = chase.Step(sample);
                var animated=bite.Step(sample,f);
                if(i==2) { begin=f; Expect(animated.Pose.Jaw==.28f,"Failed to open on move"); }
                if(i==releaseAt) released=f;
                if(early) Expect(f.Doro==animated.Doro,"Air bite changed chase position");
                if(i==154) end=animated;
                peak=MathF.Max(peak,animated.Squash);
                Expect(animated.Orange==sample.Position,"Click caused drift");
            }
            bool hit=!early && policy==BiteTiming.Release;
            Expect(bite.Hits==(hit?1:0) && bite.Misses==(hit?0:1),"Decision or replay incorrect");
            Expect((peak>0)==hit && end.Squash==0 && end.Pose.Jaw==0 && !chase.Chasing,"Unexpected delayed bite");
            log.AppendLine($"{policy} / {(early?"early":"caught while held")}: pressGap={Vector2.Distance(renderer.Mouth(begin),target):F2} releaseGap={Vector2.Distance(renderer.Mouth(released),target):F2} -> hits={bite.Hits} misses={bite.Misses} peak={peak:F3}");
        }

        using var chart = new Bitmap(1200,1260);
        using var g = Graphics.FromImage(chart);
        g.Clear(Color.FromArgb(255,245,239));
        using var bold=new Font("Microsoft YaHei UI",17,FontStyle.Bold,GraphicsUnit.Pixel);
        using var writing=new SolidBrush(Color.FromArgb(87,46,58));
        using var line = new Pen(Color.FromArgb(242,215,210));
        string[] labels=["按住张嘴","松开咬中","松口回弹","退回停靠"];
        for(int col=0;col<4;col++) g.DrawString(labels[col],bold,writing,120+col*300,18);

        int row=0;
        foreach(var (height,width) in new[]{(90,30),(180,16),(48,64),(48,16)})
        {
            int contacts=0;
            float minGap=1000,maxGap=0,peakLipGap=0;
            g.DrawLine(line,28,58+300*row,1172,58+300*row);
            g.DrawString($"Doro {height}   ·   橘子 {width} px",bold,writing,30,64+300*row);
            var aligned = new Frame(new(600,500),default,new Pose(Yaw:MathF.PI/2),height,width);
            float reach=Bite.Reach(aligned);
            var atEdge=aligned with {Orange=renderer.Mouth(aligned)+new Vector2(reach-.1f,0)};
            Expect(Bite.Reaches(atEdge) && !Bite.Reaches(atEdge with {Orange=atEdge.Orange+new Vector2(.2f,0)}),
                "Jaw range is not independent of rest dead zone");
            log.AppendLine($"{height}/{width}: side reach={reach:F2}px, both +/-0.1 boundaries correct vs movement limit {width}px");
            for(int i=0;i<8;++i)
            {
                float angle=MathF.Tau*i/8;
                var c=new Chase();
                var start=target-new Vector2(MathF.Sin(angle),MathF.Cos(angle))*320;
                c.Step(new(start,area,0,false),height,width);
                Frame f=default;
                for(int n=1;n<=150;n++) f=c.Step(new(target,area,n/120d,false),height,width);
                var b=new Bite();
                var gap=Vector2.Distance(renderer.Mouth(f),target);
                maxGap=MathF.Max(gap,maxGap); minGap=MathF.Min(gap,minGap);
                b.Step(new(target,area,2,true),f);
                var down=b.Step(new(target,area,2.10,true),f);
                b.Step(new(target,area,2.12,false),f);
                var hold=b.Step(new(target,area,2.24,false),f);
                var bounce=b.Step(new(target,area,2.32,false),f);
                var returned=b.Step(new(target,area,2.5,false),f);
                Expect(b.Hits==1 && returned==f,"Did not reach the orange or retreat");
                var p=renderer.Mouth(hold);
                var orange=renderer.Orange(hold);
                int x=orange.Width/2+(int)MathF.Round(p.X-target.X);
                int y=orange.Height/2+(int)MathF.Round(p.Y-target.Y);
                Expect(x>=0&&y>=0&&x<orange.Width&&y<orange.Height&&orange.GetPixel(x,y).A>0,
                    $"Lips miss orange at {height}/{width}, heading {angle}, pixel {x},{y}");
                peakLipGap=MathF.Max(peakLipGap,Vector2.Distance(p,target));
                contacts++;
                foreach(var pose in new[]{down,hold,bounce,returned})
                    Expect(pose.Orange==target,"Impact moved hotspot");
                if(i==1)
                {
                    int col=0;
                    foreach(var pose in new[]{down,hold,bounce,returned})
                    {
                        Vector2 offset=new Vector2(165+300*col++,235+300*row)-.5f*(f.Orange+f.Doro);
                        renderer.Paint(g,pose with { Doro=pose.Doro+offset, Orange=pose.Orange+offset });
                    }
                }
            }
            log.AppendLine($"{height}/{width}: {contacts}/8 lip pixels touch actual fruit, rest gap={minGap:F2}..{maxGap:F2}, max contact gap={peakLipGap:F2}");
            ++row;
        }
        chart.Save(Path.Combine(folder,"contact.png"),ImageFormat.Png);
        log.AppendLine($"Chosen rule: {new Bite().Timing}");
        File.WriteAllText(Path.Combine(folder,"bite.txt"),log.ToString());
        return 0;
    }
}
