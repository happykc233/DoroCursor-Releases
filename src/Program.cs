namespace DoroCursor;

internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            // Explicit offline verification never enters Desktop.Run. The worker
            // verifies its private desktop before opening a form or a test file.
            if(args is ["--isolated-review",_,"--candidate" or "--movie" or "--cadence" or "--layers" or "--layers-old" or "--layers-cold" or "--layers-60" or "--layers-120"])return Regression.Main(args);
#if DESKTOP_RELEASE
            const string verify="--verify-";
#else
            const string verify="--hand-";
#endif
            if(args is [var option] && option.StartsWith(verify,StringComparison.Ordinal))
            {
                switch(option[verify.Length..])
                {
                    case "check": return Regression.Main(["--candidate"]);
                    case "144": return Regression.Main(["--layers"]);
                    case "layers":
                        foreach(string mode in new[]{"--layers-old","--layers-60","--layers-cold","--layers","--layers-120"})
                            if(Regression.Main([mode])!=0)return 1;
                        return 0;
                    case "perf": return Regression.Main(["--cadence"]);
                    case "movie": return Regression.Main(["--movie"]);
                }
            }
#if DESKTOP_RELEASE
            var launch=Launch.Parse(args);
            if(launch.Mode==LaunchMode.Invalid)return 2;
            if(launch.Mode==LaunchMode.Guard)return DesktopCursor.Watch(launch.Owner,launch.Id);
            bool autorun=launch.Mode==LaunchMode.Autorun;
            if(autorun && !new WindowsSettings().Read().Startup)return 0;
            ApplicationConfiguration.Initialize();
            return Desktop.Run(autorun);
#elif DESKTOP_BETA
            if(args is ["--hand-trial"])
            {
                ApplicationConfiguration.Initialize();
                return HandTrial.Run();
            }
            var launch=Launch.ParseBeta(args);
            if(launch.Mode==LaunchMode.Invalid)return 2;
            if(launch.Mode==LaunchMode.Guard)return DesktopCursor.Watch(launch.Owner,launch.Id);
            bool autorun=launch.Mode==LaunchMode.Autorun;
            if(autorun && !BetaStartup.ForDesktop().CanStart())return 0;
            ApplicationConfiguration.Initialize();
            TextCatalog.SetDesktopLanguage(UiLanguage.Chinese);
            return Desktop.Run(autorun:autorun,beta:true);
#else
            if(args.Length!=0)return 2;
            ApplicationConfiguration.Initialize();
            return HandTrial.Run();
#endif
        }
        catch(Exception error)
        {
#if DESKTOP_BETA || DESKTOP_RELEASE
            if(args.Length==0)TextCatalog.Error(error);
#else
            if(args.Length==0)MessageBox.Show(error.Message,"小手光标试玩");
#endif
            return 1;
        }
    }
}
