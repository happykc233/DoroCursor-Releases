using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using static DoroCursor.WindowQA;

namespace DoroCursor;

internal static partial class InstanceTests
{
    [DllImport("user32.dll")] static extern nint GetActiveWindow();
    [DllImport("user32.dll")] static extern nint SetActiveWindow(nint hwnd);
    [DllImport("user32.dll")] static extern nint GetDC(nint window);
    [DllImport("user32.dll")] static extern int ReleaseDC(nint window,nint dc);
    [DllImport("gdi32.dll")] static extern bool BitBlt(nint dest,int x,int y,int w,int h,nint src,int sx,int sy,int op);

    // Read the last presented client pixels on the verified private desktop.
    // DrawToBitmap requests a new paint and can miss stale double-buffer data.
    // Never capture the screen DC or another process's windows.
    static Bitmap Pixels(Control window)
    {
        Check(window.IsHandleCreated&&window.Visible,"Expected a live private window");
        var dc=GetDC(window.Handle);
        Check(dc!=0,"Window DC");
        var result=new Bitmap(window.ClientSize.Width,window.ClientSize.Height,PixelFormat.Format24bppRgb);
        try
        {
            using var g=Graphics.FromImage(result);
            var dst=g.GetHdc();
            try { Check(BitBlt(dst,0,0,result.Width,result.Height,dc,0,0,0xcc0020),"Copy live window"); }
            finally {g.ReleaseHdc(dst);}
        }
        finally {ReleaseDC(window.Handle,dc);}
        return result;
    }

    internal static int CheckChrome(string folder)=>OnPrivateDesktop((_,_)=>
    {
        using var renderer=new Renderer();
        var session=new Session {Current=new(91,16,50,50,false,80,true)};
        var work=Screen.PrimaryScreen!.WorkingArea;
        using var w=new SettingsWindow(renderer,()=>false,session,work);
        w.Open();w.Hide();w.Open();
        var target=new Rectangle(work.X+10,work.Y+10,1090,670);
        w.Bounds=target;
        w.Refresh();
        Pump();
        using var report=new StreamWriter(Path.Combine(folder,"chrome.csv")){AutoFlush=true};
        int failures=0,count=0;
        report.WriteLine("case,width,height,button,colors,background,unexpected");
        void Sample(string name)
        {
            using var image=Pixels(w);
            if(name is "initial" or "partial" or "actions" or "wide" or "restored" or "reactivated")
                image.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
            for(int i=0;i<3;i++)
            {
                var b=w.CaptionButtons[i];
                using var surface=Pixels(b);
                if(name=="actions")surface.Save(Path.Combine(folder,"action-caption-"+i+".png"),ImageFormat.Png);
                if(name=="partial")surface.Save(Path.Combine(folder,"caption-"+i+".png"),ImageFormat.Png);
                var palette=new HashSet<int>();
                int bg=0,other=0;
                for(int y=0;y<b.Height;y++)
                for(int x=0;x<b.Width;x++)
                {
                    var color=surface.GetPixel(x,y);
                    palette.Add(color.ToArgb());
                    if(color.ToArgb()==SettingsArt.Title.ToArgb())bg++;
                    else if(Math.Abs(x-b.Width*.5)>b.Width*.23||Math.Abs(y-b.Height*.5)>b.Height*.26)other++;
                }
                count++;
                if(other!=0||palette.Count<2||bg<b.Width*b.Height/2)failures++;
                report.WriteLine($"{name},{w.ClientSize.Width},{w.ClientSize.Height},{i},{palette.Count},{bg},{other}");
            }
        }
        Sample("initial");
        var reset=w.PageControls.OfType<SettingsField>().Single(c=>c.AccessibleName==SettingsField.Names[SettingsField.Reset]);
        foreach(var button in w.CaptionButtons)
        {
            reset.Refresh();
            button.Invalidate(new Rectangle(0,0,button.Width,button.Height/2));
            button.Update();
            reset.Refresh();
            button.Invalidate(new Rectangle(0,button.Height/2,button.Width,button.Height-button.Height/2));
            button.Update();
        }
        Sample("partial");
        // Drive only the private form's own size/move notifications. There
        // is no system drag or cursor movement on the interactive desktop.
        SendMessage(w.Handle,0x231,0,0); // WM_ENTERSIZEMOVE
        foreach(var size in new Size[]{new(800,600),new(1040,720),new(1366,728),new(1090,670)})
        {
            w.Size=size;
            w.Update();
            Pump();
            Sample("size-"+size.Width);
        }
        w.Location=new(work.X+48,work.Y+35);
        SendMessage(w.Handle,0x232,0,0); // WM_EXITSIZEMOVE
        Pump();
        Sample("moved");
        for(int pass=1;pass<=3;pass++)
        {
            w.ShowActions(true);
            Pump();
            Sample(pass==1?"actions":"actions-"+pass);
            w.ShowActions(false);
            Pump();
            Sample("general-"+pass);
        }
        using(var other=new Form {ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,
            Bounds=new Rectangle(work.X+35,work.Y+75,150,120)})
        {
            other.Show();
            SetActiveWindow(other.Handle);
            Pump();
            Check(GetActiveWindow()==other.Handle,"Private activation did not change");
            SetActiveWindow(w.Handle);
            Pump();
            Check(GetActiveWindow()==w.Handle,"Settings failed to reactivate");
            Sample("reactivated");
        }
        Caption(w,1);
        Check(w.WindowState==FormWindowState.Maximized,"Maximize failed");
        Sample("wide");
        Caption(w,1);
        Check(w.WindowState==FormWindowState.Normal,"Restore failed");
        Sample("restored");
        string text=$"Private window, {w.DeviceDpi} DPI. {count} live caption checks, {failures} failures. Initial preferences: [91,16,50,50,80,1].";
        File.WriteAllText(Path.Combine(folder,"chrome.txt"),text);
        Check(failures==0,text);
    });
}
