namespace DoroCursor;

internal enum PointerKind { Unknown, Hidden, Arrow, Hand, Text, Cross, Busy, Resize, Forbidden, Settings, Overlay }

// Never infer links from an application's content or a drag from an unknown
// cursor. Only the two exact shared handles can enter a visible mode.
internal static class PointerKinds
{
    internal static PointerKind Read(DesktopCursor.Current current)
    {
        if(current.Flags!=1 || current.Handle==0)return PointerKind.Hidden;
        bool Is(int id)=>current.Handle==DesktopCursor.LoadCursor(0,id);
        if(Is(DesktopCursor.Normal))return PointerKind.Arrow;
        if(Is(32649))return PointerKind.Hand;
        if(Is(32513))return PointerKind.Text;
        if(Is(32515))return PointerKind.Cross;
        if(Is(32514)||Is(32650))return PointerKind.Busy;
        if(Is(32648))return PointerKind.Forbidden;
        if(Is(32642)||Is(32643)||Is(32644)||Is(32645)||Is(32646))return PointerKind.Resize;
        return PointerKind.Unknown;
    }

    internal static bool ShowsPet(this PointerKind kind)=>kind is PointerKind.Arrow or PointerKind.Hand;
}
