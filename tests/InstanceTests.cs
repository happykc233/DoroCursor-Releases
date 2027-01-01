using System.Diagnostics;


using System.Runtime.InteropServices;
using System.Text;
using static DoroCursor.WindowQA;

namespace DoroCursor;

// Verify second launches on a private desktop with no OS input or tray.
internal static partial class InstanceTests
{
    [DllImport("user32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
    static extern nint CreateDesktop(string name,nint device,nint mode,uint flags,uint rights,nint security);
    [DllImport("user32.dll",SetLastError=true)] static extern bool SetThreadDesktop(nint desktop);
    [DllImport("user32.dll")] static extern nint GetThreadDesktop(uint id);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern bool GetUserObjectInformation(nint obj,int kind,StringBuilder name,uint bytes,out uint needed);
    [DllImport("user32.dll",SetLastError=true)] static extern bool CloseDesktop(nint desktop);
    [DllImport("user32.dll")] static extern nint SendMessage(nint hwnd,int msg,nint w,nint l);

    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern nint FindWindow(string? cls,string title);

    // Receive the actual second-launch command without starting Explorer's
    // tray or the global cursor. Refuse to post unless this private desktop's
    // lookup resolves to our own test receiver.
    sealed class Receiver : NativeWindow,IDisposable
    {
        readonly SettingsWindow window;
        internal int Requests {get;private set;}
        internal Receiver(SettingsWindow window)
        {
            this.window=window;
            CreateHandle(new CreateParams {Caption=DesktopTray.WindowName,Style=unchecked((int)0x80000000),ExStyle=0x80});
        }
        internal void Request(string mutex)
        {
            Check(Handle!=0&&FindWindow(null,DesktopTray.WindowName)==Handle,"Second-launch receiver not isolated");
            using var duplicate=Desktop.TryStart(mutex);
            Check(duplicate==null,"Duplicate instance started");
            Pump();
        }
        protected override void WndProc(ref Message m)
        {
            if(m.Msg==DesktopTray.Command&&m.WParam==DesktopTray.Settings)
            {
                Requests++;
                window.Open();
                return;
            }
            base.WndProc(ref m);
        }
        public void Dispose()=>DestroyHandle();
    }

    static void Attach(nint desktop,string name)
    {
        Check(SetThreadDesktop(desktop),$"Cannot isolate thread: {Marshal.GetLastWin32Error()}");
        var label=new StringBuilder(256);
        Check(GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,label,512,out _)&&label.ToString()==name,
            "Private desktop not confirmed");
    }
    static void EarlyRequest(SettingsWindow w,nint desktop,string name,string mutex)
    {
        // The instance lock exists before the tray receiver does. Simulate
        // a second launch arriving during that interval on this desktop only.
        using var ready=new ManualResetEventSlim();
        Exception? error=null;
        var sender=new Thread(()=>
        {
            try
            {
                Attach(desktop,name);
                Check(FindWindow(null,DesktopTray.WindowName)==0,"Private receiver already exists");
                ready.Set();
                using var duplicate=Desktop.TryStart(mutex);
                Check(duplicate==null,"Duplicate instance started");
            }
            catch(Exception e){error=e;ready.Set();}
        }){IsBackground=true};
        sender.Start();
        Check(ready.Wait(4000),"Sender startup timeout");
        Thread.Sleep(100);
        using var receiver=new Receiver(w);
        var timer=Stopwatch.StartNew();
        do { Pump(); } while(sender.IsAlive&&timer.ElapsedMilliseconds<5000);
        Check(sender.Join(100),"Sender did not complete");
        if(error!=null)throw error;
        Pump();
        Check(receiver.Requests==1&&w.Visible,"Early request lost when receiver appeared after 100ms");
    }
    internal static int Run(string folder)=>OnPrivateDesktop((desktop,name)=>
    {

        string mutex=@"Local\DoroCursor.Tests."+Guid.NewGuid().ToString("N");
        using var renderer=new Renderer();
        using var w=new SettingsWindow(renderer,()=>true,new Session(),WorkAreas[2]);
        using(var first=Desktop.TryStart(mutex))
        {
            Check(first!=null,"First instance missing");
            EarlyRequest(w,desktop,name,mutex);
            HitZones(w);
            w.ShowActions(true);
            w.SelectAction(23);
            w.SeekPaused(37);
            using var receiver=new Receiver(w);
            nint handle=w.Handle;
            using(var login=Desktop.TryStart(mutex,true,()=>throw new InvalidOperationException("Login conflict dialog"),silent:true)){
                Pump();
                Check(login==null && receiver.Requests==0,"Duplicate login should stay silent");
            }
            receiver.Request(mutex);
            Check(w.Visible&&w.Handle==handle&&w.SelectedAction==23&&!w.Playing&&w.PlaybackSeconds==37,"Active launch reset settings");
            w.Hide();
            receiver.Request(mutex);
            Check(receiver.Requests==2&&w.Visible&&w.Handle==handle&&w.SelectedAction==23&&
                !w.Playing&&w.PlaybackSeconds==37,"Hidden launch lost settings");
            using var image=Pixels(w);
            image.Save(Path.Combine(folder,"reopened.png"),System.Drawing.Imaging.ImageFormat.Png);
        }
        using var startedAgain=Desktop.TryStart(mutex);
        Check(startedAgain!=null,"Instance mutex survived shutdown");
        File.WriteAllText(Path.Combine(folder,"result.txt"),
            "Private desktop. Early launch during 100 ms startup, active and hidden settings, same paused clip at 37 s, new owner after shutdown passed.");
    });

    // When a candidate runs every suite in one process, keep WinForms and
    // its hidden framework windows on the same verified worker desktop.
    [ThreadStatic] static string? isolatedName;
    [ThreadStatic] static nint isolatedHandle;
    internal static int OnPrivateDesktop(Action<nint,string> test)
    {
        if(isolatedName!=null){
            Check(GetThreadDesktop(GetCurrentThreadId())==isolatedHandle,"Desktop changed during checks");
            test(isolatedHandle,isolatedName);
            return 0;
        }
        string name="DoroWindowQA_"+Guid.NewGuid().ToString("N");
        // Object access and creation only. Do not request DESKTOP_SWITCHDESKTOP.
        var desktop=CreateDesktop(name,0,0,0,0xc7,0);
        Check(desktop!=0,$"Cannot create private desktop: {Marshal.GetLastWin32Error()}");
        Exception? error=null;
        try
        {
            var worker=new Thread(()=>
            {
                try
                {
                    Attach(desktop,name);
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException,true);
                    isolatedName=name;
                    isolatedHandle=desktop;
                    try { test(desktop,name); }
                    finally { isolatedName=null;isolatedHandle=0; }
                }
                catch(Exception e) {error=e;}
            });
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
            worker.Join();
            if(error!=null)throw new InvalidDataException("Private window verification failed",error);
        }
        finally
        {
            // A managed Join may precede the native thread's desktop detach.
            bool closed=CloseDesktop(desktop);
            for(int attempt=0;!closed&&attempt<50;attempt++)
            {
                Thread.Sleep(10);
                closed=CloseDesktop(desktop);
            }
            Check(closed,$"Could not release private desktop: {Marshal.GetLastWin32Error()}");
        }
        return 0;
    }

    sealed class Session : ISettingsStore,IWindowStore
    {
        internal CursorPreferences Current=new();
        internal WindowPreferences? Placement;
        public CursorPreferences Read()=>Current;
        public void Write(CursorPreferences next,CursorPreferences previous)=>Current=next;
        public WindowPreferences? ReadWindow()=>Placement;
        public void WriteWindow(WindowPreferences value)=>Placement=WindowPreferences.Parse(value.Serialize());
    }

    static void Caption(SettingsWindow w,int button)
    {
        w.CaptionButtons[button].AccessibilityObject.DoDefaultAction();
        Pump();
    }

    static void HitZones(SettingsWindow w)
    {
        nint PointAt(int x,int y)
        {
            var p=w.PointToScreen(new(x,y));
            return (p.Y<<16)|(p.X&0xffff);
        }
        int right=w.Width-1,bottom=w.Height-1;
        (int x,int y,int zone)[] borders=[(1,1,13),(right,1,14),(1,bottom,16),(right,bottom,17),
            (1,bottom/2,10),(right,bottom/2,11),(right/2,1,12),(right/2,bottom,15)];
        foreach(var (x,y,zone) in borders)
            Check(SendMessage(w.Handle,0x84,0,PointAt(x,y))==zone,"Missing resize zone "+zone);
        foreach(var c in w.PageControls.Concat(w.CaptionButtons))
            Check(SendMessage(w.Handle,0x84,0,PointAt(c.Left+c.Width/2,c.Top+c.Height/2))==1,"Caption intercepts "+c.Text);
        var normal=w.Bounds;
        var title=PointAt(w.Width/5,w.LeftPane.Top/2);
        Check(SendMessage(w.Handle,0x84,0,title)==2,"Missing draggable title");
        SendMessage(w.Handle,0xa3,2,title); // WM_NCLBUTTONDBLCLK, HTCAPTION
        Pump();
        Check(w.WindowState==FormWindowState.Maximized,"Double-click did not maximize");
        SendMessage(w.Handle,0xa3,2,PointAt(w.Width/5,w.LeftPane.Top/2));
        Pump();
        Check(w.WindowState==FormWindowState.Normal&&w.Bounds==normal,"Double-click did not restore");
    }

    static void Pump(int ms=24)
    {
        var timer=Stopwatch.StartNew();
        do { Application.DoEvents(); Thread.Sleep(3); } while(timer.ElapsedMilliseconds<ms);
    }
}
