using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using static DoroCursor.PointerKind;
using static DoroCursor.WindowQA;

namespace DoroCursor;

// Only virtual input and the actual renderer. No desktop capture, no settings.
internal static class DiscoveryPreview
{
    internal static void Save(string dir)
    {
        const int hz=60;
        var folder=Directory.CreateDirectory(Path.Combine(dir,"preview")).FullName;
        using var log=new StreamWriter(Path.Combine(folder,"live.csv"));
        log.WriteLine("frame60,time,cue,x,y,orangeX,orangeY,air,exclamation,pace,speed");
        var prefs=new CursorPreferences(48,16,Speed:100);
        var timeline=new HandTimeline(20);
        var track=new PointerTrack();
        float dx=11f*48/hz/(1-MathF.Exp(-1f/hz/.037f));
        Vector2 tip=new(1234+dx/2,375);
        int tick=0;
        Frame Step(PointerKind kind)
        {
            var input=new PointerSample(tip,new(0,0,1920,1080),tick++/(double)hz,false);
            return timeline.Step(track.Record(input,kind,48,16),prefs);
        }
        while(tick<10*hz && timeline.Scene?.Cue!=Cue.Hold)Step(Hand);
        Check(timeline.Scene?.Cue==Cue.Hold,"Preview wrist setup");
        for(int i=0;i<hz;i++)Step(Hand);
        tip.X-=dx;
        Step(Arrow);
        Check(timeline.Scene is {Cue:Cue.Drop,Landing:3},"Preview release");
        tip=new(1264,381);

        using var renderer=new Renderer();
        using var effects=new PetCanvas();
        using var image=new Bitmap(288,162,PixelFormat.Format24bppRgb);
        using var backdrop=new LinearGradientBrush(new Rectangle(0,0,288,162),
            Color.FromArgb(244,248,254),Color.FromArgb(242,237,247),55);
        int index=0,rest=0,jump=-1,run=-1;
        while(rest<24 && tick<20*hz)
        {
            var f=Step(Arrow);
            var s=timeline.Scene;
            if(s is {Cue:Cue.Drop,Elapsed:<2.43f})continue;
            if(s?.Cue==Cue.Cheer && jump<0)jump=index;
            if(s?.Cue==Cue.Return)run=index;
            Check(f.Orange==tip && f.Squash==0,"Preview cursor drift");
            var chase=timeline.Motion.Chase;
            if(s==null && !chase.Chasing)rest++;
            var body=s is Shot shot ? effects.Actor(renderer,shot) : effects.Render(renderer,Presentation.ForDisplay(f));
            using(var g=Graphics.FromImage(image))
            {
                g.FillRectangle(backdrop,0,0,image.Width,image.Height);
                g.TranslateTransform(-1052,-322);
                Renderer.PaintAt(g,body,f.Doro);
                Renderer.PaintAt(g,renderer.Orange(f),f.Orange);
            }
            image.Save(Path.Combine(folder,$"live-{index:D4}.png"),ImageFormat.Png);
            var label=s?.Cue.ToString()??(chase.Chasing?"Chase":"Rest");
            log.WriteLine(FormattableString.Invariant($"{index},{index/(double)hz:F4},{label},{f.Doro.X:F4},{f.Doro.Y:F4},{tip.X},{tip.Y},{s?.Air??0:F4},{s?.Mark??0:F3},{(s==null?chase.Pace:Pace.Idle)},{(s==null?chase.ActualSpeed:0):F2}"));
            index++;
        }
        Check(jump>0 && run>jump && rest==24,"Short recovery preview");
        Console.WriteLine($"Discovery preview {index} frames at {hz} Hz, 288x162, hop {jump}, return {run}, rest {index-rest}");
    }
}
