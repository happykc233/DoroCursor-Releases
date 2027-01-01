using System.Diagnostics;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.InteropServices;
using static DoroCursor.WindowQA;
namespace DoroCursor;

internal static partial class HandTests
{
    static class MotionPixel
    {
        [DllImport("user32.dll")] static extern bool DrawIconEx(nint dc,int x,int y,nint icon,int w,int h,uint step,nint brush,int flags);

        // Measure the visible pink hair, not the physics anchor or orange finger.
        // Only read the private cursor, never a screen DC. Excluded from timing.
        internal static Vector2 Head(nint handle,Bitmap bitmap)
        {
            Check(DesktopCursor.GetIconInfo(handle,out var info),"Driver private cursor");
            try
            {
                using(var g=Graphics.FromImage(bitmap))
                {
                    g.Clear(Color.Black);
                    var dc=g.GetHdc();
                    try { Check(DrawIconEx(dc,0,0,handle,0,0,0,0,3),"Driver cursor pixels"); }
                    finally {g.ReleaseHdc(dc);}
                }
                return Pink(bitmap)-new Vector2(info.HotX,info.HotY);
            }
            finally
            {
                DesktopCursor.DeleteObject(info.Mask);
                if(info.Color!=0)DesktopCursor.DeleteObject(info.Color);
            }
        }

        internal static unsafe Vector2 Pink(Bitmap image)
        {
            var bits=image.LockBits(new Rectangle(0,0,image.Width,image.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
            try
            {
                int count=0;
                Vector2 sum=default;
                for(int y=0;y<bits.Height;y++)
                {
                    byte* row=(byte*)bits.Scan0+y*bits.Stride;
                    for(int x=0;x<bits.Width;x++,row+=4)
                    {
                        if(row[2]<=row[1]+15 || row[0]<=row[1]+6)continue;
                        sum+=new Vector2(x,y);
                        count++;
                    }
                }
                return count<8?new Vector2(float.NaN):sum/count;
            }
            finally { image.UnlockBits(bits); }
        }
    }

    // Windows selects the new role before our first sample of that shape.
    // Read both private handles then, and again after the shape edge.
    static void PanelEdges(string folder)
    {
        using var log=new StreamWriter(Path.Combine(folder,"panel-edges.csv"));
        log.WriteLine("height,width,tick,role,priorX,priorY,earlyX,earlyY,currentX,currentY,earlyJump,correction,installs");
        using var renderer=new Renderer();
        using var target=new Target();
        using var pet=new DesktopLayer("Edges.Pet");
        using var tip=new DesktopLayer("Edges.Tip");
        using var watch=new OverlayWatch(pet,tip);
        var session=new DesktopSession(new(renderer,target.Cursor,pet,tip,watch),20);
        session.Command(DesktopTray.PanelMode,false);
        using var image=new Bitmap(PanelSprite.Side,PanelSprite.Side,PixelFormat.Format32bppPArgb);
        Vector2 Head(bool hand)=>MotionPixel.Head(target.Slot(hand),image);
        var screen=new Rectangle(0,0,1920,1080);
        bool steady=true;
        foreach(var (h,w) in new[]{(48,16),(90,30),(180,64)})
        {
            session.Stop();
            int start=target.Installs;
            bool last=false;
            for(int i=0;i<=96;i++)
            {
                bool hand=(i/12)%2==1;
                bool edge=hand!=last;
                Vector2 prior=edge?Head(last):default, early=edge?Head(hand):default;
                // Change vertical direction between visits to the same slot.
                double angle=i*Math.Tau/48;
                Point p=new(420+(int)(50*Math.Cos(angle)),460+(int)(140*Math.Sin(angle)));
                session.Sample(Shape(hand?"Hand":"Arrow",p),screen,i/60d,false,false,false,false,new(h,w,100));
                Check(target.Cursor.InPanel && !pet.Visible && !tip.Visible,"Lost panel during shape change");
                if(edge)
                {
                    var current=Head(hand);
                    float jump=Vector2.Distance(prior,early), fix=Vector2.Distance(current,early);
                    int installs=target.Installs-start;
                    log.WriteLine(FormattableString.Invariant($"{h},{w},{i},{session.Current.Kind},{prior.X:F2},{prior.Y:F2},{early.X:F2},{early.Y:F2},{current.X:F2},{current.Y:F2},{jump:F2},{fix:F2},{installs}"));
                    steady&=jump<.01f && fix<.01f && installs==2;
                }
                last=hand;
            }
        }
        session.Stop();
        Check(!target.Armed && !target.Changed,"Failed to restore after role swaps");
        Check(steady,"Stale inactive role or position correction");
        Console.WriteLine("PASS 24 early and late panel role changes at three sizes, stable companion");
    }

    internal static int PanelMotion(string folder)=>InstanceTests.OnPrivateDesktop((_,_)=>
    {
        using var log=new StreamWriter(Path.Combine(folder,"panel-motion.csv"));
        log.WriteLine("policy,tick120,phase,kind,tipX,tipY,bodyX,bodyY,mode,slotInstalls,elapsedUs,headRelX,headRelY,headWorldX,headWorldY,relJump,worldJump,headVisible,stepError");
        using var stats=new StreamWriter(Path.Combine(folder,"panel-stats.csv"));
        stats.WriteLine("policy,phase,ticks,installs,updateTicks,visibleTicks,meanUs,p95Us,peakUs,relOver8px,relPeak,worldPeak,errorOver8px,errorPeak,eventCount");
        foreach(string policy in new[]{"automatic","obstructed","forced"})PanelPath(policy,log,stats);
        PanelEdges(folder);
        PanelPreview(folder);
    });

    static void PanelPath(string policy,StreamWriter log,StreamWriter stats)
    {
        using var renderer=new Renderer();
        using var target=new Target();
        using var pet=new DesktopLayer("Motion.Pet");
        using var tip=new DesktopLayer("Motion.Tip");
        using var panel=new TestPanel(true){StartPosition=FormStartPosition.Manual,FormBorderStyle=FormBorderStyle.None,
            TopMost=true,Bounds=new Rectangle(10,10,620,440),ShowInTaskbar=false};
        var child=new Button { Dock=DockStyle.Fill };
        panel.Controls.Add(child);
        panel.Show(); Application.DoEvents();
        bool backup=policy!="automatic";
        using var watch=new OverlayWatch(pet,tip,policy=="obstructed"?()=>false:null);
        var output=new DesktopOutput(renderer,target.Cursor,pet,tip,watch);
        var session=new DesktopSession(output,20);
        if(policy=="forced")session.Command(DesktopTray.PanelMode,false);
        var screen=new Rectangle(0,0,1920,1080);
        var prefs=new CursorPreferences(48,16,Speed:100);
        const int hz=120;
        Point center=new(320,226);
        using var image=new Bitmap(PanelSprite.Side,PanelSprite.Side,PixelFormat.Format32bppPArgb);
        // Warm up resources and both pointer roles before timing a fresh entry.
        for(int k=0;k<24;k++)session.Sample(Shape(k<12?"Hand":"Arrow",center),screen,k/(double)hz,false,false,false,false,prefs);
        session.Stop();
        Bitmap? surface=null;
        Point origin=default;
        int events=0;
        pet.Presented=(image,at)=>{surface=image;origin=at;events++;};
        Vector2 last=new(float.NaN),priorTip=default,head=new(float.NaN),priorBody=default;
        int tick=0;
        foreach(var (phase,length) in new[]{("before",hz),("sweep",2*hz),("after",hz),("edges",hz)})
        {
            var times=new List<double>();
            int initial=target.Installs,updates=0,visible=0,large=0;
            int misses=0,presented=events;
            float maxRel=0,maxWorld=0,maxError=0;
            for(int i=0;i<length;i++,tick++)
            {
                // A continuous 2-second sweep returns to centre without a reset.
                double a=(i+1)*Math.Tau/hz;
                var p=phase!="sweep"?center:new Point(center.X+(int)Math.Round(228*Math.Sin(a)),
                    center.Y+(int)Math.Round(124*Math.Sin(2*a)));
                bool link=phase=="edges" && i/15%2==0;
                string kind=link?"Hand":"Arrow";
                var sample=Shape(kind,p);
                int old=target.Installs;
                var start=Stopwatch.GetTimestamp();
                session.Sample(sample,screen,1+tick/(double)hz,false,false,false,false,prefs);
                var us=Stopwatch.GetElapsedTime(start).TotalMicroseconds;
                times.Add(us);
                var frame=session.Model;
                var point=new Vector2(p.X,p.Y);
                Check(TestPanel.WindowFromPoint(p)==child.Handle && session.Current.Tip==point && frame.Orange==point,
                    "Panel intercepted the pointer or moved the hotspot");
                int installed=target.Installs-old;
                if(installed!=0)updates++;
                string mode=target.Cursor.InPanel?"native":pet.Visible?"layer":"system";
                if(target.Cursor.InPanel)
                {
                    if(installed!=0 || phase=="edges" && i%15==0)
                        head=MotionPixel.Head(target.Slot(link),image);
                }
                else if(pet.Visible && surface!=null)
                    head=MotionPixel.Pink(surface)+new Vector2(origin.X,origin.Y)-point;
                else head=new Vector2(float.NaN);
                bool seen=float.IsFinite(head.X);
                if(seen)visible++;
                float rel=Vector2.Distance(last,head),world=Vector2.Distance(last+priorTip,head+point);
                // Remove intentional travel of the physics body. The remaining
                // change includes head turns and the panel sprite's packing.
                float error=((head+point)-(last+priorTip)-(frame.Doro-priorBody)).Length();
                if(float.IsFinite(rel))
                {
                    maxRel=Math.Max(maxRel,rel);
                    maxWorld=Math.Max(maxWorld,world);
                    if(rel>8)large++;
                    maxError=Math.Max(maxError,error);
                    if(error>8)misses++;
                }
                log.WriteLine(FormattableString.Invariant($"{policy},{tick},{phase},{kind},{p.X},{p.Y},{frame.Doro.X:F2},{frame.Doro.Y:F2},{mode},{installed},{us:F1},{head.X:F2},{head.Y:F2},{head.X+point.X:F2},{head.Y+point.Y:F2},{rel:F2},{world:F2},{seen},{error:F2}"));
                last=head;
                priorTip=point;
                priorBody=frame.Doro;
            }
            Check(visible==length && target.Cursor.InPanel==backup,"Missing Doro or unexpected panel mode");
            Check(target.Installs-initial==(phase=="before"?2:0),"Reinstalled a role while panel active");
            if(backup)Check(maxRel<.01f,"Companion jumped relative to the tip");
            else if(phase=="sweep")Check(misses==0 && events-presented==length,"Animation fell behind body");
            times.Sort();
            string summary=FormattableString.Invariant($"{policy},{phase},{length},{target.Installs-initial},{updates},{visible},{times.Average():F1},{times[(int)Math.Ceiling(.95*length)-1]:F1},{times[^1]:F1},{large},{maxRel:F2},{maxWorld:F2},{misses},{maxError:F2},{events-presented}");
            stats.WriteLine(summary);
            Console.WriteLine("Panel motion "+summary);
        }
        session.Stop();
        Check(!target.Armed && !target.Changed && !pet.Visible && !tip.Visible,"Panel motion recovery");
    }
}
