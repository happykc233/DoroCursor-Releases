using static DoroCursor.WindowQA;

namespace DoroCursor;

internal static partial class HandTests
{
    // Exercise the release loop on a private desktop. Only the local test
    // window class owns a replacement cursor. Both launches use memory stores.
    internal static int ReleaseLoop(string folder)=>InstanceTests.OnPrivateDesktop((_,name)=>
    {
        using var log=new StreamWriter(Path.Combine(folder,"release-loop.txt")){AutoFlush=true};
        log.WriteLine("Isolated desktop "+name+" | synthetic samples, memory settings, no system cursor replacement");
        string id=Guid.NewGuid().ToString("N");
        Check(Launch.Parse([]).Mode==LaunchMode.Desktop &&
            Launch.Parse(["--autorun"]).Mode==LaunchMode.Autorun &&
            Launch.Parse(["--cursor-guard","55",id])==new Launch(LaunchMode.Guard,55,id),
            "Release entry routing");
        foreach(string[] invalid in new string[][] {
            ["--beta-autorun"],["--hand-trial"],["--hand-check"],["--hand-movie"],
            ["--autorun","extra"],["--cursor-guard","0",id],["--cursor-guard","55","invalid"],
            ["--cursor-guard","55",id,"extra"]})
            Check(Launch.Parse(invalid).Mode==LaunchMode.Invalid,"Unexpected release argument "+string.Join(" ",invalid));
        log.WriteLine("PASS release arguments, strict guard and rejected private switches");

        void VerifyMenu(bool paused,bool enabled)
        {
            foreach(var language in new[]{UiLanguage.Chinese,UiLanguage.English,UiLanguage.Japanese})
            {
                var menu=DesktopTray.BuildMenu(language,true,paused,false,enabled);
                try
                {
                    Check(BetaNative.GetMenuItemID(menu,0)==DesktopTray.Settings &&
                        BetaNative.GetMenuItemID(menu,1)==DesktopTray.Pause &&
                        BetaNative.GetMenuItemID(menu,2)==DesktopTray.PanelMode &&
                        BetaNative.GetMenuItemID(menu,4)==DesktopTray.Quit &&
                        BetaNative.GetMenuItemID(menu,5)==-1,"Unexpected release tray order");
                    uint divider=BetaNative.GetMenuState(menu,3,0x400); // MF_BYPOSITION
                    uint flags=BetaNative.GetMenuState(menu,DesktopTray.PanelMode,0);
                    Check(divider!=uint.MaxValue && (divider&0x800)!=0,"Release tray separator");
                    Check(flags!=uint.MaxValue && ((flags&8)!=0)==enabled,"Release compatibility check mark");
                }
                finally {BetaNative.DestroyMenu(menu);}
            }
        }

        var memory=new ReleaseStoreTests.Memory();
        using var renderer=new Renderer();
        using var window=new Target();
        using var pet=new DesktopLayer("Release.Tests.Pet");
        using var fruit=new DesktopLayer("Release.Tests.Fruit");
        void Restored(string where)=>Check(!window.Armed && !window.Changed && !pet.Visible && !fruit.Visible,
            "Leaked cursor or layer after "+where);
        var loginSession=new DesktopSession(new(renderer,window.Cursor,pet,fruit),20);
        bool loginSampling=false,loginQuit=false;
        using(var login=new DesktopLoop(renderer,loginSession,false,(_,on)=>loginSampling=on,()=>false,
            ()=>loginQuit=true,WorkAreas[1],command=>new DesktopSettings(command,memory.Open())))
        {
            login.Start(true);
            Check(login.Target==null && !login.Settings.Visible && loginSampling && loginSession.State.Active,
                "Autorun must start in tray without test or settings windows");
            login.Command(DesktopTray.Pause);
            Check(!loginSampling && loginSession.State.Paused,"Pause after release autorun");
            login.Command(DesktopTray.Pause);
            Check(loginSampling && !login.Settings.Visible && login.Target==null,"Unexpected popup after resume");
            login.Command(DesktopTray.Quit);
            Check(loginQuit && !loginSampling,"Release autorun quit");
        }
        Restored("autorun");
        log.WriteLine("PASS simulated autorun in tray, pause, resume, quit");

        var session=new DesktopSession(new(renderer,window.Cursor,pet,fruit),20);
        bool sampling=false,quit=false;
        using var app=new DesktopLoop(renderer,session,false,(_,on)=>sampling=on,()=>false,
            ()=>quit=true,WorkAreas[1],command=>new DesktopSettings(command,memory.Open()));
        using var tray=new TestTray(DesktopTray.WindowName,app.Command);
        void Command(int command)
        {
            BetaNative.SendMessage(tray.Handle,DesktopTray.Command,command,0);
            Application.DoEvents();
        }
        app.Start(false);
        Application.DoEvents();
        var settings=app.Settings;
        var toggle=settings.Controls.OfType<SettingsField>().Single(f=>f.Index==SettingsField.Startup);
        var autorun=settings.Controls.OfType<SettingsField>().Single(f=>f.Index==SettingsField.Autorun);
        Check(app.Target==null && settings.Visible && sampling && session.State.Active && toggle.Value==1,
            "Manual release launch should open settings and enable sampling without a test window");
        Check(autorun.Value==0 && !settings.Preferences.Startup && settings.RatePicker!=null &&
            !settings.Text.Contains("测试版") && !settings.Text.Contains("Beta",StringComparison.OrdinalIgnoreCase),
            "Release settings identity or defaults");
        Check(!session.State.ForcePanels,"Compatibility forced at launch");
        VerifyMenu(false,false);
        Command(DesktopTray.PanelMode);
        Check(session.State.ForcePanels && session.State.Active && sampling,"Enable forced panel compatibility");
        VerifyMenu(false,session.State.ForcePanels);
        Command(DesktopTray.PanelMode);
        Check(!session.State.ForcePanels,"Disable forced panel compatibility");
        log.WriteLine("PASS manual startup, no test target, independent autorun, FPS picker, release menus and compatibility check");

        double time=0;
        Point tip=new(650,335);
        void Feed(string shape,PointerKind expected,Point? at=null,bool down=false)
        {
            var point=at??tip;
            time+=.1;
            session.Update(()=>app.Sample(Shape(shape,point),WorkAreas[1],time,down,false,false));
            var current=session.Current;
            Check(current.Kind==expected,$"Release sample {shape} returned {current.Kind} instead of {expected}");
            if(expected is PointerKind.Arrow or PointerKind.Hand)
            {
                Check(current.Tip==new System.Numerics.Vector2(point.X,point.Y) && fruit.Visible &&
                    window.Armed && window.Changed,"Release pointer hotspot or protection");
                Check((current.Wrist!=null)==(expected==PointerKind.Hand),"Wrong wrist visibility");
            }
            else Restored(shape);
        }
        Feed("Hand",PointerKind.Settings,toggle.PointToScreen(new(toggle.Width/2,toggle.Height/2)));
        settings.Hide();
        Feed("Arrow",PointerKind.Arrow);
        Feed("Hand",PointerKind.Hand);
        for(int k=0;k<240 && session.Scene is not {Cue:Cue.Hold,Hanging:>=.999f};k++)
            Feed("Hand",PointerKind.Hand);
        Check(session.Scene is {Cue:Cue.Hold,Hanging:>=.999f} && !pet.Visible && fruit.Visible,
            "Release grip did not reach shared layer");
        Feed("Hand",PointerKind.Hand,down:true);
        Check(session.Current.Pressed.HasFlag(PointerButtons.Primary),"Missing primary edge during grip");
        Feed("Hand",PointerKind.Hand);
        Feed("Text",PointerKind.Text);
        Check(session.Scene==null && session.Current.Wrist==null,"Stale wrist after text cursor");
        Feed("Hand",PointerKind.Hand);
        Feed("Resize",PointerKind.Resize);
        Feed("Arrow",PointerKind.Arrow);
        log.WriteLine("PASS settings yield, arrow, hand, grip, press/release, text, resize, arrow and unchanged tip");

        Command(DesktopTray.Pause);
        Check(!sampling && session.State.Paused && toggle.Value==0,"Tray pause not reflected in settings");
        Restored("tray pause");
        Command(DesktopTray.Sleep);
        Command(DesktopTray.Wake);
        Command(DesktopTray.Lock);
        Command(DesktopTray.Unlock);
        Check(!sampling && session.State.Paused,"Wake or unlock overrode manual pause");
        Command(DesktopTray.Settings);
        Check(settings.Visible && !sampling && toggle.Value==0 && app.Target==null,"Reopening settings resumed desktop");
        VerifyMenu(true,false);
        void ClickToggle()
        {
            int centre=(toggle.Height/2<<16)|(toggle.Width/2);
            BetaNative.SendMessage(toggle.Handle,0x201,1,centre);
            BetaNative.SendMessage(toggle.Handle,0x202,0,centre);
            Application.DoEvents();
        }
        ClickToggle();
        Check(sampling && session.State.Active && toggle.Value==1 && app.Target==null,"Settings resume");
        ClickToggle();
        Check(!sampling && session.State.Paused && toggle.Value==0,"Settings pause");
        Restored("settings pause");
        Command(DesktopTray.Pause);
        Check(sampling && session.State.Active && toggle.Value==1 && autorun.Value==0 && !settings.Preferences.Startup,
            "Tray resume changed autorun or failed to update settings");
        settings.Hide();
        Feed("Hand",PointerKind.Hand);
        Command(DesktopTray.Quit);
        Check(quit && !sampling && !session.State.Active,"Release quit left sampling active");
        Restored("quit while displaying hand");
        log.WriteLine("PASS tray/settings pause sync, sleep, wake, lock, unlock, resume and exit restoration");
    });
}
