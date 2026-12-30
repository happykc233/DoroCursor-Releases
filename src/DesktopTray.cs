using System.Runtime.InteropServices;
namespace DoroCursor;

// Native tray menu. Re-register after Explorer restarts. Reopening the EXE
// delivers the same command as the Settings item to the current instance.
internal sealed class DesktopTray : NativeWindow, IDisposable
{
    internal const string WindowName="DoroCursor.Tray.1";
    internal const int Settings=1, Pause=2, Quit=3, Lock=4, Unlock=5, Sleep=6, Wake=7;
    [DllImport("wtsapi32.dll")] static extern bool WTSRegisterSessionNotification(nint window,uint flags);
    [DllImport("wtsapi32.dll")] static extern bool WTSUnRegisterSessionNotification(nint window);
    readonly bool sessionRegistered;
    internal const int Callback=0x8000+231, Command=0x111;
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Notice
    {
        public int Size;
        public nint Window;
        public int Id,Flags,Message;
        public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Tip;
        public int State,StateMask;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)] public string Info;
        public int Timeout;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=64)] public string Title;
        public int InfoFlags;
        public Guid Guid;
        public nint BalloonIcon;
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern bool Shell_NotifyIcon(int operation,ref Notice notice);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll")] static extern nint CreatePopupMenu();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool AppendMenu(nint menu,uint flags,nint id,string? text);
    [DllImport("user32.dll")] static extern bool TrackPopupMenuEx(nint menu,uint flags,int x,int y,nint owner,nint spare);
    [DllImport("user32.dll")] static extern bool DestroyMenu(nint menu);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint window);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern nint FindWindow(string? cls,string name);
    [DllImport("user32.dll")] static extern bool PostMessage(nint window,int msg,nint w,nint l);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint window,out int pid);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
    readonly uint recreated = RegisterWindowMessage("TaskbarCreated");
    readonly Action<int> command;
    readonly Func<bool> paused;
    readonly bool settingsEnabled;
    Notice notice;
    internal DesktopTray(Bitmap fruit,Action<int> command,Func<bool> paused,bool settingsEnabled)
    {
        this.command=command;
        this.paused=paused;
        this.settingsEnabled=settingsEnabled;
        CreateHandle(new CreateParams { Caption=WindowName, Style=unchecked((int)0x80000000),ExStyle=0x80 });
        notice=new Notice
        {
            Size=Marshal.SizeOf<Notice>(), Window=Handle, Id=1, Flags=7, Message=Callback,
            Icon=DesktopCursor.Check(fruit.GetHicon()), Tip=Labels(TextCatalog.DesktopLanguage,false).Tip, Info="", Title=""
        };
        if (!Shell_NotifyIcon(0,ref notice))
        {
            DesktopCursor.DestroyIcon(notice.Icon);
            DestroyHandle();
            throw new InvalidOperationException("找不到任务栏通知区域，已保留原指针。");
        }
        // Subscribe to lock/unlock for our session only. Power transitions arrive
        // separately via WM_POWERBROADCAST on this same UI thread.
        sessionRegistered=WTSRegisterSessionNotification(Handle,0);
        TextCatalog.DesktopLanguageChanged+=UpdateTip;
    }

    internal static void Reopen()
    {
        // The first process owns the mutex before the cursor guard and tray
        // are ready. Wait only in the second process, with a bounded timeout
        // for a first launch which fails during the guard's 8-second startup.
        long deadline=Environment.TickCount64+9000;
        nint h=FindWindow(null,WindowName);
        while(h==0&&Environment.TickCount64<deadline)
        {
            Thread.Sleep(40);
            h=FindWindow(null,WindowName);
        }
        if(h==0) return;
        GetWindowThreadProcessId(h,out int pid);
        AllowSetForegroundWindow(pid);
        PostMessage(h,Command,Settings,0);
    }
    internal static (string Tip,string Settings,string Pause,string Quit) Labels(UiLanguage language,bool paused)
    {
        string L(string key)=>TextCatalog.Fmt(language,key);
        return (L("Doro 与欧润吉"),L("打开设置"),L(paused?"恢复":"暂停"),L("退出软件"));
    }

    void UpdateTip(UiLanguage language)
    {
        notice.Tip=Labels(language,false).Tip;
        // Keep the existing icon, command IDs, callback HWND and pause state.
        if(!Shell_NotifyIcon(1,ref notice))Shell_NotifyIcon(0,ref notice);
    }

    internal static nint BuildMenu(UiLanguage language,bool settingsEnabled,bool paused)
    {
        var labels=Labels(language,paused);
        nint menu=DesktopCursor.Check(CreatePopupMenu());
        AppendMenu(menu,settingsEnabled?0u:1u,Settings,labels.Settings);
        AppendMenu(menu,0,Pause,labels.Pause);
        AppendMenu(menu,0x800,0,null);
        AppendMenu(menu,0,Quit,labels.Quit);
        return menu;
    }
    void RightClick()
    {
        nint menu=BuildMenu(TextCatalog.DesktopLanguage,settingsEnabled,paused());
        try
        {
            Point p=Cursor.Position;
            SetForegroundWindow(Handle);
            TrackPopupMenuEx(menu,2|0x20,p.X,p.Y,Handle,0);
            PostMessage(Handle,0,0,0);
        }
        finally { DestroyMenu(menu); }
    }
    protected override void WndProc(ref Message m)
    {
        if(m.Msg==0x02B1) // WM_WTSSESSION_CHANGE
        {
            if(m.WParam==7) command(Lock);
            if(m.WParam==8) command(Unlock);
            return;
        }
        if(m.Msg==0x0218) // PBT_APMSUSPEND, PBT_APMRESUMEAUTOMATIC, PBT_APMRESUMESUSPEND
        {
            if(m.WParam==4) command(Sleep);
            if(m.WParam==18 || m.WParam==7) command(Wake);
            m.Result=1;
            return;
        }
        if(m.Msg==Callback)
        {
            if ((int)m.LParam==0x205) RightClick();
            if ((int)m.LParam==0x203 && settingsEnabled) command(Settings);
            return;
        }
        if (m.Msg==Command) { command((int)m.WParam & 0xffff); return; }
        if (m.Msg==0x10) { command(Quit); return; }
        if (m.Msg==recreated && Handle!=0) { Shell_NotifyIcon(0,ref notice); return; }
        base.WndProc(ref m);
    }
    public void Dispose()
    {
        TextCatalog.DesktopLanguageChanged-=UpdateTip;
        if(sessionRegistered) WTSUnRegisterSessionNotification(Handle);
        Shell_NotifyIcon(2,ref notice);
        DesktopCursor.DestroyIcon(notice.Icon);
        DestroyHandle();
    }
}
