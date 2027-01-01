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
    internal readonly record struct Notice(bool? Primary=null,bool? Secondary=null,int Wheel=0,int Horizontal=0);
    readonly Action<Notice> edge;
    readonly Action moved;
    const int RefreshPosition=0x8000+83;
    bool queued;
    [DllImport("user32.dll")] static extern bool PostMessage(nint window,int id,nint w,nint l);

    // Raw mouse flags describe physical buttons. Preserve logical primary and
    // secondary semantics even when the user swaps them in Windows.
    internal static void Decode(ushort flags,short data,bool swapped,Action<Notice> send)
    {
        int primary=swapped?4:1,secondary=swapped?1:4;
        bool? Down(int mask)=>(flags&mask)!=0?true:null;
        bool? Up(int mask)=>(flags&(mask<<1))!=0?false:null;
        if((flags&0x5)!=0)send(new(Down(primary),Down(secondary)));
        if((flags&0xa)!=0)send(new(Up(primary),Up(secondary)));
        if((flags&0xc00)!=0)send(new(Wheel:(flags&0x400)!=0?data:0,Horizontal:(flags&0x800)!=0?data:0));
    }
    readonly bool registered;
    public bool Down => GetAsyncKeyState(SystemInformation.MouseButtonsSwapped?2:1)<0;
    public bool OtherButton=>GetAsyncKeyState(4)<0 || GetAsyncKeyState(5)<0 || GetAsyncKeyState(6)<0;
    public bool Right => GetAsyncKeyState(SystemInformation.MouseButtonsSwapped?1:2)<0;
    internal PointerFeed(Action<Notice> onEdge,Action onMove)
    {
        edge=onEdge;
        moved=onMove;
        CreateHandle(new CreateParams{Parent=new nint(-3)});
        var input=new Device {Page=1,Usage=2,Flags=0x100,Target=Handle};
        registered=RegisterRawInputDevices(ref input,1,Marshal.SizeOf<Device>());
    }
    protected override unsafe void WndProc(ref Message m)
    {
        if(m.Msg==RefreshPosition)
        {
            queued=false;
            moved();
            return;
        }
        if(m.Msg==0xff)
        {
            uint header=(uint)(8+2*IntPtr.Size);
            byte* data=stackalloc byte[64];
            uint size=64;
            if(GetRawInputData(m.LParam,0x10000003,data,ref size,header)==header+24 && *(uint*)data==0)
            {
                ushort flags=*(ushort*)(data+header+4);
                if((flags&0xc0f)!=0)
                    Decode(flags,*(short*)(data+header+6),SystemInformation.MouseButtonsSwapped,edge);
                else if(!queued && ((*(ushort*)(data+header)&1)!=0 ||
                    *(int*)(data+header+12)!=0 || *(int*)(data+header+16)!=0))
                {
                    // Coalesce pure motion. Only use it as a wake-up. Neither
                    // raw device deltas nor synthetic positions define a tip.
                    queued=PostMessage(Handle,RefreshPosition,0,0);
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
