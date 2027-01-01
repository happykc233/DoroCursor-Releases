using System.Drawing.Imaging;
using System.Numerics;
using static DoroCursor.WindowQA;
namespace DoroCursor;

internal static class CuriousActTests
{
    internal static int Run(string folder)
    {
        using var renderer=new Renderer();
        using var sheet=new Bitmap(5*218,4*210,PixelFormat.Format24bppRgb);
        using var g=Graphics.FromImage(sheet);
        g.Clear(Color.FromArgb(243,247,254));
        using var log=new StreamWriter(Path.Combine(folder,"curious.csv"));
        log.WriteLine("side,phase,tick,pitch,yaw,roll,hip,liftA,liftB,blink");
        int img=0;
        foreach(float face in new[]{1.1f,-1.1f})
        {
            float side=MathF.Sign(face);
            int blinks=0,sniffs=0,touches=0;
            bool shut=false,nose=false,paw=false;
            void Sample(string phase,int index,Pose p,bool show)
            {
                Check(p.Jaw==0 && float.IsFinite(p.Yaw),"Curious face");
                log.WriteLine(FormattableString.Invariant($"{side},{phase},{index},{p.HeadPitch:F5},{p.HeadYaw:F5},{p.HeadRoll:F5},{p.HipTurn:F4},{p.Lift.X:F5},{p.Lift.Y:F5},{p.Sleep.Blink:F4}"));
                if(!show || face<0)return;
                var model=renderer.Doro(new Frame(new(0,0),new(400,200),p,125,42));
                Renderer.PaintAt(g,model,new Vector2((img%5)*218+102,img/5*210+111));
                img++;
            }
            for(int k=0;k<=72;k++)
            {
                var p=CuriousAct.Start(face,k/120f,1);
                if(!shut && p.Sleep.Blink>.95f)blinks++;
                shut=p.Sleep.Blink>.95f;
                Sample("start",k,p,k is 7 or 20 or 31 or 45 or 70);
            }
            Check(blinks==1 && CuriousAct.Start(face,.6f,1)==CuriousAct.Creep(default,face,0,.54f,.9f,0,.36f),"Start / creep");
            var gait=new Gait();
            float high=0,hipMin=0,hipMax=0;
            for(int k=0;k<120;k++)
            {
                var basis=gait.Apply(new Pose(Yaw:face),new(.68f*side,0),1/120f,178,850,false,true);
                var p=CuriousAct.Creep(basis,face,k/120f,gait.Phase,1,k>=110?1:0,0);
                if(k>=110)Check(p.Lift.Length()==0 && p.HipTurn==0 && p.HeadRoll*side>.25f,"Unplanted pause");
                high=MathF.Max(high,p.Lift.X);
                hipMin=MathF.Min(hipMin,p.HipTurn);
                hipMax=MathF.Max(hipMax,p.HipTurn);
                Sample("creep",k,p,k is 27 or 38 or 55 or 88 or 115);
            }
            Check(high>.045f && hipMin<-.2f && hipMax>.2f,"Paws and hips");
            for(int k=0;k<=252;k++)
            {
                var p=CuriousAct.Find(default,face,k/120f,k/120f,0);
                Check(p.Sleep.Blink==0,"Repeated blink");
                float extent=side>0?p.Swing.X:p.Swing.Y;
                if(!paw && extent>.12f)touches++;
                paw=extent>.12f;
                bool sniff=k is >=122 and <=166 && p.HeadPitch>-.34f;
                if(!nose && sniff)sniffs++;
                nose=sniff;
                Sample("find",k,p,k is 42 or 93 or 120 or 131 or 143 or 151 or 186 or 196 or 215 or 252);
            }
            Check(CuriousAct.Find(default,face,2.1f,5,.3f)==HandAct.Probe(face,0),"Probe transition");
            Console.WriteLine($"Side {side} blink {blinks} hip {hipMin:F3}..{hipMax:F3} lift {high:F3} sniff {sniffs} touch {touches}");
            Check(sniffs==2 && touches==2,"Nose and paw beats");
        }
        sheet.Save(Path.Combine(folder,"curious.png"),ImageFormat.Png);
        return 0;
    }
}
