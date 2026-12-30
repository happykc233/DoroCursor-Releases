using System.Drawing.Imaging;
using System.Globalization;
using System.Numerics;
using System.Text;
namespace DoroCursor;

// Replay physical pointer samples only. Frames come from the shipped state
// machine and both embedded meshes. No desktop cursor or preferences are used.
internal static class PendulumTests
{
    static void Check(bool ok,string message)
    {
        if(!ok)throw new InvalidDataException(message);
    }

    public static int Run(string folder)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        using var renderer=new Renderer();
        using var canvas=new PetCanvas();
        using var sheet=new Bitmap(1620,1590);
        using var g=Graphics.FromImage(sheet);
        using var font=new Font("Microsoft YaHei UI",21,FontStyle.Bold,GraphicsUnit.Pixel);
        g.Clear(Color.FromArgb(255,247,242));
        var log=new StringBuilder("1920x1080 integer input, 120 Hz, height 140 / width 44. Positive turns clockwise.\n");
        var csv=new StringBuilder("scene,tick,x,y,left,doroX,doroY,attached,stretch,lipErrorPx,omega,lag,impact,coastTurns,speed,pace\n");
        int held=0,frames=0,cell=0;
        float error=0;
        foreach(var path in PendulumRoute.All())
        {
            var sim=new Interaction();
            int reversed=-1,wall=-1,up=-1,idle=-1;
            float coast=0,impact=0,lag=0,peak=0,walk=0;
            Vector2 previous=default,relative=default;
            float low=0,high=0,paused=0;
            for(int i=0;i<path.Samples.Count;i++)
            {
                var (p,down)=path.Samples[i];
                var input=new PointerSample(p,PendulumRoute.Screen,i/(double)PendulumRoute.Rate,down);
                var f=sim.Step(input,140,44,1,.97f) with {CenterDot=true};
                frames++;
                Check(f.Orange==p && !sim.Sitting && !sim.Orbiting,"Hotspot moved or mistaken orbit");
                if(i>=84 && down)Check(sim.Attached,"Lost bite");
                float miss=0;
                if(sim.Attached)
                {
                    held++;
                    Vector2 axis=new(MathF.Cos(f.Axis),MathF.Sin(f.Axis));
                    var lip=p-axis*(44*(.5f*f.Stretch-.088f)+PendulumRig.Hotspot(f.Stretch,44));
                    miss=Vector2.Distance(renderer.Mouth(f),lip);
                    error=Math.Max(error,miss);
                    Check(miss<.002f,"Detached mouth");
                    var d=f.Doro-f.Orange;
                    if(i>path.Stop)
                    {
                        coast+=MathF.Atan2(relative.X*d.Y-relative.Y*d.X,Vector2.Dot(relative,d))/MathF.Tau;
                        low=Math.Min(low,coast);high=Math.Max(high,coast);
                    }
                    relative=d;
                    lag=Math.Max(lag,Math.Abs(sim.LoadYaw));
                    if(sim.Impact>.1f && wall<0)wall=i;
                    impact=Math.Max(impact,sim.Impact);
                    if(path.Turn>=0 && i>=path.Turn && sim.Momentum<-.1f && reversed<0)reversed=i;
                    if(i==path.Resume-1)paused=sim.Momentum;
                    if(path.Resume>=0 && i==path.Stop)Check(paused>1 && sim.Momentum>paused+4,"No resumed drive");
                }
                if(i==path.Up)Check(sim.ReleaseLevel==3 && Vector2.Distance(f.Doro,previous)<.002f,"Jump on release");
                float speed=Vector2.Distance(previous,f.Doro)*120;
                if(path.Up>=0 && i>=path.Up && !sim.Recovering && idle<0)
                {
                    if(up<0)up=i;
                    if(i==up+1)Check(speed is >0 and <40,"Delayed return or abrupt start");
                    peak=Math.Max(peak,speed);
                    walk+=speed/120;
                    Check(sim.Chase.Pace!=Pace.Sprint,"Sprinted after standing");
                    if(!sim.Chase.Chasing)idle=i;
                }
                previous=f.Doro;
                csv.AppendLine($"{path.Id},{i},{p.X},{p.Y},{down},{f.Doro.X:F4},{f.Doro.Y:F4},{sim.Attached},{f.Stretch:F4},{miss:F6},{sim.Momentum:F3},{sim.LoadYaw:F3},{sim.Impact:F3},{coast:F5},{speed:F2},{sim.Chase.Pace}");
                string? caption=(path.Id,i) switch
                {
                    (1,286)=>"小圈加速，身体甩向外圈",
                    (1,463)=>"手停，左键仍按住",
                    (1,510)=>"橘子停在原处，Doro 继续转",
                    (2,320)=>"反向时先刹住",
                    (3,383)=>"左右晃动后继续摆",
                    (5,160)=>"轻碰边缘，保持咬住",
                    (6,369)=>"松手前，白点在叶子端",
                    (6,425)=>"撞翻后触地",
                    (6,654)=>"甩头后小跑回来",
                    _=>null
                };
                if(caption!=null)
                {
                    int x=cell%3*540,y=cell/3*530;
                    var shift=new Vector2(x+270,y+276)-Vector2.Lerp(f.Doro,p,.39f);
                    g.SetClip(new Rectangle(x,y,540,530));
                    if(path.Id==5){shift.X=x+523-1920;g.DrawLine(Pens.IndianRed,x+523,y+43,x+523,y+512);}
                    g.DrawString(caption,font,Brushes.SaddleBrown,x+21,y+13);
                    Renderer.PaintAt(g,canvas.Render(renderer,f),f.Doro+shift);
                    Renderer.PaintAt(g,renderer.Orange(f),p+shift);
                    g.ResetClip();
                    cell++;
                }
            }
            Check(sim.GripCount==1 && lag>.4f,"Missing delayed body or repeated grip");
            switch(path.Id)
            {
                case 1: Check(coast is >.91f and <1.01f && sim.Momentum==0,"Small circle did not coast to rest");break;
                case 2: Check(reversed-path.Turn is >30 and <50 && coast<-.5f,"Abrupt reversal");break;
                case 3: Check(high>.15f && low<-.018f && Math.Abs(coast)<.06f,"Missing pendulum swing");break;
                case 4: Check(coast>.85f,"Failed to accelerate again");break;
                case 5: Check(wall>=0 && impact>.7f,"Missing wall impact");break;
                case 6:
                    Check(up-path.Up==240 && idle-up is >80 and <100 && peak is >465 and <485 && walk is >260 and <264,"Incorrect recovery pace");
                    log.AppendLine($"Stand tick {up}, idle {idle}, {walk:F2}px in {(idle-up)/120f:F4}s, peak {peak:F2}px/s.");
                    break;
            }
            log.AppendLine($"Route {path.Id}: coast {coast:F4} turns, lag {lag*180/MathF.PI:F2}deg, reversal tick {reversed}, wall tick {wall}.");
        }
        Check(held==3260 && cell==9,"Missing test frames");
        log.AppendLine($"{frames} samples, {held} held. Maximum projected contact error {error:F6}px.");
        CheckDots(renderer,log);
        sheet.Save(Path.Combine(folder,"pendulum.png"),ImageFormat.Png);
        File.WriteAllText(Path.Combine(folder,"trajectory.csv"),csv.ToString());
        File.WriteAllText(Path.Combine(folder,"pendulum.txt"),log.ToString());
        return 0;
    }

    static void CheckDots(Renderer renderer,StringBuilder log)
    {
        int count=0;
        float low=1,high=0;
        foreach(int width in new[]{16,44,64})
        foreach(float stretch in new[]{1,3.5f,5.6f})
        for(int i=0;i<12;i++)
        {
            float a=i*MathF.Tau/12;
            var f=new Frame(default,new(800,500),default,48,width,.71f,Stretch:stretch,Axis:a,GripAge:stretch>1?.5f:-1,DoroOpacity:.2f);
            var plain=renderer.Orange(f);
            int half=plain.Width/2;
            Check(plain.GetPixel(half,half).A>50,"Hotspot outside mesh");
            int Radius(int sign)
            {
                int n=0;
                while(n<half && plain.GetPixel(half+(int)MathF.Round(sign*n*MathF.Cos(a)),
                    half+(int)MathF.Round(sign*n*MathF.Sin(a))).A>85)n++;
                return n;
            }
            int positive=Radius(1),negative=Radius(-1);
            if(stretch==1)Check(Math.Abs(positive-negative)<width*.21f,"Round centre offset");
            else
            {
                float ratio=positive/(float)(positive+negative);
                low=Math.Min(low,ratio);high=Math.Max(high,ratio);
                Check(Math.Abs(ratio-.16f)<.033f,"Pointer outside free lobe");
            }
            var dot=renderer.Orange(f with {CenterDot=true});
            Check(dot.GetPixel(half,half).ToArgb()==-1,"White dot missed the pointer");
            count++;
        }
        log.AppendLine($"{count} dot pairs, 12 directions. Projected pointer depth from free tip {low:P2}..{high:P2}.");
    }
}
