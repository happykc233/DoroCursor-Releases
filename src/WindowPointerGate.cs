using System.Runtime.InteropServices;

namespace DoroCursor;

internal sealed partial class SettingsWindow
{
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Point pt);
    [DllImport("user32.dll")] static extern nint GetAncestor(nint hwnd,uint flags);
    [DllImport("user32.dll")] static extern nint GetCapture();

    // A covered window does not own the pointer. Capture also covers fast
    // presses which have already moved outside by the first desktop sample.
    internal bool OwnsPointer(Point point,bool left)
    {
        if(!Visible||WindowState==FormWindowState.Minimized)return false;
        const uint Root=2;
        return left && GetAncestor(GetCapture(),Root)==Handle ||
            Bounds.Contains(point) && GetAncestor(WindowFromPoint(point),Root)==Handle;
    }
}

internal sealed class WindowPointerGate
{
    bool held,pressedHere,pendingReturn;
    internal bool Yielding { get; private set; }

    // Never feed the release of a settings drag to the desktop. A drag
    // originating in another app keeps its usual special-cursor behaviour.
    internal bool Suppressed(bool overWindow,bool left)
    {
        if(!held&&left)pressedHere=overWindow;
        held=left;
        Yielding=overWindow||pressedHere;
        if(!left)pressedHere=false;
        return Yielding;
    }

    internal PointerSample Filter(PointerSample input,bool overWindow,Interaction interaction,
        int doroHeight=90,int orangeWidth=30)
    {
        if(Suppressed(overWindow,input.Left))
        {
            pendingReturn=true;
            return input with {Visible=false};
        }
        if(pendingReturn&&input.Visible)
        {
            pendingReturn=false;
            interaction.ReturnFromSettings(input,doroHeight,orangeWidth);
        }
        return input;
    }
}

internal sealed partial class Interaction
{
    internal void ReturnFromSettings(PointerSample input,int height,int width)
    {
        // Only a sleeping pet returning from this window gets a new anchor.
        // Keep the same sleep cycle, real-time tap expiry and any wake in progress.
        if(idle.Cycle is not {Wake:SleepAct.None} sleeping)return;
        sleeping.ReturnFromSettings(input.Position);
        // An outside press may still be held. It crossed a hidden area
        // and must never turn into a fresh sleep tap or lose its drag.
        if(!input.Left)history.Reset();
        Chase=new Chase {InitialYaw=lastVisible.Pose.Yaw};
        var rest=Chase.Step(input,height,width);
        lastVisible=rest with {Pose=lastVisible.Pose with {Yaw=rest.Pose.Yaw}};
    }
}
