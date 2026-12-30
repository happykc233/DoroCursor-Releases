using System.Drawing.Imaging;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace DoroCursor;

internal static class FlightTests
{
    static readonly Rectangle Bounds=new(0,0,1920,1080);
    static void Check(bool ok,string why)
    {
        if(!ok)throw new InvalidDataException(why);
    }

    sealed class Scene(int h,int w,int hz,int spin)
    {
        public Interaction Sim{get;}=new();
        public Vector2 P=new(585,680);
        public int Index;
        public Frame Next(bool left=true)
        {
            var f=Sim.Step(new(P,Bounds,Index++/(double)hz,left),h,w);
            Check(f.Orange==P,"Flight moved the cursor");
            return f;
        }
        public Frame Whirl(List<Frame>? views=null)
        {
            Next(false);
            Next();
            P.X+=6;
            for(int i=0;i<hz*.5;i++)Next();
            Check(Sim.Attached,"No grip before rotation");
            for(int i=0;i<hz*.2;i++) {P.X+=1800f/hz; Next();}
            var pivot=P-new Vector2(0,128);
            Frame f=default;
            for(int i=1;i<=hz*2;i++)
            {
                float a=-spin*i*10f/hz;
                P=pivot+new Vector2(MathF.Round(128*MathF.Sin(a)),MathF.Round(128*MathF.Cos(a)));
                f=Next();
                Check(Sim.Attached,"Lost grip during spin");
                var axis=new Vector2(MathF.Cos(f.Axis),MathF.Sin(f.Axis));
                var lip=Bite.Lips(f);
                Check(Vector2.Distance(lip,P-axis*(w*(.5f*f.Stretch-.088f)+PendulumRig.Hotspot(f.Stretch,w)))<.002f,"Mouth drift");
                if(i<hz*.78)continue;
                if(views!=null && i%5==0 && views.Count<12)views.Add(f);
                Vector2 d=f.Doro-f.Orange;
                if(d.X<0 && MathF.Abs(d.Y)<.19f*MathF.Abs(d.X) && (views==null || views.Count==12))return f;
            }
            throw new InvalidDataException($"Did not find a sideways spinning pose {h}/{w} hz={hz}, sign={spin}");
        }
    }

    public static int Run(string folder)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Directory.CreateDirectory(folder);
        var rows=new StringBuilder("height,width,hz,sign,length,turn,dx,dy,compression,hopPx,recovered\n");
        int checkedCount=0;
        foreach(int hz in new[]{30,60,120,240})
        foreach(var (h,w) in new[]{(48,16),(90,30),(48,64),(180,16)})
        foreach(int sign in new[]{-1,1})
        {
            var scene=new Scene(h,w,hz,sign);
            Frame held=scene.Whirl();
            Check(held.Stretch>3 && held.Pose.Plant<.1f && held.Pose.AirTurn*sign>.18f &&
                held.Pose.FoldPaws && held.Pose.Heave>.08f,"Feet still planted in fast circle");
            var up=scene.Next(false);
            Check(scene.Sim.ReleaseLevel==3 && Vector2.Distance(up.Doro,held.Doro)<.002f,"Jump at release");
            float squash=0,hop=0;
            Vector2 impact=default,land=default;
            Frame f=default;
            bool hit=false;
            for(int i=1;i<=hz*2+1;i++)
            {
                if(i>hz*.15)scene.P=new(1172,729);
                f=scene.Next(false);
                float t=i/(float)hz;
                if(t>=.43 && !hit){impact=f.Doro;hit=true;}
                if(hit&&t<.8f)hop=Math.Max(hop,impact.Y-f.Doro.Y);
                if(t>.79f&&t<.85f)land=f.Doro;
                squash=Math.Max(squash,f.Pose.LandSquash);
                if(t>.54f && t<1.35f)
                    Check(f.Pose.Flip< -1.8f && f.Pose.FoldPaws,"Incomplete roll");
            }
            var d=land-held.Doro;
            var label=$"{h}/{w} hz={hz}, sign={sign} d={d} hop={hop} squash={squash}";
            Check(d.X<0 && d.Y*sign<0,"Wrong release direction "+label);
            Check(squash is >.09f and <.19f && hop>h*.07f,"Missing bounce "+label);
            Check(!scene.Sim.Recovering&&f.StunAge<0&&f.Pose.LandSquash==0,"Stuck after fall");
            rows.AppendLine($"{h},{w},{hz},{sign},{held.Stretch:F3},{held.Pose.AirTurn:F3},{d.X:F3},{d.Y:F3},{squash:F4},{hop:F3},true");
            checkedCount++;
        }
        File.WriteAllText(Path.Combine(folder,"flight.csv"),rows.ToString());
        var frames=new List<Frame>();
        var sample=new Scene(150,48,120,1);
        sample.Whirl(frames);
        Sheet(folder,"spin.png",frames,Enumerable.Range(1,12).Select(i=>$"旋转 · {i:00}").ToArray());
        int[] keyframes=[0,10,20,33,45,52,57,67,75,86,99,133,175,192,225,239];
        string[] labels=["松手","回弹","离地","翻身","即将落地","触地","压扁","弹起","弹跳最高点","再次着地","扑腾","眩晕","准备起身","翻回来","甩头","站好"];
        frames.Clear();
        for(int i=0;i<=239;i++)
        {
            var f=sample.Next(false);
            if(keyframes.Contains(i))frames.Add(f);
        }
        Sheet(folder,"landing.png",frames,labels);
        File.WriteAllText(Path.Combine(folder,"flight.txt"),
            $"{checkedCount} clockwise/counterclockwise spins at 30/60/120/240 Hz. Integer cursor. Grip, signed release direction, squash, bounce and recovery passed.\n"+
            "Held pointer and new pointer after release respected. No desktop interaction.\n");
        return 0;
    }

    static void Sheet(string folder,string name,List<Frame> frames,string[] labels)
    {
        using var r=new Renderer();
        using var canvas=new PetCanvas();
        using var bitmap=new Bitmap(4*365,frames.Count/4*336);
        using var g=Graphics.FromImage(bitmap);
        using var font=new Font("Microsoft YaHei UI",17,FontStyle.Bold,GraphicsUnit.Pixel);
        using var ink=new SolidBrush(Color.FromArgb(86,41,65));
        g.Clear(Color.FromArgb(255,249,246));
        for(int i=0;i<frames.Count;i++)
        {
            var f=frames[i];
            int x=i%4*365,y=i/4*336;
            var memo=f.ReleaseAge<0 ? labels[i] : $"{labels[i]}  {f.ReleaseAge:F2} 秒";
            var size=g.MeasureString(memo,font);
            var at=new Vector2(x+182,y+165);
            if(f.ReleaseAge is >.52f and <.72f)at.Y-=Flight.Hop(f.ReleaseAge,f.DoroHeight,f.ReleaseForce);
            Renderer.PaintAt(g,canvas.Render(r,f),at);
            g.DrawString(memo,font,ink,x+(365-size.Width)*.5f,y+300);
        }
        bitmap.Save(Path.Combine(folder,name),ImageFormat.Png);
    }
}
