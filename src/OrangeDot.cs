using System.Drawing.Imaging;

namespace DoroCursor;

// Small utilities that render just the original GLB icon omit this overlay.
internal sealed partial class Renderer
{
    static partial void DrawCenter(Bitmap image,int width)=>OrangeDot.Draw(image,width);
}

internal static class OrangeDot
{
    // The unscaled model width controls readability. The hotspot is always an integer pixel.
    internal static unsafe void Draw(Bitmap image, int orangeWidth)
    {
        float size=Math.Clamp((orangeWidth-16)/48f,0,1);
        float white=1.30f+1.70f*size;
        float rim=white+.85f+.15f*size;
        int radius=(int)MathF.Ceiling(rim+.5f);
        var region=new Rectangle(image.Width/2-radius,image.Height/2-radius,2*radius+1,2*radius+1);
        var pixels=image.LockBits(region,ImageLockMode.ReadWrite,PixelFormat.Format32bppPArgb);
        try
        {
            for(int y=-radius;y<=radius;y++)
            {
                byte* p=(byte*)pixels.Scan0+(y+radius)*pixels.Stride;
                for(int x=-radius;x<=radius;x++,p+=4)
                {
                    float distance=MathF.Sqrt(x*x+y*y);
                    float cover=Math.Clamp(rim+.5f-distance,0,1);
                    if(cover<=0)continue;
                    // Areas are disjoint. Keep the surrounding colour premultiplied and the core opaque.
                    float body=Math.Clamp(white+.5f-distance,0,1);
                    float edge=.88f*(cover-body);
                    float keep=1-body-edge;
                    p[0]=(byte)(p[0]*keep+255*body+40*edge+.5f);
                    p[1]=(byte)(p[1]*keep+255*body+42*edge+.5f);
                    p[2]=(byte)(p[2]*keep+255*body+70*edge+.5f);
                    p[3]=(byte)(p[3]*keep+255*(body+edge)+.5f);
                }
            }
        }
        finally { image.UnlockBits(pixels); }
    }
}
