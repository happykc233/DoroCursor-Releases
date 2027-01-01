namespace DoroCursor;

// This executable has no desktop mode and accepts no file paths.
internal static class Regression
{
    [STAThread]
    internal static int Main(string[] args)
    {
#if WITH_ASSETS
        if(args is ["--isolated-review",var id,var token])
        {
            InstanceTests.VerifyWorker(id);
            ApplicationConfiguration.Initialize();
            string root=Directory.CreateDirectory(Path.Combine(InstanceTests.ResultsRoot,"checks",id)).FullName;
            using var log=new StreamWriter(Path.Combine(root,"run.txt")){AutoFlush=true};
            Console.SetOut(log);
            Console.SetError(log);
            return Execute(token=="--original"?"":token,root);
        }
        return args.Length<=1?InstanceTests.Host(args.FirstOrDefault()??""):2;
#else
        if(args.Length!=0)return 2;
        ApplicationConfiguration.Initialize();
        return Execute("","");
#endif
    }

    static int Execute(string mode,string root)
    {
        try
        {
            if(mode is "" or "--candidate"){CoreTests.Run();Console.WriteLine("PASS core");}
#if WITH_ASSETS
            Console.WriteLine($"Checks {root}");
            (string Name,Func<string,int> Run)[] original=[
                ("bite",BiteTests.Run), ("chase",ChaseTests.Run), ("gait",GaitTests.Run),
                ("drag",DragTests.Run), ("edge",EdgeTests.Run), ("desktop",DesktopTests.Run),
                ("spacing",SpacingTests.Run), ("jelly",JellyTests.Run), ("sling",SlingTests.Run),
                ("face",FaceTests.Run), ("appearance",AppearanceTests.Run), ("orbit",OrbitTests.Run),
                ("flight",FlightTests.Run), ("pendulum",PendulumTests.Run), ("actions",ActionTests.Run),
                ("sleep",SleepTests.Run), ("preferences",PreferenceTests.Run), ("locale",LocaleTests.Run),
                ("scene",SceneTests.Run)
            ];
            (string Name,Func<string,int> Run)[] film=[
                ("film",StoryFilm.Verify),("release",ReleaseTests.Run),("compat",CompatTests.Run),
                ("contrast",ContrastTests.Run),("combined",CombinedTests.Run)
            ];
            (string Name,Func<string,int> Run)[] motion=[
                ("approach",ApproachTests.Run),("pounce",PounceTests.Run),("grip",GripTests.Run),
                ("trial",HandTrial.Verify),("swing",SwingTests.Run),("play",PlayTests.Run),
                ("skim",SkimTests.Run),..film
            ];
            (string Name,Func<string,int> Run)[] hand=[
                ("cost",FrameCostTests.Run),("hand",HandTests.Run),("finger",FingerTests.Run),("lease",LeaseTests.Run),
                ("search",SearchTests.Run),..motion
            ];
            (string Name,Func<string,int> Run)[] beta=[
                ("mask",MaskTests.Run),("switching",SwitchingTests.Run),("recording",RecordingTests.Run),
                ("paw",SoftPawTests.Run),("hand-gallery",HandGalleryTests.Run),("curiosity",CuriosityTests.Run),("curious-act",CuriousActTests.Run),
                ("quality",HandTests.Quality),("beta-startup",BetaStartupTests.Run),("refresh",CadenceTests.CheckRates),
                ("beta-settings",BetaSettingsTests.Run),("beta-target",BetaTargetTests.Run),
                ("beta-loop",HandTests.BetaLoop),("beta-flow",HandTests.BetaFlow),
                ("panel-cursor",PanelCursorTests.Run),("panel-sprite",PanelSpriteTests.Run),
                ("panel-motion",HandTests.PanelMotion),("order",HandTests.PanelOrder),("overlay",HandTests.Overlay),("overlay-window",HandTests.OverlayWindow)
            ];
            (string Name,Func<string,int> Run)[] formal=[
                ("release-store",ReleaseStoreTests.Run),("release-settings",ReleaseSettingsTests.Run),
                ("release-loop",HandTests.ReleaseLoop)
            ];
            (string Name,Func<string,int> Run)[] tests=mode switch
            {
                "--layers-old" => [("layers",folder=>HandTests.LayerBench(folder,-1))],
                "--layers-cold" => [("layers",folder=>HandTests.LayerBench(folder,-2))],
                "--layers-60" => [("layers",folder=>HandTests.LayerBench(folder,60))],
                "--layers" => [("layers",folder=>HandTests.LayerBench(folder,0))],
                "--layers-120" => [("layers",folder=>HandTests.LayerBench(folder,120))],
                "--cadence" => [("refresh",CadenceTests.CheckRates),("cadence",CadenceTests.Run)],
                "--movie" => [("movie",StoryFilm.Encode),("curious-movie",CuriousMovie.Encode),("paw-movie",SoftPawTests.Encode)],
                "--film" => film,
                "--prior" => [("gait",GaitTests.Run),("flight",FlightTests.Run),("actions",ActionTests.Run),("scene",SceneTests.Run)],
                "--motion" => motion,
                "--cuts" => [("cuts",MovementFilm.Run)],
                "--chrome" => [("chrome",InstanceTests.CheckChrome)],
                "--instance" => [("instance",InstanceTests.Run)],
                "--beta" => beta,
                "--formal" => formal,
                "--hand" => [..hand,..beta],
                "--candidate" => [("chrome",InstanceTests.CheckChrome),("instance",InstanceTests.Run),..hand,..formal,..beta,..original],
                "" => original,
                _ => []
            };
            if(tests.Length==0)return 2;
            foreach(var test in tests)
            {
                string folder=Directory.CreateDirectory(Path.Combine(root,test.Name)).FullName;
                var start=System.Diagnostics.Stopwatch.StartNew();
                if(test.Run(folder)!=0)throw new InvalidDataException(test.Name);
                Console.WriteLine($"PASS {test.Name} {start.ElapsedMilliseconds}ms");
            }
            Console.WriteLine("PASS all requested checks");
#endif
            return 0;
        }
        catch(Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }
}
