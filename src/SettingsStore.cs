using Microsoft.Win32;
using System.Text.Json;

namespace DoroCursor;

internal interface ISettingsStore
{
    CursorPreferences Read();
    void Write(CursorPreferences current,CursorPreferences previous);
}

// Kept separate so a language change cannot rewrite the legacy array,
// window placement or the Windows startup command.
internal interface ILanguageStore
{
    string? ReadLanguage();
    void WriteLanguage(string code);
}

internal sealed class WindowsSettings : ISettingsStore,IWindowStore,ILanguageStore
{
    CursorPreferences confirmed=new();
    public CursorPreferences Read()=>confirmed=CursorPreferences.Load(confirmed);
    public void Write(CursorPreferences current,CursorPreferences previous)
    {
        current.Save(previous);
        confirmed=current;
    }

    const string LanguageKey="Language";
    public string? ReadLanguage()
    {
        using var key=Registry.CurrentUser.OpenSubKey(CursorPreferences.Branch);
        return key?.GetValue(LanguageKey,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
    }
    public void WriteLanguage(string code)
    {
        using var key=Registry.CurrentUser.CreateSubKey(CursorPreferences.Branch);
        key.SetValue(LanguageKey,code,RegistryValueKind.String);
    }

    const string WindowKey="SettingsWindow";
    public WindowPreferences? ReadWindow()
    {
        using var key=Registry.CurrentUser.OpenSubKey(CursorPreferences.Branch);
        return WindowPreferences.Parse(key?.GetValue(WindowKey, null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string);
    }
    public void WriteWindow(WindowPreferences value)
    {
        using var key=Registry.CurrentUser.CreateSubKey(CursorPreferences.Branch);
        key.SetValue(WindowKey,value.Serialize(),RegistryValueKind.String);
    }
}

internal sealed class StartupConflict : IOException { }

// Preserve the original four array positions and the actual OS startup switch.
internal sealed record CursorPreferences(int Height=90,int Width=30,int Opacity=70,int Speed=100,bool Startup=false,
    int DoroOpacity=100,bool CenterDot=false)
{
    internal const string Branch = @"Software\DoroCursor";
    internal const string RunBranch = @"Software\Microsoft\Windows\CurrentVersion\Run";
    internal const string RunName = "DoroCursor";
    internal const string ValueName = "Preferences";
    internal static readonly int[] Low = [48,16,20,50,20];
    internal static readonly int[] High = [180,64,100,150,100];
    internal static readonly int[] Increment = [1,1,1,5,1];
    internal int this[int index] => index switch {0=>Height,1=>Width,2=>Opacity,3=>Speed,4=>DoroOpacity,_=>throw new ArgumentOutOfRangeException()};
    internal Frame Apply(Frame frame)=>frame with {DoroOpacity=DoroOpacity/100f,CenterDot=CenterDot};
    internal CursorPreferences Adjust(int index,int value)
    {
        value=Math.Clamp(value,Low[index],High[index]);
        return index switch
        {
            0=>this with { Height=value },
            1=>this with { Width=value },
            2=>this with { Opacity=value },
            3=>this with { Speed=value },
            4=>this with { DoroOpacity=value },
            _=>throw new ArgumentOutOfRangeException()
        };
    }
    static string Command => $"\"{Environment.ProcessPath}\" --autorun";
    internal static bool OwnsStartup(string? value)=>string.Equals(value,Command,StringComparison.OrdinalIgnoreCase);
    internal static string? UpdatedStartup(string? registered,bool enable)
    {
        if(!string.IsNullOrEmpty(registered)&&!OwnsStartup(registered))
        {
            if(enable)throw new StartupConflict();
            return registered;
        }
        return enable ? Command : null;
    }
    internal static CursorPreferences Parse(string? text)
    {
        CursorPreferences result=new();
        if(text is null || text.Length>=1024)return result;
        try
        {
            var values=JsonSerializer.Deserialize<int[]>(text);
            if(values is not {Length:4 or 6})return result;
            for(int i=0;i<Math.Min(values.Length,Low.Length);i++)result=result.Adjust(i,values[i]);
            return result with {CenterDot=values.Length==6 && values[5]==1};
        }
        catch(JsonException) { return result; }
    }
    internal string Serialize()=>DoroOpacity==100 && !CenterDot
        ? JsonSerializer.Serialize(new[]{Height,Width,Opacity,Speed})
        : JsonSerializer.Serialize(new[]{Height,Width,Opacity,Speed,DoroOpacity,CenterDot?1:0});
    static string? ReadRun()
    {
        using var key=Registry.CurrentUser.OpenSubKey(RunBranch);
        return key?.GetValue(RunName,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
    }
    internal static CursorPreferences Load(CursorPreferences? fallback=null)
    {
        CursorPreferences result=fallback??new();
        try
        {
            using var key=Registry.CurrentUser.OpenSubKey(Branch);
            result=Parse(key?.GetValue(ValueName) as string);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or System.Security.SecurityException) { }
        try { return result with {Startup=OwnsStartup(ReadRun())}; }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { return result with {Startup=fallback?.Startup??false}; }
    }

    internal void Save(CursorPreferences previous)
    {
        if(this!=(previous with {Startup=Startup}))
        {
            using var key=Registry.CurrentUser.CreateSubKey(Branch);
            key.SetValue(ValueName,Serialize(),RegistryValueKind.String);
        }
        if(Startup!=previous.Startup)
        {
            using var key=Registry.CurrentUser.CreateSubKey(RunBranch);
            object? existing=key.GetValue(RunName,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
            if(existing is not (null or string))throw new StartupConflict();
            var before=(string?)existing;
            var after=UpdatedStartup(before,Startup);
            if(after==before)return;
            if(after==null) key.DeleteValue(RunName,false);
            else key.SetValue(RunName,after,RegistryValueKind.String);
        }
    }
}
