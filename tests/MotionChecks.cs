using System.Numerics;
using System.Text;
namespace DoroCursor;

internal static class MotionChecks
{
    internal static string Verify(string folder)
    {
        Directory.CreateDirectory(folder);
        var csv=new StringBuilder("h,w,hz,pause,target,zeroFrames,startStretch,endStretch,endPuff,release,ok\n");
        var bounds=new Rectangle(0,0,1920,1080);
        int n=0,fail=0,zeros=0,drift=0;
        foreach(var (h,w,opacity,speed) in new[]{(48,16,.40f,.5f),(48,64,.20f,.5f),(90,30,.70f,1f),(180,16,1f,1.5f)})
        foreach(int hz in new[]{30,60,90,100,120,144,165,240})
        foreach(bool pause in new[]{true,false})
        foreach(int px in new[]{-6,-5,-4,-3,-2,-1,0,30,45,55,60,85,90,100,110,130,160,240})
        {
            var control=new Interaction();
            Vector2 p=new(625,540);
            int tick=0;
            Frame Step(bool down=true)
            {
                var frame=control.Step(new(p,bounds,tick++/(double)hz,down),h,w,speed,opacity);
                if(frame.Orange!=p)throw new InvalidDataException("Pointer lagged");
                return frame;
            }
            void Move(int v,float seconds)
            {
                float origin=p.X;
                for(int i=1;i<=(int)MathF.Round(hz*seconds);i++)
                {
                    p.X=origin+MathF.Round((float)i*v/hz);
                    Step();
                }
            }
            for(int i=0;i<hz/4;i++)Step(false);
            Step();
            p.X+=6;
            for(int i=0;i<(int)Math.Round(.65*hz);i++)Step();
            Move(85,.30f); Move(545,.35f); Move(1760,.22f); Move(-1760,.24f);
            Frame fast=Step();
            if(fast.Stretch<5.45f||!control.Attached)throw new InvalidDataException("Missing fast grip");
            if(pause)for(int i=0;i<hz/2;i++)if(Step().Stretch!=fast.Stretch)throw new InvalidDataException("Decayed on stop");
            var anchor=p;
            int still=0;
            Frame last=fast;
            for(int i=1;i<=(px<=-3?2*hz:hz);i++)
            {
                var prev=p;
                // Negative labels denote bounded jitter, a deliberate staircase,
                // slow drift, the outward tail of a flick (-5) and the same
                // 21 px back toward Doro (-6), which now releases tension.
                p=px switch
                {
                    -6 or -5=>anchor+new Vector2(MathF.Round((px==-6?21:-21)*(1-MathF.Pow(MathF.Max(0,1-i/(hz*.09f)),2))),0),
                    -4=>anchor-new Vector2(MathF.Round(4f*i/hz),0),
                    -3=>anchor-new Vector2(3*MathF.Floor(15f*i/hz),0),
                    -1=>anchor+new Vector2(i%2,0),
                    -2=>anchor+new Vector2(MathF.Round(2*MathF.Sin(35f*i/hz)),MathF.Round(2*MathF.Cos(35f*i/hz))),
                    _=>anchor-new Vector2(MathF.Round((float)i*px/hz),0)
                };
                if(p==prev)still++;
                last=Step();
                if(!control.Attached||control.HeartCount!=1)throw new InvalidDataException("Lost grip");
            }
            for(int i=0;i<hz;i++)if(Step().Stretch!=last.Stretch)throw new InvalidDataException("Moved during second pause");
            Step(false);
            float puff=new Face(last).Puff;
            bool ok=px==-6 ?
                MathF.Abs(last.Stretch-(HotspotChecks.Expected(fast.Stretch,w,21)))<.025f &&
                control.ReleaseLevel==Interaction.Classify(last.Stretch) :
                px<=0 && px!=-3 ? fast.Stretch==last.Stretch&&control.ReleaseLevel==3 :
                last.Stretch<2 && puff<.10f && control.ReleaseLevel==1;
            csv.AppendLine($"{h},{w},{hz},{pause},{px},{still},{fast.Stretch:F5},{last.Stretch:F5},{puff:F4},{control.ReleaseLevel},{ok}");
            n++;
            if(!ok){fail++;if(px<=0 && px!=-3 && px!=-6)drift++;else if(still>0)zeros++;}
        }
        File.WriteAllText(Path.Combine(folder,"integer-motion.csv"),csv.ToString());
        string result=$"Quantized drag 30-240 Hz, with and without pause: {n-fail}/{n}. Failures from duplicate frames: {zeros}. Tension changes at rest/jitter: {drift}.";
        if(fail>0)throw new InvalidDataException(result);
        return result;
    }
}
