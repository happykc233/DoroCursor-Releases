using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace DoroCursor;

internal sealed partial class SettingsWindow
{
    Gallery? gallery;
    internal Gallery Gallery
    {
        get
        {
            if(gallery==null)
            {
                gallery=new Gallery();
                Disposed+=(_,_)=>gallery.Dispose();
            }
            return gallery;
        }
    }
}

// Static frames from the original demonstrations. One transparent atlas per
// settings window, independent of the card size, current group and language.
internal sealed class Gallery : IDisposable
{
    internal const int Count=24,Columns=6;
    internal static Rectangle Cell(int index)=>new(index%Columns*ActionDemo.Width,
        index/Columns*ActionDemo.Height,ActionDemo.Width,ActionDemo.Height);
    internal static Size Size=>new(Columns*ActionDemo.Width,Count/Columns*ActionDemo.Height);
    internal readonly Bitmap Atlas;
    readonly Rectangle[] crops=new Rectangle[Count];
    internal Gallery()
    {
        using var stream=typeof(Gallery).Assembly.GetManifestResourceStream("Gallery.png")
            ??throw new InvalidDataException("Gallery.png");
        using var source=new Bitmap(stream);
        if(source.Size!=Size)throw new InvalidDataException("Gallery.png");
        Atlas=source.Clone(new Rectangle(Point.Empty,Size),PixelFormat.Format32bppPArgb);
        for(int i=0;i<Count;i++)crops[i]=Crop(Atlas,Cell(i));
    }

    internal static unsafe Rectangle Crop(Bitmap image,Rectangle source)
    {
        int left=source.Width,top=source.Height,right=-1,bottom=-1;
        var data=image.LockBits(source,ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        try
        {
            for(int y=0;y<data.Height;y++)
            {
                var row=(uint*)(data.Scan0+y*data.Stride);
                for(int x=0;x<data.Width;x++)
                {
                    if((row[x]>>24)<4)continue;
                    left=Math.Min(x,left);right=Math.Max(x,right);
                    top=Math.Min(y,top);bottom=Math.Max(y,bottom);
                }
            }
        }
        finally{image.UnlockBits(data);}
        if(right<left||bottom<top)throw new InvalidDataException("Empty thumbnail");
        var r=Rectangle.FromLTRB(source.X+left,source.Y+top,source.X+right+1,source.Y+bottom+1);
        r.Inflate(2,2);
        return Rectangle.Intersect(r,source);
    }

    internal void Draw(Graphics g,int index,RectangleF bounds)
    {
        if((uint)index>=Count||bounds.Width<=0||bounds.Height<=0)return;
        var crop=crops[index];
        float scale=Math.Min(bounds.Width/crop.Width,bounds.Height/crop.Height);
        float w=crop.Width*scale,h=crop.Height*scale;
        var target=new RectangleF(bounds.X+(bounds.Width-w)/2,bounds.Y+(bounds.Height-h)/2,w,h);
        var saved=g.Save();
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        g.DrawImage(Atlas,target,crop,GraphicsUnit.Pixel);
        g.Restore(saved);
    }
    public void Dispose()=>Atlas.Dispose();
}
