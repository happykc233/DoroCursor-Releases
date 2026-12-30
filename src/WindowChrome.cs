using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace DoroCursor;

internal sealed partial class SettingsWindow
{
    readonly CaptionButton[] captionButtons;
    internal IReadOnlyList<Control> CaptionButtons=>captionButtons;
    WindowPreferences? saved;
    bool layoutReady,applying,resumeMaximized,moving,fitQueued;
    int windowDpi;
    Rectangle normalBounds,lastWork;

    protected override CreateParams CreateParams
    {
        get
        {
            var p=base.CreateParams;
            // Do not let a later native redraw paint the system caption
            // across our tabs. Keep the resize frame and system menu.
            p.Style&=~0x00c00000; // WS_CAPTION
            return p;
        }
    }

    void InitPlacement(Rectangle? work)
    {
        try { saved=(store as IWindowStore)?.ReadWindow(); }
        catch(Exception e) when(StorageFailure(e)) { windowSaveProblem=true; }
        var area=work??(saved==null?Screen.FromPoint(Cursor.Position):Screen.FromRectangle(saved.Bounds)).WorkingArea;
        // Create a hidden HWND on the intended display to measure its real
        // DPI and our custom client area before showing any controls.
        Bounds=WindowPreferences.Fit(saved,area,DeviceDpi);
        _=Handle;
        LayoutScreen(area,DeviceDpi);
        layoutReady=true;
    }

    // First layout and isolated display simulation. Normal resize and live
    // DPI changes go through Reflow without reloading saved state.
    internal void LayoutScreen(Rectangle work,int dpi,bool fillWorkArea=false)
    {
        resumeMaximized=saved?.Maximized==true;
        FitToScreen(fillWorkArea?new(work,dpi,false):saved,work,dpi);
    }

    void FitToScreen(WindowPreferences? prior,Rectangle work,int dpi)
    {
        applying=true;
        try
        {
            windowDpi=dpi;
            lastWork=work;
            MinimumSize=WindowPreferences.Minimum(work,dpi);
            normalBounds=WindowPreferences.Fit(prior,work,dpi);
            if(WindowState==FormWindowState.Normal)
            {
                Bounds=normalBounds;
                // WinForms caps Bounds at the current desktop's maximum
                // track size. An unshown replay may target a larger monitor.
                if(!Visible&&Bounds.Size!=normalBounds.Size)
                    SetWindowPos(Handle,0,normalBounds.Left,normalBounds.Top,normalBounds.Width,
                        normalBounds.Height,0x0214); // no activation, z-order or owner changes
            }
        }
        finally {applying=false;}
        Reflow();
    }

    void RememberWindow()
    {
        if(!layoutReady||store is not IWindowStore memory)return;
        var value=new WindowPreferences(normalBounds,windowDpi,resumeMaximized);
        if(saved==value&&!windowSaveProblem)return;
        try
        {
            memory.WriteWindow(value);
            saved=value;
            windowSaveProblem=false;
        }
        catch(Exception e) when(StorageFailure(e)) {windowSaveProblem=true;}
    }

    internal void Open()
    {
        if(WindowState==FormWindowState.Minimized)
            WindowState=resumeMaximized?FormWindowState.Maximized:FormWindowState.Normal;
        if(!Visible)
        {
            var area=Screen.FromRectangle(normalBounds).WorkingArea;
            FitToScreen(new(normalBounds,windowDpi,resumeMaximized),area,DeviceDpi);
            if(resumeMaximized)WindowState=FormWindowState.Maximized;
            Show();
        }
        Activate();
        BringToFront();
        Invalidate(true);
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        if(!Visible&&!Disposing)RememberWindow();
        base.OnVisibleChanged(e);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if(e.CloseReason is CloseReason.UserClosing or CloseReason.TaskManagerClosing or CloseReason.None)
        {
            e.Cancel=true;
            Hide();
        }
        base.OnFormClosing(e);
    }

    protected override void OnLocationChanged(EventArgs e)
    {
        base.OnLocationChanged(e);
        if(!layoutReady||applying||WindowState!=FormWindowState.Normal)return;
        normalBounds=Bounds;
        // Win+Shift+Arrow moves a window without a mouse sizing loop. Wait
        // until Windows has applied its position before adapting to the screen.
        if(Visible&&!moving&&!fitQueued&&Screen.FromHandle(Handle).WorkingArea!=lastWork)
        {
            fitQueued=true;
            BeginInvoke(()=>
            {
                fitQueued=false;
                FitAfterMove();
            });
        }
    }

    protected override void OnResizeBegin(EventArgs e)
    {
        moving=true;
        base.OnResizeBegin(e);
    }

    protected override void OnResizeEnd(EventArgs e)
    {
        moving=false;
        base.OnResizeEnd(e);
        FitAfterMove();
    }

    void FitAfterMove()
    {
        if(moving||!layoutReady||applying||!Visible||WindowState!=FormWindowState.Normal)return;
        var work=Screen.FromHandle(Handle).WorkingArea;
        if(work!=lastWork)
            FitToScreen(new(Bounds,windowDpi,false),work,DeviceDpi);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if(!layoutReady||applying||WindowState==FormWindowState.Minimized)return;
        resumeMaximized=WindowState==FormWindowState.Maximized;
        if(!resumeMaximized)normalBounds=Bounds;
        Reflow();
    }

    void ToggleMaximize()=>WindowState=WindowState==FormWindowState.Maximized?
        FormWindowState.Normal:FormWindowState.Maximized;

    int HitTest(Point pt)
    {
        const int Client=1,Caption=2,LeftEdge=10,RightEdge=11,TopEdge=12,BottomEdge=15;
        if(WindowState==FormWindowState.Normal)
        {
            int edge=P(6);
            bool left=pt.X<edge,right=pt.X>=ClientSize.Width-edge;
            if(pt.Y<edge)return TopEdge+(left?1:right?2:0);
            if(pt.Y>=ClientSize.Height-edge)return BottomEdge+(left?1:right?2:0);
            if(left||right)return left?LeftEdge:RightEdge;
        }
        if(pt.Y>=LeftPane.Top)return Client;
        if(tabs.Any(b=>b.Bounds.Contains(pt))||captionButtons.Any(b=>b.Bounds.Contains(pt)))return Client;
        return Caption;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct NativeRect { public int Left,Top,Right,Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    struct MinMaxInfo { public Point Reserved,MaxSize,MaxPosition,MinTrack,MaxTrack; }
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint hwnd,nint after,int x,int y,int w,int h,uint flags);
    [DllImport("user32.dll")] static extern nint SendMessage(nint window,int msg,nint wParam,nint lParam);
    [DllImport("user32.dll")] static extern bool IsZoomed(nint hwnd);
    void RevealFocus()=>SendMessage(Handle,0x0127,0x10002,0); // WM_CHANGEUISTATE, UIS_CLEAR + UISF_HIDEFOCUS

    protected override unsafe void WndProc(ref Message m)
    {
        const int NcCalcSize=0x83,NcHitTest=0x84,GetMinMaxInfo=0x24,DpiChange=0x02e0,
            NcPaint=0x85,NcActivate=0x86,Print=0x317,PrintNonClient=2,
            DisplayChange=0x7e,SettingChange=0x1a,SetWorkArea=47;
        // Retain WS_THICKFRAME, native move/size loops, system shortcuts,
        // double-click to zoom and taskbar restore. Paint the entire client.
        if(m.Msg==0xA1&&layoutReady)Picker.Close(); // WM_NCLBUTTONDOWN
        if(m.Msg==NcPaint){m.Result=0;return;}
        if(m.Msg==NcActivate)m.LParam=-1; // keep activation, skip default non-client painting
        if(m.Msg==Print)m.LParam&=~PrintNonClient;
        if(m.Msg==GetMinMaxInfo&&applying&&!Visible)
        {
            base.WndProc(ref m);
            var info=(MinMaxInfo*)m.LParam;
            info->MaxTrack.X=Math.Max(info->MaxTrack.X,normalBounds.Width);
            info->MaxTrack.Y=Math.Max(info->MaxTrack.Y,normalBounds.Height);
            return;
        }
        if(m.Msg==NcCalcSize)
        {
            if(IsZoomed(m.HWnd))
            {
                // Windows lets the resize frame overhang the monitor when
                // zoomed. Keep the actual client within the working area.
                var p=(NativeRect*)m.LParam;
                var outer=Rectangle.FromLTRB(p->Left,p->Top,p->Right,p->Bottom);
                var area=Screen.FromRectangle(outer).WorkingArea;
                *p=new NativeRect {Left=area.Left,Top=area.Top,Right=area.Right,Bottom=area.Bottom};
            }
            m.Result=0;
            return;
        }
        if(m.Msg==NcHitTest&&layoutReady)
        {
            var screenPoint=new Point(unchecked((short)(long)m.LParam),unchecked((short)((long)m.LParam>>16)));
            m.Result=HitTest(PointToClient(screenPoint));
            return;
        }
        if(layoutReady&&!applying&&m.Msg==DpiChange)
        {
            var previous=new WindowPreferences(normalBounds,windowDpi,resumeMaximized);
            applying=true;
            try
            {
                MinimumSize=Size.Empty;
                base.WndProc(ref m);
            }
            finally {applying=false;}
            var area=Screen.FromHandle(Handle).WorkingArea;
            if(WindowState==FormWindowState.Normal)previous=previous with {Bounds=Bounds,Dpi=DeviceDpi};
            FitToScreen(previous,area,DeviceDpi);
            return;
        }
        base.WndProc(ref m);
        if(layoutReady&&!applying&&!Disposing&&!IsDisposed&&
            (m.Msg==DisplayChange||m.Msg==SettingChange&&m.WParam==SetWorkArea))
        {
            var area=Screen.FromRectangle(normalBounds).WorkingArea;
            FitToScreen(new(normalBounds,windowDpi,resumeMaximized),area,DeviceDpi);
        }
    }

    // Mouse-only chrome never steals the focused slider or card. Windows
    // keyboard commands remain available through Alt+Space and Alt+F4.
    sealed class CaptionButton : Button
    {
        readonly int index;
        bool hover,pressed;
        public CaptionButton(string name,int index,Action click)
        {
            this.index=index;
            Text=AccessibleName=name;
            AccessibleRole=AccessibleRole.PushButton;
            TabStop=false;
            TabIndex=40+index;
            BackColor=SettingsArt.Title;
            FlatStyle=FlatStyle.Flat;
            SetStyle(ControlStyles.Selectable,false);
            SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|
                ControlStyles.AllPaintingInWmPaint|ControlStyles.ResizeRedraw|ControlStyles.Opaque,true);
            Click+=(_,_)=>click();
        }
        protected override void OnMouseEnter(EventArgs e) {base.OnMouseEnter(e);hover=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e) {base.OnMouseLeave(e);hover=false;Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e) {base.OnMouseDown(e);pressed=e.Button==MouseButtons.Left;Invalidate();}
        protected override void OnMouseCaptureChanged(EventArgs e) {base.OnMouseCaptureChanged(e);pressed=false;Invalidate();}
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            // Flat buttons may skip background painting. Opaque owner drawing
            // must replace the previous contents of the shared WinForms buffer
            // before centering the icon, including the non-hovered corners.
            using(var background=new SolidBrush(BackColor))
                g.FillRectangle(background,ClientRectangle);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TranslateTransform(Width*.5f,Height*.5f);
            float zoom=Math.Min(Width/46f,Height/40f);
            g.ScaleTransform(zoom,zoom);
            if(hover) SettingsArt.Fill(g,index==2?SettingsArt.Berry:
                pressed?SettingsArt.Border:SettingsArt.TabBase,-21,-17,42,34,9);
            using var pen=new Pen(hover&&index==2?Color.White:SettingsArt.Dark,1.8f)
                {StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
            if(index==0)g.DrawLine(pen,-7,0,7,0);
            else if(index==2)
            {
                g.DrawLine(pen,-6,-6,6,6);
                g.DrawLine(pen,-6,6,6,-6);
            }
            else if(FindForm()?.WindowState==FormWindowState.Maximized)
            {
                g.DrawRectangle(pen,-7,-4,11,11);
                g.DrawLines(pen,[new PointF(-4,-7),new PointF(7,-7),new PointF(7,4)]);
            }
            else g.DrawRectangle(pen,-7,-7,14,14);
        }
    }
}
