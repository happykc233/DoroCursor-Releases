using System.Numerics;
using System.Runtime.InteropServices;
using static DoroCursor.WindowQA;

namespace DoroCursor;
internal static partial class HandTests
{
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern nint SendMessage(nint hwnd,int message,nint w,nint l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint hwnd);

    sealed class Receiver : NativeWindow,IDisposable
    {
        internal readonly List<(int Id,int X,int Y,int Data)> Events=new();
        internal Receiver(nint handle)=>AssignHandle(handle);
        protected override void WndProc(ref Message m)
        {
            if(m.Msg is >=0x200 and <=0x20e)
            {
                Events.Add((m.Msg,(short)m.LParam,(short)(m.LParam>>16),(int)m.WParam));
                m.Result=0;
                return;
            }
            base.WndProc(ref m);
        }
        public void Dispose()=>ReleaseHandle();
    }

    static void Input(string folder,Target window,DesktopOutput output,DesktopLayer pet,DesktopLayer fruit)
    {
        using var log=new StreamWriter(Path.Combine(folder,"events.csv"));
        log.WriteLine("mode,message,x,y,wParam,ownTarget,petWindow,fruitWindow");
        using var receiver=new Receiver(window.Handle);
        var session=new DesktopSession(output,20);
        var bounds=new Rectangle(0,0,760,500);
        static nint Packed(Point p)=>(p.Y<<16)|(p.X&65535);
        // WM_LBUTTONDBLCLK is one of the OS-delivered events in this fixture.
        // No system input, no real double-click synthesis and no file operations.
        (int Msg,int X,int Y,int Data)[] script=[
            (0x200,365,260,0),(0x201,365,260,1),(0x202,365,260,0),
            (0x201,365,260,1),(0x202,365,260,0),(0x203,365,260,1),(0x202,365,260,0),
            (0x204,365,260,2),(0x205,365,260,0),(0x20a,365,260,120<<16),(0x20e,365,260,-120<<16),
            (0x201,365,260,1),(0x200,381,260,1),(0x200,381,260,1),(0x200,381,260,1),
            (0x200,485,272,1),(0x202,503,275,0)];
        foreach(string mode in new[]{"off","Arrow","Hand"})
        {
            receiver.Events.Clear();
            bool overlaySeen=false;
            for(int i=0;i<script.Length;i++)
            {
                var (msg,x,y,w)=script[i];
                var p=new Point(x,y);
                if(mode!="off")
                {
                    session.Update(()=>session.Sample(Shape(mode,p),bounds,i*.05,(w&1)!=0,(w&2)!=0,
                        false,false,new(),msg==0x20a?w>>16:0,msg==0x20e?w>>16:0));
                    Check(session.Current.Tip==new Vector2(x,y)&&session.Model.Orange==session.Current.Tip,"Hotspot drift");
                    Check(session.Current.Wheel+session.Current.HorizontalWheel==w>>16,"Wheel drift");
                    var d=Point.Round(new PointF(session.Model.Doro.X,session.Model.Doro.Y));
                    Check(IsWindowVisible(pet.Handle)&&SendMessage(pet.Handle,0x84,0,Packed(d))==-1&&
                        SendMessage(pet.Handle,0x21,0,0)==3,"Doro consumed hit or focus");
                    Check(WindowFromPoint(d)==window.Handle,"Doro blocks target");
                    if(IsWindowVisible(fruit.Handle))
                    {
                        overlaySeen=true;
                        Check(SendMessage(fruit.Handle,0x84,0,Packed(p))==-1&&SendMessage(fruit.Handle,0x21,0,0)==3,
                            "Long orange consumed hit or focus");
                    }
                }
                var hit=WindowFromPoint(p);
                Check(hit==window.Handle,$"Not our private target: {mode} {i}");
                // Send only to our own HWND, never to a discovered third-party window.
                SendMessage(window.Handle,msg,w,Packed(p));
                Check(receiver.Events.Count==i+1&&receiver.Events[i]==script[i],"Unexpected receiver data");
                var e=receiver.Events[i];
                log.WriteLine($"{mode},0x{e.Id:x},{e.X},{e.Y},{e.Data},{hit==window.Handle},{IsWindowVisible(pet.Handle)},{IsWindowVisible(fruit.Handle)}");
            }
            Check(overlaySeen==(mode!="off"),"Wrong overlapping layer");
            Check(receiver.Events.SequenceEqual(script),"Different count or coordinates");
            session.Stop();
        }
        var edges=new List<PointerFeed.Notice>();
        foreach(bool swapped in new[]{false,true})
        {
            edges.Clear();
            foreach(ushort flags in new ushort[]{1,2,4,8,5,10,0x400,0x800})
                PointerFeed.Decode(flags,-120,swapped,edges.Add);
            PointerFeed.Notice primary=new(true),release=new(false),secondary=new(null,true),up=new(null,false);
            Check(edges.SequenceEqual(new PointerFeed.Notice[]{swapped?secondary:primary,swapped?up:release,
                swapped?primary:secondary,swapped?release:up,new(true,true),new(false,false),new(Wheel:-120),new(Horizontal:-120)}),
                "Raw button order");
        }
        Console.WriteLine($"PASS target window: {script.Length} messages x 3; raw buttons, swapped, wheels");
    }
}
