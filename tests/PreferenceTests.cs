using System.Drawing.Imaging;
using System.Reflection;
using System.Text;
using static DoroCursor.WindowQA;

namespace DoroCursor;

// Only memory-backed stores, the actual controls and their production handlers.
// Never open the desktop, write the registry or request OS mouse capture.
internal static class PreferenceTests
{
    sealed class Store : ISettingsStore,IWindowStore
    {
        internal string? Text,Command;
        internal int Writes;
        internal bool DenyWrite,DenyRead;
        internal WindowPreferences? Placement;
        public WindowPreferences? ReadWindow()=>Placement;
        public void WriteWindow(WindowPreferences value)=>Placement=value;
        public CursorPreferences Read()
        {
            if(DenyRead)throw new UnauthorizedAccessException();
            return CursorPreferences.Parse(Text) with {Startup=CursorPreferences.OwnsStartup(Command)};
        }
        public void Write(CursorPreferences value,CursorPreferences previous)
        {
            if(DenyWrite)throw new UnauthorizedAccessException();
            if(previous.Startup!=value.Startup)Command=CursorPreferences.UpdatedStartup(Command,value.Startup);
            Text=value.Serialize();
            Writes++;
        }
    }
    static SettingsField Field(SettingsWindow w,int index)=>w.PageControls.OfType<SettingsField>()
        .Single(f=>f.Index==index);
    internal static void Key(Control field,Keys key)
    {
        var method=field.GetType().GetMethod("OnKeyDown",BindingFlags.Instance|BindingFlags.NonPublic)!;
        method.Invoke(field,[new KeyEventArgs(key)]);
    }
    internal static void Save(SettingsWindow w,string folder,string name)
    {
        using var shot=Capture(w);
        shot.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
    }
    internal static int Run(string folder)
    {
        Directory.CreateDirectory(folder);
        var log=new StringBuilder();
        using var renderer=new Renderer();
        var memory=new Store();
        var defaults=new CursorPreferences();
        var state=new DesktopState();
        SettingsWindow Open()=>new(renderer,()=>state.Paused,memory,WorkAreas[2]);
        CursorPreferences edited;
        using(var w=Open())
        {
            w.LayoutScreen(WorkAreas[2],96);
            Check(!w.Visible&&w.Preferences==defaults&&!w.SaveProblem&&memory.Writes==0,"Defaults");
            Save(w,folder,"01-default");
            int steps=0;
            foreach(int dpi in Dpis)
            foreach(var area in WorkAreas)
            {
                w.LayoutScreen(area,dpi);
                for(int i=0;i<SettingsField.Dot;i++)
                {
                    var f=Field(w,i);
                    var p=w.Preferences;
                    int lo=CursorPreferences.Low[i],hi=CursorPreferences.High[i],step=CursorPreferences.Increment[i];
                    Key(f,Keys.Home);
                    Check(f.Value==lo&&w.Preferences==p.Adjust(i,lo),"Home");
                    Key(f,Keys.End);
                    Check(f.Value==hi&&w.Preferences==p.Adjust(i,hi),"End");
                    Key(f,Keys.Down);
                    Check(f.Value==hi-step,"Down");
                    Key(f,Keys.Up);
                    Check(f.Value==hi,"Up");
                    Key(f,Keys.Left);
                    Check(f.Value==hi-step,"Left");
                    Key(f,Keys.Right);
                    Check(f.Value==hi,"Right");
                    int left=(int)MathF.Round(f.TrackMargin*f.UiScale);
                    for(int v=lo;v<=hi;v+=step)
                    {
                        int x=(int)MathF.Round(left+(f.Width-2*left)*(v-lo)/(float)(hi-lo));
                        f.FromPointer(x);
                        Check(f.Value==v&&w.Preferences==p.Adjust(i,v)&&memory.Read()==w.Preferences,"Slider or automatic save");
                        Check(f.AccessibleDescription==f.Display,"Stale accessible value");
                        steps++;
                    }
                    f.FromPointer(-16);
                    Check(f.Value==lo,"Drag below minimum");
                    f.FromPointer(f.Width+16);
                    Check(f.Value==hi,"Drag above maximum");
                }
            }
            log.AppendLine($"All five slider values: {steps} positions across {WorkAreas.Length} work areas x {Dpis.Length} DPIs. Endpoints, beyond-range input, arrow keys, Home/End, unrelated settings and automatic save checked.");
            w.LayoutScreen(WorkAreas[2],96);
            Key(Field(w,SettingsField.Reset),Keys.Enter);
            Check(w.Preferences==defaults,"Reset");
            state.Command(DesktopTray.Pause);
            w.Commit(0,136);w.Commit(4,62);w.Commit(1,44);w.Commit(2,85);
            Key(Field(w,3),Keys.Right);
            Key(Field(w,SettingsField.Dot),Keys.Space);
            Check(w.Preferences.CenterDot&&!w.Preferences.Startup,"Dot changed startup");
            Key(Field(w,SettingsField.Startup),Keys.Enter);
            edited=new(136,44,85,105,true,62,true);
            Check(w.Preferences==edited&&memory.Read()==edited&&state.Paused,"Independent settings");
            string[] values=["136 像素","44 像素","85%","1.05 倍","62%","已开启","已开启"];
            for(int i=0;i<values.Length;i++)Check(Field(w,i).Display==values[i],"Wrong units");
            log.AppendLine("Paused edit: "+memory.Text+"; in-memory startup true, display values "+string.Join(" | ",values));
            Save(w,folder,"02-edited");
            memory.DenyWrite=true;
            w.Commit(0,91);
            Check(w.Preferences==edited&&Field(w,0).Value==136&&w.SaveProblem,"Failed write not rolled back");
            Save(w,folder,"03-write-denied");
            memory.DenyRead=true;
            w.Commit(0,92);
            Check(w.Preferences==edited&&w.SaveProblem,"Denied read lost known settings");
            memory.DenyWrite=memory.DenyRead=false;
            w.Commit(0,91);
            Check(!w.SaveProblem&&memory.Read().Height==91,"Retry did not persist");
            w.Commit(0,136);
        }
        Check(state.Paused&&memory.Placement!=null,"Window dismissal altered pause or placement");
        using(var w=Open())
        {
            Check(w.Preferences==edited,"Reopen");
            Save(w,folder,"04-reopened");
            var placement=memory.Placement;
            Key(Field(w,SettingsField.Reset),Keys.Space);
            Check(w.Preferences==defaults&&memory.Read()==defaults&&memory.Placement==placement&&state.Paused,"Reset scope");
            log.AppendLine("Write failure and simultaneous read failure kept confirmed values. Retry, reopen and reset of seven preferences preserved window state and desktop pause.");
        }
        string foreign="\"C:\\AnotherApp\\DoroCursor.exe\" --autorun";
        memory.Command=foreign;
        memory.Text="[50,18,30,85]";
        using(var w=Open())
        {
            Check(w.Preferences==new CursorPreferences(50,18,30,85),"Legacy array");
            Key(Field(w,SettingsField.Startup),Keys.Space);
            Check(w.SaveProblem&&!w.Preferences.Startup&&memory.Command==foreign,"Foreign startup command overwritten");
            Key(Field(w,SettingsField.Reset),Keys.Space);
            Check(memory.Read()==defaults&&memory.Command==foreign,"Reset removed another startup command");
        }
        Check(CursorPreferences.UpdatedStartup(foreign,false)==foreign,"Foreign removal");
        Check(CursorPreferences.Parse("[120,24,83,125,61,1]")==new CursorPreferences(120,24,83,125,false,61,true),"Extended array");
        foreach(var malformed in new[]{"invalid","[]","[120,24,83,125,61]","[1,\"x\",5,0]"})
            Check(CursorPreferences.Parse(malformed)==defaults,"Invalid settings not rejected");
        log.AppendLine("Four/six-number preference formats, malformed data and foreign startup path checks passed. All stores in memory. No OS pointer or startup changes.");
        File.WriteAllText(Path.Combine(folder,"preferences.txt"),log.ToString());
        return 0;
    }
}
