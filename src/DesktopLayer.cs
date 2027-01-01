using System.ComponentModel;
using System.Runtime.InteropServices;

namespace DoroCursor;

// Per-pixel-alpha layers never take focus, mouse input or a taskbar slot.
// The same pointer surface tracks the real tip between animation frames.
internal sealed class DesktopLayer : NativeWindow, IDisposable
{
    const int Layered=0x80000, Transparent=0x20, NoActivate=0x08000000, ToolWindow=0x80, Topmost=0x8;
    [StructLayout(LayoutKind.Sequential, Pack=1)]
    struct Blend { public byte Op,Flags,Alpha,Format; }
    [DllImport("gdi32.dll",SetLastError=true)] static extern nint CreateCompatibleDC(nint screen);
    [DllImport("gdi32.dll")] static extern nint SelectObject(nint dc,nint obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(nint dc);
    [DllImport("user32.dll")] static extern bool ShowWindow(nint hwnd,int state);
    [DllImport("user32.dll",SetLastError=true)]
    static extern bool UpdateLayeredWindow(nint hwnd,nint screen,ref Point dst,ref Size sz,nint dc,
        ref Point src,uint key,ref Blend blend,uint flags);
    [DllImport("user32.dll",SetLastError=true)]
    static extern bool SetWindowPos(nint hwnd,nint after,int x,int y,int width,int height,uint flags);
    readonly nint dc;
    // Keep one premultiplied DIB per layer. The DC always owns the same size
    // surface until the visible sprite changes dimensions or the layer closes.
    nint surface,original,bits;
    Size surfaceSize;
    internal int SurfaceBuilds {get;private set;}
    void ReleaseSurface()
    {
        if(surface==0)return;
        SelectObject(dc,original);
        DesktopCursor.DeleteObject(surface);
        surface=original=bits=0;
    }
    unsafe void Upload(Bitmap image)
    {
        var size=image.Size;
        if(surface==0 || surfaceSize!=size){
            ReleaseSurface();
            var header=new DesktopCursor.Header{Size=40,Width=size.Width,Height=-size.Height,Planes=1,Bpp=32};
            surface=DesktopCursor.Check(DesktopCursor.CreateDIBSection(0,ref header,0,out bits,0,0));
            original=SelectObject(dc,surface);
            if(original==0 || original==-1){
                var error=new Win32Exception();
                DesktopCursor.DeleteObject(surface);
                surface=0;
                throw error;
            }
            surfaceSize=size;
            SurfaceBuilds++;
        }
        var data=image.LockBits(new Rectangle(Point.Empty,size),System.Drawing.Imaging.ImageLockMode.ReadOnly,
            System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        try{
            int pitch=size.Width*4;
            if(data.Stride==pitch){
                int bytes=pitch*size.Height;
                Buffer.MemoryCopy((void*)data.Scan0,(void*)bits,bytes,bytes);
            }else for(int y=0;y<size.Height;y++)
                Buffer.MemoryCopy((void*)(data.Scan0+y*data.Stride),(void*)(bits+y*pitch),pitch,pitch);
        }
        finally{image.UnlockBits(data);}
    }
    Point tipOffset,position;
    bool visible;
    internal bool Visible=>visible;
#if WITH_ASSETS
    // Tests can capture the exact submitted layer without reading the desktop.
    internal Action<Bitmap,Point>? Presented {get;set;}
    internal unsafe bool MatchesUpload(Bitmap image)
    {
        if(surface==0 || image.Size!=surfaceSize)return false;
        var data=image.LockBits(new Rectangle(Point.Empty,image.Size),System.Drawing.Imaging.ImageLockMode.ReadOnly,
            System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        try{
            int width=surfaceSize.Width*4;
            for(int y=0;y<surfaceSize.Height;y++){
                var source=new ReadOnlySpan<byte>((void*)(data.Scan0+y*data.Stride),width);
                if(!source.SequenceEqual(new ReadOnlySpan<byte>((void*)(bits+y*width),width)))return false;
            }
            return true;
        } finally {image.UnlockBits(data);}
    }
#endif
    Frame? previous;
    readonly PetCanvas effects=new();

    internal DesktopLayer(string caption = "DoroCursor.Layer")
    {
        CreateHandle(new CreateParams
        {
            Caption=caption,
            Style=unchecked((int)0x80000000),
            ExStyle=Layered|Transparent|NoActivate|ToolWindow|Topmost
        });
        dc=DesktopCursor.Check(CreateCompatibleDC(0));
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg==0x84) { m.Result=-1; return; } // HTTRANSPARENT
        if (m.Msg==0x21) { m.Result=3; return; }  // MA_NOACTIVATE
        base.WndProc(ref m);
    }

    internal void Draw(Renderer renderer,Frame frame,bool fruit=false,Bitmap? custom=null, System.Numerics.Vector2? origin=null)
    {
        var anchor=origin??(fruit ? frame.Orange : frame.Doro);
        Point center = new((int)MathF.Round(anchor.X),(int)MathF.Round(anchor.Y));
        // An ordinary orange can reuse its last pixels while Doro moves.
        // Keep the deformation path separate: bite occlusion depends on pose.
        if(fruit && custom==null && visible && previous is Frame last &&
            !Desktop.LayeredOrange(last) && !Desktop.LayeredOrange(frame) &&
            last.OrangeWidth==frame.OrangeWidth && last.Opacity==frame.Opacity &&
            last.Squash==frame.Squash && last.CenterDot==frame.CenterDot)
        {
            AlignTip(center);
            previous=frame;
            return;
        }
        // A rear-facing bite occludes fruit pixels using the current head
        // depth. Even a stationary pointer needs the pose in the cache key.
        if(custom!=null||previous!=frame)
        {
            Bitmap image=custom??(fruit ? renderer.Orange(frame) : effects.Render(renderer,frame));
            var dst=new Point(center.X-image.Width/2,center.Y-image.Height/2);
            var sz=image.Size;
            Point src=default;
            var blend=new Blend { Alpha=255,Format=1 };
            Upload(image);
            if(!UpdateLayeredWindow(Handle,0,ref dst,ref sz,dc,ref src,0,ref blend,2))
                throw new Win32Exception();
            position=dst;
            tipOffset=new(dst.X-(int)MathF.Round(frame.Orange.X),dst.Y-(int)MathF.Round(frame.Orange.Y));
#if WITH_ASSETS
            Presented?.Invoke(image,dst);
#endif
            previous=custom==null?frame:null;
        }
        if(!visible) { ShowWindow(Handle,4); visible=true; }
    }

    internal bool TryRaise()
    {
        const uint KeepSize=1,KeepPosition=2,NoActivation=16,KeepOwnerOrder=512;
        return SetWindowPos(Handle,-1,0,0,0,0,KeepSize|KeepPosition|NoActivation|KeepOwnerOrder);
    }

    // Between model ticks translate the existing surface. Use the absolute
    // physical hotspot, never an accumulated or predicted movement delta.
    internal void AlignTip(Point tip)
    {
        Point next=new(tip.X+tipOffset.X,tip.Y+tipOffset.Y);
        if(!visible || next==position)return;
        const uint NoSize=1,NoZOrder=4,NoActivation=16;
        if(!SetWindowPos(Handle,0,next.X,next.Y,0,0,NoSize|NoZOrder|NoActivation))
            throw new Win32Exception();
        position=next;
        if(previous is Frame cached && !Desktop.LayeredOrange(cached))
            previous=cached with {Orange=new(tip.X,tip.Y)};
        else previous=null;
    }

    // Resolve occlusion on one surface so window z-order cannot flatten the paws.
    Bitmap? pair;
    internal void DrawGrip(Renderer renderer,Shot scene,Bitmap hand)
    {
        var f=scene.Model;
        var pet=effects.Actor(renderer,scene);
        var offset=System.Numerics.Vector2.Abs(renderer.Finger.Centre-f.Doro);
        int half=Math.Max(pet.Width/2,(int)Math.Ceiling(Math.Max(offset.X,offset.Y))+hand.Width/2+2);
        half=(half+31)&~31;
        if(pair==null||pair.Width<2*half+1){
            pair?.Dispose();
            pair=new(2*half+1,2*half+1,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        }
        half=pair.Width/2;
        using(var g=Graphics.FromImage(pair))
        {
            g.Clear(Color.Transparent);
            g.TranslateTransform(half-MathF.Round(f.Doro.X),half-MathF.Round(f.Doro.Y));
            Renderer.PaintAt(g,hand,renderer.Finger.Centre);
            Renderer.PaintAt(g,pet,f.Doro);
        }
        Draw(renderer,f,custom:pair);
    }
    internal void DrawActor(Renderer renderer,Shot scene)=>Draw(renderer,scene.Model,custom:effects.Actor(renderer,scene));

    internal void Hide()
    {
        if(visible) { ShowWindow(Handle,0); visible=false; }
    }
    public void Dispose()
    {
        Hide();
        pair?.Dispose();
        effects.Dispose();
        ReleaseSurface();
        DeleteDC(dc);
        DestroyHandle();
    }
}

// Effects share Doro's click-through surface. Only active bursts need the wider canvas.
internal sealed partial class PetCanvas : IDisposable
{
    Bitmap? paint;
    internal Bitmap Render(Renderer renderer,Frame f)
    {
        if(!SleepGlyph.Visible(f) && f.HeartAge<0 && f.GripAge<.21f && f.StunAge<.43f && !OrbitPose.ShowStars(f.SitAge)) return renderer.Doro(f);
        var pet=renderer.Doro(f with {DoroOpacity=1});
        int half=(int)MathF.Ceiling(f.DoroHeight*1.56f);
        if(paint==null || paint.Width!=half*2+1)
        {
            paint?.Dispose();
            paint=new(half*2+1,half*2+1,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        }
        using(var g=Graphics.FromImage(paint))
        {
            g.Clear(Color.Transparent);
            g.DrawImageUnscaled(pet,half-pet.Width/2,half-pet.Height/2);
            g.TranslateTransform(half-f.Doro.X,half-f.Doro.Y);
            Effects.Draw(g,f);
        }
        if(f.DoroOpacity<1)Fade(paint,f.DoroOpacity);
        return paint;
    }
    // Scale premultiplied colour and alpha once, after compositing the hearts,
    // sweat or stars. Overlapping artwork keeps the same apparent opacity.
    internal static unsafe void Fade(Bitmap image,float opacity)
    {
        uint factor=(uint)Math.Clamp(MathF.Round(opacity*256),0,256);
        var bits=image.LockBits(new(Point.Empty,image.Size),System.Drawing.Imaging.ImageLockMode.ReadWrite,image.PixelFormat);
        try
        {
            for(int row=0;row<bits.Height;row++)
            {
                uint* line=(uint*)(bits.Scan0+row*bits.Stride);
                for(int x=0;x<bits.Width;x++)
                {
                    uint pixel=line[x];
                    if(pixel==0)continue;
                    uint rb=((pixel&0x00ff00ff)*factor+0x00800080)>>8;
                    uint ag=(((pixel>>8)&0x00ff00ff)*factor+0x00800080);
                    line[x]=(rb&0x00ff00ff)|(ag&0xff00ff00);
                }
            }
        }
        finally{image.UnlockBits(bits);}
    }
    public void Dispose()=>paint?.Dispose();
}
