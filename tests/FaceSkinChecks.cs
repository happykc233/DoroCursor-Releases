using System.Drawing.Imaging;
using System.Numerics;
using System.Text;
namespace DoroCursor;

internal static partial class FaceTests
{
    // Test lit, depth-resolved pixels. Testing the painted texture alone misses
    // the rectangle that used to appear between the eyes of a sleeping pet.
    static void AuditSkin(Renderer r,StringBuilder report,string folder)
    {
        var asleep=new SleepPose(SleepAct.Asleep,Time:92.833336f);
        var samples=new (string name,SleepPose sleep)[]{
            ("smile",default),("blink",new(SleepAct.Focus,Blink:1)),("yawn",new(SleepAct.Yawn,T:.49f)),
            ("stretch",new(SleepAct.Stretch,T:.53f)),("eyelids",new(SleepAct.Eyelids,T:.55f)),("asleep",asleep),
            ("tap-1",asleep with {Tap=1,Reaction=.5555556f}),("tap-2",asleep with {Time=93.566666f,Tap=2,Reaction=.4385965f}),
            ("dream",asleep with {Dream=.699f,Smile=true}),("tap-3",asleep with {Tap=3,Reaction=.184f}),
            ("tap-4",asleep with {Tap=4,Reaction=.136f}),("grumpy",new(SleepAct.Grumpy,T:.78f))
        };
        var rows=new StringBuilder("pose,yaw,left,bridge,right,aboveLip,horizontal,vertical,passed\n");
        using var sheet=new Bitmap(3*340,4*190);
        using var g=Graphics.FromImage(sheet);
        g.Clear(Color.FromArgb(255,248,244));
        int count=0,failed=0;
        float worst=0;
        for(int i=0;i<samples.Length;i++)
        foreach(float yaw in new[]{.21f,0,-.4f,.4f})
        {
            var (name,sleep)=samples[i];
            // Match the second tap in the action reel, alongside the 420px closeups.
            int h=sleep.Tap==2 ? 377 : 420;
            var f=new Frame(default,default,new Pose(Yaw:yaw,Sleep:sleep),h,30,HeartAge:name=="smile"?.14f:-1);
            var rig=new Skeleton(f.Pose);
            var image=r.Doro(f);
            // Average skin patches in head space so the sample follows head
            // tilt and breathing. Keep the open yawn's upper lip out of view.
            float Patch(float x,float y)
            {
                float sum=0;
                for(int a=-1;a<=1;a++)
                for(int b=-1;b<=1;b++)
                {
                    var head=rig.OnHead(new(x+.004f*a,y+.004f*b,.49f));
                    var p=(Camera.Project(head)-r.Center)*(f.DoroHeight/r.FrontHeight);
                    var c=image.GetPixel(image.Width/2+(int)MathF.Round(p.X),image.Height/2+(int)MathF.Round(p.Y));
                    Check(c.A==255 && c.G>130,$"Non-skin sample {name} yaw={yaw} at {x},{y}");
                    sum+=(c.R+2*c.G+c.B)*.25f;
                }
                return sum/9;
            }
            float left=Patch(-.055f,.49f),middle=Patch(0,.49f),right=Patch(.055f,.49f);
            float mouth=Patch(0,sleep.Act==SleepAct.Yawn?.478f:.46f);
            // Symmetric readings cancel the broad sideways light gradient.
            // A local change of 8/255 is well above normal shading and rounding.
            float horizontal=Math.Abs(middle-(left+right)*.5f),vertical=Math.Abs(middle-mouth);
            bool pass=horizontal<8 && vertical<8;
            rows.AppendLine($"{name},{yaw:F2},{left:F2},{middle:F2},{right:F2},{mouth:F2},{horizontal:F2},{vertical:F2},{pass}");
            if(yaw==.21f) Closeup(g,r,f,new(340*(i%3),190*(i/3),340,190));
            worst=Math.Max(worst,Math.Max(horizontal,vertical));
            count++;
            if(!pass)failed++;
        }
        File.WriteAllText(Path.Combine(folder,"skin.csv"),rows.ToString());
        sheet.Save(Path.Combine(folder,"skin.png"),ImageFormat.Png);
        report.AppendLine($"Skin: {count} poses and headings, peak bridge or lip contrast {worst:F2}/255, failures {failed}.");
        AuditMouth(r,report,folder);
        Check(failed==0,$"Skin seams in {failed}/{count} frames. See skin.csv.");
    }
    static void AuditMouth(Renderer r,StringBuilder report,string folder)
    {
        var data=new StringBuilder("pose,yaw,x,lipY,bend\n");
        // Scan the top of the actual lip. Sharp tips from the recessed W
        // give a much higher second difference than a curved lip does.
        int worst=0;
        foreach(var (name,s) in new (string,SleepPose)[]{
            ("dream",new(SleepAct.Asleep,Time:96.13f,Dream:.19f)),
            ("pout",new(SleepAct.Asleep,Time:96.13f,Tap:4,Reaction:.51f)),
            ("yawn",new(SleepAct.Yawn,.51f,34))
        })
        foreach(float yaw in new[]{.21f,-.59f})
        {
            var f=new Frame(default,default,new Pose(Yaw:yaw,Sleep:s),820);
            var image=r.Doro(f);
            var mouth=r.Mouth(f)+new Vector2(image.Width/2,image.Height/2);
            int prev=0,older=0;
            for(int x=-16;x<=16;x++)
            {
                int y=-54;
                while(y<30 && image.GetPixel((int)mouth.X+x,(int)mouth.Y+y).G>=115)y++;
                Check(y is >-54 and <30,$"Lip not found {name} yaw={yaw}");
                int bend=x>=-14 ? Math.Abs(y-2*prev+older) : 0;
                data.AppendLine($"{name},{yaw:F2},{x},{y},{bend}");
                worst=Math.Max(worst,bend);
                older=prev;
                prev=y;
            }
        }
        File.WriteAllText(Path.Combine(folder,"lip-profiles.csv"),data.ToString());
        report.AppendLine($"Top lip: peak 3-column bend {worst}px at 820px.");
        Check(worst<=2,"Ragged upper lip. See lip-profiles.csv.");
    }
}
