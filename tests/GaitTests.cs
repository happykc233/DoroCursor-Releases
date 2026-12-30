using System.Globalization;
using System.Numerics;
using System.Text;
using System.Drawing.Imaging;

namespace DoroCursor;

internal static class GaitTests
{
    static readonly Rectangle StageBounds = new(0,0,1920,1080);
    const int Hz=120;
    static void Require(bool condition,string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }

    public static int Run(string folder)
    {
        Directory.CreateDirectory(folder);
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        using var renderer=new Renderer();
        var info=new StringBuilder("1920x1080 generated trajectory, h90 w30, 120Hz\n");
        var log=new StringBuilder("test,time,x,y,orangeX,speed,avgSpeed,pace,phase,swingLF,swingRF,swingLH,swingRH,liftLF,liftRF,liftLH,liftRH,lean,yaw\n");
        using var contact = new Bitmap(1200,804);
        using var gfx=Graphics.FromImage(contact);
        using var font=new Font("Microsoft YaHei UI",12);
        using var label=new SolidBrush(Color.FromArgb(93,50,64));
        gfx.Clear(Color.FromArgb(255,244,239));
        var follower=new Chase();
        Vector2 pointer=new(200,540);
        Frame frame=follower.Step(new(pointer,StageBounds,0,false));
        int tick=0;
        void Record(string test)
        {
            Pose p=frame.Pose;
            log.AppendLine($"{test},{tick/(double)Hz:F5},{frame.Doro.X:F3},{frame.Doro.Y:F3},{frame.Orange.X:F3},{follower.ActualSpeed:F3},{follower.SmoothedSpeed:F3},{follower.Pace},{follower.StridePhase:F5},{p.Swing.X:F5},{p.Swing.Y:F5},{p.Swing.Z:F5},{p.Swing.W:F5},{p.Lift.X:F5},{p.Lift.Y:F5},{p.Lift.Z:F5},{p.Lift.W:F5},{p.Lean:F4},{p.Yaw:F5}");
            Require(frame.Orange==pointer,"Orange moved away from input");
            Require(Vector2.Distance(follower.Mouth,renderer.Mouth(frame))<.001f,"Mouth lost pose");
            if (!follower.Chasing) Require(p.Lift==Vector4.Zero,"Running in place");
        }
        // A single trajectory at 120, 480 and 1440 px/s. Observe foot cycles directly on this model.
        int row=0;
        foreach(var (name,rate,frames,pace) in new[]{
            ("小碎步",120,156,Pace.Walk), ("四脚小跑",480,104,Pace.Trot), ("冲刺",1440,66,Pace.Sprint)
        })
        {
            Pace prev=follower.Pace;
            var examples=new Frame[5];
            float[] nearest=Enumerable.Repeat(float.MaxValue,5).ToArray();
            Vector4 maxLift=Vector4.Zero;
            float maxLean=0,maxBody=0;
            for(int j=0;j<frames;j++)
            {
                pointer.X+=rate/(float)Hz;
                frame=follower.Step(new(pointer,StageBounds,++tick/(double)Hz,false));
                Record("ramp");
                if (prev!=follower.Pace)
                {
                    info.AppendLine($"t={tick/(double)Hz:F4} {prev} => {follower.Pace} speed={follower.ActualSpeed:F1} average={follower.SmoothedSpeed:F1}");
                    prev=follower.Pace;
                }
                if (j<frames/3 || follower.Pace!=pace) continue;
                var p=frame.Pose;
                maxLift=Vector4.Max(maxLift,p.Lift);
                maxLean=MathF.Max(maxLean,p.Lean);
                maxBody=MathF.Max(maxBody,Math.Abs(p.Bob));
                for(int k=0;k<examples.Length;k++) {
                    float diff=MathF.Abs(follower.StridePhase-k/5f);
                    if (diff<nearest[k]) { nearest[k]=diff; examples[k]=frame; }
                }
            }
            info.AppendLine($"{name} input={rate}, max lift={maxLift}, lean={maxLean:F4}, bob={maxBody:F4}");
            Require(nearest.Max()<.095f && Vector4.Min(maxLift,new(.01f))==new Vector4(.01f),$"{pace} missing paw lift");
            Require((pace==Pace.Sprint)==(maxLean>.095f), "Sprint lean wrong");
            gfx.DrawString($"{name}    {rate} 像素 / 秒",font,label,22,row*268+10);
            for(int k=0;k<examples.Length;k++) {
                Frame f=examples[k] with { DoroHeight=154 };
                Renderer.PaintAt(gfx,renderer.Doro(f),new(120+240*k,177+row*268));
            }
            ++row;
        }
        contact.Save(Path.Combine(folder,"gaits.png"),ImageFormat.Png);

        using var turn = new Bitmap(1100,570);
        using var sheet=Graphics.FromImage(turn);
        sheet.Clear(Color.FromArgb(255,244,239));
        int lane=0;
        foreach(var (speed,expected) in new[]{(.09f,Pace.Walk),(.29f,Pace.Trot),(1f,Pace.Sprint)})
        {
            follower=new Chase();
            pointer=new(480,540);
            tick=0;
            frame=follower.Step(new(pointer,StageBounds,0,false),speed:speed);
            pointer.X=1700;
            for(int k=1;k<=42;k++)
            {
                frame=follower.Step(new(pointer,StageBounds,++tick/(double)Hz,false),speed:speed);
                Record(expected.ToString());
            }
            Require(follower.Pace==expected,$"Wrong approach pace {follower.Pace}");
            var start=frame.Doro;
            float before=follower.ActualSpeed;
            int slide=0;
            float farthest=0;
            pointer.X=280;
            for (int k=1;k<840;k++)
            {
                frame=follower.Step(new(pointer,StageBounds,++tick/(double)Hz,false),speed:speed);
                Record(expected.ToString());
                if (follower.Pace==Pace.Braking) slide++;
                farthest=Math.Max(farthest,frame.Doro.X-start.X);
                int shot=Array.IndexOf(new[]{1,6,13,20,29},k);
                if(shot>=0) Renderer.PaintAt(sheet,renderer.Doro(frame),new(120+shot*215,lane*190+116));
                if(!follower.Chasing) break;
            }
            Require(!follower.Chasing && frame.Doro.X>pointer.X, "Failed to stop on original approach side");
            Require(frame.Pose.Swing==default && frame.Pose.Lift==default,"Paws failed to settle");
            Require(expected==Pace.Sprint ? slide>1 && farthest>20 && farthest<60 : slide==0 && farthest==0,"Unexpected braking distance");
            info.AppendLine($"reverse {expected} speed={before:F1} brake={slide/(double)Hz:F4}s slide={farthest:F2}px stopped={tick/(double)Hz:F4}s");
            sheet.DrawString($"{before:F0} 像素 / 秒    反向后滑行 {farthest:F1} 像素",font,label,15,lane*190+8);
            lane++;
        }
        turn.Save(Path.Combine(folder,"turn.png"),ImageFormat.Png);

        // Regress the sub-pixel drift seen with a slowly moving target and a slightly off-axis painted mouth.
        foreach(int hz in new[]{60,120,240})
        {
            var c=new Chase();
            var sample=new PointerSample(new(300,540),StageBounds,0,false);
            var prev=c.Step(sample);
            float travel=0, yawChange=0;
            for(int k=1;k<=hz*10;k++)
            {
                var current=c.Step(sample with { Position=sample.Position+new Vector2(12f*k/hz,0),Time=(double)k/hz });
                travel+=Vector2.Distance(current.Doro,prev.Doro);
                yawChange+=MathF.Abs(MathF.IEEERemainder(current.Pose.Yaw-prev.Pose.Yaw,MathF.Tau));
                prev=current;
            }
            Require(travel<130 && yawChange<1,"Slow continuous input caused circling");
            info.AppendLine($"12px/s, 10s @ {hz}Hz travel={travel:F2}px totalYawChange={yawChange:F3}rad");
        }
        File.WriteAllText(Path.Combine(folder,"gaits.txt"),info.ToString());
        File.WriteAllText(Path.Combine(folder,"gaits.csv"),log.ToString());
        return 0;
    }
}
