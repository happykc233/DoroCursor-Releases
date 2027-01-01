using Microsoft.Win32;

namespace DoroCursor;

// Keep both names and read/write access independent from the released build.
// A test can supply the exact same key/value interface entirely in memory.
internal interface IBetaValues
{
    object? Read(string branch,string name);
    void Update(string branch,string name,Func<object?,object?> change);
}

internal sealed class BetaStartup(IBetaValues values,string? executable)
{
    internal const string RunName="DoroCursorBeta";
    internal const string Branch=@"Software\DoroCursorBeta";
    internal const string RateName="FrameRate";
    internal static BetaStartup ForDesktop()=>new(new WindowsValues(),Environment.ProcessPath);
    readonly string? command=CommandFor(executable);

    static string? CommandFor(string? path)
    {
        if(string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) ||
            path.IndexOfAny(['"','\r','\n','\0'])>=0 || !path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))
            return null;
        string line=$"\"{path}\" {Launch.BetaAutorun}";
        // Run accepts a command line up to 260 characters, including arguments.
        return line.Length<=260?line:null;
    }

    bool Owns(object? value)=>command!=null && value is string text &&
        text.Equals(command,StringComparison.OrdinalIgnoreCase);
    internal bool Enabled=>Owns(values.Read(CursorPreferences.RunBranch,RunName));

    internal static bool StorageFailure(Exception ex)=>ex is IOException or UnauthorizedAccessException
        or System.Security.SecurityException or ArgumentException;

    internal bool CanStart()
    {
        try { return Enabled; }
        catch(Exception error) when(StorageFailure(error)) { return false; }
    }

    internal void SetEnabled(bool enabled)
    {
        if(command==null)throw new IOException("No usable executable path for startup.");
        values.Update(CursorPreferences.RunBranch,RunName,existing=>{
            if(existing!=null && !Owns(existing))throw new StartupConflict();
            return enabled?command:null;
        });
        if(Enabled!=enabled)throw new IOException("Startup entry did not match the requested state.");
    }

    internal int FrameRate=>values.Read(Branch,RateName) is int hz && FrameRates.Options.Contains(hz)?hz:0;

    internal void SetFrameRate(int hz)
    {
        if(!FrameRates.Options.Contains(hz))throw new ArgumentOutOfRangeException(nameof(hz));
        values.Update(Branch,RateName,_=>hz);
        if(!Equals(values.Read(Branch,RateName),hz))throw new IOException("Frame rate was not saved.");
    }

    sealed class WindowsValues : IBetaValues
    {
        public object? Read(string branch,string name)
        {
            using var key=Registry.CurrentUser.OpenSubKey(branch);
            return key?.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
        }

        public void Update(string branch,string name,Func<object?,object?> change)
        {
            // Check ownership against the current value in the writable key,
            // including changes made since the settings window was opened.
            using var key=Registry.CurrentUser.CreateSubKey(branch);
            var before=key.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
            var after=change(before);
            if(Equals(before,after))return;
            if(after==null)key.DeleteValue(name,false);
            else key.SetValue(name,after,after is int?RegistryValueKind.DWord:RegistryValueKind.String);
        }
    }
}
