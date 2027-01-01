using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;

namespace DoroCursor;

// One borrowed surface for panels above the two click-through windows.
// Only the presentation is compacted. Never feed its coordinates into physics.
internal sealed class PanelSprite : IDisposable
{
    // Both cursor roles use 512-byte BGRA rows and an integer hotspot. Even
    // when drawn at twice the size, the resulting surface fits in 256 pixels.
    internal const int Side=128, Hotspot=Side/2;
    const int Room=Hotspot-4;
    readonly Bitmap sprite=new(Side,Side,PixelFormat.Format32bppPArgb);
    readonly PetCanvas canvas=new();

    // Raster margins are intentionally generous, especially for effects and
    // pulled fruit. Fit the visible samples, not the transparent margins.
    static unsafe (Vector2 Lo,Vector2 Hi) Ink(Bitmap source)
    {
        int w=source.Width,h=source.Height,x0=w,y0=h,x1=-1,y1=-1;
        var data=source.LockBits(new(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        try
        {
            for(int y=0;y<h;y++)
            {
                uint* row=(uint*)(data.Scan0+y*data.Stride);
                for(int x=0;x<w;x++)
                {
                    if((row[x]>>24)==0)continue;
                    x0=Math.Min(x0,x); x1=Math.Max(x1,x);
                    y0=Math.Min(y0,y); y1=y;
                }
            }
        }
        finally { source.UnlockBits(data); }
        if(x1<0)return default;
        return (new(x0-w/2,y0-h/2),new(x1-w/2,y1-h/2));
    }

    static float RadiusOf(Vector2 lo,Vector2 hi)
    {
        var span=Vector2.Max(Vector2.Abs(lo),Vector2.Abs(hi));
        return Math.Max(span.X,span.Y);
    }

    // Both Windows roles carry the very same companion pose and offset.
    // Do not bake a stale hand action, a distant chase or a stretched fruit
    // into the inactive role. Windows can select it between samples.
    internal Bitmap Companion(Renderer renderer,Frame model,bool hand)
    {
        int height=Math.Min(model.DoroHeight,60);
        var pose=new Frame(new(-height,-.82f*height),default,new Pose(Yaw:1.06f),
            height,Math.Min(model.OrangeWidth,24),model.Opacity,CenterDot:model.CenterDot);
        return Draw(renderer,pose,null,hand?renderer.DrawFinger(pose,0,false):null);
    }

    internal Bitmap Draw(Renderer renderer,Frame frame,Shot? scene,Bitmap? hand)
    {
        var pointer=hand??renderer.Orange(frame);
        var actor=scene is Shot shot ? canvas.Actor(renderer,shot) :
            canvas.Render(renderer,Presentation.ForDisplay(frame));
        var origin=Vector2.Round(frame.Orange);
        var tip=hand==null ? Vector2.Zero : Vector2.Round(renderer.Finger.Centre)-origin;
        var body=Vector2.Round(frame.Doro)-origin;
        var (lo,hi)=Ink(actor);
        var (start,end)=Ink(pointer);
        start+=tip; end+=tip;
        bool grip=hand!=null && scene is {Hanging:>=.75f};

        // Fixed size budgets keep a turn or a breathing pose from resizing
        // the tip. Reserve the full hand-to-feet length throughout a grip.
        bool joined=hand!=null ? scene is {Hanging:>0} : frame.GripAge>=0;
        float pointerSize=hand!=null ? .62f*HandAnchors.Size(frame.OrangeWidth) : .7f*frame.OrangeWidth;
        float scale,pointerScale;
        if(joined)
        {
            float envelope=hand!=null ? 1.22f*frame.DoroHeight+pointerSize : frame.DoroHeight+pointerSize;
            float extent=Math.Max(RadiusOf(lo+body,hi+body),RadiusOf(start,end));
            scale=pointerScale=Math.Min(1,Room/Math.Max(envelope,extent));
        }
        else
        {
            // Compact only the chase distance, keeping a small separate
            // pointer at its native scale even when Doro is far away.
            // The fruit surrounds the hotspot on both sides. Cap its width
            // to keep the face alongside it visible at the largest setting.
            float limit=hand==null?Math.Min(1,30f/frame.OrangeWidth):1;
            pointerScale=Math.Min(limit,Room/Math.Max(pointerSize,RadiusOf(start,end)));
            scale=Math.Min(1,Room/Math.Max(1.62f*frame.DoroHeight,RadiusOf(lo,hi)));
            float reach=Math.Max(0,Room/scale-RadiusOf(lo,hi));
            float distance=Math.Max(Math.Abs(body.X),Math.Abs(body.Y));
            if(distance>reach)body*=reach/distance;
        }
        using var g=Graphics.FromImage(sprite);
        g.Clear(Color.Transparent);
        g.InterpolationMode=InterpolationMode.HighQualityBilinear;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        // Actor has already masked hidden paw samples against the hand depth.
        if(grip)Put(g,pointer,tip,pointerScale);
        Put(g,actor,body,scale);
        if(!grip)Put(g,pointer,tip,pointerScale);
        return sprite;
    }

    internal static void Put(Graphics g,Bitmap image,Vector2 delta,float scale)
    {
        if(scale==1)
        {
            Renderer.PaintAt(g,image,new Vector2(Hotspot)+delta);
            return;
        }
        // Scale about the centre of the indexed hotspot pixel (64.5), not
        // the geometric midpoint between pixels 63 and 64.
        var anchor=new Vector2(image.Width/2+.5f,image.Height/2+.5f);
        var at=new Vector2(Hotspot+.5f)+(delta-anchor)*scale;
        g.DrawImage(image,new RectangleF(at.X,at.Y,image.Width*scale,image.Height*scale),
            new RectangleF(0,0,image.Width,image.Height),GraphicsUnit.Pixel);
    }

    public void Dispose(){ sprite.Dispose(); canvas.Dispose(); }
}
