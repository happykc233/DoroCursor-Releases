using System.Drawing.Imaging;
using System.Numerics;
using static System.MathF;
using static DoroCursor.HandEngine;

namespace DoroCursor;

internal static class GripTests
{
    const int Cycle=20*TicksPerSecond;
    static readonly InputPoint Still=new(Home-Palm);
    static void Check(bool ok,string message)
    {
        if(!ok)throw new InvalidDataException("05 "+message);
    }

    public static int Run(string folder)
    {
        using var renderer=new Renderer(){ Studio=true };
        using var canvas=new PetCanvas();
        using var report=new StreamWriter(Path.Combine(folder,"grip.txt"));
        void Result(FormattableString line)
        {
            string text=FormattableString.Invariant(line);
            Console.WriteLine(text);
            report.WriteLine(text);
        }
        var engine=new HandEngine();
        Shot catchFrame=default;
        for(int i=0;i<1300;i++)
        {
            var s=engine.Tick(Still);
            Check(Abs(IEEERemainder(s.FingerYaw-Tau*i/Cycle,Tau))<1e-5f,"reset during leap");
            if(s.Cue==Cue.Hold){catchFrame=s;break;}
        }
        Check(catchFrame.Cue==Cue.Hold && catchFrame.FingerYaw>1 && catchFrame.Hanging>.999f,"natural catch");
        Check(Abs(IEEERemainder(catchFrame.FingerYaw-catchFrame.BodyYaw,Tau))<1e-5f,"body angle on catch");
        var bounce=Enumerable.Range(0,100).Select(_=>engine.Tick(Still)).ToArray();
        float stretch=bounce.Max(s=>s.Grip.Stretch),rebound=bounce.Min(s=>s.Grip.Stretch);
        float grip=bounce.Max(s=>s.Grip.Grip);
        Check(stretch>1 && rebound<1 && Array.FindIndex(bounce,s=>s.Grip.Stretch==stretch)<
              Array.FindIndex(bounce,s=>s.Grip.Stretch==rebound) && grip>0 && Abs(bounce[^1].Grip.Stretch-1)<.02f,
              "stretch, tighten and settle");
        Result($"Catch {catchFrame.FingerYaw*180/PI:F3} deg, stretch peak {stretch:F6}, rebound {rebound:F6}, grip peak {grip:F6}, settled {bounce[^1].Grip.Stretch:F6}");
        using var log=new StreamWriter(Path.Combine(folder,"grip.csv"));
        log.WriteLine("tick120,yawDeg,bodyDeg,tipX,tipY,wristX,wristY,anchorErrorPx,stretch,grip,bodyDistanceH");
        var run=new HandEngine();
        run.ForceCatch(Home);
        var cycle=new Shot[Cycle+1];
        float maxAnchor=0,maxDelta=0;
        for(int i=0;i<=Cycle;i++)
        {
            var s=cycle[i]=run.Tick(Still);
            Check(s.Cue==Cue.Hold && s.Hanging==1 && s.Speed<1e-5f && Abs(s.AngleRate)<1e-5f,"stationary hold");
            Check(s.Input.Tip==Still.Tip && s.Model.Orange==Still.Tip,"tip");
            Check(Abs(IEEERemainder(s.FingerYaw-Tau*i/Cycle,Tau))<1e-5f &&
                Abs(IEEERemainder(s.FingerYaw-s.BodyYaw,Tau))<1e-5f,"20 second cycle");
            if(i>0)maxDelta=Max(maxDelta,Abs(IEEERemainder(s.BodyYaw-cycle[i-1].BodyYaw-Tau/Cycle,Tau)));
            float err=Max(Vector2.Distance(s.Wrist,Still.Tip+HandAnchors.Offset(s.FingerYaw,H)),
                Vector2.Distance(s.Model.Doro,s.Wrist+s.Grip.Offset*H));
            maxAnchor=Max(err,maxAnchor);
            log.WriteLine(FormattableString.Invariant($"{i},{s.FingerYaw*180/PI:F5},{s.BodyYaw*180/PI:F5},{s.Input.Tip.X:F4},{s.Input.Tip.Y:F4},{s.Wrist.X:F4},{s.Wrist.Y:F4},{err:F7},{s.Grip.Stretch:F6},{s.Grip.Grip:F6},{s.Grip.Distance:F6}"));
        }
        Check(cycle[0].Wrist.X>Still.Tip.X+15 && cycle[1200].Wrist.X<Still.Tip.X-15 &&
            cycle[0].Wrist==cycle[Cycle].Wrist && maxAnchor<.001f && maxDelta<1e-5f,"contact / wrap");
        Check(Abs(cycle[120].Grip.Distance-.55f)<.01f,"resting distance");
        Result($"Turn {Cycle+1} samples, wrist error {maxAnchor:F7} px, step error {maxDelta:E3} rad, distance {cycle[120].Grip.Distance:F4} H");
        var p=renderer.HangingProfile(cycle[0].Model);
        Check(Abs(p.Hip)<.14f && Abs(p.Feet-p.Hip)<.17f && p.Clearance>.058f,"H16");
        Result($"Profile hip {p.Hip:F5} H, feet {p.Feet:F5} H, offset {Abs(p.Feet-p.Hip):F5} H, clearance {p.Clearance:F5} H");
        int[] wings=[1670,1700,1730];
        foreach(int tick in wings)
        {
            float margin=renderer.HairPastWing(cycle[tick]);
            Check(float.IsFinite(margin) && margin>.025f,"H17 "+tick);
            Result($"Hair at {tick*360f/Cycle:F1} deg projects {margin:F5} H beyond wing");
        }
        int visible=0,covered=0;
        void Strip(string name,int[] ticks,int cell,int height)
        {
            using var image=new Bitmap(cell*ticks.Length,height);
            using var g=Graphics.FromImage(image);
            g.Clear(Color.FromArgb(255,246,238));
            using var font=new Font("Microsoft YaHei UI",20,FontStyle.Bold,GraphicsUnit.Pixel);
            using var ink=new SolidBrush(Color.FromArgb(113,55,86));
            using var rule=new Pen(Color.FromArgb(238,213,213));
            using var format=new StringFormat(){Alignment=StringAlignment.Center};
            for(int i=0;i<ticks.Length;i++)
            {
                int index=ticks[i];
                var s=cycle[index];
                var f=s.Model;
                var hand=renderer.DrawFinger(f,s.FingerYaw,s.Input.Left);
                var pet=canvas.Actor(renderer,s);
                var counts=renderer.CheckGripDepth(s);
                visible+=counts.Front;
                covered+=counts.Behind;
                Result($"Depth {(index%Cycle)*360f/Cycle:F1} deg, Doro in front {counts.Front}, finger in front {counts.Behind} samples");
                int cx=i*cell+cell/2;
                var shift=new Vector2(cx-Round(s.Wrist.X),78-Round(s.Input.Tip.Y));
                g.DrawString(FormattableString.Invariant($"{(index%Cycle)*360f/Cycle:0.#}°"),font,ink,cx,22,format);
                if(i>0)g.DrawLine(rule,i*cell,16,i*cell,height-16);
                Renderer.PaintAt(g,hand,renderer.Finger.Centre+shift);
                Renderer.PaintAt(g,pet,f.Doro+shift);
            }
            image.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
        }
        Strip("grip-views",[2400,600,1200,1800],308,452);
        Strip("grip-wing",wings,308,452);
        Check(visible>0 && covered>0,"depth never switches");
        return 0;
    }
}

internal sealed partial class Renderer
{
    internal (int Front,int Behind) CheckGripDepth(Shot s)=>bodyRaster.CheckHandSamples(
        Finger.Buffer,s.Model.Doro,Finger.Centre,HandAnchors.Size(s.Model.OrangeWidth)/(float)s.Model.DoroHeight);
}

internal sealed partial class Raster
{
    // Compare actual post-mask coverage with both original depth buffers.
    internal (int Front,int Behind) CheckHandSamples(Raster hand,Vector2 petAt,Vector2 handAt,float scale)
    {
        int x0=aa*((int)Round(handAt.X)-hand.Side/2-(int)Round(petAt.X)+Side/2);
        int y0=aa*((int)Round(handAt.Y)-hand.Side/2-(int)Round(petAt.Y)+Side/2);
        int front=0,behind=0;
        for(int y=0;y<hand.stride;y++)for(int x=0;x<hand.stride;x++){
            if((uint)(x+x0)>=(uint)stride || (uint)(y+y0)>=(uint)stride)continue;
            int i=(y+y0)*stride+x+x0,j=y*hand.stride+x;
            if(!float.IsFinite(depths[i]) || !float.IsFinite(hand.depths[j]))continue;
            bool covered=hand.depths[j]*scale>depths[i];
            if((pixels[i]==0)!=covered)throw new InvalidDataException("05 depth mismatch");
            if(covered)behind++;else front++;
        }
        return(front,behind);
    }
}
internal sealed partial class Renderer
{
    // At the wing-side view, the back of the hair should still be visible
    // behind the lower feathers. Compare the two silhouettes at the same
    // height, relative to the head, using the runtime mesh and camera.
    internal float HairPastWing(Shot shot){
        Puppet(shot.Model,shot.Grip,1,shot.Clock,turn:shot.BodyYaw);
        float scale=bodyRaster.Samples*shot.Model.DoroHeight;
        float lowest=float.NegativeInfinity;
        for(int i=0;i<pet.Vertices.Length;i++){
            var p=pet.Vertices[i].Point;
            if(p.X>.297f && p.Y<.55f && p.Z<.05f)
                lowest=MathF.Max(lowest,bodyRaster.Screen[i].Point.Y);
        }
        float hair=float.NegativeInfinity,wing=float.NegativeInfinity;
        for(int i=0;i<pet.Vertices.Length;i++){
            ref readonly var v=ref pet.Vertices[i];
            var q=bodyRaster.Screen[i].Point;
            float up=(lowest-q.Y)/scale;
            if(up<.048f||up>.097f)continue;
            if(v.Point.X>.297f && v.Point.Z<.05f)wing=MathF.Max(wing,q.X);
            if(v.Point.Z<.02f && v.Point.Y>.50f){
                int c=pet.Sample(v.UV.X,v.UV.Y);
                if((c>>16)-((c>>8)&255)>32)hair=MathF.Max(hair,q.X);
            }
        }
        return (hair-wing)/scale;
    }

    // Measure the actual reduced character in profile. At 90 degrees the
    // horizontal distance from the wrist is depth in the front view.
    internal (float Hip,float Feet,float Clearance) HangingProfile(Frame model){
        Puppet(model,new GripPose(Angle:0,Stretch:1),1,0,turn:MathF.PI/2);
        float cx=(bodyRaster.Samples*bodyRaster.Side-1)*.5f;
        float scale=bodyRaster.Samples*model.DoroHeight;
        float hip=0,feet=0,lowHip=0,lowFoot=0;
        int hips=0,toes=0;
        for(int i=0;i<pet.Vertices.Length;i++){
            var p=pet.Vertices[i].Point;
            if(p.Z>-.16f)continue;
            var q=bodyRaster.Screen[i].Point;
            if(p.Y<.045f){
                feet+=q.X-cx;toes++;
                lowFoot=MathF.Max(q.Y,lowFoot);
            }else if(p.Y>.155f){
                if(p.Z<-.26f){hip+=q.X-cx;hips++;}
                lowHip=MathF.Max(q.Y,lowHip);
            }
        }
        return (hip/hips/scale,feet/toes/scale,(lowFoot-lowHip)/scale);
    }
}
