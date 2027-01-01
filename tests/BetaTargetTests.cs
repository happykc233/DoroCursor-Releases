using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using static DoroCursor.WindowQA;

namespace DoroCursor;

// Synthetic messages only. Target the controls we own on the verified private
// desktop. Do not send WM_SETCURSOR, move the system pointer or inject input.
internal static class BetaTargetTests
{
    [DllImport("user32.dll")] static extern nint SendMessage(nint window,int id,nint w,nint l);
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Point p);
    static nint Packed(Point p)=>(p.Y<<16)|(p.X&65535);
    static Point Middle(Control c)=>new(c.Width/2,c.Height/2);

    internal static int Run(string folder)=>InstanceTests.OnPrivateDesktop((_,_)=>{
        using var w=new BetaTarget();
        using var log=new StreamWriter(Path.Combine(folder,"target.csv")){AutoFlush=true};
        log.WriteLine("case,width,height,arrow,hand,text,left,right,wheelDelta");
        w.Open(); w.Hide(); w.Open();
        w.Refresh();
        var handle=w.Handle;
        Check(w.Visible && !w.TopMost,"Test target did not open normally");
        var a=w.ArrowArea;
        var b=w.HandArea;
        var t=w.TextArea;
        static PointerKind Kind(Control c)=>PointerKinds.Read(new(){Flags=1,Handle=c.Cursor.Handle});
        void Validate(string name,bool capture=false)
        {
            Check(w.ClientRectangle.Contains(a.Bounds)&&w.ClientRectangle.Contains(b.Bounds)&&
                w.ClientRectangle.Contains(t.Bounds)&&a.Right==b.Left&&b.Width>=a.Width*2&&a.Bottom<t.Top,
                "Target bounds");
            Check(w.ClientRectangle.Contains(w.Toggle.Bounds) && w.Toggle.Bottom<a.Top &&
                TextRenderer.MeasureText(w.Toggle.Text,w.Toggle.Font).Width<w.Toggle.ClientSize.Width,
                "Pause button clipping");
            Check(t.ClientSize.Height>=t.Font.Height && t.ClientSize.Width>=TextRenderer.MeasureText(t.Text,t.Font).Width,
                "Text clipping");
            Check(Kind(a)==PointerKind.Arrow && Kind(b)==PointerKind.Hand && Kind(t)==PointerKind.Text,
                "Target did not use the system cursor handles");
            if(capture){
                w.Refresh();
                using var shot=new Bitmap(w.Width,w.Height);
                w.DrawToBitmap(shot,new(Point.Empty,w.Size));
                var offset=w.PointToScreen(Point.Empty);
                var client=new Rectangle(offset.X-w.Left,offset.Y-w.Top,w.ClientSize.Width,w.ClientSize.Height);
                using var body=shot.Clone(client,PixelFormat.Format32bppArgb);
                body.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
            }
            log.WriteLine($"{name},{w.ClientSize.Width},{w.ClientSize.Height},{Kind(a)},{Kind(b)},{Kind(t)},{w.LeftPresses},{w.RightPresses},{w.WheelDelta}");
        }
        Validate("first",true);
        foreach(var c in new[]{a,b,t})
        {
            var pt=c.PointToScreen(Middle(c));
            Check(WindowFromPoint(pt)==c.Handle && SendMessage(c.Handle,0x84,0,Packed(pt))==1,$"Private client hit {c.AccessibleName} {pt} target={c.Handle} hit={WindowFromPoint(pt)}");
        }
        foreach(var c in new[]{a,b})
        {
            var center=Middle(c);
            var p=Packed(center);
            SendMessage(c.Handle,0x201,1,p);
            SendMessage(c.Handle,0x200,1,Packed(new(center.X+8,center.Y-5)));
            SendMessage(c.Handle,0x202,0,p);
            SendMessage(c.Handle,0x204,2,p);
            SendMessage(c.Handle,0x205,0,p);
            SendMessage(c.Handle,0x20a,(c==a?-120:240)<<16,Packed(c.PointToScreen(center)));
            Check(w.LeftPresses==(c==a?1:2)&&w.RightPresses==w.LeftPresses&&
                w.WheelDelta==(c==a?-120:120),"Private click / wheel mismatch");
        }
        SendMessage(t.Handle,0xb1,0,2); // EM_SETSEL
        Check(t.SelectedText=="试试","Native text selection");
        Validate("input",true);
        w.Close();
        Check(!w.Visible&&!w.IsDisposed,"Close did not hide");
        w.Open();
        w.Open();
        Check(w.Visible && w.Handle==handle && w.LeftPresses==2,"Reopen lost state");
        // Additional sizes exercise layout and text metrics only. No system DPI changes.
        w.Hide();
        foreach(var (area,dpi) in new[]{(new Size(800,560),192),(new Size(1920,1040),144),(new Size(3840,2100),288)})
        {
            var client=BetaTarget.InitialClient(area,dpi);
            Check(client.Width<=area.Width&&client.Height<=area.Height,"Target exceeds simulated work area");
            w.ClientSize=client;
            Validate($"work-{area.Width}-{dpi}");
        }
    });
}
