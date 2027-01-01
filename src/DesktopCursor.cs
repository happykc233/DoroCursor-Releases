using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DoroCursor;

// Only OCR_NORMAL and OCR_HAND are eligible for replacement.
internal sealed class DesktopCursor : IDisposable
{
    internal const int Normal = 32512, Hand = 32649;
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
    internal static extern nint CreateDIBSection(nint dc,ref Header info,uint usage,out nint dst,nint section,uint offset);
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

    // Reloading the scheme preserves cursor alpha, scaling and animations.
    // On failure try both backups, even if the first slot cannot be reset.
    internal static bool RecoverSlots(Func<bool> reload,Func<int,bool> reset) =>
        reload() || (reset(Normal) & reset(Hand));

    sealed class Originals : IDisposable
    {
        readonly nint arrow,hand;
        internal Originals()
        {
            arrow=Check(CopyIcon(Arrow));
            try { hand=Check(CopyIcon(Check(LoadCursor(0,Hand)))); }
            catch { DestroyIcon(arrow); throw; }
        }

        bool Reset(int slot)
        {
            nint duplicate=CopyIcon(slot==Normal ? arrow : hand);
            return duplicate!=0 && SetSystemCursor(duplicate,(uint)slot);
        }

        internal bool Recover()=>RecoverSlots(()=>SystemParametersInfo(0x0057,0,0,0),Reset);

        public void Dispose()
        {
            DestroyIcon(hand);
            DestroyIcon(arrow);
        }
    }

    const string Prefix = @"Local\DoroCursor.restore.";
    readonly string id = Guid.NewGuid().ToString("N");
    readonly EventWaitHandle ready, armed, stop, pulse, expired;
    readonly Originals saved;
    readonly Process guard;
    bool closed;
    internal CursorLease Lease {get;}

    internal DesktopCursor()
    {
        string key = Prefix + id;
        ready = new(false,EventResetMode.ManualReset,key+".ready");
        armed = new(false,EventResetMode.ManualReset,key+".armed");
        stop = new(false,EventResetMode.ManualReset,key+".stop");
        pulse = new(false,EventResetMode.AutoReset,key+".pulse");
        expired = new(false,EventResetMode.ManualReset,key+".expired");
        try
        {
            saved=new Originals();
            var start = new ProcessStartInfo(Environment.ProcessPath!) {
                UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden,
                ArgumentList = { GuardFlag, Environment.ProcessId.ToString(), id }
            };
            guard = Process.Start(start) ?? throw new InvalidOperationException("无法启动指针保护。");
            if (!ready.WaitOne(8000) || guard.HasExited)
                throw new InvalidOperationException("无法确认指针恢复保护，已保留原指针。");
            Lease=new CursorLease(armed,copy=>Replace(copy,Normal),saved.Recover,copy=>Replace(copy,Hand));
        }
        catch
        {
            stop.Set();
            guard?.Dispose();
            saved?.Dispose();
            ready.Dispose(); armed.Dispose(); stop.Dispose(); pulse.Dispose(); expired.Dispose();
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
            using var pulse = EventWaitHandle.OpenExisting(key+".pulse");
            using var expired = EventWaitHandle.OpenExisting(key+".expired");
            using var saved=new Originals();
            ready.Set();
            return WatchLease(()=>stop.WaitOne(100) || owner.HasExited,armed,pulse,expired,
                ()=>Environment.TickCount64,saved.Recover);
        }
        catch { return 2; }
    }

    // EnsureProtection runs on the UI thread about every 350 ms. A paused
    // session is disarmed, so it has no deadline. A hang during installation
    // also counts: armed is set by the owner before the native call.
    internal const int HeartbeatLimitMs=5000;
    internal static int WatchLease(Func<bool> stopped,WaitHandle armed,WaitHandle pulse,
        EventWaitHandle expired,Func<long> milliseconds,Func<bool> recover)
    {
        long? lastPulse=null;
        while(!stopped())
        {
            if(!armed.WaitOne(0)){lastPulse=null;continue;}
            long now=milliseconds();
            if(pulse.WaitOne(0) || !lastPulse.HasValue)lastPulse=now;
            if(now-lastPulse.Value<HeartbeatLimitMs)continue;
            // Invalidate first. A late UI tick must never reclaim this lease.
            expired.Set();
            break;
        }
        if(!armed.WaitOne(0))return 0;
        for(int attempt=0;attempt<3;attempt++)
        {
            if(attempt>0)Thread.Sleep(100);
            if(recover())return 0;
        }
        return 1;
    }

    void Replace(nint copy,uint slot)=>
        GuardedInstall(copy,slot,guard.HasExited,pulse,expired,SetSystemCursor);

    internal static void GuardedInstall(nint copy,uint slot,bool guardExited,
        EventWaitHandle pulse,WaitHandle expired,Func<nint,uint,bool> install)
    {
        if(guardExited || expired.WaitOne(0))
        {
            DestroyIcon(copy); // Never handed to the operating system.
            throw new InvalidOperationException("指针保护已停止，无法替换指针。");
        }
        pulse.Set();
        if(!install(copy,slot))throw new Win32Exception();
        // The syscall itself could have stalled across the deadline. Propagate
        // the fault so DesktopSession restores once more before leaving.
        if(expired.WaitOne(0))throw new InvalidOperationException("指针保护已超时。");
    }

    internal void EnsureProtection()
    {
        if(guard.HasExited || expired.WaitOne(0))
        {
            Restore();
            throw new InvalidOperationException("指针保护已停止，已还原鼠标。");
        }
        pulse.Set();
    }

    // A monochrome cursor has two stacked 1-bpp planes, with each scanline
    // padded to a WORD. For all nine pixels (background AND 1) XOR 0 is
    // unchanged, including when the compositor ignores an alpha channel.
    internal static nint Transparent()
    {
        byte[] planes=[255,255, 255,255, 255,255, 0,0, 0,0, 0,0];
        var shape=new Shape { HotX=1,HotY=1,Mask=Check(CreateBitmap(3,6,1,1,planes)) };
        try { return Check(CreateIconIndirect(ref shape)); }
        finally { DeleteObject(shape.Mask); }
    }

    // Previous color cursor used only as a regression baseline.
    internal static Bitmap Blank()
    {
        var mask=new Bitmap(3,3,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        mask.SetPixel(1,1,Color.FromArgb(1,251,135,10));
        return mask;
    }

    internal void Restore()=>Lease.Restore();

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
            saved.Dispose();
            ready.Dispose(); armed.Dispose(); stop.Dispose(); pulse.Dispose(); expired.Dispose();
        }
    }
}
