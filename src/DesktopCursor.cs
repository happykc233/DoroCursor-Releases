using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DoroCursor;

// Only OCR_NORMAL is replaced. The shared handle stays under Windows' control: all
// other cursors (including text, links and resize arrows) are left untouched.
internal sealed class DesktopCursor : IDisposable
{
    internal const int Normal = 32512;
    internal const string GuardFlag = "--cursor-guard";

    [StructLayout(LayoutKind.Sequential)]
    internal struct Shape
    {
        public int Icon, HotX, HotY;
        public nint Mask, Color;
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Current
    {
        public int Size, Flags;
        public nint Handle;
        public Point Position;
    }
    [DllImport("user32.dll", SetLastError=true)]
    internal static extern nint LoadCursor(nint instance, nint id);
    [DllImport("user32.dll", SetLastError=true)]
    internal static extern bool GetCursorInfo(ref Current info);
    [DllImport("user32.dll", SetLastError=true)]
    internal static extern bool GetIconInfo(nint icon, out Shape info);
    [DllImport("user32.dll", SetLastError=true)]
    static extern nint CreateIconIndirect(ref Shape info);
    [DllImport("user32.dll", SetLastError=true)]
    internal static extern nint CopyIcon(nint source);
    [DllImport("user32.dll", SetLastError=true)]
    internal static extern bool DestroyIcon(nint icon);
    [DllImport("user32.dll", SetLastError=true)]
    internal static extern bool SetSystemCursor(nint cursor, uint id);
    [DllImport("user32.dll", SetLastError=true)]
    static extern bool SystemParametersInfo(uint action, uint param, nint data, uint flags);
    [DllImport("gdi32.dll", SetLastError=true)]
    static extern nint CreateBitmap(int width, int height, uint planes, uint bits, byte[] data);
    [DllImport("gdi32.dll")]
    internal static extern bool DeleteObject(nint value);

    internal static nint Check(nint value) => value != 0 ? value : throw new Win32Exception();
    internal static nint Arrow => Check(LoadCursor(0, Normal));
    internal static Current Read()
    {
        var info = new Current { Size = Marshal.SizeOf<Current>() };
        return GetCursorInfo(ref info) ? info : default;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Header
    {
        public int Size,Width,Height;
        public short Planes,Bpp;
        public int Compression,SizeImage,Xpels,Ypels,Used,Important;
    }
    [DllImport("gdi32.dll", SetLastError=true)]
    static extern nint CreateDIBSection(nint dc,ref Header info,uint usage,out nint dst,nint section,uint offset);
    internal static unsafe nint Surface(Bitmap image,bool premultiplied)
    {
        var header = new Header { Size = 40, Width = image.Width, Height = -image.Height, Planes=1, Bpp=32 };
        var format = premultiplied ? System.Drawing.Imaging.PixelFormat.Format32bppPArgb : System.Drawing.Imaging.PixelFormat.Format32bppArgb;
        var data=image.LockBits(new Rectangle(Point.Empty,image.Size),System.Drawing.Imaging.ImageLockMode.ReadOnly,format);
        try
        {
            nint surface=Check(CreateDIBSection(0,ref header,0,out var target,0,0));
            int bytes=image.Width*4;
            for (int i=0; i<image.Height; i++)
                Buffer.MemoryCopy((void*)(data.Scan0+i*data.Stride),(void*)(target+i*bytes),bytes,bytes);
            return surface;
        }
        finally { image.UnlockBits(data); }
    }

    internal static nint Make(Bitmap image)
    {
        // Odd-sized texture and an integer hotspot keep the centre in the same
        // physical pixel for all widths. The original alpha is premultiplied.
        int w = image.Width, h = image.Height;
        var native = new Shape { HotX = w / 2, HotY = h / 2 };
        try
        {
            native.Mask = Check(CreateBitmap(w,h,1,1,new byte[((w+15)/16)*2*h]));
            native.Color = Surface(image,false);
            return Check(CreateIconIndirect(ref native));
        }
        finally
        {
            if (native.Color != 0) DeleteObject(native.Color);
            if (native.Mask != 0) DeleteObject(native.Mask);
        }
    }

    // Windows re-reads the active cursor scheme including scaling and animations. A manually copied arrow can lose the alpha channel on high-DPI cursor schemes.
    internal static bool Recover(nint original)
    {
        if (SystemParametersInfo(0x0057,0,0,0)) return true;
        nint duplicate = CopyIcon(original);
        return duplicate != 0 && SetSystemCursor(duplicate, Normal);

    }

    const string Prefix = @"Local\DoroCursor.restore.";
    readonly string id = Guid.NewGuid().ToString("N");
    readonly EventWaitHandle ready, armed, stop;
    readonly nint saved;
    readonly Process guard;
    bool installed, closed;
    (int Size, float Opacity, float Squash, bool Dot) last;

    internal DesktopCursor()
    {
        saved = Check(CopyIcon(Arrow));
        string key = Prefix + id;
        ready = new(false,EventResetMode.ManualReset,key+".ready");
        armed = new(false,EventResetMode.ManualReset,key+".armed");
        stop = new(false,EventResetMode.ManualReset,key+".stop");
        try
        {
            var start = new ProcessStartInfo(Environment.ProcessPath!) {
                UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden,
                ArgumentList = { GuardFlag, Environment.ProcessId.ToString(), id }
            };
            guard = Process.Start(start) ?? throw new InvalidOperationException("无法启动指针保护。");
            if (!ready.WaitOne(8000) || guard.HasExited)
                throw new InvalidOperationException("无法确认指针恢复保护，已保留原指针。");
        }
        catch
        {
            stop.Set();
            guard?.Dispose();
            DestroyIcon(saved);
            ready.Dispose(); armed.Dispose(); stop.Dispose();
            throw;
        }
    }

    internal static int Watch(int pid,string id)
    {
        try
        {
            if(pid==Environment.ProcessId) return 2;
            using var owner = Process.GetProcessById(pid);
            if (!string.Equals(owner.MainModule?.FileName,Environment.ProcessPath,
                StringComparison.OrdinalIgnoreCase)) return 2;
            string key = Prefix + id;
            using var ready = EventWaitHandle.OpenExisting(key+".ready");
            using var armed = EventWaitHandle.OpenExisting(key+".armed");
            using var stop = EventWaitHandle.OpenExisting(key+".stop");
            nint saved = Check(CopyIcon(Arrow));
            try
            {
                ready.Set();
                while (!stop.WaitOne(100) && !owner.HasExited) { }
                return !armed.WaitOne(0) || Recover(saved) ? 0 : 1;
            }
            finally { DestroyIcon(saved); }
        }
        catch { return 2; }
    }

    internal void EnsureProtection()
    {
        if (guard.HasExited)
        {
            Restore();
            throw new InvalidOperationException("指针保护已停止，已还原鼠标。");
        }
    }

    internal void Show(Renderer renderer, Frame frame)
    {
        var key = (frame.OrangeWidth,frame.Opacity,frame.Squash,frame.CenterDot);
        if (installed && key == last) return;
        Install(Make(renderer.Orange(frame)));
        last = key;
    }

    internal static Bitmap Blank()
    {
        // A non-zero alpha pixel identifies this as an alpha cursor even to old
        // monochrome-mask fallback paths. It is at the orange's exact centre.
        var mask=new Bitmap(3,3,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        mask.SetPixel(1,1,Color.FromArgb(1,251,135,10));
        return mask;
    }

    internal void UseLayer()
    {
        if(installed && last.Size==0) return;
        using var empty=Blank();
        Install(Make(empty));
        last=default;
    }

    internal void Install(nint copy)
    {
        // Arm before the system call to cover termination between the two.
        armed.Set();
        if (!SetSystemCursor(copy,Normal)) throw new Win32Exception();
        installed = true;
    }

    internal void Restore()
    {
        if (installed && !Recover(saved)) throw new Win32Exception();
        installed = false;
        armed.Reset();
    }

    public void Dispose()
    {
        if (closed) return;
        closed = true;
        try { Restore(); }
        finally
        {
            stop.Set();
            guard.WaitForExit(2500);
            guard.Dispose();
            DestroyIcon(saved);
            ready.Dispose(); armed.Dispose(); stop.Dispose();
        }
    }
}
