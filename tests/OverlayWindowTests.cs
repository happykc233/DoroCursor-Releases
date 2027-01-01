using static DoroCursor.WindowQA;
namespace DoroCursor;

internal static partial class HandTests
{
    // Only inject refusal to change Z order. Use real private windows and
    // child hit tests. Never talk to a running application.
    internal static int OverlayWindow(string folder)=>InstanceTests.OnPrivateDesktop((_,_)=>
    {
        using var renderer=new Renderer();
        using var pet=new DesktopLayer("Panel.Tests.Pet");
        using var fruit=new DesktopLayer("Panel.Tests.Tip");
        using var target=new Target();
        using var log=new StreamWriter(Path.Combine(folder,"windows.csv")){AutoFlush=true};
        log.WriteLine("sample,time,shape,mode,petLayer,tipLayer,armed,handSeconds,cue,installs,x,y");
        var screen=new Rectangle(0,0,1000,720);
        Point point=new(284,231);
        double t=0;
        using var panel=new TestPanel(false){StartPosition=FormStartPosition.Manual,FormBorderStyle=FormBorderStyle.None,
            TopMost=true,Bounds=new Rectangle(20,20,520,500),ShowInTaskbar=false,Text="Recording panel"};
        var button=new Button { Dock=DockStyle.Fill,Cursor=Cursors.Hand };
        panel.Controls.Add(button);
        bool refuse=false;
        int lifts=0;
        using var watch=new OverlayWatch(pet,fruit,
            ()=>{lifts++;return !refuse && pet.TryRaise() && fruit.TryRaise();});
        var output=new DesktopOutput(renderer,target.Cursor,pet,fruit,watch);
        var session=new DesktopSession(output,20);
        using var app=new DesktopLoop(renderer,session,true,(_,_)=>{},()=>false,()=>{},WorkAreas[1]);
        session.Command(DesktopTray.Pause,false);
        void Frame(string label,string shape,string expected,double step=.02,bool left=false,int wheel=0)
        {
            t+=step;
            session.Update(()=>app.Sample(Shape(shape,point),screen,t,left,false,false,wheel));
            var f=session.Current;
            string mode=target.Cursor.InPanel?"native":fruit.Visible?"layer":"system";
            log.WriteLine(FormattableString.Invariant($"{label},{t:F4},{shape},{mode},{pet.Visible},{fruit.Visible},{target.Armed},{f.HandSeconds:F3},{session.Scene?.Cue},{target.Installs},{point.X},{point.Y}"));
            Check(expected==mode,label+" expected "+expected+", got "+mode);
            if(mode=="system")
            {
                Check(!target.Changed&&!target.Armed&&!pet.Visible&&!fruit.Visible,label+" failed recovery");
                return;
            }
            Check(f.Kind.ToString()==shape && f.Tip==new System.Numerics.Vector2(point.X,point.Y) &&
                target.Armed && target.Changed && f.Input.Visible,label+" input changed");
            if(mode=="native")
            {
                Check(!pet.Visible&&!fruit.Visible,label+" duplicate surface");
                foreach(bool link in new[]{true,false})
                {
                    Check(DesktopCursor.GetIconInfo(target.Slot(link),out var info),"Missing panel cursor");
                    try
                    {
                        Check(info.Color!=0 && info.HotX==info.HotY && info.HotX>1,"Transparent alternate slot");
                        Check(info.HotX==PanelSprite.Hotspot,"Native hotspot");
                    }
                    finally
                    {
                        DesktopCursor.DeleteObject(info.Mask);
                        if(info.Color!=0)DesktopCursor.DeleteObject(info.Color);
                    }
                }
            }
            if(panel.Visible && panel.Bounds.Contains(point))
                Check(TestPanel.WindowFromPoint(point)==button.Handle,"Panel lost hit test");
            if(mode=="layer"&&panel.Visible&&panel.Bounds.Contains(point))
                Check(!panel.Above(fruit) && (!pet.Visible||!panel.Above(pet)),"Panel still covering pet");
        }
        void ShowPanel(){panel.Show();Application.DoEvents();}
        void ClosePanel(){panel.Hide();Application.DoEvents();}

        Frame("desktop","Hand","layer");
        ShowPanel();
        Check(!session.MoveOnly(Shape("Hand",point),false),"Same shape bypassed new panel");
        Frame("stationary-panel","Hand","layer");
        Check(lifts==1 && session.Current.HandSeconds>0,"Spurious restart");
        Frame("panel-gap","Arrow","layer");
        Frame("panel-link","Hand","layer");
        Frame("text","Text","system");
        Frame("reenter","Hand","layer");
        ClosePanel();
        Frame("desktop-again","Hand","layer",.7);
        // A newly opened topmost panel can use ordinary animation.
        ShowPanel();
        int initial=target.Installs,draws=0;
        pet.Presented=(_,_)=>draws++;
        Frame("panel-layer-link","Hand","layer");
        for(int i=0;i<60;i++)Frame("animated","Hand","layer",1d/60);
        pet.Presented=null;
        Check(lifts==2 && draws>1 && target.Installs==initial,"Panel lost animation or changed a slot");
        Frame("panel-layer-arrow","Arrow","layer");
        Frame("panel-layer-hand","Hand","layer",.8);
        ClosePanel();
        Frame("leave-visible","Hand","layer",.7);
        refuse=true;
        ShowPanel();
        Frame("driver-link","Hand","native");
        int entered=target.Installs;
        nint arrow=target.Slot(false),finger=target.Slot(true);
        Check(session.Current.HandSeconds>.6,"Driver interrupted hand");
        Frame("driver-arrow","Arrow","native");
        using var gallery=new PanelGallery();
        gallery.Add(target.Slot(false),0);
        Frame("driver-hand","Hand","native");
        gallery.Add(target.Slot(true),1);
        int count=target.Installs;
        for(int i=0;i<1000;i++)
            Check(session.MoveOnly(Shape("Hand",new(point.X+i%60,point.Y)),false),"Moving inside same panel");
        Check(count==target.Installs,"Position-only installs");
        for(int i=0;i<120;i++)Frame("hold-rate","Hand","native",1d/120);
        Check(count==entered && target.Installs==entered,"Panel changed stationary or alternate artwork");
        for(int i=0;i<160 && session.Scene is not {Cue:Cue.Hold,Hanging:>=.999f};i++)
            Frame("seek","Hand","native",.1);
        Check(session.Scene is {Cue:Cue.Hold,Hanging:>=.999f},"Did not reach grip on panel");
        Check(target.Installs==entered,"Timeline replaced system cursor");
        gallery.Save(folder);
        Frame("pressed","Hand","native",.02,true,120);
        Check(session.Current.Wheel==120 && session.Current.Pressed.HasFlag(PointerButtons.Primary),"Panel button");
        Check(target.Installs==entered && target.Slot(false)==arrow && target.Slot(true)==finger,
            "Input replaced stable pair");
        double age=session.Current.HandSeconds;
        ClosePanel();
        Frame("held-close","Hand","layer",.02,true);
        Check(session.Scene?.Cue==Cue.Hold && session.Current.HandSeconds>age && !pet.Visible && fruit.Visible,"Lost grip on exit");
        Frame("release","Hand","layer");
        Check(session.Current.Released.HasFlag(PointerButtons.Primary),"Lost release");
        ShowPanel();
        Frame("reopen-grip","Hand","native");
        Check(session.Scene?.Cue==Cue.Hold,"Lost grip on entry");
        Frame("resize","Resize","system");
        Frame("driver-after-special","Arrow","native");
        app.Command(DesktopTray.Pause);
        ClosePanel();
        Frame("paused-close","Hand","system");
        app.Command(DesktopTray.Pause);
        app.Target!.Hide();
        Frame("desktop-return","Arrow","layer",.8);

        // Generic unknown host that stays above our layers.
        refuse=true;
        ShowPanel();
        Frame("unknown-resistant","Arrow","native");
        int attempts=lifts;
        Frame("unknown-resistant","Hand","native");
        Frame("unknown-resistant","Hand","native",.65);
        Check(lifts==attempts,"Fighting Z order");
        ClosePanel();
        Frame("after-resistant","Arrow","layer");
        Check(!session.State.ForcePanels,"Unexpected force setting");
        app.Command(DesktopTray.PanelMode);
        Frame("force-unknown","Arrow","native");
        int installs=target.Installs;
        for(int i=1;i<=1000;i++)Check(session.MoveOnly(Shape("Arrow",new(295+i%40,235)),false),"Force motion");
        Check(target.Installs==installs,"Repeated native install on forced move");
        Frame("force-hand","Hand","native");
        Check(target.Installs==installs,"Replaced system cursor crossing roles");
        Frame("force-text","Text","system");
        Frame("force-after-text","Hand","native");
        app.Command(DesktopTray.PanelMode);
        Frame("auto-return","Hand","layer");
        ShowPanel();
        target.RefusePanel=true;
        Frame("native-install-failure","Hand","system");
        target.RefusePanel=false;
        Frame("failed-held","Arrow","system",2.2,true);
        Frame("failed-release","Arrow","native",.3);
        app.Command(DesktopTray.Quit);
        Frame("quit","Hand","system");
    });
}
