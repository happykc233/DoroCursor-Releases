using System.Globalization;

namespace DoroCursor;

internal enum LaunchMode { Invalid, Desktop, Autorun, Guard }

internal readonly record struct Launch(LaunchMode Mode, int Owner=0, string Id="")
{
    internal const string BetaAutorun="--beta-autorun";
    internal static Launch ParseBeta(string[] args)
    {
        if(args is [BetaAutorun])return new(LaunchMode.Autorun);
        var launch=Parse(args);
        return launch.Mode==LaunchMode.Autorun ? new(LaunchMode.Invalid) : launch;
    }

    // Reject unknown or extra arguments before initializing WinForms or opening any OS resources.
    internal static Launch Parse(string[] args) => args switch
    {
        [] => new(LaunchMode.Desktop),
        ["--autorun"] => new(LaunchMode.Autorun),
        [DesktopCursor.GuardFlag, var process, {Length: 32} id]
            when int.TryParse(process,NumberStyles.None,CultureInfo.InvariantCulture,out int pid)
                && pid>0 && Guid.TryParseExact(id,"N",out _) => new(LaunchMode.Guard,pid,id),
        _ => new(LaunchMode.Invalid)
    };
}
