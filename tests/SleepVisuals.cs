using System.Diagnostics;
using System.Drawing.Imaging;
using System.Numerics;
using System.Text;

namespace DoroCursor;

internal static partial class SleepTests
{
    static unsafe int Outside(Bitmap image,Vector2 center)
    {
        int x0=(int)MathF.Round(center.X)-image.Width/2, y0=(int)MathF.Round(center.Y)-image.Height/2;
        int widest=0;
        var data=image.LockBits(new(Point.Empty,image.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        try
        {
            for(int y=0;y<image.Height;y++)
            for(int x=0;x<image.Width;x++)
            {
                if(*((byte*)data.Scan0+y*data.Stride+4*x+3)<16) continue;
                int px=x+x0,py=y+y0;
                widest=Math.Max(widest,Math.Max(Math.Max(Screen.Left-px,Screen.Top-py),
                    Math.Max(px-Screen.Right+1,py-Screen.Bottom+1)));
            }
            return widest;
        }
        finally{image.UnlockBits(data);}
    }

    static void CheckEdges(string folder,Renderer renderer,PetCanvas canvas,StringBuilder log)
    {
        using var csv=new StreamWriter(Path.Combine(folder,"sleep-edges.csv"));
        csv.WriteLine("h,w,x,y,action,time,roll,opacity,centerDot,outsidePx");
        int count=0,max=0;
        foreach(int h in new[]{48,90})
        foreach(int x in new[]{0,960,1919})
        foreach(int y in new[]{0,540,1079})
        {
            if(x==960 && y==540)continue;
            var p=new Vector2(x,y);
            var sim=new Interaction(2026);
            foreach(double t in new[]{0,16.8,33.3,48.4,66.4,76,83,90,92.7,96.3,104.65,106,111.96,114,114.01,114.34})
            {
                var target=t<114.01?p:p+new Vector2(x==1919?-80:80,0);
                var f=sim.Step(new(target,Screen,t,false),h,h/3);
                f=f with {CenterDot=count%2==0,DoroOpacity=count%3==0?.45f:1};
                var bitmap=canvas.Render(renderer,Presentation.ForDisplay(f));
                int extra=Outside(bitmap,f.Doro);
                max=Math.Max(max,extra);
                var s=f.Pose.Sleep;
                var fruit=renderer.Orange(f);
                Expect(f.Orange==target && fruit.GetPixel(fruit.Width/2,fruit.Height/2).A>0,"Corner hotspot");
                csv.WriteLine($"{h},{h/3},{x},{y},{s.Act},{s.Time:F3},{s.Roll:F4},{f.DoroOpacity:F2},{f.CenterDot},{extra}");
                count++;
            }
        }
        log.AppendLine($"T11: {count} corner/edge samples, Doro and glyphs on actual transparent layer, max overflow at alpha >=16: {max}px. Orange center opaque at actual target.");
        Expect(max==0,"New sleep pose clipped at edges");
    }

    static void CheckVisuals(string folder,StringBuilder log)
    {
        using var renderer=new Renderer();
        using var canvas=new PetCanvas();
        CheckEdges(folder,renderer,canvas,log);
        using var times=new StreamWriter(Path.Combine(folder,"frames.csv"));
        times.WriteLine("sheet,height,row,column,seconds,action,progress,blink,roll,zzz,dream,tap,reaction,yaw");
        foreach(int h in new[]{48,90})
        {
            var question=new List<Frame>();
            foreach(float yaw in new[]{.34f,1.5f,2.85f})
            {
                var sim=new Interaction(2026,yaw);
                double[] ticks=[.023,.092,.274,.405,.492,.687,.914,.996];
                int part=0;
                for(int tick=0;tick<=30*120;tick++)
                {
                    var f=sim.Step(new(Home,Screen,tick/120d,false),h,h/3);
                    var s=f.Pose.Sleep;
                    if(s.Act!=SleepAct.Question || s.T<ticks[part]) continue;
                    Expect(SleepGlyph.Visible(f)==(part is 4 or 5),"Question glyph timing");
                    question.Add(f);
                    if(++part==ticks.Length) break;
                }
                Expect(part==ticks.Length,"Missing question keyframe");
            }
            Sheet("question",question,8);
            var tired=new List<Frame>();
            foreach(float yaw in new[]{.34f,1.4f})
            foreach(var act in new[]{SleepAct.Yawn,SleepAct.Stretch})
            {
                var sim=new Interaction(2026,yaw);
                double[] moments=act==SleepAct.Yawn?[.122,.22,.34,.485,.73,.993]:[.234,.347,.49,.531,.645,.993];
                int part=0;
                for(int tick=0;tick<=60*120;tick++)
                {
                    var f=sim.Step(new(Home,Screen,tick/120d,false),h,h/3);
                    var s=f.Pose.Sleep;
                    if(s.Act!=act || s.T<moments[part]) continue;
                    tired.Add(f);
                    if(++part==moments.Length)break;
                }
                Expect(part==moments.Length,"Missing tired keyframe");
            }
            Sheet("tired",tired,6);
            var bedtime=new List<Frame>();
            foreach(float yaw in new[]{.34f,1.4f})
            {
                var sim=new Interaction(2026,yaw);
                foreach(double t in new[]{0,60d,63.85,66.42,67.04,69.99,70,73.4,75.3,78,78.4,79.999,80,82.3,83.4,85.3,86.4,89.999,90})
                {
                    var f=sim.Step(new(Home,Screen,t,false),h,h/3);
                    if(t>0)bedtime.Add(f);
                }
            }
            Sheet("bedtime",bedtime,6);
            var asleep=new Interaction(2026,.34f);
            var dozing=new List<Frame>();
            asleep.Step(new(Home,Screen,0,false),h,h/3);
            double? turn=null,dream=null,zzz=null;
            for(int i=0;i<30*120;i++)
            {
                double at=90+i/120d;
                var f=asleep.Step(new(Home,Screen,at,false),h,h/3);
                if(f.Pose.Sleep.Zzz>0)zzz??=at;
                if(f.Pose.Sleep.Dream>0)dream??=at;
                if(f.Pose.Sleep.Roll>0)turn??=at;
            }
            var loop=new Interaction(2026,.34f);
            loop.Step(new(Home,Screen,0,false),h,h/3);
            var moments2=new[]{zzz!.Value+.2,zzz.Value+1,zzz.Value+1.9,zzz.Value+2.9,
                dream!.Value+.5,dream.Value+1.9,turn!.Value+.23,turn.Value+.64,turn.Value+1.12,
                turn.Value+2,turn.Value+5.4,turn.Value+10.1};
            foreach(double at in moments2.Order())
                dozing.Add(loop.Step(new(Home,Screen,at,false),h,h/3));
            Sheet("sleeping",dozing,6);
            var reactions=new List<Frame>();
            foreach(int speed in new[]{65,320,1700})
            {
                var sim=new Interaction(2026,.34f);
                sim.Step(new(Home,Screen,0,false),h,h/3);
                for(int i=0;i<=60;i++)sim.Step(new(Home,Screen,90+i/60d,false),h,h/3);
                var target=Home;
                double now=91;
                Frame f;
                do
                {
                    target.X+=speed/120f;
                    f=sim.Step(new(target,Screen,now+=1d/120,false),h,h/3);
                } while(f.Pose.Sleep.Act==SleepAct.Asleep && now<92);
                var act=f.Pose.Sleep.Act;
                double[] steps=act switch
                {
                    SleepAct.Rub=>[.105,.265,.435,.647,.79,.99],
                    SleepAct.Grumpy=>[.17,.32,.51,.66,.78,.99],
                    SleepAct.Startle=>[.092,.207,.34,.54,.646,.99],
                    _=>throw new InvalidDataException("Wake keyframes")
                };
                foreach(double part in steps)
                    reactions.Add(sim.Step(new(target,Screen,now+part*SleepCycle.Duration(act),false),h,h/3));
            }
            Sheet("wake",reactions,6);
            var teased=new List<Frame>();
            foreach(double start in new[]{92d,106})
            {
                var sim=new Interaction(2026,.34f);
                Frame Tick(double t,bool held=false)=>sim.Step(new(Home,Screen,t,held),h,h/3);
                Tick(0);
                Tick(90);
                for(int i=0;i<5;i++)
                {
                    double release=start+.69*i;
                    Tick(release-.08,true);
                    Tick(release);
                    if(i==0)teased.Add(Tick(release+.11));
                    teased.Add(Tick(release+(i switch{0=>.59,1=>.32,2=>.21,3=>.15,_=>.70})));
                }
            }
            Sheet("taps",teased,6);
            Benchmark("wait",0);
            Benchmark("sleep",90);

            void Sheet(string name,IReadOnlyList<Frame> frames,int columns)
            {
                int side=(int)Math.Ceiling(h*(name=="wake"?3.1:2.52));
                int rows=(frames.Count+columns-1)/columns;
                using var image=new Bitmap(side*columns,side*rows);
                using var g=Graphics.FromImage(image);
                using var pale=new SolidBrush(Color.FromArgb(249,246,239));
                using var dark=new SolidBrush(Color.FromArgb(42,40,51));
                for(int i=0;i<frames.Count;i++)
                {
                    var f=frames[i];
                    var s=f.Pose.Sleep;
                    int row=i/columns,col=i%columns;
                    times.WriteLine($"{name},{h},{row+1},{col+1},{s.Time:F4},{s.Act},{s.T:F5},{s.Blink:F4},{s.Roll:F4},{s.Zzz:F4},{s.Dream:F4},{s.Tap},{s.Reaction:F4},{f.Pose.Yaw:F4}");
                    g.FillRectangle(row%2==0?pale:dark,col*side,row*side,side,side);
                    var origin=new Vector2(col*side+side*.47f,row*side+side*.56f)-f.Doro;
                    void Draw(Bitmap bitmap,Vector2 center)=>g.DrawImageUnscaled(bitmap,
                        (int)MathF.Round(center.X+origin.X)-bitmap.Width/2,
                        (int)MathF.Round(center.Y+origin.Y)-bitmap.Height/2);
                    Draw(canvas.Render(renderer,Presentation.ForDisplay(f)),f.Doro);
                    Draw(renderer.Orange(f),f.Orange);
                }
                image.Save(Path.Combine(folder,$"{name}-{h}.png"),ImageFormat.Png);
            }

            void Benchmark(string stage,double start)
            {
                var sim=new Interaction(2026,.34f);
                const int count=300;
                var samples=new double[count];
                using var process=Process.GetCurrentProcess();
                sim.Step(new(Home,Screen,0,false),h,h/3);
                long peak=0;
                for(int i=-15;i<count;i++)
                {
                    double time=start+(i+15)/60d;
                    var begin=Stopwatch.GetTimestamp();
                    var f=sim.Step(new(Home,Screen,time,false),h,h/3);
                    canvas.Render(renderer,Presentation.ForDisplay(f));
                    renderer.Orange(f);
                    if(i<0) continue;
                    samples[i]=Stopwatch.GetElapsedTime(begin).TotalMilliseconds;
                    if(i%15==0)
                    {
                        process.Refresh();
                        peak=Math.Max(peak,process.WorkingSet64);
                    }
                }
                Array.Sort(samples);
                log.AppendLine($"Replay {stage} {h}/{h/3}, {count} samples at 60 Hz, mean {samples.Average():F3}ms p95 {samples[284]:F3}ms, peak sampled process WS {peak/1048576d:F2} MiB (logic + desktop canvas, no OS presentation).");
            }
        }
    }
}
