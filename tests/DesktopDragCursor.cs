namespace DoroCursor;

// Historical 2.1.3 control for tests only. No production callers.
// OLE file drags may replace OCR_NORMAL with an application-owned Move/Copy glyph.
// Never modify that cursor. During such a drag only, place the orange under it.
// OS text, hand, resize, wait, forbidden and hidden pointers always win.
internal sealed class DesktopDragCursor
{
    readonly HashSet<nint> special = new[] {
        32513,32514,32515,32516,32640,32641,32642,32643,32644,32645,32646,32648,32649,32650,32651,32671,32672
    }.Select(id=>DesktopCursor.LoadCursor(0,id)).Append(nint.Zero).ToHashSet();
    readonly Size distance=SystemInformation.DragSize;
    Point? origin;
    bool wasNormal,held,moved;
    nint lastDrop;
    double expires;

    internal void Reset()
    {
        origin=null;
        wasNormal=held=moved=false;
        lastDrop=0;
        expires=0;
    }

    internal bool UseOverlay(DesktopCursor.Current current,bool left,double now)
    {
        bool normal=current.Handle==DesktopCursor.Arrow;
        if(!left)
        {
            // OLE finishes the drop after the button-up notification. Treat that same
            // in-flight glyph as a drag cursor only until Windows replaces it.
            if(held) expires=now+.090;
            held=false;
            if(lastDrop!=0 && current.Handle==lastDrop && !normal &&
                !special.Contains(current.Handle) && now<=expires) return true;
            Reset();
        }
        else
        {
            if(!held && (normal || wasNormal)) origin=current.Position;
            held=true;
            if(origin is Point start)
            {
                moved |= Math.Abs(start.X-current.Position.X)>=distance.Width ||
                    Math.Abs(start.Y-current.Position.Y)>=distance.Height;
            }
        }
        wasNormal=normal;
        bool show=moved && !normal && !special.Contains(current.Handle);
        lastDrop=show ? current.Handle : 0;
        return show;
    }
}
