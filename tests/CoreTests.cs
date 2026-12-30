using System.Numerics;
using System.Text;
using static DoroCursor.WindowQA;
namespace DoroCursor;

internal static class CoreTests
{
    internal static void Run()
    {
        string id=Guid.NewGuid().ToString("N");
        string[][] invalid=[
            [""],["--autorun","extra"],["--trace"],["--trace","secret"],
            ["--bench","secret"],["--proof","secret"],["--preview"],["--scene-test","secret"],
            ["--bite-test","secret"],["--test","secret"],["--cursor-guard"],["--cursor-guard","1"],
            ["--cursor-guard","0",id],["--cursor-guard","-1",id],["--cursor-guard","x",id],
            ["--cursor-guard","123","folder"],["--cursor-guard","123",id,"extra"]
        ];
        foreach(string[] args in invalid)Check(Launch.Parse(args).Mode==LaunchMode.Invalid,"Accepted unknown arguments");
        Check(Launch.Parse([]).Mode==LaunchMode.Desktop,"Desktop launch");
        Check(Launch.Parse(["--autorun"]).Mode==LaunchMode.Autorun,"Startup launch");
        Check(Launch.Parse(["--cursor-guard","543",id])==new Launch(LaunchMode.Guard,543,id),"Guard handshake");
        foreach(UiLanguage language in Enum.GetValues<UiLanguage>())
            Check(!TextCatalog.ErrorMessage(language,new IOException("sensitive sample")).Contains("sensitive"),"Error leaks details");

        var state=new DesktopState();
        foreach(int command in new[]{DesktopTray.Pause,DesktopTray.Lock,DesktopTray.Sleep,DesktopTray.Unlock,DesktopTray.Wake})
        {
            state.Command(command);
            Check(!state.Active&&state.Paused,"Manual pause lost");
        }
        state.Command(DesktopTray.Pause);
        Check(state.Active,"Resume");
        string? run=CursorPreferences.UpdatedStartup(null,true);
        Check(CursorPreferences.OwnsStartup(run)&&CursorPreferences.UpdatedStartup(run,false)==null,"Startup round trip");
        Check(CursorPreferences.UpdatedStartup("foreign",false)=="foreign","Foreign entry removed");
        try { CursorPreferences.UpdatedStartup("foreign",true); throw new InvalidDataException("Foreign entry overwritten"); }
        catch(StartupConflict) { }
        Check(CursorPreferences.Parse("[91,16,50,50]").Height==91,"Legacy settings");
        Check(CursorPreferences.Parse("[91,16,50,50,49,1]").CenterDot,"Extended settings");

        foreach(int hz in new[]{30,60,120})
        foreach(var (h,w,speed) in new[]{(90,30,1f),(91,16,.5f),(180,16,.5f),(48,64,1.5f)})
        {
            var sim=new Interaction(2026);
            Vector2 center=new(960,540);
            Frame Sample(double time,bool down=false)=>sim.Step(new(center,WorkAreas[2],time,down),h,w,speed);
            Sample(0);Sample(.10,true);
            Check(Sample(.20).Squash==0,"Pressed before contact");
            float prior=0,peak=0;
            bool returning=false;
            for(int i=1;i<=hz*.4;i++)
            {
                var frame=Sample(.20+i/(double)hz);
                var amount=frame.Squash;
                if(amount<prior)returning=true;
                Check(frame.Orange==center&&amount>=0&&(!returning||amount<=prior),"Click drift or rebound");
                prior=amount;peak=Math.Max(peak,amount);
            }
            Check(sim.Click.Hits==1&&peak is >.08f and <=.101f&&prior==0,"Stationary click recovery");
        }
#if WITH_ASSETS
        DizzyReturnTests.Run();
#endif
        WindowQA.Placement();
        WindowQAInput.Run(new StringBuilder());
    }
}
