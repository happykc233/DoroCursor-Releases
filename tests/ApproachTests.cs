using System.Numerics;
namespace DoroCursor;

internal static class ApproachTests
{
    internal static int Run(string folder)
    {
        using var log=new StreamWriter(Path.Combine(folder,"approach.csv"));
        log.WriteLine("hz,height,width,x,y,seconds,wristError,tipError,state");
        var area=new Rectangle(-1920,-240,1920,1080);
        foreach(int hz in new[]{30,60,120,144})
        foreach(var size in new[]{new CursorPreferences(90,30),new(178,60),new(48,64),new(180,16)})
        foreach(Vector2 tip in new Vector2[]{new(-960,300),new(-1919,-239),new(-1,-239),new(-1,839),new(-1919,839)})
        {
            var path=new PointerTrack();
            var story=new HandTimeline(20);
            bool hit=false;
            Shot s=default;
            float drift=0;
            for(int i=0;i<hz*14;i++)
            {
                var f=path.Record(new(tip,area,i/(double)hz,false),PointerKind.Hand,size.Height,size.Width);
                var model=story.Step(f,size);
                s=story.Scene!.Value;
                if(model.Orange!=tip||f.SpeedH!=0||s.Speed!=0)throw new InvalidDataException("False movement");
                if(s.Cue!=Cue.Hold)continue;
                hit=true;
                drift=Vector2.Distance(s.Wrist,model.Doro-s.Grip.Offset*size.Height);
                break;
            }
            log.WriteLine($"{hz},{size.Height},{size.Width},{tip.X},{tip.Y},{s.Clock:F5},{drift:F6},{(s.Input.Tip-tip).Length()},{s.Cue}");
            if(!hit || drift>.002f) throw new InvalidDataException($"Catch {tip} H={size.Height} W={size.Width} {s.Cue} {drift}");
        }
        Console.WriteLine("PASS 80 approaches, physical corners and middle at 30/60/120/144 Hz");
        return 0;
    }
}
