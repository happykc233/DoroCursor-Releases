using System.Runtime.InteropServices;
namespace DoroCursor;

// Query display paths only on first use or after a cache expiry. Keep the
// frequency ratio (e.g. 60000/1001) rather than rounding to the UI label.
internal static class FrameRates
{
    internal static readonly int[] Options=[0,30,60,90,120,144,165,180,240,360];
    static readonly Dictionary<string,(long Until,double Hz)> known=new(StringComparer.OrdinalIgnoreCase);
    internal static int ForWindow(nint hwnd)=>(int)Math.Round(Display(Screen.FromHandle(hwnd).DeviceName));
    internal static double Target(int preference,string device)=>
        preference!=0 && Array.IndexOf(Options,preference)>0?preference:Display(device);
    internal static double Display(string device)
    {
        long now=Environment.TickCount64;
        lock(known){
            if(known.TryGetValue(device,out var found) && now<found.Until)return found.Hz;
            var hz=Read(device);
            known[device]=(now+2000,hz);
            return hz;
        }
    }

    [StructLayout(LayoutKind.Sequential,Pack=4)]
    struct PathInfo
    {
        internal long Adapter;
        internal uint Source,SourceMode,SourceStatus;
        internal long TargetAdapter;
        internal uint Target,TargetMode,Technology,Rotation,Scaling,Numerator,Denominator;
        internal uint ScanLine,Available,TargetStatus,Flags;
    }
    [StructLayout(LayoutKind.Sequential,Pack=4,CharSet=CharSet.Unicode)]
    struct SourceName
    {
        internal uint Type,Size;
        internal long Adapter;
        internal uint Id;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] internal string Name;
    }
    [StructLayout(LayoutKind.Explicit,Size=64)]
    struct ModeInfo { }
    [StructLayout(LayoutKind.Explicit,Size=220)]
    struct DeviceMode
    {
        [FieldOffset(68)] internal ushort Size;
        [FieldOffset(184)] internal uint Frequency;
    }

    internal static double Frequency(uint numerator,uint denominator,uint fallback)
    {
        double ratio=denominator==0?0:numerator/(double)denominator;
        return ratio is >=10 and <=1000?ratio:fallback is >=10 and <=1000?fallback:60;
    }

    static double Read(string device)
    {
        // EnumDisplaySettings is also available on virtual/remote displays
        // without an active CCD path. A missing device degrades to 60 Hz.
        var mode=new DeviceMode{Size=220};
        uint rounded=EnumDisplaySettingsW(device,-1,ref mode)?mode.Frequency:0;
        const uint Active=2;
        if(GetDisplayConfigBufferSizes(Active,out uint n,out uint m)==0 &&
            n is >0 and <=256 && m is >0 and <=1024){
            var paths=new PathInfo[n];
            if(QueryDisplayConfig(Active,ref n,paths,ref m,new ModeInfo[m],0)==0){
                for(int i=0;i<n;i++){
                    ref var p=ref paths[i];
                    var name=new SourceName{Type=1,Size=(uint)Marshal.SizeOf<SourceName>(),
                        Adapter=p.Adapter,Id=p.Source,Name=""};
                    if(DisplayConfigGetDeviceInfo(ref name)==0 &&
                        string.Equals(device,name.Name,StringComparison.OrdinalIgnoreCase))
                        return Frequency(p.Numerator,p.Denominator,rounded);
                }
            }
        }
        return Frequency(0,0,rounded);
    }

    [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern bool EnumDisplaySettingsW(string device,int index,ref DeviceMode mode);
    [DllImport("user32.dll")]
    static extern int GetDisplayConfigBufferSizes(uint flags,out uint paths,out uint modes);
    [DllImport("user32.dll")]
    static extern int QueryDisplayConfig(uint flags,ref uint paths,[Out] PathInfo[] buffer,
        ref uint modes,[Out] ModeInfo[] data,nint topology);
    [DllImport("user32.dll")]
    static extern int DisplayConfigGetDeviceInfo(ref SourceName name);
}
