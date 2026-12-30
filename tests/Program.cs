namespace DoroCursor;

// This executable has no desktop mode and accepts no file paths.
internal static class Regression
{
    [STAThread]
    static int Main(string[] args)
    {
        if(args.Length!=0&&args is not ["--chrome"] and not ["--instance"])return 2;
        ApplicationConfiguration.Initialize();
        try
        {
            if(args.Length==0){CoreTests.Run();Console.WriteLine("PASS core");}
#if WITH_ASSETS
            // Keep each run in a new build-local directory. All inputs are synthetic.
            string root=Path.Combine(AppContext.BaseDirectory,"checks",Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            Console.WriteLine($"Checks {root}");
            (string Name,Func<string,int> Run)[] tests=args switch
            {
                ["--chrome"] => [("chrome",InstanceTests.CheckChrome)],
                ["--instance"] => [("instance",InstanceTests.Run)],
                _ => [

                ("bite",BiteTests.Run), ("chase",ChaseTests.Run), ("gait",GaitTests.Run),
                ("drag",DragTests.Run), ("edge",EdgeTests.Run), ("desktop",DesktopTests.Run),
                ("spacing",SpacingTests.Run), ("jelly",JellyTests.Run), ("sling",SlingTests.Run),
                ("face",FaceTests.Run), ("appearance",AppearanceTests.Run), ("orbit",OrbitTests.Run),
                ("flight",FlightTests.Run), ("pendulum",PendulumTests.Run), ("actions",ActionTests.Run),
                ("sleep",SleepTests.Run), ("preferences",PreferenceTests.Run), ("locale",LocaleTests.Run),
                ("scene",SceneTests.Run)
                ]
            };
            foreach(var test in tests)
            {
                string folder=Directory.CreateDirectory(Path.Combine(root,test.Name)).FullName;
                var start=System.Diagnostics.Stopwatch.StartNew();
                if(test.Run(folder)!=0)throw new InvalidDataException(test.Name);
                Console.WriteLine($"PASS {test.Name} {start.ElapsedMilliseconds}ms");
            }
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
