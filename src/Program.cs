namespace DoroCursor;

internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        var launch=Launch.Parse(args);
        if(launch.Mode==LaunchMode.Invalid) return 2;
        if(launch.Mode==LaunchMode.Guard) return DesktopCursor.Watch(launch.Owner,launch.Id);

        ApplicationConfiguration.Initialize();
        try { return Desktop.Run(launch.Mode==LaunchMode.Autorun); }
        catch(Exception error)
        {
            TextCatalog.Error(error);
            return 1;
        }
    }
}
