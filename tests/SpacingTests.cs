using System.Numerics;
using System.Text;
using System.Globalization;
namespace DoroCursor;

internal static class SpacingTests
{
    public static int Run(string folder)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        using var renderer=new Renderer();
        Rectangle bounds=new(0,0,1920,1080);
        Vector2 target=new(900,540);
        var log=new StringBuilder("24 approaches per setting. 120 Hz. Center unmodified on every frame.\n");
        var data=new StringBuilder("h,w,approach,atRest,atContact,atReturn,maxStep,gripFrame,dragRest,dragShift\n");
        foreach(var (h,w,speed,opacity) in new[]{(48,16,.5f,.5f),(90,30,1,.7f),(48,64,1,.7f),(180,16,1,.7f)})
        {
            float peak=0,minAir=float.MaxValue,peakShift=0;
            int latest=0;
            for(int i=0;i<24;++i)
            {
                void Check(bool ok,string reason)
                {
                    if(!ok) throw new InvalidDataException($"{h}/{w} from {i*15} degrees: {reason}");
                }
                var interaction=new Interaction();
                int frameIndex=0;
                Frame At(Vector2 p,bool left=false)
                {
                    var f=interaction.Step(new(p,bounds,frameIndex++/120d,left),h,w,speed,opacity);
                    Check(f.Orange==p,"hotspot drift");
                    return f;
                }
                Vector2 dir=new(MathF.Sin(i*MathF.PI/12),MathF.Cos(i*MathF.PI/12));
                At(target-380*dir);
                Frame rest=default;
                for(int k=0;k<138;k++) rest=At(target);
                Check(!interaction.Chase.Chasing && Bite.Reaches(rest),"did not settle in range");
                float d=Vector2.Distance(renderer.Mouth(rest),target);
                float air=d-.5f*w;
                minAir=Math.Min(minAir,air);
                Check(air>=6,"insufficient resting distance");
                for(int k=0;k<17;k++)
                {
                    var open=At(target,true);
                    if(k==0) Check(open.Pose.Jaw==.28f,"no gradual opening");
                    if(k>=9) Check(open.Pose.Jaw==1,"no fully open smile");
                    Check(open.Doro==rest.Doro && open.Squash==0,"pressed before release");
                }
                Frame prev=rest;
                float step=0,contact=0;
                for(int k=0;k<42;k++)
                {
                    var bite=At(target);
                    Check(bite.Pose.Reach==default,"click stretched the head");
                    step=Math.Max(step,Vector2.Distance(prev.Doro,bite.Doro));
                    if(k==14)
                    {
                        var lips=renderer.Mouth(bite)-target;
                        contact=lips.Length();
                        var fruit=renderer.Orange(bite);
                        int x=fruit.Width/2+(int)MathF.Round(lips.X), y=fruit.Height/2+(int)MathF.Round(lips.Y);
                        Check(x>=0&&x<fruit.Width&&y>=0&&y<fruit.Height&&fruit.GetPixel(x,y).A>0,"lips missed fruit");
                    }
                    prev=bite;
                }
                peak=Math.Max(peak,step);
                Check(step<h*.11f,"abrupt click movement");
                Check(interaction.Click.Hits==1 && prev.Doro==rest.Doro && prev.Squash==0,"click failed to return");
                float after=Vector2.Distance(renderer.Mouth(prev),target);
                At(target,true);
                Vector2 p=target+new Vector2(Interaction.DragThreshold.Width,0);
                int grip=0;
                for(int k=1;k<=80;k++)
                {
                    var drag=At(p,true);
                    if(grip==0 && interaction.Attached) grip=k;
                    if(grip==0) Check(drag.Squash==0,"squeeze before contact");
                    prev=drag;
                }
                Check(grip>1 && grip<40,$"failed to close gap before drag, grip={grip}");
                latest=Math.Max(latest,grip);
                float shift=0;
                for(int k=0;k<80;k++)
                {
                    var f=At(p);
                    float delta=Vector2.Distance(prev.Doro,f.Doro);
                    if(k==0) Check(delta<.01f,"jump on release");
                    shift=Math.Max(shift,delta);
                    prev=f;
                }
                peakShift=Math.Max(peakShift,shift);
                float final=Vector2.Distance(renderer.Mouth(prev),p);
                Check(shift<h*.06f,"abrupt drag release");
                Check(final>=.5f*w+6&&!interaction.Chase.Chasing&&!interaction.Attached&&prev.Squash==0,"did not reopen gap");
                Check(interaction.Click.Hits==1&&interaction.Click.Misses==0,"extra click");
                data.AppendLine($"{h},{w},{i*15},{d:F3},{contact:F3},{after:F3},{step:F3},{grip},{final:F3},{shift:F3}");
                var fixedPos=prev.Doro;
                for(int k=0;k<30;k++)
                    Check(At(p+new Vector2(w,0)).Doro==fixedPos,"at one width body moved");
                At(p+new Vector2(w+1,0));
                Check(interaction.Chase.Chasing,"one more pixel did not start chase");
            }
            log.AppendLine($"{h}/{w} opacity={opacity:F2} speed={speed:F2} click 24/24, drag 24/24, one-width rest 24/24; max click step={peak:F2}px max drag retreat step={peakShift:F2}px grip by frame {latest}");
        }
        File.WriteAllText(Path.Combine(folder,"spacing-tests.txt"),log.ToString());
        File.WriteAllText(Path.Combine(folder,"motions.csv"),data.ToString());
        return 0;
    }
}
