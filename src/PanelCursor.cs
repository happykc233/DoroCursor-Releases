using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace DoroCursor;

// Only build an owned HCURSOR. Installation and recovery belong to CursorLease.
internal static class PanelCursor
{
    [DllImport("user32.dll",SetLastError=true)]
    static extern nint CreateIconIndirect(ref DesktopCursor.Shape shape);
    [DllImport("gdi32.dll",SetLastError=true)]
    static extern nint CreateBitmap(int width,int height,uint planes,uint bits,byte[] data);

    internal static nint Make(Bitmap image)
    {
        int n=image.Width;
        if(n!=image.Height ||
            image.PixelFormat is not (PixelFormat.Format32bppArgb or PixelFormat.Format32bppPArgb))
            throw new ArgumentException("Expected a square 32-bit ARGB cursor.",nameof(image));
        const int side=PanelSprite.Side;
        if(n<=side)return Pack(image,side);

        // The alternate role may be a large single fruit or finger, rather
        // than the composited pair. Keep its pixel hotspot at the same index.
        using var resized=new Bitmap(side,side,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(resized))
        {
            g.InterpolationMode=InterpolationMode.HighQualityBilinear;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            PanelSprite.Put(g,image,default,(side-4f)/n);
        }
        return Pack(resized,side);
    }

#if WITH_ASSETS
    // Unpadded controls used only by the private memory-DC comparison.
    internal static nint Unpadded(Bitmap image)=>Pack(image,image.Width);
#endif

    static unsafe nint Pack(Bitmap image,int n)
    {
        // CreateBitmap takes MSB-first bits and WORD-aligned scanlines.
        int stride=checked((n+15)/16*2);
        byte[] mask=new byte[checked(stride*n)];
        Array.Fill(mask,(byte)255);
        using var color=new Bitmap(n,n,PixelFormat.Format32bppArgb);
        int width=image.Width,pad=n/2-width/2;
        var src=image.LockBits(new(0,0,width,width),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try
        {
            var dst=color.LockBits(new(0,0,n,n),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
            try
            {
                for(int y=0;y<n;y++)
                {
                    var output=(uint*)(dst.Scan0+y*dst.Stride);
                    new Span<uint>(output,n).Clear();
                    if((uint)(y-pad)>=(uint)width)continue;
                    var input=(uint*)(src.Scan0+(y-pad)*src.Stride);
                    for(int x=0;x<width;x++)
                    {
                        uint pixel=input[x];
                        // Scrub RGB under zero alpha. On classic AND/XOR paths
                        // the background must survive in both the pad and holes.
                        if((pixel>>24)==0)continue;
                        int col=x+pad;
                        mask[y*stride+(col>>3)]&=(byte)~(0x80>>(col&7));
                        output[col]=pixel;
                    }
                }
            }
            finally { color.UnlockBits(dst); }
        }
        finally { image.UnlockBits(src); }

        var shape=new DesktopCursor.Shape { HotX=n/2,HotY=n/2 };
        try
        {
            shape.Mask=DesktopCursor.Check(CreateBitmap(n,n,1,1,mask));
            shape.Color=DesktopCursor.Surface(color,false);
            return DesktopCursor.Check(CreateIconIndirect(ref shape));
        }
        finally
        {
            if(shape.Color!=0)DesktopCursor.DeleteObject(shape.Color);
            if(shape.Mask!=0)DesktopCursor.DeleteObject(shape.Mask);
        }
    }
}
