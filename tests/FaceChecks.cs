using System.Diagnostics;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
namespace DoroCursor;

internal static partial class FaceTests
{
    static int[] Pixels(Bitmap b)
    {
        var image=b.LockBits(new(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        var result=new int[b.Width*b.Height];
        try { Marshal.Copy(image.Scan0,result,0,result.Length); }
        finally {b.UnlockBits(image);}
        return result;
    }
    static int Different(int[] a,int[] b)
    {
        Check(a.Length==b.Length,"Canvas size changed");
        int count=0;
        for(int i=0;i<a.Length;i++) if(a[i]!=b[i]) count++;
        return count;
    }
    static void Verify(Renderer r,string folder)
    {
        var report=new StringBuilder();
        var trail=new StringBuilder("height,phase,index,heartAge,gripAge,force,stretch,releaseAge,stunAge,active,hits,grips\n");
        foreach(int height in new[]{48,90,180})
        {
            var still=Portrait(0,height);
            var basePixels=Pixels(r.Doro(still));
            var smile=Pixels(r.Doro(Portrait(1,height)));
            Check(Different(smile,basePixels)>7,"Smile unreadable");
            Check(Different(smile,Pixels(r.Doro(still with {HeartAge=.40f})))==0,"Happy hold under .40s");
            var phases=new List<int>();
            for(int k=0;k<=29;k++)
            {
                var f=still with {HeartAge=.40f+k*.005f};
                int diff=Different(smile,Pixels(r.Doro(f)));
                phases.Add(diff);
                Check(Bite.Lips(f)==Bite.Lips(still),"Smile affected lip anchor");
            }
            Check(phases.Distinct().Count()>=7,"Too few eyelid phases");
            Check(Different(basePixels,Pixels(r.Doro(still with {HeartAge=.55f})))==0,"Incomplete smile recovery");
            Check(Different(basePixels,Pixels(r.Doro(Portrait(11,height))))==0,"Tumble recovery mismatch");
            Check(Different(Pixels(r.Doro(Portrait(9,height))),Pixels(r.Doro(still with {StunAge=1.07f})))>5,"Static spiral");
            int[] pull=Pixels(r.Doro(Portrait(4,height)));
            int[] medium=Pixels(r.Doro(Portrait(5,height))),maximum=Pixels(r.Doro(Portrait(7,height)));
            Check(Different(pull,medium)>7 && Different(medium,maximum)>7,"Pull stages indistinguishable");
            for(int i=0;i<12;i++)
            {
                var test=Portrait(i,height);
                Check(Different(Pixels(r.Orange(still with {Stretch=test.Stretch,GripAge=test.GripAge})),Pixels(r.Orange(test)))==0,"Fruit changed");
            }
            Check(Different(basePixels,Pixels(r.Doro(still)))==0,"Stale pose cache");
            var back=still with {Pose=new Pose(Yaw:MathF.PI)};
            Check(Different(Pixels(r.Doro(back)),Pixels(r.Doro(back with {HeartAge=.14f})))==0,"Smile visible from back");
            Check(Different(Pixels(r.Doro(back)),Pixels(r.Doro(back with {StunAge=.66f})))==0,"Spiral visible from back");
            report.AppendLine($"h={height}: smile changes {Different(smile,basePixels)} pixels, 400ms still closed; 145ms opening {phases.Distinct().Count()} distinct difference counts, clear pixels after 545ms. Back, fruit, cache and three efforts passed.");
            Gestures(height,trail,report);
        }
        AuditMesh(report,folder);
        AuditTransitions(r,report);
        AuditSkin(r,report,folder);
        foreach(int h in new[]{48,90,180})
        {
            for(int mode=0;mode<4;mode++)
            {
                int step=new[]{0,1,7,9}[mode];
                double elapsed=0;
                for(int k=-4;k<32;k++)
                {
                    Frame f=Portrait(step,h);
                    f=f with {Pose=f.Pose with {Yaw=(k-16)/25f}};
                    long start=Stopwatch.GetTimestamp();
                    r.Doro(f);
                    if(k>=0) elapsed+=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                }
                report.AppendLine($"h={h} {new[]{"neutral","joy","pull","stun"}[mode]} 32 varying yaw frames: {elapsed/32:F3}ms mean.");
            }
        }
        File.WriteAllText(Path.Combine(folder,"face-checks.txt"),report.ToString());
        File.WriteAllText(Path.Combine(folder,"gesture.csv"),trail.ToString());
    }

    static void Gestures(int h,StringBuilder trail,StringBuilder report)
    {
        int w=h==48?16:h==90?30:64;
        var state=new Interaction();
        var area=new Rectangle(0,0,1920,1080);
        Vector2 p=new(930,390);
        int index=0;
        Frame Step(string label,bool left=false,bool right=false,bool visible=true)
        {
            var f=state.Step(new(p,area,index/120d,left,right,visible),h,w,h==48?.5f:1,h==48?.46f:.7f);
            trail.AppendLine($"{h},{label},{index++},{f.HeartAge:F5},{f.GripAge:F5},{f.ReleaseForce:F4},{f.Stretch:F3},{f.ReleaseAge:F5},{f.StunAge:F5},{new Face(f).Active},{state.Click.Hits},{state.GripCount}");
            Check(f.Orange==p,"Hotspot moved");
            return f;
        }
        Check(!new Face(Step("idle")).Active && !new Face(Step("right",false,true)).Active,"Unexpected expression");
        for(int i=0;i<18;i++) Check(!new Face(Step("down",true)).Active,"Smile before release");
        for(int i=0;i<84;i++)
        {
            var f=Step("click");
            Check(new Face(f).Active==(f.HeartAge is >=0 and <.545f),"Click timing");
        }
        Check(state.Click.Hits==1,"Expected click");
        for(int i=0;i<8;i++) { Step("rapid",true);Step("rapid",true);Step("rapid");Step("rapid");Step("rapid"); }
        for(int i=0;i<100;i++) Step("clear");
        Check(state.Click.Hits==9 && state.HeartCount==9 && !new Face(Step("clear")).Active,"Rapid click or cache");
        p.X+=790;
        Step("miss",true);
        for(int i=0;i<10;i++) Check(!new Face(Step("miss")).Active,"Miss expression");
        Check(state.Click.Misses==1,"Missing air bite");
        p.X=550;Step("early",true);p.X-=20;
        Step("early",true);Step("early");
        for(int i=0;i<260;i++) Check(!new Face(Step("early")).Active,"Early release triggered expression");
        foreach(var (v,level) in new[]{(120,1),(540,2),(1700,3)})
        {
            p=new(930,390);
            for(int i=0;i<200;i++) Step("wait");
            Step("catch",true);
            p.Y+=Interaction.DragThreshold.Height;
            bool first=true;
            for(int i=0;i<36;i++)
            {
                Frame f=Step("catch",true);
                if(!state.Attached) Check(!new Face(f).Active,"Early drag smile");
                else if(first)
                {
                    Check(f.HeartAge==0 && new Face(f).Active,"No smile at grip");
                    first=false;
                }
            }
            Frame held=default;
            for(int i=0;i<30;i++)
            {
                p.Y+=v/120f;
                held=Step("pull",true);
            }
            Check(new Face(held).Active && (level<3 || new Face(held).Puff>.96f),"Missing timely strain");
            for(int i=0;i<310;i++)
            {
                var f=Step("recover");
                if(i==0) Check(state.ReleaseLevel==level,"Incorrect release level");
                if(level<3)Check(f.StunAge<0,"Unexpected dizzy eyes");
                if(i is >15 and <220) Check(new Face(f).Active==(level==3),"Unexpected tumble expression");
                if(i>245)Check(!new Face(f).Active,"No eye reset after shake");
            }
        }
        Step("reset",true); Step("reset");
        for(int i=0;i<20;i++) Step("reset");
        Check(!new Face(Step("hidden",false,false,false)).Active && !new Face(Step("return")).Active,"Hidden effects leaked");
        Step("pause",true);Step("pause");
        state.Cancel();
        for(int i=0;i<70;i++) Check(!new Face(Step("pause")).Active,"Pause retained blink");
        report.AppendLine($"h={h} 120Hz {index} updates. One click + eight rapid; 0 false smiles on air, early drag, right. Light/medium/heavy, pause, special and restoration passed.");
    }

    static void AuditTransitions(Renderer r,StringBuilder report)
    {
        // Regression for the sliver of the old lash just outside the right
        // corner of the mouth. Compare the actual shader with and without
        // the old dark texel while turning through 360 degrees.
        int probes=0;
        foreach(int i in new[]{1,5,7,9})
        for(int k=0;k<72;k++)
        {
            var f=Portrait(i);
            f=f with {Pose=f.Pose with {Yaw=k*MathF.Tau/72}};
            if(i==1)f=f with {HeartAge=.4f*k/71};
            if(i==9)f=f with {StunAge=.43f+k/75f};
            var face=new Face(f);
            for(int j=0;j<=8;j++)
            {
                Vector3 p=new(.08373f+j*.000232f,.45489f-j*.000291f,.478f);
                float m=1,n=1;
                int dark=face.Paint(p,0x120405,ref m);
                int clear=face.Paint(p,0xede7eb,ref n);
                Check(dark==clear && m==n,"Old inner lash leaked through a closed eye");
                probes++;
            }
        }
        report.AppendLine($"Inner right lash: {probes} samples across 72 headings and four expressions, no original dark line.");
        // In the upper lip's centre every column stays dark from the original
        // W through to the pink tongue, even at a diagnostic 850px body size.
        int columns=0;
        foreach(int i in new[]{5,7})
        {
            var f=Portrait(i,850);
            f=f with {Pose=Stunt.Hold(new Pose(Jaw:.18f),(f.Stretch-1)/4.6f,3,.8f)};
            var image=r.Doro(f);
            var lip=r.Mouth(f)+new Vector2(image.Width/2,image.Height/2);
            for(int x=(int)lip.X-10;x<=(int)lip.X+10;x++)
            {
                bool black=false,pink=false;
                for(int y=(int)lip.Y-26;y<=(int)lip.Y+28;y++)
                {
                    Color c=image.GetPixel(x,y);
                    if(c.R<85 && c.G<55)black=true;
                    if(!black)continue;
                    Check(c.G<200,"Skin gap between tongue and upper lip");
                    if(c.R>215 && c.G>135){pink=true;break;}
                }
                Check(black && pink,"Missing lip or tongue");
                columns++;
            }
        }
        report.AppendLine($"Tongue: {columns} interior columns at 850px, upper lip joins the pink tongue without exposed skin.");
    }

    static void AuditMesh(StringBuilder report,string folder)
    {
        var model=new Mesh("doro");
        Face smile=new(Portrait(1));
        int[] count=[0,0],residual=[0,0];
        var data=new StringBuilder("screenSide,x,y,z,rgb,output\n");
        for(int n=0;n<model.Indices.Length;n+=3)
        {
            var a=model.Vertices[model.Indices[n]];
            if(a.Point.Z<.34f||a.Point.Y<.38f||a.Point.Y>.65f) continue;
            var b=model.Vertices[model.Indices[n+1]];
            var c=model.Vertices[model.Indices[n+2]];
            for(int i=0;i<=8;i++)
            for(int j=0;j<=8-i;j++)
            {
                float u=i/8f,v=j/8f;
                var p=a.Point+u*(b.Point-a.Point)+v*(c.Point-a.Point);
                int side=p.X<0?0:1;
                if(p.Z<.36f || MathF.Abs(p.X) is <.052f or >.211f)continue;
                float x=(Math.Abs(p.X)-(side==0?.123f:.137f))/.061f;
                float y=(p.Y-(side==0?.530f:.503f))/.061f;
                if(MathF.Abs(x)>1.18f || MathF.Abs(y)>1.32f || (p.Y<.463f && p.X<0))continue;
                var uv=a.UV+u*(b.UV-a.UV)+v*(c.UV-a.UV);
                int rgb=model.Sample(uv.X,uv.Y);
                int red=rgb>>16,green=(rgb>>8)&255,blue=rgb&255;
                // Pink hair crosses the eye in front of its outer corner.
                if(green>165 || (p.Y>.56f && red>175 && red-blue>22 && blue-green>16))continue;
                float light=1;
                int painted=smile.Paint(p,rgb,ref light);
                count[side]++;
                if(MathF.Abs(y-(.20f-.59f*x*x-.047f*x))<.40f && MathF.Abs(x)<.99f)continue;
                if(((painted>>8)&255)<125 || (painted>>16)<210)
                {
                    residual[side]++;
                    if(residual[side]<60)data.AppendLine($"{side},{p.X:F5},{p.Y:F5},{p.Z:F5},{rgb:x6},{painted:x6}");
                }
            }
        }
        File.WriteAllText(Path.Combine(folder,"eye-inspection.csv"),data.ToString());
        report.AppendLine($"Original dark eye texel samples left={count[0]}, right={count[1]}. Dark beyond smile arc left={residual[0]} right={residual[1]}.");
        Check(count[0]>100&&count[1]>100&&residual.Sum()==0,"Original lash visible");
    }
}
