using System.Drawing.Imaging;
using System.Globalization;
using System.Numerics;
using System.Text;
namespace DoroCursor;

internal static class OrbitTests
{
    static readonly Rectangle ScreenArea=new(0,0,1920,1080);
    static readonly Vector2 Rest=new(960,540);
    static Vector2 Pixel(Vector2 p)=>new(MathF.Round(p.X),MathF.Round(p.Y));
    static Vector2 Arc(Vector2 center,float radius,float turns,int style)
    {
        float angle=turns*MathF.Tau+.53f;
        if(style==2) radius*=1+.12f*MathF.Sin(3*angle);
        return Pixel(center+new Vector2(radius*MathF.Cos(angle),radius*MathF.Sin(angle)*(style==1?.57f:1)));
    }

    static void Require(bool ok,string reason)
    {
        if(!ok)throw new InvalidDataException(reason);
    }

    static Vector2 Stand(Interaction sim,int h=90,int w=30,float speed=1)
    {
        for(int j=0;j<20;++j)sim.Step(new(Rest,ScreenArea,j*.01,false),h,w,speed);
        return sim.Step(new(Rest,ScreenArea,.2,false),h,w,speed).Doro;
    }

    public static int Run(string folder)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        var log=new StringBuilder();
        var csv=new StringBuilder("height,width,speed,hz,secondsPerLoop,style,sign,radius,latchedTurn,dizzyTurn,stanceDrift,peakStepPx,ok\n");
        int pass=0,count=0;
        foreach(var (h,w,speed) in new[]{(48,16,.5f),(90,30,1f),(160,40,1f),(180,16,1.5f),(48,64,1f)})
        foreach(int hz in new[]{30,60,120})
        foreach(float period in new[]{.56f,.92f,1.6f,2.4f})
        foreach(int shape in new[]{0,1,2})
        foreach(int sign in new[]{1,-1})
        foreach(float scale in new[]{1.2f,1.5f,1.8f})
        {
            var sim=new Interaction();
            var center=Stand(sim,h,w,speed);
            float latch=0,hit=0,error=-1,maxStep=0;
            float radius=MathF.Max(h*scale,1.35f*w);
            Vector2 prev=center,planted=default;
            for(int i=0;i<=period*3.1f*hz;++i)
            {
                float turns=i/(float)hz/period;
                var p=Arc(center,radius,sign*turns,shape);
                Frame f=sim.Step(new(p,ScreenArea,.21+i/(double)hz,false),h,w,speed,.3f);
                Require(f.Orange==p && f.Stretch==1 && f.Opacity==.3f && f.StunAge<0,"Pointer or grip state");
                if(sim.Orbiting && latch==0)
                {
                    // Half a turn of normal pursuit may move the body. Returning to its
                    // original position was the very pull-back this regression guards.
                    latch=turns;
                    planted=prev;
                    var offset=planted-center;
                    if(shape==1)offset.Y/=.57f;
                    float edge=shape==2?radius*(1+.12f*MathF.Sin(3*MathF.Atan2(offset.Y,offset.X))):radius;
                    Require(offset.Length()<=edge+1,"Stopped outside the hand-drawn loop");
                }
                if(latch>0)maxStep=MathF.Max(maxStep,Vector2.Distance(prev,f.Doro));
                prev=f.Doro;
                if(sim.Sitting)
                {
                    hit=turns;
                    error=Vector2.Distance(planted,f.Doro);
                    break;
                }
            }
            bool ok=latch is >=.42f and <=.62f && hit is >=2.96f and <=3.08f &&
                error==0 && maxStep==0 && sim.SitCount==1;
            count++;
            if(ok)pass++;
            csv.AppendLine($"{h},{w},{speed},{hz},{period},{shape},{sign},{radius:F1},{latch:F3},{hit:F3},{error:F2},{maxStep:F2},{ok}");
        }
        File.WriteAllText(Path.Combine(folder,"orbits.csv"),csv.ToString());
        log.AppendLine($"Circle/ellipse/irregular, both directions: {pass}/{count}; anchored at last visible stance.");
        Require(pass==count,$"Orbit detection {pass}/{count}");
        RadiusAndContinuity(log);
        Approach(folder,log);
        FullTurns(log);
        Boundaries(log);
        FalsePositives(log);
        CrossingStrokes(folder,log);
        SwitchDirections(log);
        Poster(folder,log);
        File.WriteAllText(Path.Combine(folder,"orbit.txt"),log.ToString());
        return 0;
    }

    static void RadiusAndContinuity(StringBuilder log)
    {
        int rejected=0,cancelled=0;
        foreach(var (h,w,speed) in new[]{(48,16,.5f),(90,30,1f),(180,16,1.5f)})
        foreach(int hz in new[]{30,60,120})
        foreach(int sign in new[]{-1,1})
        {
            foreach(float scale in new[]{2.2f,3.5f,5f})
            foreach(int style in new[]{0,1,2})
            {
                var sim=new Interaction(2026);
                Vector2 center=Stand(sim,h,w,speed);
                for(int i=0;i<=hz*4;i++)
                {
                    float a=sign*i*MathF.Tau/hz;
                    Vector2 p=Pixel(center+scale*h*new Vector2(MathF.Cos(a),
                        style==2?.15f*MathF.Sin(3.2f*a):MathF.Sin(a)*(style==1?.57f:1)));
                    var f=sim.Step(new(p,ScreenArea,.21+i/(double)hz,false),h,w,speed);
                    Require(f.Orange==p&&!sim.Orbiting&&sim.SitCount==0,"Distant loop or sweep froze pursuit");
                }
                rejected++;
            }
            var motion=new Interaction(2026);
            var origin=Stand(motion,h,w,speed);
            double time=.2;
            Frame Tick(Vector2 p)=>motion.Step(new(p,ScreenArea,time+=1d/hz,false),h,w,speed);
            Frame previous=default;
            for(int i=0;i<=hz;i++)previous=Tick(Arc(origin,1.5f*h,sign*i/(float)hz,0));
            Require(motion.Orbiting,"Nearby orbit failed to start");
            var far=origin+new Vector2(600*sign,220);
            var after=Tick(far);
            Require(!motion.Orbiting&&after.Doro==previous.Doro&&after.Orange==far,"Cancellation moved the body");
            for(int i=0;i<2*hz;i++)
            {
                previous=after;
                after=Tick(far);
                Require(Vector2.Distance(previous.Doro,after.Doro)<=ScreenArea.Width*speed/hz+.01f,"Pursuit jump");
            }
            Require(!motion.Chase.Chasing&&motion.Chase.RestOrange==far&&motion.SitCount==0,"Pursuit did not resume");
            cancelled++;
        }

        // Even a one-pixel step over the limit must cancel before jitter filtering.
        var tracker=new OrbitTracker();
        for(int i=0;i<=60;i++) tracker.Sample(100*new Vector2(MathF.Cos(i*MathF.PI/60),MathF.Sin(i*MathF.PI/60)),
            Vector2.Zero,i/120d,48,16);
        Require(tracker.Active,"Near limit");
        tracker.Sample(new(-101,0),Vector2.Zero,.51,48,16);
        Require(!tracker.Active,"One pixel beyond the limit");
        for(int i=0;i<=90;i++)
            tracker.Sample(70*new Vector2(MathF.Cos(i*MathF.PI/60),MathF.Sin(i*MathF.PI/60)),
                i<20?Vector2.Zero:new(450,0),1+i/120d,48,16);
        Require(!tracker.Active,"Stale body position");
        log.AppendLine($"No planting on {rejected} oversized circles, ellipses and sweeps. {cancelled} immediate cancellations followed by continuous pursuit. Near-limit and stale-anchor checks passed.");
    }

    // Real hand motion usually begins by sliding the fruit away from where
    // it came to rest. Also exercise a full-speed approach before settling.
    static void Approach(string folder,StringBuilder log)
    {
        var data=new StringBuilder("h,w,period,sideways,lead,offset,latch,finish,centerShift,pass\n");
        int ok=0,n=0;
        foreach(var (h,w,speed) in new[]{(48,16,.5f),(90,30,1f),(160,40,1f),(180,16,1.5f)})
        foreach(float period in new[]{.67f,1.25f,2.0f})
        foreach(int travel in new[]{0,1,-1})
        foreach(int lead in new[]{0,7,15})
        foreach(float offset in new[]{0f,.15f,-.21f})
        {
            var sim=new Interaction();
            double t=0;
            Frame Tick(Vector2 p)=>sim.Step(new(Pixel(p),ScreenArea,t+=1d/60,false),h,w,speed);
            Tick(Rest-new Vector2(travel*460,55*travel));
            Frame f=default;
            for(int i=0;i<54;i++)f=Tick(Rest);
            var center=f.Doro;
            float initial=MathF.Atan2(Rest.Y-center.Y,Rest.X-center.X);
            Vector2 At(float turns)
            {
                float a=initial+turns*MathF.Tau;
                float rad=1.71f*h*(1+.10f*MathF.Sin(3*a));
                return center+new Vector2(rad*MathF.Cos(a)+offset*h,.77f*rad*MathF.Sin(a)-offset*h*.62f);
            }
            for(int i=0;i<lead;i++)Tick(Vector2.Lerp(Rest,At(0),(i+1f)/lead));
            float latch=0,finish=0;
            for(int i=0;i<=3.3f*period*60;i++)
            {
                float turns=i/(period*60);
                f=Tick(At(turns));
                if(sim.Orbiting && latch==0) latch=turns;
                if(sim.Sitting){finish=turns;break;}
            }
            bool good=latch is >=.30f and <.76f && finish is >=2.9f and <3.17f;
            data.AppendLine($"{h},{w},{period},{travel},{lead},{offset},{latch:F3},{finish:F3},{Vector2.Distance(f.Doro,center):F1},{good}");
            if(good)ok++;
            n++;
        }
        File.WriteAllText(Path.Combine(folder,"approach.csv"),data.ToString());
        log.AppendLine($"Hand approach, offset wavy ellipses and pursuit before a new loop: {ok}/{n}");
        Require(ok==n,$"Hand approach {ok}/{n}");
    }

    // If the resting orange is already on the circle there is no separate
    // approach frame. Returning exactly to that pixel three times should count.
    static void FullTurns(StringBuilder log)
    {
        int pass=0,count=0;
        foreach(var (h,w,speed) in new[]{(48,16,.5f),(90,30,1f),(160,40,1f),(180,16,1.5f)})
        foreach(int hz in new[]{30,60,120})
        foreach(float period in new[]{.8f,1f,1.5f})
        foreach(int sign in new[]{1,-1})
        {
            var sim=new Interaction();
            var center=Stand(sim,h,w,speed);
            float initial=MathF.Atan2(Rest.Y-center.Y,Rest.X-center.X);
            float radius=Vector2.Distance(Rest,center);
            int samples=(int)MathF.Round(period*hz);
            for(int j=1;j<=3*samples;++j)
            {
                float a=initial+sign*MathF.Tau*j/samples;
                var point=Pixel(center+radius*new Vector2(MathF.Cos(a),MathF.Sin(a)));
                var frame=sim.Step(new(point,ScreenArea,.2+j/(double)hz,false),h,w,speed);
                Require(!sim.Sitting || j>=2.96f*samples,"Early dizziness");
                Require(frame.Orange==point,"Orange left the pointer");
            }
            if(sim.Sitting)pass++;
            count++;
        }
        log.AppendLine($"Three exact revolutions from the resting pixel: {pass}/{count}");
        Require(pass==count,$"Resting circle {pass}/{count}");
    }

    static void Boundaries(StringBuilder log)
    {
        var sim=new Interaction();
        var center=Stand(sim);
        double t=.21;
        Frame Move(float turns,bool left=false,bool right=false,bool visible=true)
        {
            t+=1d/120;
            Vector2 p=Arc(center,147,turns,0);
            var f=sim.Step(new(p,ScreenArea,t,left,right,visible));
            Require(f.Orange==p,"Pointer drifted");
            return f;
        }
        Frame last=default;
        void Start()
        {
            sim=new Interaction();
            t=.21;
            center=Stand(sim);
            for(int j=0;j<=160;j++)last=Move(j/120f);
            Require(sim.Orbiting && last.OrbitTurns is >1.30f and <1.36f,"Setup");
        }

        Start();
        for(int i=0;i<72;i++)last=Move(160/120f);
        Require(sim.Orbiting && last.OrbitTurns>1.3f,"Short pause");
        for(int i=1;i<=235;i++)last=Move((160-i)/120f);
        Require(last.OrbitTurns is >2.92f and <2.99f && !sim.Sitting,"Reversal kept partial turn");
        for(int i=236;i<=241;i++)last=Move((160-i)/120f);
        Require(sim.Sitting && last.OrbitSpin==-1 && sim.SitCount==1,"Reverse direction");
        var seat=last.Doro;
        double end=sim.CoolUntil-3;
        for(int i=0;t<end-.01;i++)
        {
            last=Move(i/80f,i is >12 and <19,i is >23 and <25);
            Require(last.Doro==seat && sim.Sitting && !sim.Attached && last.GripAge<0 && last.StunAge<0,"Seat tracking or grip");
        }
        Require(last.SitAge>2.76f,"Seat duration");
        for(int i=0;t<sim.CoolUntil-.01;i++)
        {
            last=Move(i/67f);
            Require(!sim.Orbiting && sim.SitCount==1 && last.ReleaseAge<0,"Cooldown");
        }
        Require(!sim.Sitting && sim.Click.Hits+sim.Click.Misses==0,"Click buffered while sitting");
        for(int i=0;i<110;i++)last=Move(0);
        center=last.Doro;
        for(int i=0;i<=365;i++)last=Move(i/120f);
        Require(sim.SitCount==2 && sim.Sitting,"Did not re-arm");
        for(int i=0;i<340;i++)last=Move(i/3000f,i>=105);
        for(int i=0;i<180;i++)last=Move(.12f,true);
        Require(sim.Attached && sim.GripCount==1,"A drag still held after standing must pursue then attach");
        Start();
        var old=last.Doro;
        last=Move(160/120f,true);
        Require(!sim.Orbiting && last.Pose.Jaw>0 && last.Doro==old,"Press while circling");
        Move(160/120f);
        Require(sim.Click.Hits+sim.Click.Misses==1,"Click did not pass through");
        Start();
        for(int i=0;i<130;i++)last=Move(160/120f);
        Require(!sim.Orbiting && last.OrbitTurns==0 && !sim.Sitting,"One-second cutoff");
        for(int i=1;i<=216;i++)last=Move((160+i)/120f);
        Require(sim.SitCount==0,"Count survived long stop");
        foreach(bool pause in new[]{false,true})
        foreach(bool seatFirst in new[]{false,true})
        {
            Start();
            if(seatFirst)for(int j=161;j<=365;j++)last=Move(j/120f);
            Require(sim.Sitting==seatFirst,"Interrupt setup");
            if(pause) sim.Cancel();
            else Move(3,false,false,false);
            last=Move(3);
            Require(!sim.Sitting && !sim.Orbiting && last.SitAge<0 && last.OrbitTurns==0,"Stale effect after interrupt");
        }
        log.AppendLine("0.6s short pause, >1s reset, reverse retaining one whole turn, click cancel, no buffered click, held drag recapture, pause and hidden clear, 2.8s sit and 3s cooldown passed.");
    }

    static void FalsePositives(StringBuilder log)
    {
        int checkedFrames=0;
        foreach(int path in Enumerable.Range(0,7))
        {
            var sim=new Interaction();
            Vector2 center=Stand(sim);
            for(int i=0;i<840;i++)
            {
                float angle=i/120f*MathF.Tau;
                Vector2 point=path switch
                {
                    0=>center+new Vector2(230*MathF.Sin(angle),0),
                    1=>center+new Vector2(250*MathF.Sin(angle),38),
                    2=>Rest+new Vector2(29*MathF.Sin(angle),29*MathF.Cos(angle)),
                    3=>center+new Vector2(160*MathF.Sin(angle),160*MathF.Sin(2*angle)),
                    4=>center+new Vector2(270*MathF.Sin(angle),7*MathF.Sin(4*angle)),
                    5=>Arc(center,150,i/96f,0),
                    _=>Arc(center,150,i/96f,0)
                };
                var f=sim.Step(new(Pixel(point),ScreenArea,.21+i/120d,path==5,path==6));
                Require(!sim.Sitting && (path==3||!sim.Orbiting),$"False gesture path {path} at {i}");
                Require(f.Orange==Pixel(point),"False-positive path cursor");
                checkedFrames++;
            }
        }
        log.AppendLine($"Horizontal sweeps, offset swipes, idle micro-circles, figure eight, wobbly line, left drag and right button: no dizziness over {checkedFrames} frames.");
    }

    static void CrossingStrokes(string folder,StringBuilder log)
    {
        var data=new StringBuilder("h,w,hz,phase,sign,shape,aspect,firstSit,correct\n");
        int good=0,total=0,shortPass=0,shortTotal=0;
        foreach(var (h,w,speed) in new[]{(48,16,.5f),(90,30,1f),(160,48,1f),(180,16,1.5f)})
        foreach(float phase in new[]{.24f,1.17f,2.41f,3.75f,5.25f})
        foreach(int sign in new[]{-1,1})
        foreach(int hz in new[]{30,60,120})
        foreach(int shape in new[]{0,1,2})
        foreach(float aspect in new[]{1f,.57f,1.4f})
        {
            var sim=new Interaction();
            int i=0,first=-1;
            Frame Tick(Vector2 p)=>sim.Step(new(Pixel(p),ScreenArea,i++/(double)hz,false),h,w,speed);
            Frame f=default;
            for(int j=0;j<42;j++)f=Tick(new(980,535));
            var center=f.Doro;
            int end=shape==0 ? (int)(hz*2.90) : hz*4+10;
            for(int j=0;j<=end;j++)
            {
                float a=phase+MathF.Tau*sign*j/hz;
                var v=new Vector2(MathF.Cos(a),aspect*MathF.Sin(shape==0?a:a*2));
                if(shape==2)v=new(v.Y,v.X);
                f=Tick(center+1.4f*h*v);
                if(first==-1 && sim.Sitting)first=i-1;
            }
            bool pass=sim.SitCount==0;
            data.AppendLine($"{h},{w},{hz},{phase},{sign},{shape},{aspect},{first},{pass}");
            if(shape==0){shortTotal++;if(pass)shortPass++;}
            else{total++;if(pass)good++;}
        }
        File.WriteAllText(Path.Combine(folder,"crossings.csv"),data.ToString());
        string result=$"No false dizziness across 4 horizontal/vertical figure eights: {good}/{total}. Stopping after 2.9 turns: {shortPass}/{shortTotal}.";
        log.AppendLine(result);
        Require(good==total && shortPass==shortTotal,result);
    }

    static void SwitchDirections(StringBuilder log)
    {
        int good=0,total=0;
        foreach(var (h,w,speed) in new[]{(48,16,.5f),(90,30,1f),(160,48,1f),(180,16,1.5f)})
        foreach(int hz in new[]{30,60,120})
        foreach(int sign in new[]{-1,1})
        foreach(int first in new[]{1,2})
        foreach(int shape in new[]{0,1,2})
        {
            var sim=new Interaction();
            var center=Stand(sim,h,w,speed);
            int hit=-1;
            for(int j=0;j<=3*hz;j++)
            {
                float turns=first-Math.Abs(first-j/(float)hz);
                var p=Arc(center,1.65f*h,sign*turns,shape);
                var f=sim.Step(new(p,ScreenArea,.21+j/(double)hz,false),h,w,speed);
                if(sim.Sitting && hit<0)hit=j;
            }
            if(sim.SitCount==1 && hit>=2.96f*hz)good++;
            total++;
        }
        log.AppendLine($"Reversing direction after one or two full turns around the same center: {good}/{total}.");
        Require(good==total,$"Whole-turn reversals {good}/{total}");
    }

    static void Poster(string folder,StringBuilder log)
    {
        using var r=new Renderer();
        using var pet=new PetCanvas();
        using var board=new Bitmap(1360,996);
        using var g=Graphics.FromImage(board);
        using var font=new Font("Microsoft YaHei UI",19,FontStyle.Bold,GraphicsUnit.Pixel);
        using var ink=new SolidBrush(Color.FromArgb(86,48,66));
        using var panel=new SolidBrush(Color.FromArgb(255,244,237));
        g.Clear(Color.FromArgb(255,252,249));
        var sim=new Interaction();
        var center=Stand(sim,155,42);
        float[] times=[.87f,1.67f,2.55f,3.17f,3.56f,3.94f,4.55f,5.2f,5.52f,5.79f];
        string[] labels=["第一圈","第二圈","腿打结","刹不住","眼睛转圈","坐下","晕乎乎","甩头","眨眼","站好"];
        int n=0;
        for(int i=0;i<=696;i++)
        {
            float s=i/120f;
            var f=sim.Step(new(Arc(center,210,MathF.Min(s,3),0),ScreenArea,.21+s,false),155,42);
            if(n<times.Length && s>=times[n])
            {
                int x=n%5*272,y=n/5*498;
                g.FillRectangle(panel,x+4,y+4,264,490);
                g.DrawString(labels[n],font,ink,x+24,y+26);
                g.DrawString($"{s:F2} s",font,ink,x+177,y+26);
                var image=pet.Render(r,f);
                Renderer.PaintAt(g,image,new(x+136,y+279));
                n++;
            }
        }
        Require(n==10 && sim.SitCount==1,"Timeline");
        board.Save(Path.Combine(folder,"orbit.png"),ImageFormat.Png);
        log.AppendLine("Ten poses rendered from one complete input sequence. Actual pet/effect layer. Cursor omitted from the close-ups.");
        PawViews(folder,r,log);
    }

    static void PawViews(string folder,Renderer r,StringBuilder log)
    {
        using var art=new Bitmap(1660,1100);
        using var g=Graphics.FromImage(art);
        using var font=new Font("Microsoft YaHei UI",19,FontStyle.Bold,GraphicsUnit.Pixel);
        using var ink=new SolidBrush(Color.FromArgb(86,48,66));
        using var panel=new SolidBrush(Color.FromArgb(255,244,237));
        g.Clear(Color.FromArgb(255,252,249));
        string[] labels=["屈膝","坐下","眩晕","起身","站好"];
        float[] phase=[.74f,.91f,1.42f,2.63f,2.8f];
        float[] view=[0,.81f,1.57f];
        for(int row=0;row<3;row++)
        for(int col=0;col<5;col++)
        {
            int x=col*332,y=row*365;
            float age=phase[col];
            var pose=OrbitPose.Sit(view[row]+1.25f,age,1);
            Require(age>=2.8f || pose.FoldPaws,"Use true hip pivots");
            g.FillRectangle(panel,x+3,y+3,326,358);
            g.DrawString(labels[col],font,ink,x+26,y+22);
            g.DrawString($"{age:F2} s",font,ink,x+225,y+22);
            var f=new Frame(new(x+161,y+223),default,pose,211,42,SitAge:age,OrbitSpin:1);
            Renderer.PaintAt(g,r.Doro(f),f.Doro);
        }
        art.Save(Path.Combine(folder,"paws.png"),ImageFormat.Png);
        log.AppendLine("Paws: front, 3/4 and side at knee bend, landing, seated sway, rise and neutral. Effects hidden for mesh inspection.");
    }
}
