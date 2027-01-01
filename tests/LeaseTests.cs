using System.ComponentModel;
using static DoroCursor.DesktopCursor;
namespace DoroCursor;

// Only private icon handles and fake slots. No DesktopCursor instance or OS writes.
internal static class LeaseTests
{
    internal static int Run(string folder)
    {
        static void Check(bool ok,string message)
        {
            if(!ok)throw new InvalidDataException(message);
        }
        using var log=new StreamWriter(Path.Combine(folder,"leases.csv"));
        log.WriteLine("action,slot,armed");
        using var armed=new EventWaitHandle(false,EventResetMode.ManualReset);
        HashSet<int> active=[];
        int installs=0,recoveries=0,failSlot=0;
        bool failRestore=false;
        void Install(nint copy,int slot)
        {
            try
            {
                Check(armed.WaitOne(0),"Missing protection");
                if(slot==Hand)
                {
                    Check(GetIconInfo(copy,out var info),"Invalid hand mask");
                    try { Check(info.HotX==1 && info.HotY==1 && info.Color==0,"Mask hotspot"); }
                    finally { DeleteObject(info.Mask);if(info.Color!=0)DeleteObject(info.Color); }
                }
                active.Add(slot);
                installs++;
                log.WriteLine($"install,{slot},1");
                if(failSlot==slot)throw new IOException("Injected replacement failure");
            }
            finally { DestroyIcon(copy); }
        }
        bool Restore()
        {
            Check(armed.WaitOne(0) && active.Count>0,"Premature disarm");
            log.WriteLine($"{(failRestore?"restore-failure":"restore")},{string.Join('+',active)},1");
            if(failRestore)return false;
            recoveries++;
            active.Clear();
            return true;
        }
        void Restored()
        {
            Check(active.Count==0 && !armed.WaitOne(0),"Lease left active");
            log.WriteLine("restored,0,0");
        }

        var lease=new CursorLease(armed,p=>Install(p,Normal),Restore,p=>Install(p,Hand));
        lease.UseHandLayer();
        Check(active.SetEquals([Normal,Hand]),"Cold link needs both slots");
        lease.Restore();
        lease.Restore();
        Restored();
        using var renderer=new Renderer();
        var frame=new Frame(new(230,200),new(340,200),default,90,30);
        lease.Show(renderer,frame);
        for(int i=0;i<2400;i++)lease.UseHandLayer();
        Check(active.SetEquals([Normal,Hand]) && installs==5 && recoveries==1,"Per-frame replacement");
        lease.Show(renderer,frame);
        Check(installs==6 && recoveries==1,"Stale orange cache");
        lease.UseLayer();
        lease.UseHandLayer();
        lease.UseLayer();
        Check(installs==7 && recoveries==1,"Reload on drag / hand");
        failRestore=true;
        try { lease.Restore();throw new InvalidDataException("Ignored failed restore"); }
        catch(Win32Exception) { }
        try { lease.Show(renderer,frame);throw new InvalidDataException("Switch despite failed restore"); }
        catch(Win32Exception) { }
        Check(active.SetEquals([Normal,Hand]) && armed.WaitOne(0) && installs==7,"Lost failed slot");
        failRestore=false;
        lease.Restore();
        Restored();
        foreach(int slot in new[]{Normal,Hand})
        {
            failSlot=slot;
            try { lease.UseHandLayer();throw new InvalidDataException("Expected installation fault"); }
            catch(IOException) { }
            Check(active.Contains(slot) && armed.WaitOne(0),"Unprotected partial installation");
            failSlot=0;
            lease.Restore();
            Restored();
        }

        var legacy=new CursorLease(armed,p=>Install(p,Normal),Restore);
        legacy.UseLayer();
        legacy.UseHandLayer();
        Restored();

        foreach(bool reload in new[]{true,false})
        foreach(int fail in new[]{0,Normal,Hand})
        {
            List<int> attempts=[];
            bool ok=RecoverSlots(()=>reload,slot=>{attempts.Add(slot);return slot!=fail;});
            Check(ok==(reload||fail==0),"Wrong recovery result");
            Check(reload ? attempts.Count==0 : attempts.SequenceEqual([Normal,Hand]),"Missing fallback slot");
            log.WriteLine($"scheme-{reload}-failed-{fail},{string.Join('+',attempts)},0");
        }
        // Use the watchdog's own monitoring loop and real local events. No
        // process control or system cursor replacement. Only retries sleep.
        using var watchdog=new StreamWriter(Path.Combine(folder,"watchdog.csv"));
        watchdog.WriteLine("scenario,clockMs,expired,restoreAttempts,guardResult");
        foreach(string scenario in new[]{"paused","alive","stalled","stopped","retry","unrecoverable"})
        {
            using var pulse=new EventWaitHandle(false,EventResetMode.AutoReset);
            using var expired=new EventWaitHandle(false,EventResetMode.ManualReset);
            long now=0;
            int restores=0,step=0;
            bool Poll()
            {
                switch(step++)
                {
                    case 0: armed.Reset();return false;
                    case 1: now=60000;return false;
                    case 2:
                        if(scenario=="paused")return true;
                        armed.Set();pulse.Set();return false;
                    case 3: now+=HeartbeatLimitMs-1;return false;
                    case 4:
                        now++;
                        if(scenario=="stopped")return true;
                        if(scenario=="alive")pulse.Set();
                        return false;
                    case 5:
                        Check(scenario=="alive","Missed deadline");
                        now+=HeartbeatLimitMs-1;
                        armed.Reset();
                        return false;
                    default: return true;
                }
            }
            bool timedOut=scenario is "stalled" or "retry" or "unrecoverable";
            int rc=WatchLease(Poll,armed,pulse,expired,()=>now,()=>
            {
                Check(expired.WaitOne(0)==timedOut && armed.WaitOne(0),"Watchdog invalidation order");
                restores++;
                return scenario!="unrecoverable" && (scenario!="retry" || restores>=2);
            });
            Check(expired.WaitOne(0)==timedOut && (!timedOut||now==60000+HeartbeatLimitMs),"Watchdog deadline");
            int expected=scenario switch{"alive" or "paused"=>0,"retry"=>2,"unrecoverable"=>3,_=>1};
            Check(restores==expected && rc==(scenario=="unrecoverable"?1:0),"Watchdog recovery retries");
            watchdog.WriteLine($"{scenario},{now},{timedOut},{restores},{rc}");
            armed.Reset();
            if(!timedOut)continue;
            foreach(uint slot in new uint[]{Normal,Hand})
            {
                using var blank=Blank();
                try
                {
                    GuardedInstall(Make(blank),slot,false,pulse,expired,(_,_)=>throw new InvalidDataException("Late replacement"));
                    throw new InvalidDataException("Expired lease accepted");
                }
                catch(InvalidOperationException){ }
            }
        }
        using(var pulse=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var expired=new EventWaitHandle(false,EventResetMode.ManualReset))
        using(var blank=Blank())
        {
            try
            {
                GuardedInstall(Make(blank),Hand,true,pulse,expired,(_,_)=>throw new InvalidDataException("No guard"));
                throw new InvalidDataException("Guard absence ignored");
            }
            catch(InvalidOperationException){ }
            Check(!pulse.WaitOne(0),"Sent pulse to a dead guard");
            int sent=0;
            try
            {
                GuardedInstall(Make(blank),Hand,false,pulse,expired,(p,slot)=>
                {
                    DestroyIcon(p);
                    Check(pulse.WaitOne(0) && slot==Hand,"Install missing pulse");
                    sent++;
                    expired.Set();
                    return true;
                });
                throw new InvalidDataException("Timeout inside native call ignored");
            }
            catch(InvalidOperationException){ }
            Check(sent==1,"Missing fake install");
        }
        return 0;
    }
}
