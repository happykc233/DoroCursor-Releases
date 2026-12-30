using static DoroCursor.WindowQA;
namespace DoroCursor;

// An isolated fixture. The language store is independent of all preference
// and window state reads/writes, including the simulated Run path.
internal static partial class LocaleTests
{
    sealed class Memory : ISettingsStore,IWindowStore,ILanguageStore
    {
        internal string? Code;
        internal string Values="[95,34,75,105,84,1]";
        internal string? Run=CursorPreferences.UpdatedStartup(null,true);
        internal WindowPreferences? Window;
        internal bool DenyLanguageRead,DenyLanguageWrite,DenyPreferences;
        internal int Writes,LanguageWrites;
        public CursorPreferences Read()=>CursorPreferences.Parse(Values) with { Startup=CursorPreferences.OwnsStartup(Run) };
        public void Write(CursorPreferences next,CursorPreferences previous)
        {
            if(DenyPreferences)throw new UnauthorizedAccessException();
            if(previous.Startup!=next.Startup)Run=CursorPreferences.UpdatedStartup(Run,next.Startup);
            Values=next.Serialize();
            Writes++;
        }
        public WindowPreferences? ReadWindow()=>Window;
        public void WriteWindow(WindowPreferences value)=>Window=value;
        public string? ReadLanguage()=>DenyLanguageRead?throw new UnauthorizedAccessException():Code;
        public void WriteLanguage(string value)
        {
            if(DenyLanguageWrite)throw new UnauthorizedAccessException();
            Code=value;
            LanguageWrites++;
        }
    }
    static readonly string[] Errors=[
        "无法启动指针保护。","无法确认指针恢复保护，已保留原指针。","指针保护已停止，已还原鼠标。",
        "找不到任务栏通知区域，已保留原指针。","模型资源格式有误","unexpected content"
    ];
    static void General(Renderer renderer,string folder,UiLanguage language,StreamWriter report)
    {
        string code=TextCatalog.Code(language);
        string L(string key)=>TextCatalog.Fmt(language,key);
        var memory=new Memory {Code=code,Values="[90,30,70,100]"};
        bool paused=false;
        SettingsWindow Open()=>new(renderer,()=>paused,memory,WorkAreas[2]);
        using(var w=Open())
        {
            w.LayoutScreen(WorkAreas[2],96);
            Check(w.Language==language&&!w.SaveProblem&&w.Text==L("Doro 与欧润吉")+" · "+L("鼠标设置"),"Reopen "+code);
            Check(w.Picker.Text==TextCatalog.Names[(int)language]&&w.Picker.AccessibleName==L("语言"),"Button language");
            Check(w.CaptionButtons.Select(c=>c.AccessibleName).SequenceEqual([L("最小化"),L("最大化"),L("关闭")]),"Title bar");
            Check(w.PageControls.Take(2).Select(c=>c.AccessibleName).SequenceEqual([L("常规"),L("动作")]),"Tabs");
            var tray=DesktopTray.Labels(language,false);
            var waiting=DesktopTray.Labels(language,true);
            Check(tray==(L("Doro 与欧润吉"),L("打开设置"),L("暂停"),L("退出软件"))&&waiting.Pause==L("恢复"),"Tray");
            report.WriteLine($"{code}  {tray.Tip} | {tray.Settings} | {tray.Pause} | {waiting.Pause} | {tray.Quit}");
            foreach(string key in Errors)
            {
                string message=TextCatalog.ErrorMessage(language,new InvalidOperationException(key));
                Check(!message.Contains("unexpected content")&&message.Length>3&&
                    (language==UiLanguage.Chinese||!message.Contains('针')&&!message.Contains('标')),"Mixed error");
                report.WriteLine("  "+message.Replace("\n"," "));
            }
            var osError=TextCatalog.ErrorMessage(language,new System.ComponentModel.Win32Exception(5,"unlocalized contents"));
            Check(osError==L("启动失败，请检查程序是否完整。")+"\n"+string.Format(L("Windows 错误 {0}"),5),"OS error context");
            report.WriteLine("  "+osError.Replace("\n"," "));
            var fields=w.PageControls.OfType<SettingsField>().ToDictionary(f=>f.Index);
            w.Commit(3,105);
            Check(fields[3].Display==(language==UiLanguage.English?"1.05×":"1.05 倍")&&
                fields[0].Display==(language==UiLanguage.Chinese?"90 像素":"90 px"),"Units");
            w.Commit(3,100);
            w.Commit(SettingsField.Startup,0);
            void Save(string label)=>PreferenceTests.Save(w,folder,code+"-"+label);
            Save("01-general");
            w.LayoutScreen(WorkAreas[0],120);
            paused=true;
            var picker=w.Picker;
            int writes=memory.LanguageWrites;
            Check(picker.Command(Keys.Enter)&&picker.Expanded,"Picker Enter");
            var access=picker.AccessibilityObject;
            Check(access.GetChildCount()==3,"Menu count");
            for(int i=0;i<3;i++)
            {
                var option=access.GetChild(i)!;
                Check(option.Name==TextCatalog.Names[i]&&option.State.HasFlag(AccessibleStates.Selected)==(i==(int)language),"Menu item");
            }
            Save("02-menu-paused");
            picker.Command(Keys.Down);
            Check(picker.Highlight==((int)language+1)%3,"Menu navigation");
            Check(picker.Command(Keys.Escape)&&!picker.Expanded&&memory.LanguageWrites==writes&&w.Language==language,"Cancel");
            memory.DenyPreferences=true;
            var p=w.Preferences;
            w.Commit(2,55);
            Check(w.Preferences==p&&w.SaveProblem&&w.SaveStatus==L("保存失败，请检查权限后重试。"),"Save failure");
            Save("03-preferences-failed");
            memory.DenyPreferences=false;
            w.Commit(2,55);
            Check(!w.SaveProblem&&w.Preferences.Opacity==55,"Save retry");
            memory.DenyLanguageWrite=true;
            void Next()
            {
                Check(picker.Command(Keys.Space)&&picker.Command(Keys.Down)&&picker.Command(Keys.Enter),"Menu select");
            }
            Next();
            Check(w.Language==language&&w.SaveProblem&&w.SaveStatus==L("语言保存失败，请检查权限后重试。"),"Language rollback");
            Save("04-language-failed");
            memory.DenyLanguageRead=true;
            Next();
            Check(w.Language==language&&w.SaveProblem,"Keep last confirmed language");
            memory.DenyLanguageRead=memory.DenyLanguageWrite=false;
            Next();
            Check((int)w.Language==((int)language+1)%3&&!w.SaveProblem,"Language retry");
            w.Choose(language);
            w.Commit(SettingsField.Reset,1);
            Check(w.Preferences==new CursorPreferences()&&memory.Code==code&&paused,"Reset changed language");
            Layout(w,language,report);
        }
        using var reopened=Open();
        Check(reopened.Language==language&&reopened.Preferences==new CursorPreferences(),"Lost language");
    }

    static void Legacy(Renderer renderer,string? code,string values)
    {
        var memory=new Memory {Code=code,Values=values};
        string? command=memory.Run;
        using var w=new SettingsWindow(renderer,()=>false,memory,WorkAreas[2]);
        Check(w.Language==UiLanguage.Chinese&&w.Preferences==(CursorPreferences.Parse(values) with {Startup=true}),"Legacy preference load");
        foreach(var language in new[]{UiLanguage.English,UiLanguage.Japanese,UiLanguage.Chinese})
        {
            w.Choose(language);
            Check(w.Language==language&&memory.Code==TextCatalog.Code(language),"Storage code");
            Check(memory.Values==values&&memory.Run==command&&memory.Writes==0&&w.Preferences.Startup,"Unrelated writes");
        }
        Check(memory.LanguageWrites==3,"Language writes");
    }
    public static int Run(string folder)
    {
        Directory.CreateDirectory(folder);
        using var renderer=new Renderer();
        using var log=File.CreateText(Path.Combine(folder,"languages.txt"));
        Legacy(renderer,null,"[106,29,42,115]");
        Legacy(renderer,"not-a-language","[90,40,80,125,34,1]");
        log.WriteLine("Missing, invalid, four/six values, separate language writes and original startup path checked in memory.");
        foreach(var language in Enum.GetValues<UiLanguage>())General(renderer,folder,language,log);
        ActionLabels(renderer,folder,log);
        GlyphProbe.Report(log);
        log.WriteLine("In-memory General checks passed. Tray strings and error paths exercised without changing the system pointer or registering a tray icon.");
        return 0;
    }
}
