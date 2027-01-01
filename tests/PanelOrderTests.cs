using System.Runtime.InteropServices;
using static DoroCursor.WindowQA;
namespace DoroCursor;

internal static partial class HandTests
{
    sealed class TestPanel(bool passive):Form
    {
        protected override bool ShowWithoutActivation=>passive;
        protected override CreateParams CreateParams
        {
            get { var p=base.CreateParams; if(passive)p.ExStyle|=0x08000000;return p; }
        }
        [DllImport("user32.dll")] static extern nint GetWindow(nint window,uint command);
        [DllImport("user32.dll")] internal static extern nint WindowFromPoint(Point point);
        [DllImport("user32.dll")] internal static extern nint GetActiveWindow();
        internal bool Above(DesktopLayer layer)
        {
            nint h=layer.Handle;
            for(int i=0;i<100 && (h=GetWindow(h,3))!=0;i++)
                if(h==Handle)return true;
            return false;
        }
    }

    internal static int PanelOrder(string folder)=>InstanceTests.OnPrivateDesktop((_,_)=>
    {
        using var renderer=new Renderer();
        using var target=new Target();
        using var pet=new DesktopLayer("Order.Pet");
        using var tip=new DesktopLayer("Order.Tip");
        using var log=new StreamWriter(Path.Combine(folder,"order.csv")){AutoFlush=true};
        log.WriteLine("panel,blockedBefore,blockedAfter,hitChildBefore,hitChildAfter,activeUnchanged");
        var screen=Screen.PrimaryScreen!.Bounds;
        Point pt=new(screen.Left+200,screen.Top+230);
        var session=new DesktopSession(new(renderer,target.Cursor,pet,tip),20);
        foreach(string name in new[]{"topmost","nonactivating","borderless-full","nested-control"})
        {
            session.Sample(Shape("Hand",pt),screen,1,false,false,false,false,new());
            using var panel=new TestPanel(name=="nonactivating") {StartPosition=FormStartPosition.Manual,
                TopMost=true,ShowInTaskbar=false,FormBorderStyle=FormBorderStyle.None,
                Bounds=name=="borderless-full"?screen:new(screen.Left+20,screen.Top+10,450,465)};
            var child=new Button {Dock=DockStyle.Fill,Cursor=Cursors.Hand};
            if(name=="nested-control"){
                var parent=new Panel{Dock=DockStyle.Fill};
                parent.Controls.Add(child);panel.Controls.Add(parent);
            }else panel.Controls.Add(child);
            panel.Show();Application.DoEvents();
            bool before=panel.Above(pet)&&panel.Above(tip);
            bool hit=TestPanel.WindowFromPoint(pt)==child.Handle;
            nint active=TestPanel.GetActiveWindow();
            Check(pet.TryRaise() && tip.TryRaise(),"SetWindowPos");
            Application.DoEvents();
            bool after=panel.Above(pet)||panel.Above(tip);
            bool hitAfter=TestPanel.WindowFromPoint(pt)==child.Handle;
            bool same=active==TestPanel.GetActiveWindow();
            log.WriteLine($"{name},{before},{after},{hit},{hitAfter},{same}");
            Check(before&&!after&&hit&&hitAfter&&same,"Order, focus or hit changed at "+name);
            session.Stop();
            // Re-open above hidden layers. No vendor-specific exceptions.
            panel.Hide();panel.Show();Application.DoEvents();
            using var automatic=new OverlayWatch(pet,tip);
            var outside=new Point(screen.Right-12,screen.Bottom-10);
            Check(!automatic.Native(outside,pt,1.5),"Body-only overlay unexpectedly native");
            Check(!panel.Above(pet)&&!panel.Above(tip),"Hidden layers not prepared");
            Check(!automatic.Native(pt,pt,1.6),"Normal panel mistaken for driver");
            if(name=="borderless-full")
            {
                panel.Region=new Region(new Rectangle(0,0,450,screen.Height));
                Application.DoEvents();
                Check(panel.Bounds.Contains(outside) && TestPanel.GetActiveWindow()==panel.Handle &&
                    !automatic.Native(outside,outside,1.7) && !automatic.Native(pt,outside,1.8),
                    "Foreground bounds forced native outside the interactive area");
            }

            // A second promotion in the same half second must not cause a
            // tug-of-war. Do not oscillate between modes at the boundary.
            panel.Hide();panel.Show();Application.DoEvents();
            Check(panel.Above(tip) && automatic.Native(pt,pt,1.9),"Repeated promotion missed");
            Check(automatic.Native(outside,pt,2.0),"Body-only obstruction");
            Check(automatic.Native(outside,outside,2.07),"Premature exit through panel hole");
            Check(!automatic.Native(outside,outside,2.21),"Delayed exit stuck");
            Check(!automatic.Native(pt,outside,2.25),"Re-entry did not retry after sustained exit");

            panel.Hide();panel.Show();Application.DoEvents();
            using var resistant=new OverlayWatch(pet,tip,()=>false);
            Check(resistant.Native(pt,pt,2.3),"Refused promotion missed");
            panel.Hide();Application.DoEvents();
            Check(!resistant.Native(pt,pt,2.31),"Did not release hidden panel");
            Console.WriteLine($"PASS {name}: prepared hidden layers, child hit, body-only, reordering, grace and close");
        }
    });
}
