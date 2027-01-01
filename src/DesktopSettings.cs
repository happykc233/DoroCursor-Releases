namespace DoroCursor;

// The desktop switch controls this process. Only persisted preferences go to Windows.
internal sealed class DesktopSettings(Action<int> command,WindowsSettings store)
    : ISettingsStore,IWindowStore,ILanguageStore,IDesktopSwitch
{
    public bool ReadProblem=>store.ReadProblem;
    public void Toggle()=>command(DesktopTray.Pause);
    public CursorPreferences Read()=>store.Read();
    public void Write(CursorPreferences value,CursorPreferences previous)=>store.Write(value,previous);
    public WindowPreferences? ReadWindow()=>store.ReadWindow();
    public void WriteWindow(WindowPreferences value)=>store.WriteWindow(value);
    public string? ReadLanguage()=>store.ReadLanguage();
    public void WriteLanguage(string code)=>store.WriteLanguage(code);
}
