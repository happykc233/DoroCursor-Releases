namespace DoroCursor;

// Only Desktop.Run opts into the current user's beta store. In-memory instances
// keep the same two switches for their lifetime and never access Windows settings.
internal sealed class BetaSettings(Action<int> command,BetaStartup? persistent=null) : ISettingsStore,IWindowStore,ILanguageStore,IDesktopSwitch
{
    CursorPreferences preferences=new();
    WindowPreferences? window;
    string language=TextCatalog.Code(UiLanguage.Chinese);

    internal static BetaSettings ForDesktop(Action<int> command)=>new(command,BetaStartup.ForDesktop());
    public bool ReadProblem {get;private set;}

    public CursorPreferences Read()
    {
        if(persistent==null)return preferences;
        ReadProblem=false;
        // A denied read of one field must not discard the other or reset any
        // in-memory preferences. Keep the last known value for the blocked field.
        try { preferences=preferences with {Startup=persistent.Enabled}; }
        catch(Exception error) when(BetaStartup.StorageFailure(error)) { ReadProblem=true; }
        try { preferences=preferences with {FrameRate=persistent.FrameRate}; }
        catch(Exception error) when(BetaStartup.StorageFailure(error)) { ReadProblem=true; }
        return preferences;
    }

    public void Write(CursorPreferences current,CursorPreferences previous)
    {
        if(persistent!=null)
        {
            if(current.Startup!=previous.Startup)
            {
                persistent.SetEnabled(current.Startup);
                preferences=preferences with {Startup=current.Startup};
            }
            if(current.FrameRate!=previous.FrameRate)persistent.SetFrameRate(current.FrameRate);
        }
        preferences=current;
        if(ReadProblem)Read();
    }
    public WindowPreferences? ReadWindow()=>window;
    public void WriteWindow(WindowPreferences value)=>window=value;
    public string ReadLanguage()=>language;
    public void WriteLanguage(string code)=>language=TextCatalog.Code(TextCatalog.Parse(code));

    public void Toggle()=>command(DesktopTray.Pause);
    internal static string Title(UiLanguage language)=>language switch {
        UiLanguage.English=>"Hand Cursor Beta",
        UiLanguage.Japanese=>"ハンドカーソル ベータ版",
        _=>"小手测试版"
    };
    internal static string Switch(UiLanguage language)=>language switch {
        UiLanguage.English=>"Desktop cursor",
        UiLanguage.Japanese=>"デスクトップカーソル",
        _=>"启用桌面光标"
    };
    internal static string Status(UiLanguage language)=>language switch {
        UiLanguage.English=>"Only startup and FPS are saved",
        UiLanguage.Japanese=>"自動起動と FPS のみ保存",
        _=>"仅保存自启动和帧率"
    };
}
