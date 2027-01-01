using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using static DoroCursor.WindowQA;

namespace DoroCursor;

// GDI draws on private bitmaps. The deliberate wrong-pitch read is a model
// of a capture error, not a measurement of any particular capture driver.
internal static class PanelPixelTests
{
    [StructLayout(LayoutKind.Sequential)]
    struct Plane
    {
        public int Type,Width,Height,Stride;
        public ushort Planes,Bits;
        public nint Data;
    }
    [DllImport("gdi32.dll")] static extern int GetObjectW(nint h,int size,out Plane plane);
    [DllImport("user32.dll")]
    static extern bool DrawIconEx(nint dc,int x,int y,nint cursor,int w,int h,uint step,nint brush,int flags);

    internal static void Compare(string folder,Bitmap sprite)
    {
        using var csv=new StreamWriter(Path.Combine(folder,"panel-pixels.csv")){AutoFlush=true};
        csv.WriteLine("source,colorPitch,maskPitch,readPitch256B,simulatedWrongPixels,drawPercent,drawSide,within256,projectedHotspot,centerError,nativeRed,nativeOrange,nativePink");
        foreach(int n in new[]{128,192,255,256})
        {
            // Same artwork and hotspot on every surface. No resampling here.
            using var source=new Bitmap(n,n,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(source))
                g.DrawImageUnscaled(sprite,n/2-64,n/2-64);
            nint icon=n==128 ? PanelCursor.Make(source) : PanelCursor.Unpadded(source);
            try
            {
                Check(DesktopCursor.GetIconInfo(icon,out var info),"Read alignment control");
                try
                {
                    Check(info.HotX==n/2 && info.HotY==n/2,"Alignment hotspot");
                    Check(GetObjectW(info.Color,Marshal.SizeOf<Plane>(),out var color)!=0 &&
                        color.Width==n && color.Height==n && color.Bits==32 && color.Stride==4*n,"Color pitch");
                    Check(GetObjectW(info.Mask,Marshal.SizeOf<Plane>(),out var mask)!=0 &&
                        mask.Width==n && mask.Height==n && mask.Bits==1 && mask.Stride==(n+15)/16*2,"Mask pitch");
                    int pitch=(color.Stride+255)&~255;
                    int changed=Simulate(source,pitch/4,folder);
                    Check(n==255?changed>1000:changed==0,"Unexpected pitch control");
                    foreach(int percent in new[]{100,125,150,200})
                    {
                        int side=(n*percent+50)/100;
                        int hot=(info.HotX*percent+50)/100;
                        using var canvas=new Bitmap(side,side,PixelFormat.Format24bppRgb);
                        using(var g=Graphics.FromImage(canvas))
                        {
                            g.Clear(Color.Black);
                            nint dc=g.GetHdc();
                            try { Check(DrawIconEx(dc,0,0,icon,side,side,0,0,3),"Scale private cursor"); }
                            finally { g.ReleaseHdc(dc); }
                        }
                        int orange=0,pink=0;
                        for(int y=0;y<side;y++)for(int x=0;x<side;x++)
                        {
                            var c=canvas.GetPixel(x,y);
                            if(c.R>c.G+20 && c.G>c.B+10)orange++;
                            if(c.R>c.G+15 && c.B>c.G+6)pink++;
                        }
                        int red=canvas.GetPixel(hot,hot).R;
                        csv.WriteLine($"{n},{color.Stride},{mask.Stride},{pitch},{changed},{percent},{side},{side<=256},{hot},{hot-side/2},{red},{orange},{pink}");
                        if(n==128)Check(side<=256 && hot==side/2 && red>0 && orange>12 && pink>20,"Compact cursor scale");
                        if(percent==100)Check(red>0 && orange>12 && pink>20,"Unscaled control");
                    }
                }
                finally { DesktopCursor.DeleteObject(info.Mask); DesktopCursor.DeleteObject(info.Color); }
            }
            finally { DesktopCursor.DestroyIcon(icon); }
        }
    }

    static int Simulate(Bitmap source,int pitch,string folder)
    {
        int n=source.Width,changed=0;
        using var distorted=new Bitmap(n,n,PixelFormat.Format32bppPArgb);
        for(int y=0;y<n;y++)for(int x=0;x<n;x++)
        {
            int offset=y*pitch+x;
            var c=offset>=n*n?Color.FromArgb(0):source.GetPixel(offset%n,offset/n);
            if(c.ToArgb()!=source.GetPixel(x,y).ToArgb())changed++;
            distorted.SetPixel(x,y,c);
        }
        if(n==255)
        {
            source.Save(Path.Combine(folder,"pitch-255-correct.png"),ImageFormat.Png);
            distorted.Save(Path.Combine(folder,"pitch-255-simulated.png"),ImageFormat.Png);
        }
        return changed;
    }
}
