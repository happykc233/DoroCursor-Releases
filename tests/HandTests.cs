using System.Runtime.InteropServices;
using static DoroCursor.WindowQA;

namespace DoroCursor;

internal static partial class HandTests
{
    internal static int Run(string folder)=>InstanceTests.OnPrivateDesktop((_,_)=>
    {
        using var renderer=new Renderer();
        using var window=new Target();
        using var pet=new DesktopLayer();
        using var fruit=new DesktopLayer("DoroCursor.Tests.Orange");
        var output=new DesktopOutput(renderer,window.Cursor,pet,fruit);
        Recovery(folder,window,output);
        Compare(folder,renderer);
        Input(folder,window,output,pet,fruit);
        Replay(folder,renderer,window,output,pet,fruit);
        Boundaries(folder,window,output);
        Scale(folder);
        Stories(folder,output);
    });

    static void Recovery(string folder,Target target,DesktopOutput output)
    {
        using var report=new StreamWriter(Path.Combine(folder,"recovery.csv"));
        report.WriteLine("case,installed,armedBeforeInstall,originalRestored,petHidden,fruitHidden,disarmed");
        var f=new Frame(new(230,200),new(340,200),default,90,30);
        foreach(var (reason,name) in new[]{(DesktopTray.Pause,"pause"),(DesktopTray.Lock,"lock"),(DesktopTray.Sleep,"sleep"),(DesktopTray.Quit,"quit")})
        {
            var session=new DesktopSession(output);
            output.Arrow(f);
            Check(target.Changed&&target.Armed,"Replacement not protected");
            session.Command(reason,false);
            Check(!session.State.Active,"Command ignored");
            Restored(name);
        }
        // A render error must also clear the transparent cursor used for long fruit.
        output.Arrow(f with {Stretch=1.2f});
        Check(target.Changed && output.FruitVisible,"No layered orange");
        var broken=new DesktopSession(output);
        try { broken.Update(()=>throw new IOException("injected draw error")); }
        catch(IOException){}
        Restored("render-fault");
        bool installFailed=false;
        target.FailInstall=true;
        try { broken=new DesktopSession(output); broken.Update(()=>output.Arrow(f with {OrangeWidth=40})); }
        catch(IOException){ installFailed=true; }
        finally { target.FailInstall=false; }
        Check(installFailed,"Did not exercise installation failure");
        Restored("install-fault");
        output.Arrow(f);
        target.FailRestore=true;
        try { output.Hide(); }
        catch(System.ComponentModel.Win32Exception){}
        Check(target.Armed && target.Changed,"Lost guard on restore failure");
        target.FailRestore=false;
        output.Hide();
        Restored("retry-after-failed-recovery");
        Console.WriteLine("PASS private window cursor recovery before any switching");
        void Restored(string name)
        {
            Check(!target.Changed&&!target.Armed&&!output.PetVisible&&!output.FruitVisible,name);
            report.WriteLine($"{name},1,1,{!target.Changed},{!output.PetVisible},{!output.FruitVisible},{!target.Armed}");
        }
    }

    // The only mutable cursor slot in this fixture belongs to a unique window
    // class on the private desktop. Never instantiate DesktopCursor or PointerFeed.
    sealed class Target : IDisposable
    {
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct Class
        {
            public uint Style;
            public nint Proc;
            public int ClassBytes,WindowBytes;
            public nint Module,Icon,Cursor,Brush,Menu;
            public string Name;
        }
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern ushort RegisterClass(ref Class wc);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool UnregisterClass(string name,nint module);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern nint CreateWindowEx(int ex,string name,string title,int style,
            int x,int y,int w,int h,nint parent,nint menu,nint module,nint param);
        [DllImport("user32.dll")] static extern bool DestroyWindow(nint hwnd);
        [DllImport("user32.dll",EntryPoint="GetClassLongPtrW")] static extern nint Get(nint hwnd,int index);
        [DllImport("user32.dll",EntryPoint="SetClassLongPtrW")] static extern nint Set(nint hwnd,int index,nint value);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern nint GetModuleHandle(string? name);

        const int CursorSlot=-12;
        readonly string name="DoroTarget_"+Guid.NewGuid().ToString("N");
        readonly nint module=GetModuleHandle(null),original=DesktopCursor.Arrow;
        readonly EventWaitHandle armed=new(false,EventResetMode.ManualReset);
        internal readonly nint Handle;
        internal readonly CursorLease Cursor;
        internal bool Armed=>armed.WaitOne(0);
        nint link;
        internal nint Slot(bool hand)=>hand?link:Get(Handle,CursorSlot);
        internal int Installs {get;private set;}
        internal bool Changed=>Get(Handle,CursorSlot)!=original || link!=0;
        internal void CheckMasks()
        {
            Check(Changed && Armed,"Missing slot protection");
            foreach(bool hand in new[]{false,true})
            {
                Check(DesktopCursor.GetIconInfo(Slot(hand),out var info),"Inspect local cursor");
                try { Check(info.HotX==1 && info.HotY==1 && info.Color==0,"Unexpected painted role"); }
                finally
                {
                    DesktopCursor.DeleteObject(info.Mask);
                    if(info.Color!=0)DesktopCursor.DeleteObject(info.Color);
                }
            }
        }
        internal bool FailInstall,FailRestore,RefusePanel;
        internal Target()
        {
            var wc=new Class {Name=name,Module=module,Cursor=original,
                Proc=NativeLibrary.GetExport(GetModuleHandle("user32.dll"),"DefWindowProcW")};
            Check(RegisterClass(ref wc)!=0,"Private class");
            Handle=CreateWindowEx(0x08000080,name,"Doro test receiver",unchecked((int)0x90000000),
                0,0,760,500,0,0,module,0);
            Check(Handle!=0&&!Changed,"Original arrow missing");
            // This class represents the normal cursor. The independent link
            // handle stays local and is released with the same guard.
            Cursor=new CursorLease(armed,Install,Restore,copy=>{
                Check(Armed,"Unprotected hand replacement");
                if(link!=0)DesktopCursor.DestroyIcon(link);
                Installs++;
                link=copy;
            });
        }
        void Install(nint copy)
        {
            Check(Armed,"Install before guard");
            Installs++;
            Replace(copy);
            if(RefusePanel)throw new System.ComponentModel.Win32Exception(87);
            if(FailInstall)throw new IOException("injected installation fault");
        }
        bool Restore()
        {
            if(FailRestore)return false;
            Replace(original);
            if(link!=0){DesktopCursor.DestroyIcon(link);link=0;}
            return !Changed;
        }
        void Replace(nint next)
        {
            var old=Set(Handle,CursorSlot,next);
            Check(old!=0 && Get(Handle,CursorSlot)==next,"Private cursor slot");
            if(old!=original)DesktopCursor.DestroyIcon(old);
        }
        public void Dispose()
        {
            FailRestore=false;
            Cursor.Restore();
            DestroyWindow(Handle);
            UnregisterClass(name,module);
            armed.Dispose();
        }
    }
}
