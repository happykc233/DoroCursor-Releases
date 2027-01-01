namespace DoroCursor;

// No real registry access. Even reading a beta value or an unrelated branch
// fails the test. A fresh WindowsSettings simulates the next process.
internal static class ReleaseStoreTests
{
    const string ProgramPath=@"D:\工具 箱\DoroCursor.exe";
    const string Command="\""+ProgramPath+"\" --autorun";
    const string Placement="[-1720,15,1030,701,144,1]";
    internal sealed class Memory : IReleaseValues
    {
        internal readonly Dictionary<string,object> Entries=new();
        internal readonly List<string> Writes=[];
        internal string? DenyRead,DenyWrite;
        internal bool IgnoreWrite;
        static void Key(string branch,string name)
        {
            bool valid=branch switch
            {
                @"Software\DoroCursor"=>name is "Preferences" or "FrameRate" or "Language" or "SettingsWindow",
                @"Software\Microsoft\Windows\CurrentVersion\Run"=>name=="DoroCursor",
                _=>false
            };
            Check(valid,"unexpected key "+branch+" / "+name);
        }

        public object? Read(string branch,string name)
        {
            Key(branch,name);
            if(DenyRead==name)throw new UnauthorizedAccessException();
            return Entries.GetValueOrDefault(name);
        }

        public void Update(string branch,string name,Func<object?,object?> change)
        {
            Key(branch,name);
            if(DenyWrite==name)throw new UnauthorizedAccessException();
            var after=change(Entries.GetValueOrDefault(name));
            Writes.Add(name);
            if(IgnoreWrite)return;
            if(after==null)Entries.Remove(name);else Entries[name]=after;
        }
        internal WindowsSettings Open()=>new(this,ProgramPath);
    }
    static void Check(bool ok,string message)
    {
        if(!ok)throw new InvalidDataException("release settings: "+message);
    }
    static void Reject<T>(Action action) where T:Exception
    {
        try { action(); }
        catch(T){return;}
        throw new InvalidDataException("expected "+typeof(T).Name);
    }

    internal static int Run(string folder)
    {
        using var log=new StreamWriter(Path.Combine(folder,"release-store.txt")){AutoFlush=true};
        var clean=new Memory();
        var fresh=clean.Open();
        Check(fresh.Read()==new CursorPreferences() && fresh.ReadLanguage()==null &&
              fresh.ReadWindow()==null && clean.Writes.Count==0 && !fresh.ReadProblem,"first run");
        var active=new CursorPreferences(Startup:true);
        fresh.Write(active,new());
        Check(Equals(clean.Entries["DoroCursor"],Command) && clean.Open().Read()==active &&
              clean.Writes.SequenceEqual(["DoroCursor"]),"enable");
        fresh.Write(new(),active);
        Check(clean.Entries.Count==0 && !fresh.Read().Startup,"disable");
        log.WriteLine("PASS first run does not write. Explicit login startup uses the quoted release executable and --autorun.");

        foreach(var (legacy,expected) in new (string,CursorPreferences)[]{
            ("[91, 16, 57, 125]",new(91,16,57,125,true)),
            ("[135,44,85,105,62,1]",new(135,44,85,105,true,62,true))})
        {
            var data=new Memory();
            var oldCommand=Command.ToUpperInvariant().Replace("--AUTORUN","--autorun");
            data.Entries["DoroCursor"]=oldCommand;
            data.Entries["Preferences"]=legacy;
            data.Entries["Language"]="ja";
            data.Entries["SettingsWindow"]=Placement;
            var settings=data.Open();
            Check(settings.Read()==expected && settings.ReadLanguage()=="ja" &&
                settings.ReadWindow()?.Serialize()==Placement && data.Writes.Count==0,"upgrade");
            foreach(int rate in FrameRates.Options.Skip(1).Append(0))
            {
                var next=expected with {FrameRate=rate};
                settings.Write(next,settings.Read());
                Check(Equals(data.Entries["FrameRate"],rate) && data.Open().Read()==next &&
                    Equals(data.Entries["Preferences"],legacy) && Equals(data.Entries["DoroCursor"],oldCommand) &&
                    data.Writes.All(key=>key=="FrameRate"),"independent frame rate "+rate);
            }
            settings.Write(expected with {FrameRate=165},expected);
            data.Writes.Clear();
            var edited=settings.Read() with {Height=120};
            settings.Write(edited,settings.Read());
            Check(data.Writes.SequenceEqual(["Preferences"]) &&
                Equals(data.Entries["Preferences"],expected.CenterDot?"[120,44,85,105,62,1]":"[120,16,57,125]") &&
                data.Open().Read()==edited,"legacy appearance write");
            data.Writes.Clear();
            var window=new WindowPreferences(new Rectangle(10,20,960,680),120,false);
            settings.WriteWindow(window);
            settings.WriteLanguage("en");
            Check(data.Writes.SequenceEqual(["SettingsWindow","Language"]) &&
                data.Open().ReadWindow()==window && data.Open().ReadLanguage()=="en" &&
                data.Open().Read()==edited,"independent window and language");
            settings.Write(new(),edited);
            Check(data.Open().Read()==new CursorPreferences() && !data.Entries.ContainsKey("DoroCursor") &&
                data.Open().ReadWindow()==window && data.Open().ReadLanguage()=="en","reset");
            log.WriteLine($"PASS upgrade {legacy}, {FrameRates.Options.Length} FPS choices, exact original bytes preserved, language, placement, reset.");
        }

        var other=new Memory();
        var foreign=other.Open();
        foreach(object value in new object[]{42,"","foreign.exe","\"C:\\Older\\DoroCursor.exe\" --autorun",
            Command+" extra","\""+ProgramPath+"\" --beta-autorun"})
        {
            other.Entries["DoroCursor"]=value;
            Check(!foreign.Read().Startup,"foreign ownership");
            Reject<StartupConflict>(()=>foreign.Write(active,new()));
            Reject<StartupConflict>(()=>foreign.Write(new(),active));
            foreign.Write(new(FrameRate:90),new());
            foreign.Write(new(),new(FrameRate:90));
            Check(Equals(other.Entries["DoroCursor"],value) && !other.Writes.Contains("DoroCursor"),"foreign modified");
        }
        log.WriteLine("PASS occupied startup entry, changes after opening settings, foreign path and beta command kept intact.");

        var blocked=new Memory();
        blocked.Entries["Preferences"]="[115,27,82,130,73,1]";
        blocked.Entries["DoroCursor"]=Command;
        var known=new CursorPreferences(115,27,82,130,true,73,true);
        foreach(object bad in new object[]{"144",31,1000,-1,new byte[]{1}}){
            blocked.Entries["FrameRate"]=bad;
            Check(blocked.Open().Read()==known && blocked.Writes.Count==0,"invalid rate changed legacy values");
        }
        blocked.Entries["FrameRate"]=120;
        var store=blocked.Open();
        var saved=known with {FrameRate=120};
        Check(store.Read()==saved,"known state");
        foreach(string key in new[]{"FrameRate","Preferences","DoroCursor"}){
            blocked.DenyRead=key;
            Check(store.Read()==saved && store.ReadProblem,"lost confirmed "+key);
            blocked.DenyRead=null;
            Check(store.Read()==saved && !store.ReadProblem,"retry "+key);
        }
        blocked.DenyRead="Preferences";
        var unavailable=blocked.Open();
        var fallback=unavailable.Read();
        Check(fallback==new CursorPreferences(Startup:true,FrameRate:120) && unavailable.ReadProblem,"independent reads");
        Reject<IOException>(()=>unavailable.Write(fallback with {Width=22},fallback));
        blocked.DenyRead=null;
        blocked.DenyWrite="FrameRate";
        Reject<UnauthorizedAccessException>(()=>store.Write(saved with {FrameRate=144},saved));
        blocked.DenyWrite="DoroCursor";
        Reject<UnauthorizedAccessException>(()=>store.Write(new(),saved));
        blocked.DenyWrite=null;
        blocked.IgnoreWrite=true;
        Reject<IOException>(()=>store.Write(saved with {FrameRate=60},saved));
        Reject<IOException>(()=>store.Write(saved with {Startup=false},saved));
        Reject<ArgumentOutOfRangeException>(()=>store.Write(saved with {FrameRate=42},saved));
        Check(store.Read()==saved && blocked.Open().Read()==saved,"failed write changed settings");
        log.WriteLine("PASS malformed frame rate, denied reads and writes, last known values, retry, silent write failure. Memory-only.");
        return 0;
    }
}
