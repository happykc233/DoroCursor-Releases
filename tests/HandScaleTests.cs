using System.Numerics;
using static DoroCursor.WindowQA;
namespace DoroCursor;

internal static partial class HandTests
{
    static void Stories(string folder,DesktopOutput output)
    {
        var prefs=new CursorPreferences(178,60);
        var screen=new Rectangle(0,0,1280,720);
        using var reader=new StreamReader(typeof(HandTests).Assembly.GetManifestResourceStream("story.csv")!);
        reader.ReadLine();
        using var log=new StreamWriter(Path.Combine(folder,"story-check.csv"));
        log.WriteLine("scene,tick120,previous,kind,tipX,tipY,wristX,wristY,errorPixels,bodyX,bodyY,visible");
        var session=new DesktopSession(output,20);
        int scene=0,count=0,wristCount=0;
        float maxError=0;
        while(reader.ReadLine() is string line)
        {
            string[] col=line.Split(',');
            int chapter=int.Parse(col[0]),tick=int.Parse(col[1]);
            var kind=Enum.Parse<PointerKind>(col[2]);
            Vector2 tip=new(float.Parse(col[3]),float.Parse(col[4]));
            var p=new Point((int)MathF.Round(tip.X),(int)MathF.Round(tip.Y));
            var shape=Shape(col[2],p);
            void Sample(double time)=>session.Update(()=>session.Sample(shape,screen,time,bool.Parse(col[5]),
                bool.Parse(col[6]),false,false,prefs));
            if(chapter!=scene)
            {
                session.Stop();
                scene=chapter;
                // Scene 19 starts mid-turn. Align only the reference clock; no forced pose.
                if(scene==19)Sample(-Math.Round(float.Parse(col[7])*2400/Math.Tau)/120);
            }
            Sample(tick/120d);
            var f=session.Current;
            Check(f.Kind==kind && output.PetVisible==(kind!=PointerKind.Text)&&output.FruitVisible==(kind!=PointerKind.Text),"Story visibility");
            Check(f.Tip==new Vector2(p.X,p.Y),"Story hotspot");
            float error=0;
            if(kind==PointerKind.Hand)
            {
                var reference=new Vector2(float.Parse(col[8]),float.Parse(col[9]));
                // Round the simulated pointer to OS pixels once. Compare wrist offsets relative to each tip.
                error=Vector2.Distance(f.Wrist!.Value-f.Tip,reference-tip);
                maxError=MathF.Max(maxError,error);
                Check(error<.001f,"Reference wrist drift");
                wristCount++;
            }
            else Check(f.Wrist==null,"Stale anchor");
            log.WriteLine($"{chapter},{tick},{f.Previous},{kind},{p.X},{p.Y},{f.Wrist?.X:F5},{f.Wrist?.Y:F5},{error:F6},{session.Model.Doro.X:F4},{session.Model.Doro.Y:F4},{output.PetVisible}");
            count++;
        }
        session.Stop();
        Check(count==977 && wristCount==378,"Unexpected reference");
        Console.WriteLine($"PASS 0.1.5 input scenes 02/19: {count} frames, {wristCount} wrist offsets, max error {maxError:F7}px");
    }

    static void Scale(string folder)
    {
        using var csv=new StreamWriter(Path.Combine(folder,"scale.csv"));
        csv.WriteLine("hz,simDpi,H,width,seconds,tipX,tipY,held,wristX,wristY,referenceErrorPx,speedH");
        int samples=0;
        float maxError=0,maxSpeed=0;
        foreach(int hz in new[]{30,60,120,144})
        foreach(int dpi in new[]{96,144,192})
        foreach(var (height,width) in new[]{(48,16),(90,30),(178,60)})
        {
            var track=new PointerTrack();
            var screen=new Rectangle(-1920*dpi/96,-240,1920*dpi/96,1080*dpi/96);
            Vector2 tip=new(-400*dpi/96,300*dpi/96);
            for(int i=0;i<=20*hz;i++)
            {
                double t=i/(double)hz;
                var f=track.Record(new(tip,screen,t,(int)t%2==1),PointerKind.Hand,height,width);
                // Independent analytic projection, not the production rig transform.
                double angle=t*Math.PI/10;
                float dx=(float)((.18550052*Math.Cos(angle)+.02744330*Math.Sin(angle))*.58/1.0594134);
                Vector2 expected=tip+new Vector2(dx,.58f)*MathF.Round(width*178f/60);
                float error=Vector2.Distance(f.Wrist!.Value,expected);
                maxError=Math.Max(maxError,error);
                maxSpeed=Math.Max(maxSpeed,f.SpeedH);
                Check(f.Tip==tip&&error<.001f&&f.SpeedH==0 && f.HandSeconds==t,"Scale or fake motion");
                if(i%hz==0)csv.WriteLine($"{hz},{dpi},{height},{width},{t},{tip.X},{tip.Y},{(int)f.Held},{f.Wrist.Value.X:F5},{f.Wrist.Value.Y:F5},{error:F6},{f.SpeedH}");
                samples++;
            }
            // Raw displacement is still inspectable across screens, but not a fling.
            var cross=track.Record(new(new(10,300),new(0,0,1920,1080),20.01,false),PointerKind.Arrow,height,width);
            Check(cross.Delta.X>400&&!cross.Continuous&&cross.SpeedH==0,"Cross-screen fling");
            var simultaneous=track.Record(new(new(30,290),cross.Input.Bounds,20.01,true),PointerKind.Hand,height,width);
            Check(simultaneous.Delta==new Vector2(20,-10)&&simultaneous.SpeedH==0&&simultaneous.Yaw==0,
                "Equal timestamp motion");
            var last=track.Record(new(new(10,290),cross.Input.Bounds,20.03,false),PointerKind.Arrow,height,width);
            Check(last.Delta.X==-20&&Math.Abs(last.SpeedH-1000f/height)<.001f&&last.Released==PointerButtons.Primary,
                "Last movement lost");
        }
        Console.WriteLine($"PASS {samples} turn samples; max analytic error {maxError:F7}px, stationary peak {maxSpeed} H/s");
    }
}
