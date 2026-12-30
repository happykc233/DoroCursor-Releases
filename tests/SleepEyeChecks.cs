using System.Text;
namespace DoroCursor;

internal static partial class SleepTests
{
    // The two original irises sit at different heights. Judge the new pair
    // against one cheek plane in head space, independent of either old iris.
    // Positive x points outwards. Every column must contain just one inner
    // tip or two distinct strokes, with no third brow or exposed pupil.
    static bool FoldedEye(Face face,int side)
    {
        bool Dark(float x,float y,int source=0xede7eb)
        {
            float px=side*((side<0?.123f:.137f)+.061f*x);
            float py=.515f-.0075f*x+.061f*y;
            float light=1;
            int painted=face.Paint(new(px,py,.45f),source,ref light);
            return ((painted>>8)&255)<95;
        }
        bool Column(float x,float offset)
        {
            int bands=0,start=0;
            bool previous=false;
            for(int i=-40;i<=40;i++)
            {
                bool dark=Dark(x,i*.025f);
                if(!previous && dark)start=i;
                if(previous && !dark)
                {
                    float center=(start+i-1)*.0125f;
                    float expected=bands==0?-offset:offset;
                    if(Math.Abs(center-expected)>.052f)return false;
                    bands++;
                }
                previous=dark;
            }
            return !previous && bands==(offset==0?1:2);
        }
        return Column(-.56f,0) && Column(0,.28f) && Column(.55f,.51f) &&
            !Dark(0,0,0x492055) && !Dark(.55f,0,0x492055);
    }

    static void CheckEyes(string folder,StringBuilder log)
    {
        using var csv=new StreamWriter(Path.Combine(folder,"eyes.csv"));
        csv.WriteLine("route,action,tap,frames,fullFolds,failed");
        int failures=0,frames=0;
        void Sample(string route,Route sim,SleepAct act,double time,int ticks,float dx=0,int tap=0)
        {
            int full=0,bad=0;
            for(int i=0;i<ticks;i++)
            {
                var f=sim.At(time+i/120d,dx);
                var s=f.Pose.Sleep;
                var m=new SleepMotion(f.Pose);
                var face=new Face(f);
                bool left=FoldedEye(face,-1),right=FoldedEye(face,1);
                bool grumpy=act==SleepAct.Grumpy,tapped=tap is 3 or 4;
                bool folded=grumpy && s.T<=.88f || tapped && s.Reaction is >=.075f and <=.818f;
                bool ok=s.Act==act && s.Tap==tap;
                if(folded)
                {
                    full++;
                    ok&=left && right;
                }
                if(grumpy || tapped)
                {
                    ok&=m.LidL==m.LidR;
                    if(tapped || s.T<=.93f)ok&=m.LidL==1;
                }
                else ok&=!left && !right;
                if(!ok)bad++;
            }
            csv.WriteLine($"{route},{act},{tap},{ticks},{full},{bad}");
            frames+=ticks;
            failures+=bad;
        }

        var clicks=Sleeping();
        for(int i=0;i<5;i++)
        {
            double time=91+i*.70;
            Tap(clicks,time);
            if(i<4)Sample("click",clicks,SleepAct.Asleep,time,72,tap:i+1);
            else Sample("fifth",clicks,SleepAct.Grumpy,time,432);
        }
        foreach(var (speed,act) in new[]{(65,SleepAct.Rub),(320,SleepAct.Grumpy),(1700,SleepAct.Startle)})
        {
            var move=Sleeping();
            move.At(91);
            int tick=0;
            float dx;
            do
            {
                dx=speed*++tick/120f;
                move.At(91+tick/120d,dx);
            }while(dx<=30);
            Sample($"move-{speed}",move,act,91+tick/120d,(int)Math.Ceiling(120*SleepCycle.Duration(act)),dx);
        }
        log.AppendLine($"Eyes: {frames} frames at 120Hz across taps and three wake speeds. Failures {failures}. See eyes.csv.");
        Expect(failures==0,$"Unexpected wake eyes in {failures} frames. See eyes.csv.");
    }
}
