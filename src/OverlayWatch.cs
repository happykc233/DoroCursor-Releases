using System.Runtime.InteropServices;

namespace DoroCursor;

// A panel's actual position matters, not the name of its owner. Prefer
// the same two non-activating surfaces even for full-monitor overlays.
internal sealed class OverlayWatch(DesktopLayer pet,DesktopLayer fruit,Func<bool>? raise=null) : IDisposable
{
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Point point);
    [DllImport("user32.dll")] static extern nint GetAncestor(nint window,uint flags);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] static extern int GetWindowLongW(nint window,int index);
    [DllImport("user32.dll")] static extern nint GetWindow(nint window,uint command);

    nint lastHit,blocked,lastRaised;
    double nextRaise,leaveAt;
    PanelSprite? sprite;
    internal PanelSprite Sprite=>sprite??=new();
    public void Dispose()=>sprite?.Dispose();

    static nint Root(Point point)=>GetAncestor(WindowFromPoint(point),2);
    internal bool TargetChanged(Point point)=>Root(point)!=lastHit;
    internal void Reset()
    {
        lastHit=blocked=lastRaised=0;
        nextRaise=leaveAt=0;
    }

    internal bool Native(Point point,Point body,double now,bool joined=false)
    {
        nint hit=lastHit=Root(point), other=point==body?hit:Root(body);
        // Refusal / repeated reordering is sticky until the pair leaves.
        // One short pass over a hole in a still-visible panel should not
        // replace both system cursors twice. Closing the window is immediate.
        if(blocked!=0)
        {
            if(Topmost(blocked))
            {
                if(blocked==hit || blocked==other)leaveAt=now+.18;
                if(now<leaveAt)return true;
            }
            blocked=0;
        }
        if(lastRaised!=hit && lastRaised!=other && !Topmost(lastRaised))lastRaised=0;
        if(Clear(hit,now,joined) && (other==hit || Clear(other,now,joined)))return false;
        leaveAt=now+.18;
        return true;
    }

    bool Topmost(nint window)
    {
        const int Style=-20, TopmostFlag=8;
        return window!=0 && window!=pet.Handle && window!=fruit.Handle &&
            (GetWindowLongW(window,Style)&TopmostFlag)!=0 && IsWindowVisible(window) && !IsIconic(window);
    }

    bool Clear(nint target,double now,bool joined)
    {
        if(!Topmost(target) || !Covered(target,joined))return true;
        // Never fight a panel that repeatedly promotes itself. Never move,
        // activate, message or restack the panel. Only touch our own windows.
        if(lastRaised!=target || now>=nextRaise)
        {
            lastRaised=target;
            nextRaise=now+.5;
            bool ok=raise?.Invoke()??(pet.TryRaise() && fruit.TryRaise());
            if(ok && !Covered(target,joined))return true;
        }
        blocked=target;
        return false;
    }

    bool Covered(nint target,bool joined)=>Above(target,fruit.Handle)||!joined && Above(target,pet.Handle);

    static bool Above(nint target,nint layer)
    {
        // Hidden layers retain a Z position. Include them on the very first
        // sample after startup and when returning from a special pointer.
        const uint Previous=3;
        for(int i=0;i<64;i++)
        {
            layer=GetWindow(layer,Previous);
            if(layer==0)return false;
            if(layer==target)return true;
        }
        return true; // order could not be established, favour a visible cursor
    }
}
