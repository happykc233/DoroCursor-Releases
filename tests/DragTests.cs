using System.Drawing.Imaging;
using System.Numerics;
using System.Text;
using System.Globalization;
namespace DoroCursor;

internal static class DragTests
{
    public static int Run(string folder)
    {
        Directory.CreateDirectory(folder);
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        using var renderer=new Renderer();
        Rectangle rect=new(0,0,1920,1080);
        var text=new StringBuilder();
        var trace=new StringBuilder("index,px,py,bodyX,bodyY,holding,stretch,lipDistance\n");
        static void Assert(bool condition,string reason)
        {
            if(!condition) throw new InvalidDataException(reason);
        }
        Vector2 start=new(350,500);
        int dx=Interaction.DragThreshold.Width;
        text.AppendLine($"Windows drag threshold {Interaction.DragThreshold}, trajectory at 120 Hz");
        foreach(int jitter in new[]{0,dx-1,dx})
        {
            var test=new Interaction();
            test.Step(new(start,rect,0,false));
            test.Step(new(start,rect,.01,true));
            var next=start+new Vector2(jitter,0);
            for(int n=0;n<6;n++)
                test.Step(new(n%2==0?next:start,rect,.02+n*.02,true));
            bool attached=test.Attached;
            test.Step(new(start,rect,.19,false));
            test.Step(new(start,rect,.20,false,true));
            test.Step(new(start,rect,.21,false));
            bool drag=jitter>=dx;
            Assert(test.Click.Hits==(drag?0:1) && test.Click.Misses==0 && drag==attached,"Gesture overlap");
            text.AppendLine($"jitter={jitter}px, repeated x3: clickHits={test.Click.Hits}, attached={attached}");
        }

        foreach(bool early in new[]{true,false})
        {
            var normal=new Chase();
            var approach=new Chase();
            bool closing=false;
            var interaction=new Interaction();
            int lockIndex=-1;
            float peakDelta=0, firstNudge=0;
            for(int i=0;i<255;i++)
            {
                Vector2 p=i==0?start:new Vector2(i<5?1430:1445,500);
                bool down=i>=3 && i<(early?8:130);
                var sample=new PointerSample(p,rect,i/120d,down);
                var control=normal.Step(sample);
                var at=approach.Step(sample,closeIn:closing && down);
                var value=interaction.Step(sample);
                Assert(value.Orange==p,"Lagging fruit");
                if(interaction.Attached && lockIndex<0)
                {
                    Assert(Bite.Reaches(at,touching:true),"Attached out of reach");
                    firstNudge=Vector2.Distance(value.Doro,at.Doro);
                    Assert(firstNudge<.001f,"Teleport at pickup");
                    lockIndex=i;
                }
                if(lockIndex<0)
                {
                    peakDelta=Math.Max(peakDelta,Vector2.Distance(value.Doro,(closing ? at : control).Doro));
                    Assert(value.Squash==0 && value.Stretch==1,"Premature compression");
                    if(interaction.Dragging && (!approach.Chasing || Bite.Reaches(at))) closing=true;
                }
                if(i==254) Assert(value.Squash==0 && value.Stretch==1 && !interaction.Attached && !interaction.Chase.Chasing,"Failed release");
            }
            Assert(peakDelta==0 && (lockIndex<0)==early,"Normal chase changed before catch");
            Assert(interaction.Click.Hits+interaction.Click.Misses==0,"Drag fired click");
            text.AppendLine($"early={early}, latchFrame={lockIndex}, pre-catch displacement error={peakDelta:F4}px, max first correction={firstNudge:F2}px, extra clicks=0");
        }

        using var image=new Bitmap(1200,760);
        using var g=Graphics.FromImage(image);
        g.Clear(Color.FromArgb(255,244,238));
        using var font=new Font("Microsoft YaHei UI",17,FontStyle.Bold,GraphicsUnit.Pixel);
        using var ink=new SolidBrush(Color.FromArgb(89,48,65));
        string[] labels=["慢拖","快拖","突然反向","停住仍咬住","松手回弹","恢复待机"];
        for(int j=0;j<6;j++) g.DrawString(labels[j],font,ink,150+400*(j%3),16+380*(j/3));
        foreach(var (h,w) in new[]{(90,30),(48,64),(180,16),(144,48),(48,16)})
        {
            var state=new Interaction();
            Vector2 point=new(555,530);
            float slow=0,fast=0,still=0,peak=0,low=1,maxYaw=0;
            int count=0,grip=-1;
            Frame previous=default;
            for(int i=0;i<=540;i++)
            {
                if(i==2) point.X+=dx;
                if(i>=3&&i<=55) point.X+=1;
                if(i>55&&i<=79) point.X+=16;
                if(i>79&&i<=111) point.X-=16;
                if(i>111&&i<=125) point.Y+=i%2==0 ? -6 : 6;
                var sample=new PointerSample(point,rect,i/120d,i>=1&&i<170);
                int actualH=i>88 && i<108 && h==48?180:h;
                int actualW=i>88 && i<108 && w==64?16:w;
                Frame f=state.Step(sample,actualH,actualW,h==48&&w==16?.5f:1,h==48&&w==16?.5f:.7f);
                Assert(f.Orange==point,"Hotspot moved");
                var lips=renderer.Mouth(f);
                if(grip<0 && state.Attached) grip=i;
                if(i>=2 && grip<0) Assert(f.Squash==0&&f.Stretch==1&&i<25,$"Missed natural pickup at {h}/{w}");
                if(grip>=0 && i<170)
                {
                    Assert(state.Attached,"Lost hold during drag");
                    var orange=renderer.Orange(f);
                    int x=orange.Width/2+(int)MathF.Round(lips.X-point.X);
                    int y=orange.Height/2+(int)MathF.Round(lips.Y-point.Y);
                    Assert(x>=0&&y>=0&&x<orange.Width&&y<orange.Height&&orange.GetPixel(x,y).A>0,$"Mouth at transparent pixel, frame {i}, {h}/{w}");
                    if(i>grip) maxYaw=MathF.Max(maxYaw,MathF.Abs(MathF.IEEERemainder(f.Pose.Yaw-previous.Pose.Yaw,MathF.Tau)));
                    ++count;
                }
                if(i==55) slow=f.Stretch;
                if(i==79) fast=f.Stretch;
                if(i==169) still=f.Stretch;
                if(i==170) Assert(!state.Attached && Vector2.Distance(previous.Doro,f.Doro)<1,"Release jumped");
                peak=Math.Max(peak,f.Stretch); low=Math.Min(low,f.Stretch);
                if(h==144)
                {
                    trace.AppendLine($"{i},{point.X:F3},{point.Y:F3},{f.Doro.X:F3},{f.Doro.Y:F3},{state.Attached},{f.Stretch:F4},{Vector2.Distance(lips,point):F2}");
                    int j=Array.IndexOf(new[]{55,79,86,169,181,540},i);
                    if(j>=0)
                    {
                        Vector2 offset=new Vector2(200+400*(j%3),208+380*(j/3))-(f.Doro+f.Orange)*.5f;
                        renderer.Paint(g,f with {Doro=f.Doro+offset,Orange=f.Orange+offset});
                    }
                }
                previous=f;
            }
            Assert(fast>slow+2 && slow>1 && still>1.5f && peak<=5.6001f && low<1 && maxYaw<=.12f,$"Deformation or turn discontinuity {slow}, {fast}, {still}, {peak}, {low}, {maxYaw}");
            Assert(previous.Squash==0&&previous.Stretch==1&&!state.Attached&&!state.Chase.Chasing&&state.Click.Hits+state.Click.Misses==0,"Failed to return to idle");
            Assert(count==170-grip,"Missing contact frames");
            text.AppendLine($"{h}/{w} first contact at {grip}, contact pixels {count}/{170-grip}, 120px/s={slow:F3}x, 1920px/s={fast:F3}x, stop={still:F3}x, rebound={low:F3}x, maxTurn={maxYaw:F4} rad/frame");
        }
        image.Save(Path.Combine(folder,"drag.png"),ImageFormat.Png);
        File.WriteAllText(Path.Combine(folder,"drag.txt"),text.ToString());
        File.WriteAllText(Path.Combine(folder,"drag.csv"),trace.ToString());
        return 0;
    }
}
