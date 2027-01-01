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
                gallery=new Gallery(()=>Studio);
                VisibleChanged+=(_,_)=>{if(!Visible)gallery.ReleaseImages();};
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
    Bitmap? atlas;
    readonly Rectangle[] crops=new Rectangle[Count+ActionDemo.PerGroup];
    readonly Bitmap?[] hand=new Bitmap?[ActionDemo.PerGroup];
    readonly Func<Renderer> studio;
    internal Gallery(Func<Renderer> renderer)=>studio=renderer;
    Bitmap LoadAtlas()
    {
        using var stream=typeof(Gallery).Assembly.GetManifestResourceStream("Gallery.png")
            ??throw new InvalidDataException("Gallery.png");
        using var source=new Bitmap(stream);
        if(source.Size!=Size)throw new InvalidDataException("Gallery.png");
        var image=source.Clone(new Rectangle(Point.Empty,Size),PixelFormat.Format32bppPArgb);
        for(int i=0;i<Count;i++)crops[i]=Crop(image,Cell(i));
        return image;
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
        if((uint)index>=crops.Length||bounds.Width<=0||bounds.Height<=0)return;
        Bitmap image;
        if(index<Count)image=atlas??=LoadAtlas();
        else
        {
            int id=index-Count;
            if(hand[id]==null)
            {
                var clip=new HandGallery(id);
                var bitmap=hand[id]=new Bitmap(384,384,PixelFormat.Format32bppPArgb);
                var poster=clip.Sample(clip.PosterSeconds);
                using var canvas=new PetCanvas();
                using(var graphics=Graphics.FromImage(bitmap))
                    clip.Paint(graphics,studio(),canvas,new(0,0,384,384),poster,
                        id==0 ? -(poster.Scene?.BodyYaw??0) : 0);
                crops[index]=Crop(bitmap,new(Point.Empty,bitmap.Size));
            }
            image=hand[id]!;
        }
        var crop=crops[index];
        float scale=Math.Min(bounds.Width/crop.Width,bounds.Height/crop.Height);
        float w=crop.Width*scale,h=crop.Height*scale;
        var target=new RectangleF(bounds.X+(bounds.Width-w)/2,bounds.Y+(bounds.Height-h)/2,w,h);
        var saved=g.Save();
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        g.DrawImage(image,target,crop,GraphicsUnit.Pixel);
        g.Restore(saved);
    }
    // Keep selection and playback state, release full-size thumbnail images
    // when the window goes back to the tray. Draw lazily on the next visit.
    internal void ReleaseImages()
    {
        atlas?.Dispose();
        atlas=null;
        foreach(var b in hand)b?.Dispose();
        Array.Clear(hand);
    }
    public void Dispose()=>ReleaseImages();
}
