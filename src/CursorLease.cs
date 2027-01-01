using System.ComponentModel;
using static DoroCursor.DesktopCursor;

namespace DoroCursor;

// Windows can select either role before the next sample reaches the UI thread.
// Keep both protected through a continuous arrow/link run. Normally both
// are transparent and the single click-through tip layer owns the artwork.
// Never tear down and reload the whole scheme just to change between the two.
internal sealed class CursorLease(EventWaitHandle armed,Action<nint> replace,Func<bool> recover,
    Action<nint>? replaceHand=null)
{
    enum Mode { Original, Changing, Orange, Layer, Panel }
    Mode mode;
    bool handMasked;
    (int Size, float Opacity, float Squash, bool Dot) last;

    internal void Show(Renderer renderer,Frame frame)
    {
        var key=(frame.OrangeWidth,frame.Opacity,frame.Squash,frame.CenterDot);
        if(mode==Mode.Orange && key==last)return;
        if(mode==Mode.Changing)Restore();
        Install(Make(renderer.Orange(frame)),Mode.Orange);
        last=key;
    }

    internal void UseLayer()
    {
        if(mode==Mode.Layer)return;
        if(mode==Mode.Changing)Restore();
        Install(Transparent(),Mode.Layer);
    }

    internal void UseHandLayer()
    {
        if(replaceHand==null){Restore();return;}
        UseLayer();
    }

    void Install(nint normal,Mode next)
    {
        armed.Set();
        mode=Mode.Changing;
        replace(normal);
        if(!handMasked && replaceHand!=null)
        {
            replaceHand(Transparent());
            handMasked=true;
        }
        mode=next;
    }

    internal bool InPanel=>mode==Mode.Panel;

    // Construct both handles before changing either role. The callbacks
    // consume ownership even on failure. Free any not yet handed over.
    internal void Panel(Bitmap orange,Bitmap finger,bool link)
    {
        if(replaceHand==null)throw new InvalidOperationException("Missing hand slot");
        if(mode==Mode.Changing)Restore();
        nint first=0,second=0;
        try
        {
            first=PanelCursor.Make(link?finger:orange);
            second=PanelCursor.Make(link?orange:finger);
            armed.Set();
            mode=Mode.Changing;
            handMasked=false;
            (link?replaceHand:replace)(Take(ref first));
            (link?replace:replaceHand)(Take(ref second));
            mode=Mode.Panel;
        }
        finally
        {
            if(first!=0)DestroyIcon(first);
            if(second!=0)DestroyIcon(second);
        }

        static nint Take(ref nint value)
        {
            nint handle=value;
            value=0;
            return handle;
        }
    }

    internal void Restore()
    {
        if(mode==Mode.Original)return;
        mode=Mode.Changing;
        if(!recover())throw new Win32Exception();
        handMasked=false;
        armed.Reset();
        mode=Mode.Original;
    }
}
