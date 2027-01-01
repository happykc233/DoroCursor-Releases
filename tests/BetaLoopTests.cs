using System.Runtime.InteropServices;
using static DoroCursor.WindowQA;

namespace DoroCursor;

internal static partial class HandTests
{
    static class BetaNative
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct Bounds { public int Left,Top,Right,Bottom; }
        [DllImport("user32.dll")] internal static extern bool GetWindowRect(nint h,out Bounds bounds);
        [DllImport("user32.dll")] internal static extern nint SendMessage(nint h,int msg,nint w,nint l);
        [DllImport("user32.dll")] internal static extern int GetMenuItemID(nint menu,int position);
        [DllImport("user32.dll")] internal static extern uint GetMenuState(nint menu,uint item,uint flags);
        [DllImport("user32.dll")] internal static extern bool DestroyMenu(nint menu);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern nint FindWindow(string? type,string name);
    }

    sealed class TestTray : NativeWindow,IDisposable
    {
        readonly Action<int> command;
        internal TestTray(string name,Action<int> command)
        {
            this.command=command;
            CreateHandle(new CreateParams {Caption=name,Style=unchecked((int)0x80000000),ExStyle=0x80});
            Check(Handle!=0 && BetaNative.FindWindow(null,name)==Handle,"Tray receiver outside test");
        }
        protected override void WndProc(ref Message m)
        {
            if(m.Msg==DesktopTray.Command){command((int)m.WParam);return;}
            base.WndProc(ref m);
        }
        public void Dispose()=>DestroyHandle();
    }

    // Snapshot the submitted grip layer over the actual form on our own desktop.
    // No screen capture or reading input state from the interactive session.
    static void SaveGrip(string folder,BetaTarget target,Bitmap layer,Point location)
    {
        using var window=new Bitmap(target.Width,target.Height);
        target.DrawToBitmap(window,new(Point.Empty,target.Size));
        Point client=target.PointToScreen(Point.Empty);
        using var image=new Bitmap(target.ClientSize.Width,target.ClientSize.Height);
        using(var g=Graphics.FromImage(image)){
            g.DrawImageUnscaled(window,target.Left-client.X,target.Top-client.Y);
            g.DrawImageUnscaled(layer,location.X-client.X,location.Y-client.Y);
        }
        image.Save(Path.Combine(folder,"desktop-grip.png"),System.Drawing.Imaging.ImageFormat.Png);
    }

    internal static int BetaLoop(string folder)=>InstanceTests.OnPrivateDesktop((_,name)=>
    {
        using var log=new StreamWriter(Path.Combine(folder,"desktop.txt")){AutoFlush=true};
        log.WriteLine("Private window class + synthetic samples on "+name);
        string id=Guid.NewGuid().ToString("N");
        Check(Launch.ParseBeta([]).Mode==LaunchMode.Desktop &&
            Launch.ParseBeta(["--autorun"]).Mode==LaunchMode.Invalid &&
            Launch.ParseBeta(["--beta-autorun"]).Mode==LaunchMode.Autorun &&
            Launch.ParseBeta(["--beta-autorun","extra"]).Mode==LaunchMode.Invalid &&
            Launch.ParseBeta(["--cursor-guard","55",id])==new Launch(LaunchMode.Guard,55,id) &&
            Launch.ParseBeta(["--cursor-guard","55","invalid"]).Mode==LaunchMode.Invalid &&
            Launch.ParseBeta(["--hand-check","unexpected"]).Mode==LaunchMode.Invalid,"Beta entry");
        log.WriteLine("PASS entry routing, beta-only autorun, strict guard arguments");
        var menu=DesktopTray.BuildMenu(UiLanguage.Chinese,true,true,true);
        try
        {
            int[] order=[DesktopTray.Settings,DesktopTray.TestHand,DesktopTray.Pause,DesktopTray.PanelMode,0,DesktopTray.Quit];
            foreach(int i in new[]{0,1,2,3,5})Check(BetaNative.GetMenuItemID(menu,i)==order[i],"Beta menu "+i);
        }
        finally { BetaNative.DestroyMenu(menu); }
        foreach(bool enabled in new[]{false,true})
        {
            menu=DesktopTray.BuildMenu(UiLanguage.English,true,false,true,enabled);
            try
            {
                uint flags=BetaNative.GetMenuState(menu,DesktopTray.PanelMode,0);
                Check(flags!=uint.MaxValue && ((flags&8)!=0)==enabled,"Compatibility mode check mark");
            }
            finally { BetaNative.DestroyMenu(menu); }
        }
        string mutex=@"Local\DoroCursor.BetaTests."+id;
        using var owned=Desktop.TryStart(mutex,true);
        Check(owned!=null,"Test mutex not acquired");
        int conflicts=0,wrongWindow=0;
        using var regular=new TestTray(DesktopTray.WindowName,_=>wrongWindow++);
        using var conflict=Desktop.TryStart(mutex,true,()=>conflicts++);
        Application.DoEvents();
        Check(conflict==null && wrongWindow==0 && conflicts==1,"Beta contacted regular tray");
        log.WriteLine("PASS menu commands and refusal to message other edition");
        using var renderer=new Renderer();
        using var window=new Target();
        using var pet=new DesktopLayer("Beta.Tests.Pet");
        using var fruit=new DesktopLayer("Beta.Tests.Fruit");
        var loginSession=new DesktopSession(new(renderer,window.Cursor,pet,fruit),20);
        bool loginSampling=false;
        using(var login=new DesktopLoop(renderer,loginSession,true,(_,on)=>loginSampling=on,()=>false,()=>{},WorkAreas[1]))
        {
            login.Start(true);
            Check(loginSampling && loginSession.State.Active && !login.Settings.Visible && !login.Target!.Visible,
                "Autorun should enable sampling without opening either window");
            login.Command(DesktopTray.Pause);
            Check(!loginSampling,"Pause after autorun");
            login.Command(DesktopTray.Pause);
            Check(loginSampling && !login.Target!.Visible,"Resume after autorun should not open test area");
            login.Command(DesktopTray.Quit);
            Check(!loginSampling,"Quit after autorun");
        }
        log.WriteLine("PASS simulated login in tray, no popups, active sampling, pause, resume and quit");
        var session=new DesktopSession(new(renderer,window.Cursor,pet,fruit),20);
        bool sampling=false,quit=false;
        int refreshed=0;
        using var app=new DesktopLoop(renderer,session,true,(_,on)=>sampling=on,()=>false,()=>quit=true,WorkAreas[1]);
        app.StatusChanged=()=>refreshed++;
        using var receiver=new TestTray(DesktopTray.BetaWindowName,app.Command);
        var target=app.Target!;
        var settings=app.Settings;
        app.Start(false);
        Application.DoEvents();
        var toggle=settings.Controls.OfType<SettingsField>().Single(f=>f.Index==SettingsField.Startup);
        Check(settings.Visible && !target.Visible && session.State.Paused && !sampling && toggle.Value==0,"Cold launch");
        double time=0;
        void Feed(Control control,PointerKind expected,bool left=false,int wheel=0)
        {
            var p=control.PointToScreen(new(control.Width/2,control.Height/2));
            time+=1d/60;
            session.Update(()=>app.Sample(new(){Position=p,Flags=1,Handle=control.Cursor.Handle},
                new(0,0,3840,2160),time,left,false,false,wheel));
            Check(session.Current.Kind==expected,$"{control.AccessibleName} {session.Current.Kind} expected {expected}");
            if(expected is PointerKind.Hand or PointerKind.Arrow)
                Check(session.Current.Tip==new System.Numerics.Vector2(p.X,p.Y) && fruit.Visible &&
                    window.Armed && window.Changed,"Active pointer centre or visibility");
            else Check(!window.Armed && !window.Changed && !pet.Visible && !fruit.Visible,"Pointer not returned");
        }
        Feed(toggle,PointerKind.Unknown);
        log.WriteLine("PASS paused startup opens settings without sampling or installing a cursor");
        // Target only our switch. Never move the mouse or inject system input.
        int centre=(toggle.Height/2<<16)|(toggle.Width/2);
        BetaNative.SendMessage(toggle.Handle,0x201,1,centre);
        BetaNative.SendMessage(toggle.Handle,0x202,0,centre);
        Application.DoEvents();
        Check(target.Visible && sampling && session.State.Active && toggle.Value==1 && refreshed==1,"Enable and offer target");
        settings.Hide();
        Feed(target.ArrowArea,PointerKind.Arrow);
        Feed(target.HandArea,PointerKind.Hand);
        Check(session.Current.Wrist!=null,"Missing wrist");
        using var movement=new StreamWriter(Path.Combine(folder,"tip-motion.csv"));
        movement.WriteLine("surface,tipDeltaX,tipDeltaY,layerDeltaX,layerDeltaY,errorPixels");
        void MoveBetweenSamples(DesktopLayer layer,string surface)
        {
            var prior=session.Current;
            string role=prior.Kind.ToString();
            string other=role=="Arrow"?"Hand":"Arrow";
            Check(layer.Visible && PointerKinds.Read(Shape(role,default))==prior.Kind,"Tip not visible");
            Check(BetaNative.GetWindowRect(layer.Handle,out var initial),"Read layer position");
            foreach(int dx in new[]{-18,-34,-60,-85,-98,-75,0})
            {
                Point delta=new(dx,dx/7);
                Point next=new((int)prior.Tip.X+delta.X,(int)prior.Tip.Y+delta.Y);
                Check(session.MoveOnly(Shape(role,next),false),"Unexpected full movement draw");
                Check(BetaNative.GetWindowRect(layer.Handle,out var b),"Read aligned layer");
                int x=b.Left-initial.Left,y=b.Top-initial.Top;
                int error=Math.Abs(delta.X-x)+Math.Abs(delta.Y-y);
                movement.WriteLine($"{surface},{delta.X},{delta.Y},{x},{y},{error}");
                Check(error==0 && session.Current==prior,"Tip drift or contaminated movement history");
            }
            Check(!session.MoveOnly(Shape(other,default),false) &&
                !session.MoveOnly(Shape(role,new(-300,240)),false) &&
                !session.MoveOnly(Shape(role,default),true),"Boundary should resample");
        }
        Feed(target.ArrowArea,PointerKind.Arrow);
        MoveBetweenSamples(fruit,"orange");
        Feed(target.HandArea,PointerKind.Hand);
        MoveBetweenSamples(fruit,"hand");
        bool captured=false;
        fruit.Presented=(image,origin)=>{
            if(!captured && session.Current.HandSeconds>=19.5 && session.Scene is {Hanging:>=.999f})
            {
                SaveGrip(folder,target,image,origin);
                captured=true;
            }
        };
        for(int frame=0;frame<550&&!captured;frame++){
            time+=1d/30;
            Feed(target.HandArea,PointerKind.Hand);
        }
        fruit.Presented=null;
        Check(captured && !pet.Visible && fruit.Visible,"Grip did not reach shared display surface");
        MoveBetweenSamples(fruit,"grip");
        log.WriteLine("PASS movement between samples, separate and combined layers, 21 positions with zero drift");
        Feed(target.HandArea,PointerKind.Hand,true,120);
        Check(session.Current.Wheel==120 && session.Current.Pressed.HasFlag(PointerButtons.Primary),"Click / wheel");
        Feed(target.HandArea,PointerKind.Hand,false);
        Feed(target.TextArea,PointerKind.Text);
        log.WriteLine($"PASS real settings control opens target, arrow -> hand -> grip -> press/wheel -> text at {time:F3}s");
        Feed(target.HandArea,PointerKind.Hand);
        for(int i=0;i<2;i++)BetaNative.SendMessage(target.Handle,0x100,(int)Keys.Escape,1);
        Check(toggle.Value==0 && !sampling && !window.Armed && !window.Changed && target.Visible &&
            target.Toggle.Text=="启用桌面光标","Escape did not pause or key repeat resumed the session");
        target.Toggle.PerformClick();
        Check(sampling && toggle.Value==1 && target.Toggle.Text.Contains("Esc"),"Resume from target");
        target.Toggle.PerformClick();
        Check(!sampling && toggle.Value==0 && !window.Armed && !window.Changed,"Pause from target");
        target.Toggle.PerformClick();
        log.WriteLine("PASS Esc recovery, repeated Esc stays paused, target button sync in both directions");
        target.Close();
        Check(!target.Visible && !target.IsDisposed,"Close should preserve test window");
        using var second=Desktop.TryStart(mutex,true,()=>conflicts++);
        Application.DoEvents();
        Check(second==null && settings.Visible && conflicts==1 && wrongWindow==0,"Reopen beta only");
        Feed(toggle,PointerKind.Settings);
        settings.Hide();
        app.Command(DesktopTray.TestHand);
        Check(target.Visible,"Reopen from tray");
        Feed(target.HandArea,PointerKind.Hand);
        app.Command(DesktopTray.Pause);
        Check(toggle.Value==0 && !sampling && !window.Armed && !window.Changed,"Tray pause");
        app.Command(DesktopTray.Sleep);
        app.Command(DesktopTray.Wake);
        Check(!sampling && !session.State.Active,"Wake overrode pause");
        app.Command(DesktopTray.Pause);
        Check(sampling && toggle.Value==1 && refreshed==7,"Restore from tray");
        Feed(target.ArrowArea,PointerKind.Arrow);
        app.Command(DesktopTray.Quit);
        Check(quit && !sampling && !pet.Visible && !fruit.Visible && !window.Armed && !window.Changed,"Quit failed");
        log.WriteLine("PASS beta reopen only, settings yield, target reopen, pause, sleep/wake, resume and quit");
    });
}
