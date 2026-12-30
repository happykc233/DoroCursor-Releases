using System.Numerics;

namespace DoroCursor;

internal static class BiteRecoveryTests
{
    // Sample a stationary left click through the same event classifier as the desktop.
    // Keep the input timestamps fixed and sweep the display phase in 1 ms steps.
    public static void Run(string folder,Renderer renderer)
    {
        using var summary=new StreamWriter(Path.Combine(folder,"recovery.txt"));
        using var trace=new StreamWriter(Path.Combine(folder,"recovery.csv"));
        trace.WriteLine("doro,orange,speed,hz,age_ms,squash,visible_width,visible_height,hot_x,hot_y,heart_age");
        Vector2 target=new(1050,530);
        Rectangle area=new(0,0,1920,1080);
        var failures=new List<string>();
        int phases=0,inspected=0;
        foreach(var (height,width,speed,opacity,dot) in new[]{
            (90,30,1f,.7f,false), (91,16,.5f,.5f,true), (48,64,1.5f,1f,false)})
        foreach(int hz in new[]{30,60,120})
        {
            float maxJump=0,maxReturn=0,min=0,peak=0,weakest=1;
            int minFrames=int.MaxValue,rest=0,shortest=int.MaxValue,tallest=0;
            var issues=new HashSet<string>();
            for(int phase=0;phase*hz<1000;phase++)
            {
                phases++;
                var interaction=new Interaction(seed:2026);
                Frame At(double time,bool down)
                {
                    var f=interaction.Step(new(target,area,time,down),height,width,speed,opacity);
                    if(f.Orange!=target || Desktop.LayeredOrange(f,false) || interaction.Dragging || interaction.Attached)
                        issues.Add("stationary click displaced centre or became a drag");
                    return f;
                }
                var restFrame=At(0,false);
                var press=At(.1,true);
                var held=At(.18,true);
                int earlyHits=interaction.Click.Hits;
                var release=At(.2,false);
                if(restFrame.Squash!=0 || press.Squash!=0 || held.Squash!=0 || earlyHits!=0 || release.Squash!=0)
                    issues.Add("compressed before contact");
                float previous=0,high=0;
                bool falling=false,heart=false;
                int frames=0;
                for(int n=0;n<=hz*.4;n++)
                {
                    double age=phase/1000d+n/(double)hz;
                    var f=age==0?release:At(.2+age,false);
                    float value=f.Squash;
                    if(!float.IsFinite(value) || ((age<.07 || age>=.32) && value!=0))
                        issues.Add("compression outside contact and recovery");
                    if(falling && value>0 && value>previous+.0001f) issues.Add("second squeeze");
                    if(value<previous) falling=true;
                    if(value>.02f) frames++;
                    maxJump=Math.Max(maxJump,Math.Abs(value-previous));
                    maxReturn=Math.Max(maxReturn,previous-value);
                    high=Math.Max(high,value);
                    min=Math.Min(min,value);
                    previous=value;
                    heart|=f.HeartAge>=0;
                    if(phase!=0)continue;
                    var size=Measure(renderer.Orange(f with {CenterDot=dot}),dot);
                    inspected++;
                    if(n==0)rest=size.Height;
                    if(value==0 && size.Height!=rest)issues.Add("resting height did not return");
                    shortest=Math.Min(shortest,size.Height);
                    tallest=Math.Max(tallest,size.Height);
                    trace.WriteLine($"{height},{width},{speed},{hz},{age*1000:F3},{value:F6},{size.Width},{size.Height},{size.X},{size.Y},{f.HeartAge:F6}");
                }
                if(!heart || interaction.HeartCount!=1 || interaction.Click.Hits!=1 ||
                   interaction.Click.Misses!=0 || interaction.GripCount!=0)issues.Add("click count or heart");
                peak=Math.Max(peak,high);
                weakest=Math.Min(weakest,high);
                minFrames=Math.Min(minFrames,frames);
            }
            // One visible squeeze. At 60 Hz limit a one-frame change to 5% of
            // resting height, and the slower return to 3.33%. Scale for sample time.
            if(min<0 || tallest>rest)issues.Add("stretched above rest");
            if(weakest<.05f || peak>.13f || minFrames<2 || shortest>=rest)issues.Add("squeeze depth or duration");
            if(maxJump>3f/hz)issues.Add("abrupt change");
            if(maxReturn>2f/hz)issues.Add("abrupt recovery");
            string name=$"{height}/{width} speed={speed} hz={hz}";
            string status=issues.Count==0?"PASS":string.Join(", ",issues);
            summary.WriteLine($"{name} peak={weakest:F4}..{peak:F4} min={min:F4} maxDelta={maxJump:F4} "+
                $"maxReturn={maxReturn:F4} minFrames={minFrames} pixelHeight={rest}->{shortest} max={tallest} {status}");
            if(issues.Count!=0) failures.Add(name);
        }
        summary.WriteLine($"{phases} stationary clicks, {inspected} private cursor checks, {failures.Count} failing groups. No cursor installed.");
        if(failures.Count!=0)throw new InvalidDataException("See recovery.txt: "+string.Join("; ",failures));
        PeakContact(folder,renderer);
    }

    // Locate the strongest squeeze actually displayed at each refresh rate.
    // Compare projected lips to the rendered fruit, independent of the bite solver.
    static void PeakContact(string folder,Renderer renderer)
    {
        using var report=new StreamWriter(Path.Combine(folder,"peak-contact.csv"));
        report.WriteLine("doro,orange,speed,hz,phase_ms,yaw_deg,peak_ms,squash,mouth_x,mouth_y,alpha");
        Vector2 target=new(960,540);
        Rectangle area=new(0,0,1920,1080);
        int samples=0,missed=0,minAlpha=255;
        foreach(var (h,w,speed) in new[]{(90,30,1f),(91,16,.5f),(48,16,.5f),(180,16,.5f),(48,64,1f),(180,64,1.5f)})
        foreach(int hz in new[]{30,60,120})
        for(int phase=0;phase*hz<1000;phase++)
        for(int yaw=0;yaw<360;yaw+=15)
        {
            var gesture=new Interaction(seed:2026,initialYaw:yaw*MathF.PI/180);
            Frame Step(double time,bool down=false)=>Presentation.ForDisplay(
                gesture.Step(new(target,area,time,down),h,w,speed));
            Step(0);
            Step(.1,true);
            Step(.18,true);
            var peak=Step(.2);
            double peakTime=0;
            for(int n=0;n<=hz*.35;n++)
            {
                double age=phase/1000d+n/(double)hz;
                if(age==0)continue;
                var f=Step(.2+age);
                if(f.Squash>peak.Squash){peak=f;peakTime=age;}
            }
            var lip=renderer.Mouth(peak)-target;
            var fruit=renderer.Orange(peak);
            int x=fruit.Width/2+(int)MathF.Round(lip.X);
            int y=fruit.Height/2+(int)MathF.Round(lip.Y);
            int alpha=x>=0&&y>=0&&x<fruit.Width&&y<fruit.Height?fruit.GetPixel(x,y).A:0;
            minAlpha=Math.Min(minAlpha,alpha);
            if(alpha==0 || peak.Squash<=0 || peak.Orange!=target || gesture.Click.Hits!=1)missed++;
            samples++;
            report.WriteLine($"{h},{w},{speed},{hz},{phase},{yaw},{1000*peakTime:F3},{peak.Squash:F6},{lip.X:F4},{lip.Y:F4},{alpha}");
        }
        File.WriteAllText(Path.Combine(folder,"peak-contact.txt"),
            $"Peak lip pixels on rendered fruit: {samples-missed}/{samples}, minimum alpha={minAlpha}/255. "+
            "6 size pairs, 24 headings, 1 ms phase steps at 30/60/120 Hz.");
        if(missed>0)throw new InvalidDataException($"Peak lip contact failed in {missed}/{samples} samples, see peak-contact.csv");
    }

    // Inspect only private HCURSOR copies. Never install a system cursor.
    static (int Width,int Height,int X,int Y) Measure(Bitmap image,bool dot)
    {
        int cx=image.Width/2,cy=image.Height/2;
        int left=image.Width,right=-1,top=image.Height,bottom=-1;
        for(int y=0;y<image.Height;y++)
        for(int x=0;x<image.Width;x++)
        {
            if(image.GetPixel(x,y).A==0)continue;
            left=Math.Min(left,x);right=Math.Max(right,x);
            top=Math.Min(top,y);bottom=Math.Max(bottom,y);
        }
        if(left>right || Math.Abs(left+right-2*cx)>2 || Math.Abs(top+bottom-2*cy)>2 ||
            (dot && image.GetPixel(cx,cy).ToArgb()!=-1))throw new InvalidDataException("Orange or dot is off-centre");
        nint cursor=DesktopCursor.Make(image);
        try
        {
            if(!DesktopCursor.GetIconInfo(cursor,out var shape))throw new InvalidDataException("Could not inspect cursor");
            try
            {
                if(shape.HotX!=cx || shape.HotY!=cy)throw new InvalidDataException("Bite moved native hotspot");
                return (right-left+1,bottom-top+1,cx,cy);
            }
            finally{DesktopCursor.DeleteObject(shape.Color);DesktopCursor.DeleteObject(shape.Mask);}
        }
        finally{DesktopCursor.DestroyIcon(cursor);}
    }
}
