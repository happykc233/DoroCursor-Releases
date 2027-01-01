using Microsoft.Win32.SafeHandles;
using System.Diagnostics;
using System.Runtime.InteropServices;
namespace DoroCursor;

// Only the wait happens off the UI thread. One timer is armed AFTER a frame
// finishes, so slow painting cannot fill the input queue with stale frames.
internal sealed class FramePulse : NativeWindow,IDisposable
{
    const int FrameMessage=0x8000+401;
    sealed class Alarm : WaitHandle
    {
        internal Alarm()=>SafeWaitHandle=CreateWaitableTimerExW(0,0,2,0x100002);
    }
    Alarm? alarm;
    AutoResetEvent? done;
    Thread? worker;
    System.Windows.Forms.Timer? fallback;
    bool enabled,disposed;
    long deadline;
    internal event Action? Tick;
    internal Func<double> Target {get;set;}=()=>60;
    internal bool Precise=>alarm!=null && fallback==null;
    internal bool Enabled
    {
        get=>enabled;
        set { if(value)Start();else Stop(); }
    }

    public void Start()
    {
        if(enabled || disposed)return;
        if(worker==null && fallback==null){
            alarm=new Alarm();
            if(!alarm.SafeWaitHandle.IsInvalid){
                CreateHandle(new CreateParams{Parent=new IntPtr(-3)}); // message-only HWND
                done=new(false);
                var waits=new WaitHandle[]{done,alarm};
                nint window=Handle;
                worker=new Thread(()=>{
                    while(WaitHandle.WaitAny(waits)==1)
                        if(!PostMessageW(window,FrameMessage,0,0))break;
                }){IsBackground=true,Name="Doro frame wait"};
                worker.Start();
            }else{
                alarm.Dispose();
                alarm=null;
            }
        }
        enabled=true;
        deadline=Stopwatch.GetTimestamp();
        Schedule();
    }

    public void Stop()
    {
        if(!enabled)return;
        enabled=false;
        if(alarm!=null)CancelWaitableTimer(alarm.SafeWaitHandle);
        fallback?.Stop();
    }
    void Schedule()
    {
        if(!enabled)return;
        double hz=Math.Clamp(Target(),10,1000);
        long now=Stopwatch.GetTimestamp();
        long period=(long)Math.Round(Stopwatch.Frequency/hz);
        // Keep an absolute clock to absorb normal wake-up jitter. On overrun,
        // yield briefly and draw the current time; never replay missed ticks.
        deadline=Math.Max(deadline+period,now+Stopwatch.Frequency/2500);
        long delay=-Math.Max(1,(long)((deadline-now)*(1e7/Stopwatch.Frequency)));
        if(Precise && SetWaitableTimer(alarm!.SafeWaitHandle,ref delay,0,0,0,false))return;
        if(fallback==null){
            fallback=new System.Windows.Forms.Timer();
            fallback.Tick+=(_,_)=>Fire();
        }
        fallback.Interval=Math.Max(1,(int)Math.Round(1000/hz));
        fallback.Start();
    }

    protected override void WndProc(ref Message m)
    {
        if(m.Msg!=FrameMessage){base.WndProc(ref m);return;}
        if(enabled && Precise)Fire();
    }

    void Fire()
    {
        if(!enabled)return;
        try{Tick?.Invoke();}
        finally {Schedule();}
    }

    public void Dispose()
    {
        if(disposed)return;
        disposed=true;
        Stop();
        done?.Set();
        worker?.Join();
        done?.Dispose();
        alarm?.Dispose();
        fallback?.Dispose();
        if(Handle!=0)DestroyHandle();
    }

    [DllImport("kernel32.dll",ExactSpelling=true)]
    static extern SafeWaitHandle CreateWaitableTimerExW(nint security,nint name,uint flags,uint access);
    [DllImport("kernel32.dll")]
    static extern bool SetWaitableTimer(SafeWaitHandle timer,ref long due,int period,nint callback,nint context,bool resume);
    [DllImport("kernel32.dll")]
    static extern bool CancelWaitableTimer(SafeWaitHandle timer);
    [DllImport("user32.dll",ExactSpelling=true)]
    static extern bool PostMessageW(nint hwnd,uint message,nint w,nint l);
}
