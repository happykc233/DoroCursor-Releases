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

// The production store and upgrade tests share exactly the same value names,
// types and ownership checks. Only the final IO is replaceable.
internal interface IReleaseValues
{
    object? Read(string branch,string name);
    void Update(string branch,string name,Func<object?,object?> change);
}

internal sealed class WindowsSettings(IReleaseValues values,string? executable) : ISettingsStore,IWindowStore,ILanguageStore
{
    internal WindowsSettings():this(new RegistryValues(),Environment.ProcessPath) { }

    const string Branch=CursorPreferences.Branch, RunBranch=CursorPreferences.RunBranch,
        RunName=CursorPreferences.RunName, ValueName=CursorPreferences.ValueName;
    const string LanguageKey="Language", WindowKey="SettingsWindow", RateKey="FrameRate";
    CursorPreferences confirmed=new();
    bool appearanceUnread;
    internal bool ReadProblem {get;private set;}

    static bool StorageFailure(Exception ex)=>ex is IOException or UnauthorizedAccessException
        or System.Security.SecurityException or ArgumentException;

    public CursorPreferences Read()
    {
        // A missing FrameRate means "follow the display". Read each value
        // independently, preserving its last confirmed state on access errors.
        ReadProblem=appearanceUnread=false;
        var appearance=confirmed;
        bool startup=confirmed.Startup;
        int rate=confirmed.FrameRate;
        try { appearance=CursorPreferences.Parse(values.Read(Branch,ValueName) as string); }
        catch(Exception ex) when(StorageFailure(ex)) { ReadProblem=appearanceUnread=true; }
        try { startup=CursorPreferences.OwnsStartup(values.Read(RunBranch,RunName) as string,executable); }
        catch(Exception ex) when(StorageFailure(ex)) { ReadProblem=true; }
        try { rate=values.Read(Branch,RateKey) is int hz && FrameRates.Options.Contains(hz)?hz:0; }
        catch(Exception ex) when(StorageFailure(ex)) { ReadProblem=true; }
        return confirmed=appearance with {Startup=startup,FrameRate=rate};
    }

    public void Write(CursorPreferences current,CursorPreferences previous)
    {
        bool appearance=current!=(previous with {Startup=current.Startup,FrameRate=current.FrameRate});
        if(appearance && appearanceUnread)throw new IOException("Previous appearance settings are unavailable.");
        if(!FrameRates.Options.Contains(current.FrameRate))throw new ArgumentOutOfRangeException(nameof(current));
        if(current.Startup!=previous.Startup)
        {
            // Another installation may have taken the Run value since Read().
            values.Update(RunBranch,RunName,before=>{
                if(before!=null && !CursorPreferences.OwnsStartup(before as string,executable))
                    throw new StartupConflict();
                return CursorPreferences.UpdatedStartup(before as string,current.Startup,executable);
            });
            if(CursorPreferences.OwnsStartup(values.Read(RunBranch,RunName) as string,executable)!=current.Startup)
                throw new IOException("Startup update was not confirmed.");
            confirmed=confirmed with {Startup=current.Startup};
        }
        if(current.FrameRate!=previous.FrameRate)
        {
            values.Update(Branch,RateKey,_=>current.FrameRate);
            if(!Equals(values.Read(Branch,RateKey),current.FrameRate))throw new IOException("Frame rate was not saved.");
            confirmed=confirmed with {FrameRate=current.FrameRate};
        }
        if(appearance)values.Update(Branch,ValueName,_=>current.Serialize());
        confirmed=current;
    }

    public string? ReadLanguage()=>values.Read(Branch,LanguageKey) as string;
    public void WriteLanguage(string code)=>values.Update(Branch,LanguageKey,_=>code);
    public WindowPreferences? ReadWindow()=>WindowPreferences.Parse(values.Read(Branch,WindowKey) as string);
    public void WriteWindow(WindowPreferences value)=>values.Update(Branch,WindowKey,_=>value.Serialize());

    sealed class RegistryValues : IReleaseValues
    {
        public object? Read(string branch,string name)
        {
            using var key=Registry.CurrentUser.OpenSubKey(branch);
            return key?.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
        }

        public void Update(string branch,string name,Func<object?,object?> change)
        {
            using var key=Registry.CurrentUser.CreateSubKey(branch);
            var before=key.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
            var after=change(before);
            if(Equals(before,after))return;
            if(after==null)key.DeleteValue(name,false);
            else key.SetValue(name,after,after is int?RegistryValueKind.DWord:RegistryValueKind.String);
        }
    }
}


internal sealed class StartupConflict : IOException { }

// Preserve the original four array positions and the actual OS startup switch.
internal sealed record CursorPreferences(int Height=90,int Width=30,int Opacity=70,int Speed=100,bool Startup=false,
    int DoroOpacity=100,bool CenterDot=false,int FrameRate=0)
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
    static string? Command(string? path)
    {
        if(string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) ||
            path.IndexOfAny(['"','\r','\n','\0'])>=0 || !path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))
            return null;
        return $"\"{path}\" --autorun";
    }
    internal static bool OwnsStartup(string? value)=>OwnsStartup(value,Environment.ProcessPath);
    internal static bool OwnsStartup(string? value,string? path)=>
        value!=null && string.Equals(value,Command(path),StringComparison.OrdinalIgnoreCase);
    internal static string? UpdatedStartup(string? registered,bool enable)=>
        UpdatedStartup(registered,enable,Environment.ProcessPath);
    internal static string? UpdatedStartup(string? registered,bool enable,string? path)
    {
        if(registered!=null && !OwnsStartup(registered,path))
        {
            if(enable)throw new StartupConflict();
            return registered;
        }
        if(!enable)return null;
        return Command(path) is {Length:<=260} line ? line : throw new IOException("Invalid startup path.");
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
}
