using System.Numerics;
using static DoroCursor.WindowQA;
namespace DoroCursor;

internal static class DizzyReturnTests
{
    enum Route { Nearby, Medium, Far, Toward, Away }

    static Vector2 Pixel(Vector2 p)=>new(MathF.Round(p.X),MathF.Round(p.Y));

    // Trigger the real three-turn gesture, then move the fruit during the sit.
    // Do not initialize the chase state or the recovery clock from a fixture.
    static (Interaction sim,Frame upright,double time) Stand(Rectangle area,int h,int w,float speed,int hz,Route route)
    {
        var sim=new Interaction(2026);
        double time=0;
        Frame Step(Vector2 p)=>sim.Step(new(p,area,time+=1d/hz,false),h,w,speed);
        Vector2 rest=new(area.Width*.3f,area.Height*.5f);
        var center=Step(rest).Doro;
        for(int i=0;i<hz*.2;i++)Step(rest);
        float radius=Math.Max(1.45f*h,1.35f*w);
        Frame frame=default;
        for(int i=0;i<3.3*hz && !sim.Sitting;i++)
        {
            float a=.53f+MathF.Tau*i/(.92f*hz);
            frame=Step(Pixel(center+radius*new Vector2(MathF.Cos(a),MathF.Sin(a))));
        }
        Check(sim.Sitting,"No dizziness before recovery");
        var anchor=frame.Doro;
        float distance=route switch
        {
            Route.Nearby=>2*h, Route.Medium=>660f,
            Route.Away=>.32f*area.Width, _=>.64f*area.Width
        };
        var target=Pixel(anchor+Vector2.UnitX*distance);
        while(sim.Sitting)frame=Step(target);
        Check(frame.Doro==anchor && frame.Orange==target,"Dizzy exit snapped");
        Check(sim.CoolUntil-time is >2.96 and <=3.01,"Dizzy cooldown changed");
        return (sim,frame,time);
    }

    internal static void Run()
    {
        foreach(var (width,h,w,speed) in new[]{(1920,48,16,.5f),(1920,90,30,1f),(1920,91,16,.5f),(3840,48,64,1.5f),(1280,180,16,.5f)})
        foreach(int hz in new[]{30,60,120})
        foreach(var route in Enum.GetValues<Route>())
        {
            var area=new Rectangle(0,0,width,width*9/16);
            var (sim,start,time)=Stand(area,h,w,speed,hz,route);
            float peak=0,early=0,first=0,step=0,prior=0,travel=0;
            var frame=start;
            int i=0;
            for(i=1;sim.Chase.Chasing && i<=4*hz;i++)
            {
                float t=i/(float)hz;
                var p=start.Orange;
                if(route==Route.Toward)p.X-=MathF.Round(MathF.Min(t,.8f)*width*.18f);
                if(route==Route.Away)p.X+=MathF.Round(MathF.Min(t,.8f)*width*.18f);
                frame=sim.Step(new(p,area,time+t,false),h,w,speed);
                Check(frame.Orange==p && sim.SitCount==1 && !sim.Orbiting,"Dizzy return lost pointer or cooldown");
                float current=sim.Chase.ActualSpeed;
                if(i==1)first=current;
                if(t<=.50f)
                {
                    Check(sim.Chase.Pace is not (Pace.Sprint or Pace.Braking),"Sprint during first steps");
                    early=Math.Max(early,current);
                    step=Math.Max(step,current-prior);
                    travel=Vector2.Distance(start.Doro,frame.Doro);
                }
                peak=Math.Max(peak,current);
                prior=current;
            }
            float stop=(i-1)/(float)hz;
            float jog=Math.Min(.23f*width,3.1f*h*MathF.Sqrt(speed));
            string label=$"{width} {h}/{w} x{speed} hz={hz} {route}";
            Check(first<=jog*3.5f/hz && early<=jog && step<=jog*7/hz,"Abrupt recovery "+label);
            Check(peak<=width*speed+1 && stop<3 && !sim.Chase.Chasing,"Return did not settle "+label);
            if(route==Route.Nearby)Check(stop is >.20f and <1.4f && peak<1.2f*jog,"Short sprint "+label);
            if(width==1920 && h==48)
            {
                if(route==Route.Medium)
                    Check(travel is >30 and <42 && peak is >600 and <820 && stop is >1.8f and <2.25f,"660px recovery "+label);
                if(route==Route.Far)Check(peak>930,"Never resumed configured chase "+label);
            }
            var rest=sim.Step(new(frame.Orange,area,time+i/(double)hz,false),h,w,speed);
            Check(rest.Doro==frame.Doro && sim.Chase.ActualSpeed==0 && sim.Chase.RestOrange==frame.Orange,"Dizzy rest drift "+label);
            if(hz==60)Console.WriteLine(FormattableString.Invariant($"dizzy {label} first={first:F1} early={early:F1} step={step:F1} dx={travel:F1} peak={peak:F1} stop={stop:F3}"));
        }
        NewInput();
        Console.WriteLine("PASS dizzy return: 75 paths, fresh click, drag and normal chase");
    }

    static void NewInput()
    {
        var area=new Rectangle(0,0,1920,1080);
        var (sim,frame,t)=Stand(area,48,16,.5f,60,Route.Medium);
        var point=frame.Orange;
        Frame Tick(bool held=false)=>sim.Step(new(point,area,t+=1d/60,held),48,16,.5f);
        Tick();
        Check(Tick(true).Pose.Jaw>0 && sim.Click.Holding,"Fresh click ignored");
        Tick();
        Check(sim.Click.Misses==1 && sim.Click.Hits==0,"Dizzy click was buffered");

        (sim,frame,t)=Stand(area,48,16,.5f,60,Route.Medium);
        point=frame.Orange;
        Tick(true);
        point.X+=32;
        for(int i=0;i<60 && !sim.Attached;i++)Tick(true);
        Check(sim.Attached && sim.GripCount==1,"Dizzy return delayed an active drag");

        (sim,frame,t)=Stand(area,48,16,.5f,60,Route.Nearby);
        point=frame.Orange;
        for(int i=0;i<90 && sim.Chase.Chasing;i++)Tick();
        point.X+=800;
        for(int i=0;i<10;i++)Tick();
        Check(sim.Chase.ActualSpeed>940,"Dizzy speed persisted into ordinary chase");
    }
}
