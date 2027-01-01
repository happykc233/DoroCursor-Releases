using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using static DoroCursor.WindowQA;
namespace DoroCursor;

// Two private HCURSORs, never installed. The fallback uses the actual planes
// returned by GetIconInfo and GDI's AND/XOR operations on memory DCs only.
internal static class MaskTests
{
    [DllImport("user32.dll")]
    static extern bool DrawIconEx(nint dc,int x,int y,nint icon,int w,int h,uint step,nint brush,int flags);
    [DllImport("gdi32.dll")] static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")] static extern nint SelectObject(nint dc,nint bitmap);
    [DllImport("gdi32.dll")] static extern bool BitBlt(nint dst,int x,int y,int w,int h,nint src,int sx,int sy,uint op);
    [DllImport("gdi32.dll")] static extern int GetBitmapBits(nint image,int bytes,[Out]byte[] bits);

    [StructLayout(LayoutKind.Sequential)]
    struct NativeBitmap
    {
        public int Type,Width,Height,Stride;
        public ushort Planes,Depth;
        public nint Bits;
    }
    [DllImport("gdi32.dll")] static extern int GetObjectW(nint image,int bytes,out NativeBitmap info);

    static void Classic(nint dst,int x,int y,DesktopCursor.Shape shape)
    {
        const uint SrcAnd=0x008800c6,SrcInvert=0x00660046;
        nint src=DesktopCursor.Check(CreateCompatibleDC(dst));
        try
        {
            nint original=DesktopCursor.Check(SelectObject(src,shape.Mask));
            try
            {
                Check(BitBlt(dst,x,y,3,3,src,0,0,SrcAnd),"AND plane");
                if(shape.Color!=0)DesktopCursor.Check(SelectObject(src,shape.Color));
                Check(BitBlt(dst,x,y,3,3,src,0,shape.Color==0?3:0,SrcInvert),"XOR plane");
            }
            finally { SelectObject(src,original); }
        }
        finally { DeleteDC(src); }
    }

    internal static int Run(string folder)=>InstanceTests.OnPrivateDesktop((_,_)=>{
        using var log=new StreamWriter(Path.Combine(folder,"mask.csv")){AutoFlush=true};
        log.WriteLine("cursor,path,background,hotX,hotY,colorPlane,changedPixels,blackPixels");
        using var blank=DesktopCursor.Blank();
        using var font=new Font("Microsoft YaHei UI",21,GraphicsUnit.Pixel);
        foreach(bool current in new[]{false,true})
        {
            var handle=current?DesktopCursor.Transparent():DesktopCursor.Make(blank);
            try
            {
                Check(DesktopCursor.GetIconInfo(handle,out var shape),"Private cursor inspection");
                try
                {
                    Check(shape.Icon==0 && shape.HotX==1 && shape.HotY==1,"Cursor hotspot");
                    Check(GetObjectW(shape.Mask,Marshal.SizeOf<NativeBitmap>(),out var mask)!=0 &&
                        mask.Width==3 && mask.Height==(current?6:3) && mask.Depth==1,"Mask dimensions");
                    if(current){
                        var bits=new byte[12];
                        Check(shape.Color==0 && GetBitmapBits(shape.Mask,bits.Length,bits)==bits.Length,"Monochrome cursor");
                        for(int row=0;row<6;row++)
                            Check((bits[row*2]&0xe0)==(row<3?0xe0:0),"Unexpected mask bits");
                    }
                    foreach(var bg in new[]{"white","dark","text"})
                    foreach(bool classic in new[]{false,true})
                    {
                        using var before=new Bitmap(72,36,PixelFormat.Format24bppRgb);
                        using(var g=Graphics.FromImage(before)){
                            g.Clear(bg=="dark"?Color.FromArgb(27,32,40):Color.White);
                            if(bg=="text")g.DrawString("小手区",font,Brushes.DarkSlateBlue,new PointF(2,3));
                        }
                        if(bg=="text"){
                            var colors=new HashSet<int>();
                            for(int y=17;y<=19;y++)
                            for(int x=35;x<=37;x++)colors.Add(before.GetPixel(x,y).ToArgb());
                            Check(colors.Count>1,"Text test missed the glyph");
                        }
                        using var after=(Bitmap)before.Clone();
                        using(var g=Graphics.FromImage(after)){
                            nint dc=g.GetHdc();
                            try {
                                int x=36-shape.HotX,y=18-shape.HotY;
                                if(classic)Classic(dc,x,y,shape);
                                else Check(DrawIconEx(dc,x,y,handle,0,0,0,0,3),"DI_NORMAL");
                            }
                            finally { g.ReleaseHdc(dc); }
                        }
                        int changed=0,black=0;
                        for(int y=0;y<after.Height;y++)
                        for(int x=0;x<after.Width;x++){
                            int pixel=after.GetPixel(x,y).ToArgb();
                            if(pixel==before.GetPixel(x,y).ToArgb())continue;
                            changed++;
                            if((pixel&0xffffff)==0)black++;
                        }
                        log.WriteLine($"{(current?"mono":"alpha1")},{(classic?"AND-XOR":"DI_NORMAL")},{bg},{shape.HotX},{shape.HotY},{shape.Color!=0},{changed},{black}");
                        if(current)Check(changed==0,"Transparent cursor altered the background");
                        if(!current&&classic&&bg=="white")Check(black>=8,"Baseline mask fallback was not exercised");
                    }
                }
                finally {
                    DesktopCursor.DeleteObject(shape.Mask);
                    if(shape.Color!=0)DesktopCursor.DeleteObject(shape.Color);
                }
            }
            finally { DesktopCursor.DestroyIcon(handle); }
        }
    });
}
