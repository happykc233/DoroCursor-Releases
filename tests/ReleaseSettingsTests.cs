using System.Drawing.Imaging;
using static DoroCursor.WindowQA;

namespace DoroCursor;

// Persist the same settings across two hidden windows, independently of the
// running desktop. No real store, input, shell or cursor APIs are involved.
internal static class ReleaseSettingsTests
{
    sealed class Memory : ISettingsStore,IWindowStore,ILanguageStore,IDesktopSwitch
    {
        internal CursorPreferences Saved=new(Height:88,Width:26,Opacity:75,Speed:110,DoroOpacity:89,CenterDot:true);
        internal bool Paused,Deny;
        internal int Toggles,Writes;
        WindowPreferences? placement;
        string locale="zh-CN";
        public bool ReadProblem {get;set;}
        public CursorPreferences Read()=>Saved;
        public void Write(CursorPreferences current,CursorPreferences previous)
        {
            Check(previous==Saved,"Unconfirmed settings overwrite");
            if(Deny)throw new UnauthorizedAccessException();
            Saved=current;
            Writes++;
        }
        public WindowPreferences? ReadWindow()=>placement;
        public void WriteWindow(WindowPreferences value)=>placement=value;
        public string ReadLanguage()=>locale;
        public void WriteLanguage(string value)=>locale=value;
        public void Toggle(){Paused=!Paused;Toggles++;}
    }

    internal static int Run(string folder)=>InstanceTests.OnPrivateDesktop((_,name)=>
    {
        using var report=new StreamWriter(Path.Combine(folder,"release-settings.txt")){AutoFlush=true};
        report.WriteLine($"Private desktop {name}, unshown windows, in-memory settings and desktop state.");
        using var renderer=new Renderer();
        var store=new Memory();
        var area=WorkAreas[2];
        SettingsWindow Open()=>new(renderer,()=>store.Paused,store,area);
        using(var window=Open())
        {
            void Save(string file)
            {
                Check(!window.Visible&&!window.TimerRunning,"Unexpected live settings window");
                using var image=Capture(window);
                image.Save(Path.Combine(folder,file+".png"),ImageFormat.Png);
            }
            var fields=window.PageControls.OfType<SettingsField>().ToDictionary(f=>f.Index);
            var desktop=fields[SettingsField.Startup];
            var startup=fields[SettingsField.Autorun];
            var rate=window.RatePicker??throw new InvalidDataException("No frame-rate selector");
            window.LayoutScreen(area,96);
            Check(window.Text==SettingsWindow.Caption && window.SaveStatus=="更改自动保存" && window.Preferences==store.Saved
                && desktop.Value==1 && startup.Value==0 && store.Writes==0,"Release defaults and labels");
            Save("01-general");
            store.ReadProblem=true;
            Check(window.SaveProblem && window.SaveStatus.Contains("读取失败"),"Unreadable settings not indicated");
            store.ReadProblem=false;
            rate.Command(Keys.Enter);
            Save("02-rates");
            rate.Command(Keys.Escape);
            foreach(var lang in Enum.GetValues<UiLanguage>())
            {
                window.Choose(lang);
                string L(string key)=>TextCatalog.Fmt(lang,key);
                Check(window.Text==L("Doro 与欧润吉")+" · "+L("鼠标设置") && window.AccessibleDescription==L("更改自动保存")
                    && desktop.Text==BetaSettings.Switch(lang) && startup.Text==L("开机自启动") && rate.AccessibleName==L("帧率")
                    && TextCatalog.DesktopLanguage==lang && store.ReadLanguage()==TextCatalog.Code(lang),"Localization "+lang);
                Check(rate.Text==string.Format(L("自动跟随显示器 · {0} Hz"),FrameRates.ForWindow(window.Handle)),"Auto target");
                int layouts=0;
                foreach(var work in WorkAreas)
                foreach(int dpi in Dpis)
                foreach(bool fill in new[]{false,true})
                {
                    window.LayoutScreen(work,dpi,fill);
                    var controls=window.PageControls.Concat(window.CaptionButtons).ToArray();
                    foreach(var c in controls)
                        Check(window.ClientRectangle.Contains(c.Bounds)&&!controls.Any(o=>o!=c&&o.Bounds.IntersectsWith(c.Bounds)),
                            "Overlap or clipping "+c.Text);
                    rate.Command(Keys.Enter);
                    Check(window.RightPane.Contains(rate.Bounds) && rate.AccessibilityObject.GetChildCount()==10,"Dropdown layout");
                    rate.Command(Keys.Escape);
                    layouts++;
                }
                window.LayoutScreen(area,96);
                if(lang!=UiLanguage.Chinese)Save("03-"+TextCatalog.Code(lang));
                report.WriteLine($"{lang} | {layouts} layouts | {window.Text} | {window.SaveStatus}");
            }
            window.Choose(UiLanguage.Chinese);
            PreferenceTests.Key(desktop,Keys.Space);
            window.Commit(SettingsField.Startup,0);
            Check(store.Paused && desktop.Value==0 && store.Toggles==1 && store.Writes==0,"Pause changed saved preferences");
            PreferenceTests.Key(startup,Keys.Enter);
            foreach(int hz in FrameRates.Options.Skip(1))
            {
                rate.Command(Keys.Enter);
                rate.Command(Keys.Down);
                rate.Command(Keys.Enter);
                Check(store.Saved.FrameRate==hz && rate.Text==hz+" FPS" && store.Saved.Startup && store.Paused,"Rate "+hz);
            }
            window.Commit(SettingsField.FrameRate,144);
            store.Deny=true;
            window.Commit(SettingsField.FrameRate,60);
            Check(window.SaveProblem && window.SaveStatus.Contains("保存失败") && rate.Text=="144 FPS","Denied write");
            store.Deny=false;
            window.Commit(0,97);
            Check(!window.SaveProblem && store.Saved.Height==97 && store.Saved.Startup && store.Saved.FrameRate==144,"Recovery");
            Save("04-paused");
            report.WriteLine("PASS pause independent of startup, all ten rates, save denial, rollback and recovery.");

            int writes=store.Writes;
            void Click(int tab)=>window.PageControls.OfType<SettingsCommand>().Single(c=>c.TabIndex==tab).AccessibilityObject.DoDefaultAction();
            Click(1);
            for(int group=0;group<3;group++)
            {
                Click(2+group);
                for(int slot=0;slot<12;slot++)
                {
                    Click(10+slot);
                    int i=12*group+slot;
                    var demo=window.CurrentDemo!;
                    Check(demo.Index==i && demo.Duration>0 && (demo.Hand!=null)==(group==2) && window.Playing,"Action "+i);
                    if(i==28)
                    {
                        window.SeekPaused(demo.Hand!.PosterSeconds);
                        Save("05-hand-actions");
                        Click(31);
                        Check(window.Playing && window.PlaybackSeconds==0,"Replay");
                    }
                }
            }
            Click(0);
            Check(!window.ActionsVisible && window.PageControls.Contains(rate) && store.Paused && store.Toggles==1
                && store.Writes==writes,"Gallery changed the desktop or preferences");
            window.Choose(UiLanguage.Japanese);
            report.WriteLine("PASS 36 actions, hand gallery screenshot, pause and replay without desktop side effects.");
        }
        Check(store.ReadWindow()!=null,"Placement missing");
        using var reopened=Open();
        Check(reopened.Language==UiLanguage.Japanese && reopened.Preferences==store.Saved && reopened.RatePicker?.Text=="144 FPS"
            && reopened.Preferences is {Height:97,Startup:true,CenterDot:true},"Release settings reload");
        reopened.Commit(SettingsField.Reset,0);
        Check(store.Saved==new CursorPreferences() && store.Paused && store.Toggles==1,"Reset resumed desktop");
        store.Paused=false;
        reopened.RefreshDesktop();
        var active=reopened.PageControls.OfType<SettingsField>().Single(f=>f.Index==SettingsField.Startup);
        Check(active.Value==1 && !store.Saved.Startup && store.Toggles==1,"Tray resume not reflected");
        report.WriteLine("PASS reopening saved values and language, reset while paused, tray state refresh.");
    });
}
