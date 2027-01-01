using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using static DoroCursor.WindowQA;
namespace DoroCursor;

internal static class BetaSettingsTests
{
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern nint SendMessage(nint hwnd,int message,nint wParam,nint lParam);

    // No system input. Only the private, unshown form's own child control
    // receives the two local messages. No desktop layers or tray are started.
    static void Press(SettingsField field,Keys key)
    {
        Check(field.FindForm() is SettingsWindow {Visible:false},"Expected hidden settings");
        SendMessage(field.Handle,0x0100,(int)key,1);
        SendMessage(field.Handle,0x0101,(int)key,unchecked((int)0xC0000001));
    }

    internal static int Run(string folder)=>InstanceTests.OnPrivateDesktop((desktop,name)=>
    {
        using var report=new StreamWriter(Path.Combine(folder,"beta-settings.txt")){AutoFlush=true};
        report.WriteLine($"Hidden controls on private desktop {name}. Memory-only store. Pause callback uses DesktopState only.");
        using var renderer=new Renderer();
        var state=new DesktopState();
        state.Command(DesktopTray.Pause);
        int commands=0;
        var memory=new BetaSettings(id=>{
            Check(id==DesktopTray.Pause,"Unexpected desktop command");
            state.Command(id);
            commands++;
        });
        Check(FrameRates.Options.SequenceEqual([0,30,60,90,120,144,165,180,240,360]),"Frame rate choices");
        var area=WorkAreas[2];
        using(var w=new SettingsWindow(renderer,()=>state.Paused,memory,area)){
            w.LayoutScreen(area,96);
            var fields=w.PageControls.OfType<SettingsField>().ToDictionary(f=>f.Index);
            var toggle=fields[SettingsField.Startup];
            var autorun=fields[SettingsField.Autorun];
            var rate=w.RatePicker??throw new InvalidDataException("Frame-rate selector missing");
            void Save(string file)
            {
                Check(!w.Visible && !w.TimerRunning,"Unintended window or timer");
                using var image=Capture(w);
                image.Save(Path.Combine(folder,file+".png"),ImageFormat.Png);
            }
            void Expect(bool enabled,int calls)
            {
                Check(state.Active==enabled && toggle.Value==(enabled?1:0) && commands==calls,
                      $"Switch mismatch enabled={enabled} value={toggle.Value} commands={commands}");
                Check(memory.Read()==w.Preferences && autorun.Value==(w.Preferences.Startup?1:0) && !w.SaveProblem,
                    "Startup state or memory out of sync");
            }
            Check(w.Language==UiLanguage.Chinese && w.Text.Contains("小手测试版") &&
                  toggle.Text=="启用桌面光标" && autorun.Text=="开机自启动" && w.SaveStatus.Contains("帧率")
                  && rate.AccessibleName=="帧率" && rate.Hertz==FrameRates.ForWindow(w.Handle)
                  && rate.Text=="自动跟随显示器 · "+rate.Hertz+" Hz","Beta labels");
            Expect(false,0);
            Save("01-paused");
            Press(autorun,Keys.Space);
            Check(w.Preferences.Startup,"Startup toggle not committed");
            Expect(false,0);
            rate.Command(Keys.Enter);
            Save("01-rate-list");
            rate.Command(Keys.End);
            rate.Command(Keys.Escape);
            Check(!rate.Expanded && w.Preferences.FrameRate==0,"Esc committed a selection");
            foreach(int hz in FrameRates.Options.Skip(1))
            {
                rate.Command(Keys.Space);
                rate.Command(Keys.Down);
                rate.Command(Keys.Enter);
                Check(w.Preferences.FrameRate==hz && rate.Text==hz+" FPS" && memory.Read().Startup,"Rate "+hz);
                Expect(false,0);
            }
            rate.Command(Keys.Enter);
            var options=rate.AccessibilityObject;
            Check(options.GetChildCount()==10 && options.GetChild(0)?.Name?.Contains(" Hz")==true,"Rate options");
            options.GetChild(5)!.DoDefaultAction();
            w.Commit(SettingsField.FrameRate,97);
            Check(!rate.Expanded && w.Preferences.FrameRate==144,"Select 144 or reject unknown rate");
            Press(toggle,Keys.Space);
            Expect(true,1);
            w.Commit(SettingsField.Startup,1);
            Expect(true,1);
            Press(fields[0],Keys.Right);
            Press(fields[SettingsField.Dot],Keys.Space);
            Check(memory.Read()==new CursorPreferences(Height:91,CenterDot:true,Startup:true,FrameRate:144),"In-memory changes");
            Save("02-active");
            Press(fields[SettingsField.Reset],Keys.Enter);
            Check(w.Preferences==new CursorPreferences() && memory.Read()==w.Preferences,"Reset");
            Expect(true,1);
            Press(toggle,Keys.Enter);
            Expect(false,2);
            state.Command(DesktopTray.Pause);
            w.RefreshBeta();
            Expect(true,2);
            state.Command(DesktopTray.Pause);
            w.RefreshBeta();
            Expect(false,2);
            Press(autorun,Keys.Enter);
            w.Commit(SettingsField.FrameRate,90);
            Press(fields[SettingsField.Reset],Keys.Space);
            Check(memory.Read()==new CursorPreferences() && rate.Text.Contains(" Hz"),"Paused reset");
            Expect(false,2);
            report.WriteLine("PASS startup and all rates, auto "+rate.Hertz+" Hz, Esc, accessible selection, reset while paused.");
            report.WriteLine("PASS paused by default, Space, repeated enable, sliders, marker, reset while active, Enter, tray refresh in both directions.");
            foreach(var lang in Enum.GetValues<UiLanguage>()){
                w.Choose(lang);
                Check(w.Text.Contains(BetaSettings.Title(lang)) && w.AccessibleDescription==BetaSettings.Status(lang)
                    && toggle.AccessibleName==BetaSettings.Switch(lang) && toggle.Text==toggle.AccessibleName
                    && memory.ReadLanguage()==TextCatalog.Code(lang) && TextCatalog.DesktopLanguage==lang,"Language "+lang);
                Expect(false,2);
                Check(autorun.Text==TextCatalog.Fmt(lang,"开机自启动") && rate.AccessibleName==TextCatalog.Fmt(lang,"帧率")
                    && rate.Text==string.Format(TextCatalog.Fmt(lang,"自动跟随显示器 · {0} Hz"),rate.Hertz),"Translated options");
                if(lang!=UiLanguage.Chinese)Save("03-"+TextCatalog.Code(lang));
                int count=0;
                foreach(var work in WorkAreas)
                foreach(int dpi in Dpis)
                foreach(bool fill in new[]{false,true})
                {
                    w.LayoutScreen(work,dpi,fill);
                    var controls=w.PageControls.Concat(w.CaptionButtons).ToArray();
                    foreach(var control in controls)
                    {
                        Check(w.ClientRectangle.Contains(control.Bounds)&&control.Width>0&&control.Height>0,
                            "Outside client "+control.Text);
                        foreach(var other in controls)
                            Check(other==control||!control.Bounds.IntersectsWith(other.Bounds),"Overlap "+control.Text+" / "+other.Text);
                    }
                    foreach(var button in new[]{toggle,autorun})
                    {
                        var text=TypeFit.Measure(lang,button.Text,button.LabelSize,true);
                        Check(text.Width+60<button.Width/w.UiScale && text.Height<button.Height/w.UiScale,
                            "Toggle label "+button.Text);
                    }
                    Check(rate.TabIndex>autorun.TabIndex && autorun.TabIndex>toggle.TabIndex && rate.TabIndex<w.Picker.TabIndex
                        && w.Picker.TabIndex<fields[SettingsField.Reset].TabIndex,"Tab order");
                    rate.Command(Keys.Enter);
                    Check(rate.Expanded&&w.RightPane.Contains(rate.Bounds),"Dropdown bounds "+rate.Bounds);
                    for(int i=0;i<10;i++)
                    {
                        var row=rate.Row(i);
                        Check(rate.ClientRectangle.Contains(row),"Option bounds "+i);
                        float width=row.Width-49*w.UiScale;
                        var fit=TypeFit.Fit(lang,rate.Caption(i),18*w.UiScale,true,width,row.Height);
                        Check(fit.Width<=width && fit.Height<=row.Height,"Option caption "+i);
                    }
                    rate.Command(Keys.Escape);
                    count++;
                }
                report.WriteLine($"{lang} | {count} layouts | no clipped controls or switch labels | all ten rows inside pane");
                w.LayoutScreen(WorkAreas[0],96);
                Save("04-small-"+TextCatalog.Code(lang));
                w.LayoutScreen(area,96);
                report.WriteLine($"{lang} | {w.Text} | {toggle.Text} | {w.SaveStatus}");
            }
            rate.Command(Keys.Enter);
            w.ShowActions(true);
            Check(!rate.Expanded&&!w.PageControls.Contains(rate),"Frame rate dropdown on Actions");
            w.ShowActions(false);
            w.Commit(2,54);
            Press(autorun,Keys.Space);
            w.Commit(SettingsField.FrameRate,165);
            Expect(false,2);
        }
        Check(memory.ReadWindow()!=null,"Placement missing in session");
        using(var reopened=new SettingsWindow(renderer,()=>state.Paused,memory,area)){
            Check(reopened.Preferences.Opacity==54 && reopened.Language==UiLanguage.Japanese && reopened.Preferences.Startup
                && reopened.RatePicker?.Text=="165 FPS",
                "Session state lost on reopening");
        }
        var fresh=new BetaSettings(_=>throw new InvalidOperationException("Unexpected command"));
        Check(fresh.Read()==new CursorPreferences() && fresh.ReadWindow()==null &&
            fresh.ReadLanguage()==TextCatalog.Code(UiLanguage.Chinese),"Fresh session did not reset");
        using var clean=new SettingsWindow(renderer,()=>state.Paused,fresh,area);
        Check(clean.Language==UiLanguage.Chinese && !clean.Visible,"New beta language");
        report.WriteLine("PASS memory session restored both new settings and placement, fresh defaults Chinese.");
        Failures(renderer,folder,report);
    });

    sealed class Blocked : IBetaValues
    {
        internal bool Unreadable=true,Conflict;
        public object? Read(string branch,string name)=>Unreadable?throw new UnauthorizedAccessException():null;
        public void Update(string branch,string name,Func<object?,object?> change)
        {
            if(Conflict)change("other application");
            throw new UnauthorizedAccessException();
        }
    }
    static void Failures(Renderer renderer,string folder,StreamWriter report)
    {
        var blocked=new Blocked();
        var memory=new BetaSettings(_=>throw new InvalidOperationException("Desktop action"),new(blocked,@"C:\QA\Beta.exe"));
        using var w=new SettingsWindow(renderer,()=>true,memory,WorkAreas[2]);
        Check(w.SaveProblem && w.SaveStatus.Contains("读取失败"),"Read failure hidden");
        blocked.Unreadable=false;
        w.Commit(SettingsField.FrameRate,120);
        Check(w.SaveProblem && w.SaveStatus.Contains("保存失败") && w.RatePicker!.Text.Contains(" Hz")
              && !w.Preferences.Startup && w.Preferences.FrameRate==0,"Failed rate edit not reverted");
        using var image=Capture(w);
        image.Save(Path.Combine(folder,"05-denied.png"),ImageFormat.Png);
        blocked.Conflict=true;
        w.Commit(SettingsField.Autorun,1);
        Check(w.SaveProblem && w.SaveStatus.Contains("其他程序") && !w.Preferences.Startup,"Startup conflict");
        report.WriteLine("PASS simulated denied read, denied write, and startup conflict. Display reverted to confirmed preferences.");
    }
}
