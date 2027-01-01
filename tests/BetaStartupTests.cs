namespace DoroCursor;

// Exercise the same startup command generation, identity check and read-back as
// the desktop. No HKCU keys, executable launches or user preferences are used.
internal static class BetaStartupTests
{
    const string ProgramPath=@"D:\桌面 工具\小手 Beta\DoroCursor.exe";
    const string Command="\""+ProgramPath+"\" --beta-autorun";
    sealed class Fake : IBetaValues
    {
        internal object? Run,Rate;
        internal int RunWrites,RateWrites;
        internal string? DenyRead,DenyWrite;
        internal bool IgnoreWrites;

        ref object? Value(string branch,string name)
        {
            // Even attempting to access the release entry is a test failure.
            if(branch==CursorPreferences.RunBranch && name=="DoroCursorBeta")return ref Run;
            if(branch==@"Software\DoroCursorBeta" && name=="FrameRate")return ref Rate;
            throw new InvalidDataException("Unexpected key "+branch+" / "+name);
        }
        public object? Read(string branch,string name)
        {
            if(name==DenyRead)throw new UnauthorizedAccessException();
            return Value(branch,name);
        }
        public void Update(string branch,string name,Func<object?,object?> change)
        {
            if(name==DenyWrite)throw new UnauthorizedAccessException();
            ref var before=ref Value(branch,name);
            var after=change(before);
            if(Equals(before,after) || IgnoreWrites)return;
            before=after;
            if(name==BetaStartup.RunName)RunWrites++;else RateWrites++;
        }
    }

    static void Check(bool ok,string message)
    {
        if(!ok)throw new InvalidDataException("beta startup: "+message);
    }
    static void Reject<T>(Action write,string message) where T:Exception
    {
        try { write(); }
        catch(T){return;}
        throw new InvalidDataException("expected "+typeof(T).Name+": "+message);
    }
    static void NoCommands(int id)=>throw new InvalidDataException("Unexpected desktop command "+id);

    internal static int Run(string folder)
    {
        using var log=new StreamWriter(Path.Combine(folder,"beta-startup.txt")){AutoFlush=true};
        Check(Launch.ParseBeta([]).Mode==LaunchMode.Desktop &&
            Launch.ParseBeta(["--beta-autorun"]).Mode==LaunchMode.Autorun &&
            Launch.ParseBeta(["--beta-autorun","extra"]).Mode==LaunchMode.Invalid &&
            Launch.ParseBeta(["--autorun"]).Mode==LaunchMode.Invalid &&
            Launch.Parse(["--beta-autorun"]).Mode==LaunchMode.Invalid &&
            Launch.Parse(["--autorun"]).Mode==LaunchMode.Autorun,"launch separation");
        log.WriteLine("PASS beta-only login argument, manual entry, release argument, extra arguments.");
        var memory=new BetaSettings(NoCommands);
        var desired=new CursorPreferences(Height:114,Startup:true,FrameRate:144);
        memory.Write(desired,new());
        Check(memory.Read()==desired && new BetaSettings(NoCommands).Read()==new CursorPreferences(),"memory isolation");

        var fake=new Fake();
        var startup=new BetaStartup(fake,ProgramPath);
        BetaSettings Open()=>new(NoCommands,startup);
        var first=Open();
        Check(first.Read()==new CursorPreferences() && !startup.CanStart(),"default off");
        first.Write(new(Height:114),first.Read());
        first.WriteLanguage("en");
        Check(fake.RunWrites==0 && fake.RateWrites==0,"incidental persistence");
        first.Write(desired,first.Read());
        Check(Equals(fake.Run,Command) && startup.CanStart() && fake.RunWrites==1 && fake.RateWrites==1,"enable");
        Check(new BetaStartup(fake,ProgramPath.ToUpperInvariant()).CanStart(),"path case");
        Check(!new BetaStartup(fake,@"D:\另一版\DoroCursor.exe").CanStart(),"wrong executable accepted");
        var second=Open();
        Check(second.Read()==new CursorPreferences(Startup:true,FrameRate:144)
            && second.ReadLanguage()==TextCatalog.Code(UiLanguage.Chinese),"wrong fields persisted");
        log.WriteLine("PASS memory isolation, defaults, quoted Unicode path, exact ownership, session-only fields.");

        foreach(int rate in FrameRates.Options)
        {
            var before=second.Read();
            second.Write(before with {FrameRate=rate},before);
            Check(Open().Read()==new CursorPreferences(Startup:true,FrameRate:rate) && fake.RunWrites==1,"rate "+rate);
        }
        var keepRate=second.Read() with {Startup=false};
        second.Write(keepRate,second.Read());
        Check(fake.Run==null && !startup.CanStart() && Open().Read()==keepRate,"disable changed frame rate");
        second.Write(desired,second.Read());
        second.Write(new(),second.Read());
        Check(!startup.CanStart() && Open().Read()==new CursorPreferences(),"reset");
        foreach(object bad in new object[]{-1,31,999,"120",new byte[]{1}})
        {
            fake.Rate=bad;
            Check(Open().Read().FrameRate==0 && Equals(fake.Rate,bad),"invalid rate read");
        }
        Reject<ArgumentOutOfRangeException>(()=>startup.SetFrameRate(77),"invalid rate");
        log.WriteLine($"PASS {FrameRates.Options.Length} frame rate choices, unrelated startup unchanged, disable, reset, corrupt values.");

        foreach(object foreign in new object[]{"",42,"other.exe",Command+" --extra",Command.Replace("Beta","Previous"),
                 "\""+ProgramPath+"\" --autorun"})
        {
            fake.Run=foreign;
            Check(!startup.CanStart() && !Open().Read().Startup,"foreign enabled");
            Reject<StartupConflict>(()=>startup.SetEnabled(true),"foreign overwrite");
            Reject<StartupConflict>(()=>startup.SetEnabled(false),"foreign removal after external change");
            Check(Equals(fake.Run,foreign),"foreign modified");
        }
        fake.Run=null;
        foreach(string? path in new string?[]{null,"relative.exe",@"D:\not-an-exe.txt","D:\\a\"b.exe",
            "D:\\"+new string('a',250)+".exe"})
        {
            var bad=new BetaStartup(fake,path);
            Reject<IOException>(()=>bad.SetEnabled(true),"unusable path");
            Check(!bad.CanStart() && fake.Run==null,"invalid path stored");
        }
        log.WriteLine("PASS conflicting program or version, invalid value type, extra flags, unquoted or unusable paths.");

        fake.Run=Command;
        fake.Rate=90;
        fake.DenyRead=BetaStartup.RunName;
        var denied=Open();
        Check(!startup.CanStart() && denied.Read()==new CursorPreferences(FrameRate:90) && denied.ReadProblem,"run read denied");
        fake.DenyRead=BetaStartup.RateName;
        Check(denied.Read()==new CursorPreferences(Startup:true,FrameRate:90) && denied.ReadProblem,"rate read denied");
        fake.DenyRead=null;
        var saved=denied.Read();
        Check(!denied.ReadProblem,"stale read error");
        fake.DenyWrite=BetaStartup.RunName;
        Reject<UnauthorizedAccessException>(()=>denied.Write(new(),saved),"disable denied");
        Check(denied.Read()==saved,"failed disable retained");
        fake.DenyWrite=BetaStartup.RateName;
        Reject<UnauthorizedAccessException>(()=>denied.Write(saved with {FrameRate=144},saved),"rate denied");
        Check(denied.Read()==saved,"failed rate retained");
        fake.DenyWrite=null;
        fake.IgnoreWrites=true;
        Reject<IOException>(()=>startup.SetEnabled(false),"unconfirmed command");
        Reject<IOException>(()=>startup.SetFrameRate(120),"unconfirmed rate");
        Check(denied.Read()==saved,"silent failure");
        log.WriteLine("PASS denied reads and writes, partial access, retry and failed read-back, synthetic values only.");
        return 0;
    }
}
