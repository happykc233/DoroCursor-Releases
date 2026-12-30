using System.Text;

namespace DoroCursor;

internal static partial class SleepTests
{
    static Route Sleeping(int w=30)
    {
        var r=new Route(2026,w,3*w);
        r.At(0);
        r.At(90);
        return r;
    }

    static void Tap(Route r,double up,float x=0,double duration=.065)
    {
        int before=r.Sim.TapCount;
        r.At(up-duration,x,left:true);
        Expect(r.Sim.TapCount<=before,"Counted a press");
        r.At(up,x);
        Expect(r.Last.Stretch==1 && r.Last.Squash==0 && r.Last.HeartAge<0 && r.Last.GripAge<0 &&
            r.Sim.Click.Hits==0 && r.Sim.Click.Misses==0,"Sleep click changed fruit");
    }

    static void CheckTaps(string folder,StringBuilder log)
    {
        using var csv=new StreamWriter(Path.Combine(folder,"taps.csv"));
        csv.WriteLine("case,release,liveCount,face,action");
        int tests=0;
        foreach(var (times,counts) in new (double[],int[])[]
        {
            ([0,.5,1,2,3],[1,2,3,4,5]),
            ([0,.5,1,2,3.01],[1,2,3,4,4]),
            ([2.7,2.9,3.1,3.3,3.5],[1,2,3,4,5]),
            ([0,.8,1.6,2.4,3.2],[1,2,3,4,4]),
            ([0,.011,.022,.033,.044],[1,2,3,4,5])
        })
        {
            var r=Sleeping();
            var initial=r.Last.Doro;
            tests++;
            for(int i=0;i<5;i++)
            {
                Tap(r,92+times[i],duration:tests==5?.004:.06);
                csv.WriteLine($"{tests},{times[i]:F4},{r.Sim.TapCount},{r.Rest.Tap},{r.Rest.Act}");
                Expect(r.Sim.TapCount==counts[i],"Rolling count "+tests);
                Expect(counts[i]==5 ? (r.Rest.Act==SleepAct.Grumpy && r.Rest.Tap==0) :
                    (r.Rest.Act==SleepAct.Asleep && r.Rest.Tap==counts[i] && r.Rest.Reaction==0),"Expression queue");
            }
            r.At(92+times[4]+1.7);
            Expect(r.Rest.Tap==0,"Expired taps played backwards");
            r.At(92+times[4]+3.8);
            Expect(r.Last.Doro==initial && !r.Sim.Chase.Chasing,"Woke in place with run");
        }
        var invalid=Sleeping();
        invalid.At(91,right:true);
        invalid.At(91.1);
        Tap(invalid,92,duration:.6);
        invalid.At(92.2,left:true);
        invalid.At(92.24,Math.Max(8,Interaction.DragThreshold.Width),left:true);
        invalid.At(92.28);
        invalid.At(92.35,left:true);
        invalid.At(92.37,Math.Max(8,Interaction.DragThreshold.Width));
        invalid.At(92.4,left:true);
        invalid.At(92.46,visible:false);
        invalid.At(92.48);
        invalid.At(92.5,left:true,visible:false);
        invalid.At(92.54);
        invalid.At(92.6,left:true);
        invalid.At(92.62,left:true,visible:false);
        invalid.At(92.64);
        invalid.At(92.7,left:true,visible:false);
        invalid.At(92.72,visible:false);
        invalid.At(92.8);
        Expect(invalid.Sim.TapCount==0 && invalid.Rest.Tap==0,"Counted a drag, right, hold or hidden gesture");
        foreach(double hide in new[]{.4,5})
        {
            var r=Sleeping();
            for(int i=0;i<4;i++)Tap(r,91+i*.2);
            r.At(91.7,400,visible:false);
            r.At(91.7+hide);
            Tap(r,91.85+hide);
            Expect(hide==.4 ? r.Rest.Act==SleepAct.Grumpy : r.Rest.Tap==1,"Real window stopped while hidden");
        }
        var supine=Sleeping();
        for(int i=0;i<5;i++)
        {
            Tap(supine,106+i*.29);
            Expect(supine.Rest.Roll==1 && supine.Rest.Act==(i<4?SleepAct.Asleep:SleepAct.Unroll),"Supine response");
        }
        supine.At(108.36);
        Expect(supine.Rest.Act==SleepAct.Grumpy && supine.Rest.Roll==0,"Supine fifth skipped unroll");
        var interrupted=Sleeping();
        Tap(interrupted,91);
        interrupted.Sim.Cancel(true);
        interrupted.At(94,left:true);
        interrupted.At(94.03);
        Expect(interrupted.Sim.TapCount==0 && interrupted.Sim.Click.Hits==0,"Pause retained tap");

        using var hold=new StreamWriter(Path.Combine(folder,"hold.csv"));
        hold.WriteLine("holdMs,limit200,limit350,limit500,counted");
        foreach(int ms in new[]{80,150,210,280,349,350,351,420,500,680})
        {
            var r=Sleeping();
            Tap(r,92,duration:ms/1000d);
            hold.WriteLine($"{ms},{ms<=200},{ms<=350},{ms<=500},{r.Sim.TapCount>0}");
            Expect((ms<=350)==(r.Sim.TapCount==1),"Tap duration boundary "+ms);
        }
        CheckGestureOrder(log);
        log.AppendLine("T08/T09/T10: 5 rolling-window sequences, 10 press durations, right, drags, hidden releases, 0.4s vs 5s hidden, pause, supine fifth. See taps.csv and hold.csv.");
    }

    static void CheckGestureOrder(StringBuilder log)
    {
        foreach(int w in new[]{16,30})
        foreach(int order in new[]{-1,0,1,2})
        {
            var r=Sleeping(w);
            for(int i=0;i<4;i++)Tap(r,91+i*.25);
            r.At(92,w,left:true);
            if(order==-1)r.At(92.08,w+1,left:true);
            r.At(92.1,order is 1 or 2?w:w+1);
            if(order==2)r.At(92.1,w+1);
            var act=order==1?SleepAct.Grumpy:SleepAct.Rub;
            r.At(92.12,600);
            Expect(r.Rest.Act==act,"Fifth/move order "+order);
            r.At(92.2,600,left:true);
            r.At(92.29,600);
            Expect(r.Rest.Act==act && r.Sim.Click.Hits==0,"Wake click interrupted");
            r.At(93,600,left:true);
            r.At(96.9,600,left:true);
            r.At(97,600);
            Expect(r.Sim.Click.Hits+r.Sim.Click.Misses==0 && r.Sim.GripCount==0,"Deferred wake click");
        }
        foreach(int release in new[]{0,1,2})
        {
            var r=Sleeping();
            r.At(91);
            r.At(91.01,100);
            r.At(91.3,100,left:true);
            r.At(91.6,630,left:true);
            if(release==0)r.At(91.7,630);
            r.At(92.02,630,left:release!=0);
            Expect(!r.Sim.Attached && r.Sim.Chase.Chasing,"Instant wake drag attachment");
            if(release==1)r.At(92.03,630);
            for(int i=0;i<140;i++)r.At(92.05+i/120d,630,left:release==2);
            Expect(r.Sim.Attached==(release==2) && r.Sim.Click.Hits==0 && r.Sim.Click.Misses==0,"Wake drag routing");
        }
        var normal=Sleeping();
        for(int i=0;i<5;i++)Tap(normal,91+.2*i);
        normal.At(96);
        normal.At(96.1,left:true);
        normal.At(96.2);
        Expect(normal.Sim.Click.Hits==1 && normal.Sim.HeartCount==1,"Fresh click after wake");
        log.AppendLine("T09/T11: 2 widths x 4 orders including same sample and identical timestamps. No deferred bite; still-held drag only after contact. A fresh click bites normally.");
    }
}
