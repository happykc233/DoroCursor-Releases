using System.Drawing.Drawing2D;
using System.Numerics;

namespace DoroCursor;

// Desktop pause belongs to the running session, independently of autorun.
internal interface IDesktopSwitch
{
    bool ReadProblem {get;}
    void Toggle();
}

internal sealed partial class SettingsWindow : Form
{
    internal const string Caption = "Doro 与欧润吉 · 鼠标设置";
    readonly Icon badge;
    readonly Bitmap logo;
    readonly SettingsField[] fields;
    readonly ISettingsStore store;
    readonly Func<bool> paused;
    internal CursorPreferences Preferences { get; private set; }
    bool saveProblem,windowSaveProblem;

    internal SettingsWindow(Renderer renderer,Func<bool> paused,ISettingsStore? store=null,Rectangle? work=null)
    {
        this.paused=paused;
        this.store=store??new WindowsSettings();
        Preferences=this.store.Read();
        Text=Caption;
        AutoScaleMode=AutoScaleMode.None;
        BackColor=SettingsArt.Paper;
        FormBorderStyle=FormBorderStyle.Sizable;
        StartPosition=FormStartPosition.Manual;
        DoubleBuffered=true;
        KeyPreview=true;
        logo=(Bitmap)renderer.Orange(new(default,default,default,OrangeWidth:96,Opacity:1)).Clone();
        nint raw=logo.GetHicon();
        try { badge=(Icon)Icon.FromHandle(raw).Clone(); }
        finally { DesktopCursor.DestroyIcon(raw); }
        Icon=badge;
        fields=Enumerable.Range(0,SettingsField.Names.Length+(this.store is IDesktopSwitch?1:0)).Select(i=>new SettingsField(i,Commit)).ToArray();
        captionButtons=[
            new("最小化",0,()=>WindowState=FormWindowState.Minimized),
            new("最大化",1,ToggleMaximize),
            new("关闭",2,Hide)
        ];
        SetupActions();
        SetupScene();
        Controls.AddRange(fields);
        Controls.AddRange(captionButtons);
        SetupLanguage();
        InitPlacement(work);
        RefreshValues();
    }

    static bool StorageFailure(Exception error)=>
        error is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException;

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        PaintContents(e.Graphics);
    }

    internal void PaintContents(Graphics g,double? seconds=null)
    {
        if(!layoutReady||ClientSize.Width<=0||ClientSize.Height<=0)return;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        if(g.IsVisible(new Rectangle(0,0,ClientSize.Width,LeftPane.Top)))PaintHeader(g);
        if(g.IsVisible(LeftPane))
        {
            var before=g.Save();
            g.SetClip(LeftPane,CombineMode.Intersect);
            PaintBackdrop(g);
            if(ActionsVisible)PaintAction(g,seconds??PlaybackSeconds);
            else PaintGeneral(g);
            g.Restore(before);
        }
        if(g.IsVisible(RightPane))
        {
            if(ActionsVisible)PaintInstructions(g);
            else PaintRules(g);
        }
        using var edge=new Pen(SettingsArt.Border);
        g.DrawRectangle(edge,0,0,ClientSize.Width-1,ClientSize.Height-1);
    }

    protected override void Dispose(bool disposing)
    {
        if(disposing&&!IsDisposed)
        {
            RememberWindow();
            layoutReady=false;
            DisposeScene();
            DisposeActions();
            backdrop?.Dispose();
            flatBackdrop?.Dispose();
            logo.Dispose();
            badge.Dispose();
        }
        base.Dispose(disposing);
    }
}
