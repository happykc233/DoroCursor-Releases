using static DoroCursor.WindowQA;

namespace DoroCursor;

// Reconstruct both compositor orderings across the same boundary. Windows
// may change the selected role before our next sample, or paint the new
// cursor over the previous window surface. All handles are private.
internal static class SwitchingTests
{
    internal static int Run(string folder)=>HandTests.Switching(folder);
}
internal static partial class HandTests
{
    internal static int Switching(string folder)=>InstanceTests.OnPrivateDesktop((_,_)=>
    {
        using var renderer=new Renderer();
        using var target=new Target();
        using var pet=new DesktopLayer("Switch.Pet");
        using var tip=new DesktopLayer("Switch.Tip");
        using var log=new StreamWriter(Path.Combine(folder,"switching.csv")){AutoFlush=true};
        log.WriteLine("frame60,kind,priorLayer,selectedBeforeSample,selectedAfterSample,retainedLayerCount,afterSampleCount,blankRisk,doubleRisk,installs");
        var prefs=new CursorPreferences(48,16,100);
        var session=new DesktopSession(new(renderer,target.Cursor,pet,tip),20);
        var bounds=new Rectangle(0,0,760,500);
        Point point=new(341,224);
        double t=0;
        int blanks=0,doubles=0,steps=0,grips=0;
        bool hit=false;
        tip.Presented=(image,at)=>
        {
            int x=point.X-at.X,y=point.Y-at.Y;
            hit=x>=0&&x<image.Width&&y>=0&&y<image.Height&&image.GetPixel(x,y).A>0;
        };
        bool Painted(bool hand)
        {
            Check(DesktopCursor.GetIconInfo(target.Slot(hand),out var icon),"Private cursor missing");
            try{return icon.Color!=0;}
            finally{DesktopCursor.DeleteObject(icon.Mask);if(icon.Color!=0)DesktopCursor.DeleteObject(icon.Color);}
        }
        int Surface()=>tip.Visible || (pet.Visible && session.Current.Kind==PointerKind.Hand && session.Scene is {Hanging:>=.75f})?1:0;
        void Frame(bool hand,double dt=1d/60)
        {
            t+=dt;
            session.Sample(Shape(hand?"Hand":"Arrow",point),bounds,t,false,false,false,false,prefs);
            Check(session.Current.Tip.X==point.X && session.Current.Tip.Y==point.Y && target.Armed,"Input changed");
            if(hand && session.Scene is {Hanging:>=.75f})grips++;
        }
        void Edge(int frame,bool hand,int dx)
        {
            int prior=Surface();
            bool early=Painted(hand);
            point.X+=dx;
            hit=false;
            Frame(hand);
            bool late=Painted(hand);
            int first=prior+(early?1:0), overlap=prior+(late?1:0), final=Surface()+(late?1:0);
            bool blank=first==0 || overlap==0;
            bool twice=first>1 || overlap>1;
            if(blank)blanks++;
            if(twice)doubles++;
            steps++;
            log.WriteLine($"{frame},{(hand?"hand":"orange")},{prior},{(early?1:0)},{(late?1:0)},{overlap},{final},{blank},{twice},{target.Installs}");
            Check(final==1,"Missing final pointer");
            if(tip.Visible)Check(hit && IsWindowVisible(tip.Handle),"Pixel missing at submitted tip");
        }
        Frame(false);
        foreach(int n in new[]{136,677,836,1361,1406,1454})Edge(n,session.Current.Kind==PointerKind.Arrow,0);
        foreach(var (away,back) in new[]{(1467,1473),(1719,1730)})
        {
            Frame(true);
            for(int i=0;i<180 && session.Scene is not {Cue:Cue.Hold,Hanging:>=.999f};i++)Frame(true,.075);
            Check(session.Scene is {Cue:Cue.Hold,Hanging:>=.999f},"No grip at recorded switch");
            Edge(away,false,22);
            Edge(back,true,-19);
            session.Stop();
        }
        Check(grips>0&&!target.Armed&&!target.Changed,"Grip or restore missing");
        Console.WriteLine($"Switch: {steps} edges, {blanks} blanks, {doubles} overlaps");
        Check(steps==10 && blanks==0 && doubles==0,"Unexpected inter-frame gap or overlap");
        Check(target.Installs==4,"Reinstalled slots within a continuous run");
        tip.Presented=null;
        SwitchPreview(folder,session,target,pet,tip);
    });
}
