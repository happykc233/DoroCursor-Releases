using System.Runtime.InteropServices;
namespace DoroCursor;

/// <summary>
/// Windows mouse raw-input button notifications wake the same sampler as the render timer.
/// Do not suppress legacy mouse messages. No keyboard registration, hooks or synthetic input.
/// </summary>
internal sealed class PointerFeed : NativeWindow, IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct Device
    {
        public ushort Page,Usage;
        public uint Flags;
        public nint Target;
    }
    [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(ref Device list,uint count,int size);
    [DllImport("user32.dll")] static extern unsafe uint GetRawInputData(nint handle,uint command,byte* dst,ref uint size,uint headerSize);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    readonly Action<bool> edge;
    readonly bool registered;
    public bool Down => GetAsyncKeyState(SystemInformation.MouseButtonsSwapped?2:1)<0;
    public bool OtherButton=>GetAsyncKeyState(4)<0 || GetAsyncKeyState(5)<0 || GetAsyncKeyState(6)<0;
    public bool Right => GetAsyncKeyState(SystemInformation.MouseButtonsSwapped?1:2)<0;
    internal PointerFeed(Action<bool> onEdge)
    {
        edge=onEdge;
        CreateHandle(new CreateParams{Parent=new nint(-3)});
        var input=new Device {Page=1,Usage=2,Flags=0x100,Target=Handle};
        registered=RegisterRawInputDevices(ref input,1,Marshal.SizeOf<Device>());
    }
    protected override unsafe void WndProc(ref Message m)
    {
        if(m.Msg==0xff)
        {
            uint header=(uint)(8+2*IntPtr.Size);
            byte* data=stackalloc byte[64];
            uint size=64;
            if(GetRawInputData(m.LParam,0x10000003,data,ref size,header)==header+24 && *(uint*)data==0)
            {
                ushort flags=*(ushort*)(data+header+4);
                if((flags&15)!=0)
                {
                    int down=SystemInformation.MouseButtonsSwapped?4:1;
                    if((flags&down)!=0) edge(true);
                    if((flags&(down<<1))!=0) edge(false);
                }
            }
        }
        base.WndProc(ref m);
    }
    public void Dispose()
    {
        if(registered)
        {
            var input=new Device {Page=1,Usage=2,Flags=1,Target=0};
            RegisterRawInputDevices(ref input,1,Marshal.SizeOf<Device>());
        }
        DestroyHandle();
    }
}
