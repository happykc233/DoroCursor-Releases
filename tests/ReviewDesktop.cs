#if WITH_ASSETS
using System.Runtime.InteropServices;
using System.Text;
using static DoroCursor.WindowQA;

namespace DoroCursor;

internal static partial class InstanceTests
{
    // With full self-extraction BaseDirectory points into the runtime cache.
    // Keep QA output beside the copied EXE, including the child process log.
#if HAND_REVIEW
    internal static string ResultsRoot=>Path.GetDirectoryName(Environment.ProcessPath!)!;
#else
    internal static string ResultsRoot=>AppContext.BaseDirectory;
#endif
    const string Prefix="DoroWindowQA_";
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Startup
    {
        public int size;
        public string? reserved,desktop,title;
        public int x,y,cx,cy,cols,rows,attributes,flags;
        public short show,reservedCount;
        public nint data,input,output,error;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Child { public nint process,thread; public uint pid,tid; }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CreateProcessW(string file,StringBuilder command,nint proc,nint thread,
        bool inherit,uint flags,nint env,string? cwd,ref Startup startup,out Child child);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(nint handle,uint ms);
    [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(nint handle,out int code);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint handle);

    // Own the desktop in the parent. WinForms/COM may keep native helper
    // threads attached until process exit, even after the STA thread has joined.
    internal static int Host(string mode)
    {
        string id=Guid.NewGuid().ToString("N"),name=Prefix+id;
        string file=Environment.ProcessPath!;
        if(mode is not ("--candidate" or "--formal" or "--chrome" or "--instance" or "--hand" or "--cuts"
            or "--layers" or "--layers-old" or "--layers-cold" or "--layers-60" or "--layers-120"
            or "--beta" or "--cadence" or "--movie" or "--motion" or "--film" or "--prior" or ""))return 2;
        string token=mode==""?"--original":mode;
        var command=new StringBuilder().Append('"').Append(file).Append('"');
#if !HAND_REVIEW
        if(Path.GetFileNameWithoutExtension(file).Equals("dotnet",StringComparison.OrdinalIgnoreCase))
            command.Append(" \"").Append(typeof(Regression).Assembly.Location).Append('"');
#endif
        command.Append(" --isolated-review ").Append(id).Append(' ').Append(token);
        var desktop=CreateDesktop(name,0,0,0,0xc7,0);
        Check(desktop!=0,$"CreateDesktop failed {Marshal.GetLastWin32Error()}");
        int result=1;
        try
        {
            var start=new Startup{size=Marshal.SizeOf<Startup>(),desktop=name,flags=1,show=0};
            Check(CreateProcessW(file,command,0,0,false,0x08000000,0,null,ref start,out var child),
                $"Create review worker failed {Marshal.GetLastWin32Error()}");
            CloseHandle(child.thread);
            try
            {
                Check(WaitForSingleObject(child.process,uint.MaxValue)==0,"Worker wait failed");
                Check(GetExitCodeProcess(child.process,out result),"No worker exit code");
            }
            finally { CloseHandle(child.process); }
        }
        finally
        {
            Check(CloseDesktop(desktop),$"CloseDesktop failed {Marshal.GetLastWin32Error()}");
        }
        string root=Path.Combine(ResultsRoot,"checks",id);
        var log=Path.Combine(root,"run.txt");
        if(!File.Exists(log))return 1;
        Console.Write(File.ReadAllText(log));
        File.WriteAllText(Path.Combine(root,"isolation.txt"),
            $"Isolated worker exit {result}. Desktop closed by owner after worker exit. No desktop switch.");
        return result;
    }

    internal static void VerifyWorker(string id)
    {
        if(!Guid.TryParseExact(id,"N",out _))throw new InvalidDataException("Invalid worker id");
        var desktop=GetThreadDesktop(GetCurrentThreadId());
        var label=new StringBuilder(256);
        Check(GetUserObjectInformation(desktop,2,label,512,out _) && label.ToString()==Prefix+id,
              "Worker is not on its own private desktop");
        isolatedName=label.ToString();
        isolatedHandle=desktop;
    }
}
#endif
