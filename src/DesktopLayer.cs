using System.ComponentModel;
using System.Runtime.InteropServices;

namespace DoroCursor;

// Per-pixel-alpha layers never take focus, mouse input or a taskbar slot.
// The orange is the actual OS pointer, so it follows movement even between rendered frames.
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
    readonly nint dc;
    bool visible;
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

    internal void Draw(Renderer renderer,Frame frame,bool fruit=false)
    {
        var anchor=fruit ? frame.Orange : frame.Doro;
        Point center = new((int)MathF.Round(anchor.X),(int)MathF.Round(anchor.Y));
        // A rear-facing bite occludes fruit pixels using the current head
        // depth. Even a stationary pointer needs the pose in the cache key.
        if(previous!=frame)
        {
            Bitmap image=fruit ? renderer.Orange(frame) : effects.Render(renderer,frame);
            var dst=new Point(center.X-image.Width/2,center.Y-image.Height/2);
            var sz=image.Size;
            Point src=default;
            var blend=new Blend { Alpha=255,Format=1 };
            nint surface=DesktopCursor.Surface(image,true);
            nint original=SelectObject(dc,surface);
            try
            {
                if(!UpdateLayeredWindow(Handle,0,ref dst,ref sz,dc,ref src,0,ref blend,2))
                    throw new Win32Exception();
            }
            finally
            {
                SelectObject(dc,original);
                DesktopCursor.DeleteObject(surface);
            }
            previous=frame;
        }
        if(!visible) { ShowWindow(Handle,4); visible=true; }
    }

    internal void Hide()
    {
        if(visible) { ShowWindow(Handle,0); visible=false; }
    }
    public void Dispose()
    {
        Hide();
        effects.Dispose();
        DeleteDC(dc);
        DestroyHandle();
    }
}

// Effects share Doro's click-through surface. Only active bursts need the wider canvas.
internal sealed class PetCanvas : IDisposable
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
    static unsafe void Fade(Bitmap image,float opacity)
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
