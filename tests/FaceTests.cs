using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Numerics;
using System.Globalization;
using System.Text;
namespace DoroCursor;

internal static partial class FaceTests
{
    static void Check(bool ok,string message)
    {
        if(!ok) throw new InvalidDataException(message);
    }
    public static int Run(string folder)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        using var r=new Renderer();
        using var image=new Bitmap(1420,1050);
        using var g=Graphics.FromImage(image);
        g.Clear(Color.FromArgb(255,248,244));
        g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        using var title=new Font("Microsoft YaHei UI",25,FontStyle.Bold,GraphicsUnit.Pixel);
        using var font=new Font("Microsoft YaHei UI",17,FontStyle.Regular,GraphicsUnit.Pixel);
        using var ink=new SolidBrush(Color.FromArgb(91,53,68));
        using var accent=new SolidBrush(Color.FromArgb(189,65,99));
        using var line=new Pen(Color.FromArgb(230,210,207));
        using var centered=new StringFormat{Alignment=StringAlignment.Center};
        g.DrawString("Doro  ·  咬中时的笑脸",title,ink,38,22);
        for(int col=0;col<4;col++)
        {
            float yaw=new[]{0f,.60f,-.74f,1.15f}[col];
            int x=210+col*334;
            g.DrawString(new[]{"正面","右转","左转","侧面"}[col],font,ink,x,80,centered);
            for(int j=0;j<4;j++)
            {
                var (h,a,y)=new[]{(193,-1f,266),(193,.16f,583),(90,.17f,819),(48,.17f,954)}[j];
                var f=new Frame(new(x,y),default,new Pose(Yaw:yaw),h,h/3,HeartAge:a);
                Renderer.PaintAt(g,r.Doro(f),f.Doro);
            }
        }
        foreach(int y in new[]{413,735,899})g.DrawLine(line,22,y,1390,y);
        image.Save(Path.Combine(folder,"smiles.png"),ImageFormat.Png);
        using var large=new Bitmap(1900,960);
        using var art=Graphics.FromImage(large);
        art.Clear(Color.WhiteSmoke);
        for(int col=0;col<2;col++)
        {
            var f=new Frame(new Vector2(460+col*940,500),default,new Pose(HeadPitch:.23f),735,32,HeartAge:col==0?-1:.11f);
            Renderer.PaintAt(art,r.Doro(f),f.Doro);
        }
        large.Save(Path.Combine(folder,"inspection.png"),ImageFormat.Png);
        using var blink=new Bitmap(1410,880);
        using var bg=Graphics.FromImage(blink);
        bg.Clear(Color.FromArgb(255,248,244));
        for(int i=0;i<12;i++)
        {
            float t=i==0?-.1f:i==1?.0001f:i==2?.135f:.400f+(i-3)*.0185f;
            int x=176+350*(i%4),y=157+292*(i/4);
            var pose=new Pose(HeadPitch:.13f);
            var f=new Frame(new Vector2(x,y),default,pose,208,30,HeartAge:t);
            Renderer.PaintAt(bg,r.Doro(f),f.Doro);
            bg.DrawString(t<0?"原眼":$"{t*1000:F0} 毫秒",font,ink,x,y-142,centered);
        }
        blink.Save(Path.Combine(folder,"blink.png"),ImageFormat.Png);
        Portraits(r,folder);
        Faces(r,folder);
        Verify(r,folder);
        return 0;
    }

    internal static Frame Portrait(int i,int h=161)
    {
        var p=new Pose(HeadPitch:.08f);
        Frame f=new(default,default,p,h,h/3);
        return i switch
        {
            0=>f,1=>f with {HeartAge=.14f},2=>f with {HeartAge=.461f},3=>f with {HeartAge=.57f},
            4=>f with {Stretch=1.28f,GripAge=.6f,Pose=p with {Jaw=.18f}},
            5=>f with {Stretch=2.5f,GripAge=.6f,Pose=p with {Jaw=.18f}},
            6=>f with {Stretch=3.4f,GripAge=.8f,Pose=p with {Jaw=.18f}},
            7=>f with {Stretch=5.6f,GripAge=1f,Pose=p with {Jaw=.18f}},
            8=>f with {StunAge=.115f,ReleaseForce=1},9=>f with {StunAge=.81f},
            10=>f with {StunAge=1.71f},_=>f with {StunAge=2f}
        };
    }

    internal static void Closeup(Graphics g,Renderer r,Frame f,Rectangle rect)
    {
        var center=new Vector2(rect.Left+rect.Width*.5f,rect.Top+rect.Height*.5f);
        var eye=new Skeleton(f.Pose).OnHead(new Vector3(.004f,.494f,.465f));
        var offset=(Camera.Project(eye)-r.Center)*(f.DoroHeight/r.FrontHeight);
        var state=g.Save();
        g.SetClip(rect);
        Renderer.PaintAt(g,r.Doro(f),center-offset);
        g.Restore(state);
    }
    static void Faces(Renderer r,string folder)
    {
        using var board=new Bitmap(1400,1040);
        using var g=Graphics.FromImage(board);
        g.Clear(Color.FromArgb(255,248,244));
        for(int row=0;row<4;row++)
        for(int col=0;col<3;col++)
        {
            var f=Portrait(new[]{1,5,7,9}[row],618);
            f=f with {Pose=f.Pose with {Yaw=(col-1)*.475f}};
            Closeup(g,r,f,new(4+col*466,4+row*260,460,252));
        }
        board.Save(Path.Combine(folder,"closeups.png"),ImageFormat.Png);
    }
    static void Portraits(Renderer r,string folder)
    {
        using var board=new Bitmap(1360,1090);
        using var g=Graphics.FromImage(board);
        g.Clear(Color.FromArgb(255,248,244));
        g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        using var title=new Font("Microsoft YaHei UI",26,FontStyle.Bold,GraphicsUnit.Pixel);
        using var font=new Font("Microsoft YaHei UI",18,FontStyle.Bold,GraphicsUnit.Pixel);
        using var ink=new SolidBrush(Color.FromArgb(82,46,58));
        using var accent=new SolidBrush(Color.FromArgb(188,65,99));
        using var line=new Pen(Color.FromArgb(231,212,210));
        using var centered=new StringFormat{Alignment=StringAlignment.Center};
        g.DrawString("Doro 的表情",title,ink,35,22);
        g.DrawString("同一视角看眼睛和脸颊",font,ink,260,30);
        string[] labels=["原本的眼睛","咬中眯眼","慢慢睁开","恢复原样",
            "轻拉 · 认真盯住","中拉 · 鼓起腮帮","用力闭紧","快甩 · 满脸通红",
            "撞击瞪圆","倒地转圈","起身半睁","甩完恢复"];
        for(int i=0;i<12;i++)
        {
            int x=170+340*(i%4), y=222+332*(i/4);
            var f=Portrait(i,170);
            Renderer.PaintAt(g,r.Doro(f),new(x,y));
            g.DrawString(labels[i],font,i%4==0?accent:ink,x,y-125,centered);
            Renderer.PaintAt(g,r.Doro(Portrait(i,48)),new(x,y+125));
            if(i%4==0&&i>0) g.DrawLine(line,35,y-144,1325,y-144);
        }
        board.Save(Path.Combine(folder,"portraits.png"),ImageFormat.Png);
    }
}
