using System.Drawing.Imaging;
using System.Globalization;
using System.Numerics;
using System.Text;
namespace DoroCursor;

internal static class SlingTests
{
    static readonly Rectangle Bounds=new(0,0,1920,1080);
    static void Check(bool ok,string message)
    {
        if(!ok) throw new InvalidDataException(message);
    }
    static bool Contact(Renderer r,Frame f)
    {
        var image=r.Orange(f);
        Vector2 d=r.Mouth(f)-f.Orange;
        int x=image.Width/2+(int)MathF.Round(d.X), y=image.Height/2+(int)MathF.Round(d.Y);
        return x>=0 && y>=0 && x<image.Width && y<image.Height && image.GetPixel(x,y).A>0;
    }
    static unsafe float Overflow(Bitmap image,Vector2 at)
    {
        int w=image.Width,h=image.Height,ox=(int)MathF.Round(at.X)-w/2,oy=(int)MathF.Round(at.Y)-h/2;
        var data=image.LockBits(new(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        int max=0;
        try
        {
            for(int y=0;y<h;y++) for(int x=0;x<w;x++)
            {
                if(*((byte*)data.Scan0+y*data.Stride+4*x+3)<16) continue;
                int xx=x+ox,yy=y+oy;
                max=Math.Max(max,Math.Max(Math.Max(-xx,-yy),Math.Max(xx-1919,yy-1079)));
            }
        }
        finally {image.UnlockBits(data);}
        return max;
    }
    sealed class Scene(int h,int w,int fps=120)
    {
        internal readonly Interaction State=new();
        internal Vector2 Target=new(715,540);
        internal double Now;
        internal Frame Next(bool held=true,bool visible=true)
        {
            var f=State.Step(new(Target,Bounds,Now,held,false,visible),h,w,h==48&&w==16?.5f:1,h==48&&w==16?.5f:.7f);
            Check(f.Orange==Target,"Pointer lag");
            Now+=1d/fps;
            return f;
        }
        internal Frame Wait(float time,bool held=true)
        {
            Frame f=default;
            for(int i=0;i<Math.Max(1,(int)MathF.Round(time*fps));i++) f=Next(held);
            return f;
        }
        internal void Grip()
        {
            Next(false);
            Next();
            Target.X+=Interaction.DragThreshold.Width;
            Wait(.25f);
            Check(State.Attached && State.HeartCount==1,"One drag should yield a single burst");
        }
        internal Frame Pull(float speed,float seconds,Vector2 direction)
        {
            int count=Math.Max(1,(int)MathF.Round(seconds*fps));
            Frame f=default;
            for(int i=0;i<count;i++)
            {
                Target+=direction*(speed/fps);
                f=Next();
                Check(State.Attached,"Lost grip");
            }
            return f;
        }
    }

    internal static int Run(string folder)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        using var r=new Renderer();
        using var canvas=new PetCanvas();
        var log=new StringBuilder();
        var rows=new StringBuilder("h,w,fps,px_s,stretch,stop,level,contactSamples,compressed,overshoot,cycles\n");
        Check(Interaction.Classify(1.999f)==1 && Interaction.Classify(2)==2 &&
            Interaction.Classify(3)==2 && Interaction.Classify(3.001f)==3,"Thresholds");
        int cases=0,contacts=0;
        foreach(int fps in new[]{30,60,120,240})
        foreach(var (h,w) in new[]{(48,16),(90,30),(48,64),(180,16)})
        foreach(var (speed,level) in new[]{(120f,1),(540f,2),(1720f,3)})
        {
            var a=new Scene(h,w,fps);
            a.Grip();
            var pull=a.Pull(speed,.3f,Vector2.UnitX);
            var stop=a.Wait(.4f);
            Check(MathF.Abs(stop.Stretch-pull.Stretch)<.001f && stop.GripAge>.2f,"Lost tension while paused");
            Check(level!=3 || stop.Stretch is >5 and <=5.6f,"Full pull missing");
            Check(stop.Pose.Lean<0 && Contact(r,stop),"No lean or physical grip");
            int samples=0,cycles=0;
            float min=10,max=0;
            bool over=true;
            for(int i=0;i<fps*3;i++)
            {
                float time=(float)i/fps;
                Frame f=a.Next(false);
                if(i==0)
                {
                    Check(a.State.ReleaseLevel==level,$"level {level} expected from speed {speed}, got {a.State.ReleaseLevel}");
                    Check(Vector2.Distance(stop.Doro,f.Doro)<.05f,"Release jumped");
                }
                if(level>=2 && time<=.0801f)
                {
                    Check(Contact(r,f),$"Gap before impact, t={time} {h}/{w}");
                    samples++;
                }
                Check(f.GripAge<0,"Sweat persisted after release");
                if(time<.6f)
                {
                    min=Math.Min(min,f.Stretch);
                    if(time>.08f)max=Math.Max(max,f.Stretch);
                    if(!over && f.Stretch>1.002f){cycles++;over=true;}
                    if(f.Stretch<.998f)over=false;
                }
                if(time>.601f) Check(f.Stretch==1,"Rebound did not finish");
                if(time>.5f && time<1.25f)
                    Check(level==3 ? f.StunAge>0 && f.Pose.Flip< -1.7f : f.StunAge<0 && MathF.Abs(f.Pose.Flip)<.1f,"Wrong tumble");
            }
            Check(min<.95f && max>1.04f && cycles is 2 or 3,$"Invalid spring {cycles}, min={min} max={max}");
            // Keep the original three-second sample. A slow post-fall trot may
            // still be in progress after the two-second roll and head shake.
            if(level==3 && a.State.Chase.Chasing)
            {
                Check(!a.State.Recovering && !a.State.Dragging && a.State.Chase.Pace!=Pace.Sprint,"Late tumble or sprint");
                int extra=0;
                while(a.State.Chase.Chasing && extra<fps*.05f){a.Next(false);extra++;}
                log.AppendLine($"Continued trot {h}/{w} at {fps} Hz, stopped {3f+extra/(float)fps:F3}s after release.");
            }
            Check(!a.State.Chase.Chasing&&!a.State.Recovering&&!a.State.Dragging&&a.State.Click.Hits==0,$"Not idle {h}/{w} {fps}Hz level {level}");
            rows.AppendLine($"{h},{w},{fps},{speed},{pull.Stretch:F3},{stop.Stretch:F3},{level},{samples},{min:F3},{max:F3},{cycles}");
            cases++; contacts+=samples;
        }
        File.WriteAllText(Path.Combine(folder,"sweep.csv"),rows.ToString());
        log.AppendLine($"Classification, hold, spring and full recovery {cases}/48. Initial impact sprite contacts {contacts}/{contacts}. Monotonic boundaries <2, [2,3], >3.");
        foreach(int fps in new[]{60,120,240})
        {
            var quick=new Scene(48,16,fps);
            quick.Grip();
            Frame f=quick.Pull(1800,.05f,Vector2.UnitX);
            quick.Next(false);
            Check(quick.State.ReleaseLevel==3,"Short fling did not trigger");
            log.AppendLine($"48/16 50% speed and opacity, {fps} Hz, 90px in 50ms after catch = {f.Stretch:F3}x, tumble.");
        }
        StopAndFlick(log,folder);
        log.AppendLine(MotionChecks.Verify(folder));
        PullBack(log,folder);
        Events(log);
        Transitions(log,r);
        HoldAngles(r,folder);
        Edges(log,r,folder);
        TestOverlay(log,r);
        DrawCases(r,canvas,folder);
        File.WriteAllText(Path.Combine(folder,"actions.txt"),log.ToString());
        return 0;
    }

    static void PullBack(StringBuilder log,string folder)
    {
        var rows=new StringBuilder("height,width,hz,sign,back,atButtonUp,before,after,angleDelta,drift,level\n");
        float drift=0,turn=0;
        int count=0;
        foreach(var (h,w) in new[]{(48,16),(90,30),(114,38),(180,16),(48,64)})
        foreach(int hz in new[]{30,60,120,240})
        foreach(int sign in new[]{-1,1})
        foreach(float amount in new[]{.65f,1.55f,2.02f})
        foreach(bool atButtonUp in new[]{false,true})
        {
            var scene=new Scene(h,w,hz);
            scene.Grip();
            scene.Pull(1800,.26f,Vector2.UnitX*sign);
            Frame before=scene.Wait(.56f);
            Check(before.Stretch>=5.5f,"Pull-back trial did not reach full extension");
            float back=MathF.Round(w*amount);
            scene.Target.X-=back*sign;
            Frame end=atButtonUp?scene.Next(false):scene.Wait(.35f);
            if(!atButtonUp)scene.Next(false);
            float rotation=MathF.Abs(MathF.IEEERemainder(end.Axis-before.Axis,MathF.Tau));
            float move=Vector2.Distance(end.Doro,before.Doro);
            int grade=scene.State.ReleaseLevel;
            rows.AppendLine($"{h},{w},{hz},{sign},{back},{atButtonUp},{before.Stretch:F4},{end.Stretch:F4},{rotation:F3},{move:F3},{grade}");
            float expected=HotspotChecks.Expected(before.Stretch,w,back);
            Check(MathF.Abs(end.Stretch-expected)<.09f && grade==Interaction.Classify(expected),
                $"Pull-back at release h={h} w={w} final={atButtonUp} got {end.Stretch} expected {expected}");
            Check(rotation<.10f && move<h*.39f,"A short backtrack swung Doro to the other side.");
            turn=MathF.Max(turn,rotation);
            drift=MathF.Max(drift,move/h);
            ++count;
        }
        File.WriteAllText(Path.Combine(folder,"pullback.csv"),rows.ToString());
        log.AppendLine($"Pulling back before passing Doro: {count} releases, including final button-up movement. Maximum turn {turn:F3} rad, body shift {drift:F3} pet heights.");
    }

    static void StopAndFlick(StringBuilder log,string folder)
    {
        var data=new StringBuilder("gesture,fps,t,x,stretch,gripAge,lean,level\n");
        foreach(int fps in new[]{60,120,240})
        foreach(bool shortPull in new[]{false,true})
        {
            var scene=new Scene(48,16,fps);
            scene.Grip();
            var start=scene.Target;
            int frames=(int)MathF.Round((shortPull?.083333f:.33f)*fps);
            string kind=shortPull?"accelerate-decelerate":"full-speed";
            void Record(Frame f,int index)=>data.AppendLine($"{kind},{fps},{(double)index/fps:F5},{f.Orange.X:F3},{f.Stretch:F6},{f.GripAge:F5},{f.Pose.Lean:F5},{scene.State.ReleaseLevel}");
            Frame f=default;
            for(int i=1;i<=frames;i++)
            {
                float u=(float)i/frames;
                float dx=shortPull?96*u*u*(3-2*u):1900f*i/fps;
                scene.Target=start+new Vector2(dx,0);
                f=scene.Next();
                Record(f,i);
            }
            float last=f.Stretch;
            for(int i=1;i<=5*fps;i++)
            {
                f=scene.Next();
                Check(f.Stretch==last && f.Pose.Lean<0 && f.GripAge>0,"Tension decayed during hold");
                Record(f,i+frames);
            }
            var up=scene.Next(false);
            Record(up,frames+5*fps+1);
            Check(scene.State.ReleaseLevel==3 && (shortPull||last>5.5f),"Stopped flick did not tumble");
            log.AppendLine($"{kind} 48/16 50% speed, {fps} Hz, {f.Orange.X-start.X:F1}px / {(double)frames/fps:F4}s: stopped at {last:F4}x, 5s held {f.Stretch:F4}x, level 3.");
        }
        File.WriteAllText(Path.Combine(folder,"hold.csv"),data.ToString());
    }

    static void Events(StringBuilder log)
    {
        var s=new Interaction();
        Vector2 p=new(900,540);
        Frame Step(double t,bool left=false,bool right=false)=>s.Step(new(p,Bounds,t,left,right));
        Step(0); Step(.01,false,true); Step(.025);
        Check(s.HeartCount==0,"Right click caused hearts");
        var waves=new HashSet<double>();
        for(int i=0;i<=92;i++)
        {
            var f=Step(.04+i*.005,i<40 && i%8<4);
            if(f.HeartAge>=0) waves.Add(Math.Round(.04+i*.005-f.HeartAge,4));
            Check(s.ReleaseLevel==0,"A click knocked Doro over");
        }
        Check(waves.Count==5 && s.HeartCount==5 && s.Click.Hits==5,"Lost rapid click burst");
        Check(Step(.56).PrevHeartAge>=0,"Previous burst not tracked");
        Check(Step(1.8).HeartAge<0,"Burst did not expire");
        p=new(70,520);Step(1.81,true);Step(1.83);
        Check(s.HeartCount==5 && s.Click.Misses==1,"Miss triggered hearts");
        p=new(1540,530);Step(1.85,true);p.X+=40;Step(1.87,true);Step(1.9);
        for(int i=1;i<300;i++) Step(1.9+i/120d);
        Check(s.HeartCount==5&&s.GripCount==0,"Early release triggered a late burst");
        log.AppendLine("5 clicks 40ms apart: 5 distinct heart bursts, previous retained, all timed out. Right, miss, early release: 0 new bursts.");
    }

    static void HoldAngles(Renderer renderer,string folder)
    {
        var mesh=new Mesh("doro");
        var weights=Array.ConvertAll(mesh.Vertices,v=>new Joint(v.Point));
        var table=new StringBuilder("angle,left,top,right,bottom,lipX,lipY\n");
        for(int i=0;i<72;i++)
        {
            float angle=i*MathF.Tau/72;
            var pose=Stunt.Hold(new(Yaw:angle),1,10,.65f);
            var rig=new Skeleton(pose);
            Vector2 low=new(10),high=new(-10);
            for(int j=0;j<mesh.Vertices.Length;j++)
            {
                rig.Skin(mesh.Vertices[j],weights[j],out var p,out _);
                var v=(Camera.Project(p)-renderer.Center)/renderer.FrontHeight;
                low=Vector2.Min(low,v); high=Vector2.Max(high,v);
            }
            var lips=Chase.MouthOffset(pose,180)/180;
            table.AppendLine($"{5*i},{-low.X:F4},{-low.Y:F4},{high.X:F4},{high.Y:F4},{lips.X:F4},{lips.Y:F4}");
        }
        File.WriteAllText(Path.Combine(folder,"held-angles.csv"),table.ToString());
    }

    static void Transitions(StringBuilder log,Renderer r)
    {
        foreach(bool stillDown in new[]{false,true})
        {
            var a=new Scene(90,30);
            a.Grip();
            a.Pull(1680,.24f,Vector2.UnitX);
            int airborne=0;
            Frame f=default;
            for(int i=0;i<46;i++)
            {
                a.Target.X-=12;
                f=a.Next();
                Check(a.State.Attached && Contact(r,f),"Detached during reversal");
                if(f.Pose.Flip>.13f)airborne++;
            }
            Check(f.Pose.Yaw<-.8f && airborne>8 && f.Pose.Plant>.6f,"Swing and replant");
            a.Next(false);
            a.Wait(.35f,false);
            a.Next(true);
            a.Target=new(1580,600);
            var mid=a.Wait(.45f);
            Check(mid.StunAge>.7f && mid.Pose.Flip< -1.6f && a.State.HeartCount==1,"New drag interrupted fall");
            var end=a.Wait(1.15f,stillDown);
            Check(a.State.Recovering&&!a.State.Attached,"Fall ended too soon");
            a.Wait(1.5f,stillDown);
            Check(a.State.Attached==stillDown && a.State.HeartCount==(stillDown?2:1),"Held new drag handoff");
            a.CancelTest();
        }
        var hidden=new Scene(48,16);
        hidden.Grip();hidden.Pull(1800,.18f,Vector2.UnitX);
        hidden.Next(false);hidden.Wait(.55f,false);
        var off=hidden.Next(false,false);var resumed=hidden.Next(false);
        Check(off.HeartAge<0&&resumed.StunAge<0&&resumed.Stretch==1&&!hidden.State.Recovering,"Hidden effects leaked");
        log.AppendLine("Reversal and airborne grip pixels 92/92. Movement during tumble leaves it intact. New drag held at end: catch after pursuit. Released beforehand: no bite. Pause and special region clear pending effects.");
    }

    static void CancelTest(this Scene a)
    {
        a.State.Cancel(true);
        var f=a.Next();
        Check(f.StunAge<0&&f.GripAge<0&&f.HeartAge<0&&f.Stretch==1&&!a.State.Attached,"Pause retained effects");
    }

    static void Edges(StringBuilder log,Renderer r,string folder)
    {
        int trials=0;
        float max=0;
        var edgeLog=new StringBuilder("h,w,x,y,release,impact,flight,down,rise\n");
        foreach(var (h,w) in new[]{(48,16),(90,30),(48,64),(180,16)})
        foreach(int x in new[]{0,960,1919})
        foreach(int y in new[]{0,540,1079})
        {
            if(x==960&&y==540) continue;
            var a=new Scene(h,w);
            a.Grip();
            Vector2 from=a.Target,dest=new(x,y);
            for(int i=1;i<=24;i++){a.Target=Vector2.Lerp(from,dest,i/24f);a.Next();}
            var held=a.Wait(.4f);
            Check(held.Stretch>3,"Edge fling not long enough");
            var release=a.Next(false);
            string line=$"{h},{w},{x},{y},{Overflow(r.Doro(release),release.Doro)}";
            for(int i=1;i<=200;i++)
            {
                var f=a.Next(false);
                if(i is 10 or 28 or 76 or 191)
                {
                    float outside=Overflow(r.Doro(f),f.Doro);
                    line+=$",{outside}";
                    max=Math.Max(max,outside);
                }
            }
            edgeLog.AppendLine(line);
            trials++;
        }
        File.WriteAllText(Path.Combine(folder,"edges.csv"),edgeLog.ToString());
        Check(max<1,$"Tumble clipped beyond screen {max}");
        log.AppendLine($"Flight, landed and getting up at 4 edges + 4 corners, {trials} combinations. Maximum cropped pixels at those stages {max}.");
    }

    static void TestOverlay(StringBuilder log,Renderer r)
    {
        var f=new Frame(default,new(968,491),default,48,64,Stretch:5.6f,GripAge:.5f);
        var plain=f with {Stretch=1,GripAge=-1};
        int ordinary=r.Orange(plain).Width;
        int firstGrip=r.Orange(plain with {GripAge=0}).Width;
        Check(firstGrip>ordinary && r.Orange(plain).Width==ordinary,"Stale extended surface on release");
        Check(Desktop.LayeredOrange(f,false)&&Desktop.LayeredOrange(f,true),"Long fruit used cursor bitmap");
        Check(!Desktop.LayeredOrange(new(default,default,default),false),"Idle should use normal cursor");
        using var mask=DesktopCursor.Blank();
        Check(mask.Width==3 && mask.GetPixel(1,1).A<=1,"Double fruit");
        int minWidth=1000;
        for(int i=0;i<12;i++)
        {
            var img=r.Orange(f with {Axis=i*MathF.PI/6});
            Check(img.Width%2==1 && img.Height%2==1,"Off-center overlay");
            Check(Overflow(img,new(img.Width/2,img.Height/2))==0,"Off canvas");
            int y=img.Height/2;
            if(i==0)
            {
                int count=0;
                for(int x=0;x<img.Width;x++) if(img.GetPixel(x,y).A>0) count++;
                minWidth=count;
                Check(count>=357,"Large fruit clipped");
            }
            var dib=DesktopCursor.Surface(img,true);
            Check(dib!=0,"Failed transparent layer upload");
            DesktopCursor.DeleteObject(dib);
        }
        log.AppendLine($"Desktop composition path, 12 directions at 64px x5.6, horizontal ink={minWidth}px. Full-size DIB allocated. Original click center is the odd layer midpoint. No live pointer change.");
    }

    static unsafe Rectangle Ink(Bitmap image,Vector2 at)
    {
        int w=image.Width,h=image.Height,left=w,right=0,top=h,bottom=0;
        var data=image.LockBits(new(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        try
        {
            for(int y=0;y<h;y++) for(int x=0;x<w;x++)
            {
                if(*((byte*)data.Scan0+y*data.Stride+4*x+3)<8) continue;
                left=Math.Min(left,x); top=Math.Min(top,y);
                right=Math.Max(right,x); bottom=Math.Max(bottom,y);
            }
        }
        finally {image.UnlockBits(data);}
        return new(left+(int)MathF.Round(at.X)-w/2,top+(int)MathF.Round(at.Y)-h/2,right-left+1,bottom-top+1);
    }

    static void DrawCases(Renderer r,PetCanvas canvas,string folder)
    {
        using var board=new Bitmap(1720,1514);
        using var g=Graphics.FromImage(board);
        g.Clear(Color.FromArgb(255,248,242));
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var title=new Font("Microsoft YaHei UI",27,FontStyle.Bold,GraphicsUnit.Pixel);
        using var font=new Font("Microsoft YaHei UI",18,FontStyle.Bold,GraphicsUnit.Pixel);
        using var ink=new SolidBrush(Color.FromArgb(91,43,55));
        using var accent=new SolidBrush(Color.FromArgb(178,64,89));
        using var line=new Pen(Color.FromArgb(234,209,206));
        g.DrawString("咬住、拉长与回弹",title,ink,34,22);
        void Cell(int index,string caption,Frame f)
        {
            int x=index%4*430, y=index/4*360+66;
            var pet=canvas.Render(r,f);
            var fruit=r.Orange(f);
            var inkBounds=Rectangle.Union(Ink(pet,f.Doro),Ink(fruit,f.Orange));
            var origin=new Vector2(x+215,y+196)-new Vector2(inkBounds.Left+inkBounds.Width/2,inkBounds.Top+inkBounds.Height/2);
            Check(inkBounds.Width<405 && inkBounds.Height<311,$"Layout overflow in {caption}");
            g.DrawString(caption,font,index%4==0?accent:ink,x+26,y+15);
            Renderer.PaintAt(g,pet,f.Doro+origin);
            Renderer.PaintAt(g,fruit,f.Orange+origin);
            g.DrawLine(line,x+24,y+359,x+406,y+359);
        }
        var click=new Scene(120,40);
        click.Next(false); click.Wait(.13f); click.Next(false);
        Cell(0,"咬中冒心",click.Wait(.22f,false));
        var s=new Scene(96,32);s.Grip();
        Cell(1,"慢拖",s.Pull(120,.24f,Vector2.UnitX));
        Cell(2,"快拖",s.Pull(1860,.24f,Vector2.UnitX));
        Cell(3,"按住不松",s.Wait(.42f));
        Cell(4,"反向腾空",s.Pull(1800,.12f,-Vector2.UnitX));
        Cell(5,"重新撑住",s.Pull(1800,.27f,-Vector2.UnitX));
        Cell(6,"拉住蓄力",s.Wait(.22f));
        s.Next(false);
        Cell(7,"松手收缩",s.Wait(.052f,false));
        Cell(8,"挤扁碰撞",s.Wait(.028f,false));
        Cell(9,"弹回翻身",s.Wait(.145f,false));
        Cell(10,"倒地眩晕",s.Wait(.345f,false));
        Cell(11,"四脚扑腾",s.Wait(.45f,false));
        Cell(12,"站起来",s.Wait(.575f,false));
        Cell(13,"甩头",s.Wait(.25f,false));
        Cell(14,"恢复追赶",s.Wait(.25f,false));
        Cell(15,"停稳",s.Wait(.35f,false));
        board.Save(Path.Combine(folder,"actions.png"),ImageFormat.Png);
    }
}
