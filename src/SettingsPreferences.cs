using System.Drawing.Drawing2D;
namespace DoroCursor;

internal sealed partial class SettingsWindow
{
    // Called only for a committed change. The preview can debounce a sequence
    // of speed edits and use fields[3].Adjusting to wait for pointer release.
    partial void PreferenceChanged(int index);
    string? SaveError=>languageProblem??(startupConflict?"自启动已指向其他程序":
        saveProblem?"保存失败，请检查权限后重试。":windowSaveProblem?"窗口保存失败，请检查权限后重试。":
        store is IDesktopSwitch {ReadProblem:true}?"设置读取失败，请检查权限。":null);
    internal bool SaveProblem=>SaveError!=null;
    internal string SaveStatus=>SaveError is string error?Local(error):
        store is BetaSettings?BetaSettings.Status(Language):Local("更改自动保存");
    bool startupConflict;
    string Local(string chinese)=>TextCatalog.Fmt(Language,chinese);
    (string Name,string How,string Detail) LocalAction(int index)=>ActionCatalog.Get(Language,index);
    internal string LocalCue(int index,Frame frame)
    {
        var s=frame.Pose.Sleep;
        return index switch
        {
            21 when s.Act==SleepAct.Grumpy=>Local("第 5 下 · 起床了"),
            21 when s.Tap>0=>Local("原地轻点 · 第 {n} 下").Replace("{n}",s.Tap.ToString()),
            21=>Local("3 秒内轻点 5 次"),
            23=>Local("原速 {t} / 90 秒").Replace("{t}",Math.Clamp((int)s.Time,0,90).ToString()),
            _=>Local("动作演示")
        };
    }

    void RefreshValues()
    {
        for(int i=0;i<SettingsField.Dot;i++) fields[i].Value=Preferences[i];
        fields[SettingsField.Dot].Value=Preferences.CenterDot?1:0;
        fields[SettingsField.Startup].Value=(store is IDesktopSwitch ? !paused() : Preferences.Startup)?1:0;
        if(store is IDesktopSwitch)
        {
            fields[SettingsField.Autorun].Value=Preferences.Startup?1:0;
            UpdateRate();
        }
        Invalidate();
    }
    internal void RefreshDesktop()
    {
        if(store is IDesktopSwitch && !IsDisposed)RefreshValues();
    }
    internal void RefreshBeta()=>RefreshDesktop();

    internal void Commit(int index,int value)
    {
        // Pause is live session state. Never serialize it as a startup flag,
        // and do not let Restore defaults start or stop the desktop cursor.
        if(store is IDesktopSwitch desktop && index==SettingsField.Startup)
        {
            bool enabled=!paused();
            if((value!=0)!=enabled)desktop.Toggle();
            RefreshDesktop();
            return;
        }
        if(index==SettingsField.FrameRate&&!FrameRates.Options.Contains(value))return;
        var next = index switch
        {
            SettingsField.Startup or SettingsField.Autorun=>Preferences with {Startup=value!=0},
            SettingsField.FrameRate=>Preferences with {FrameRate=value},
            SettingsField.Dot=>Preferences with {CenterDot=value!=0},
            SettingsField.Reset=>new CursorPreferences(),
            _=>Preferences.Adjust(index,value)
        };
        if(next==Preferences)return;
        try
        {
            bool retryRead=store is IDesktopSwitch {ReadProblem:true};
            store.Write(next,Preferences);
            Preferences=retryRead?store.Read():next;
            saveProblem=startupConflict=false;
        }
        catch(Exception error) when(StorageFailure(error))
        {
            // A denied write may also mean a denied read. Preserve the last
            // confirmed state if the store is unavailable in both directions.
            try { Preferences=store.Read(); }
            catch(Exception readError) when(StorageFailure(readError)) { }
            saveProblem=true;
            startupConflict=error is StartupConflict;
        }
        RefreshValues();
        AccessibleDescription=SaveStatus;
        if(!saveProblem)PreferenceChanged(index);
    }

    void PaintRules(Graphics g)
    {
        using var pen=new Pen(SettingsArt.Border,Math.Max(1,UiScale));
        void Rule(int last,int next)
        {
            int y=(fields[last].Bottom+fields[next].Top)/2;
            g.DrawLine(pen,content.Left,y,content.Right,y);
        }
        Rule(4,1);
        Rule(SettingsField.Dot,3);
        var desktop=fields[SettingsField.Startup];
        int divider=(desktop.Right+(RatePicker==null?LanguageSlot.Left:fields[SettingsField.Autorun].Left))/2;
        g.DrawLine(pen,divider,desktop.Top+P(8),divider,desktop.Bottom-P(8));
        if(RatePicker!=null)
        {
            int line=(LanguageSlot.Bottom+fields[SettingsField.Reset].Top)/2;
            g.DrawLine(pen,content.Left,line,content.Right,line);
            Label(g,Local("帧率"),18,SettingsArt.Dark,
                Rectangle.FromLTRB(content.Left+P(4),LanguageSlot.Top,RatePicker.Left-P(8),LanguageSlot.Bottom),true,StringAlignment.Near);
        }
        else Rule(SettingsField.Startup,SettingsField.Reset);
        var reset=fields[SettingsField.Reset];
        bool trouble=SaveProblem;
        int y=reset.Top+reset.Height/2,x=content.Left+P(5);
        using var mark=new Pen(trouble?Color.Firebrick:Color.FromArgb(56,128,56),P(2.4f))
            {StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
        if(trouble)
        {
            g.DrawLine(mark,x+P(7),y-P(7),x+P(7),y+P(2));
            g.DrawEllipse(mark,x+P(7),y+P(6),1,1);
        }
        else g.DrawLines(mark,[new PointF(x,y),new PointF(x+P(5),y+P(5)),new PointF(x+P(16),y-P(6))]);
        string status=SaveStatus;
        Label(g,status,trouble?14:16,
            trouble?Color.Firebrick:SettingsArt.Dark,
            Rectangle.FromLTRB(x+P(25),reset.Top,reset.Left-P(4),reset.Bottom),false,StringAlignment.Near,true);
    }
}
