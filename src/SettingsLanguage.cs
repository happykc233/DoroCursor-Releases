using System.Drawing.Drawing2D;
namespace DoroCursor;

internal sealed partial class SettingsWindow
{
    internal UiLanguage Language {get;private set;}
    internal LanguagePicker Picker {get;private set;}=null!;
    string? languageProblem;
    void SetupLanguage()
    {
        Picker=new(Choose);
        Controls.Add(Picker);
        MouseDown+=(_,_)=>Picker.Close();
        Deactivate+=(_,_)=>Picker.Close();
        VisibleChanged+=(_,_)=>Picker.Close();
        Resize+=(_,_)=>{if(WindowState==FormWindowState.Minimized)Picker.Close();};
        ApplyLanguage(ReadLanguage(UiLanguage.Chinese));
    }

    partial void OnPageChanged()
    {
        Picker.Close();
        Picker.Visible=!ActionsVisible;
    }

    partial void LanguageKey(Keys key,ref bool handled)
    {
        if(ActionsVisible||!(Picker.Focused||Picker.Expanded))return;
        if(key is Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.Home or Keys.End or Keys.Enter or Keys.Space)
            RevealFocus();
        handled=Picker.Command(key);
    }

    UiLanguage ReadLanguage(UiLanguage lastKnown)
    {
        try { return TextCatalog.Parse((store as ILanguageStore)?.ReadLanguage()); }
        catch(Exception error) when(StorageFailure(error))
        {
            languageProblem??="语言读取失败，请检查权限。";
            return lastKnown;
        }
    }

    internal void Choose(UiLanguage language)
    {
        Picker.Close();
        if(language==Language&&languageProblem==null)return;
        try
        {
            (store as ILanguageStore)?.WriteLanguage(TextCatalog.Code(language));
            languageProblem=null;
        }
        catch(Exception error) when(StorageFailure(error))
        {
            languageProblem="语言保存失败，请检查权限后重试。";
            language=ReadLanguage(Language);
        }
        ApplyLanguage(language);
        Reflow();
    }

    void ApplyLanguage(UiLanguage language)
    {
        Language=language;
        Picker.Apply(language);
        AccessibleDescription=SaveStatus;
        if(store is WindowsSettings)TextCatalog.SetDesktopLanguage(language);
        Text=AccessibleName=Local("Doro 与欧润吉")+" · "+Local("鼠标设置");
        foreach(var field in fields)field.Apply(Language);
        void Set(Control c,string key)
        {
            c.Text=c.AccessibleName=Local(key);
            c.Invalidate();
        }
        foreach(var button in Controls.OfType<SettingsCommand>())button.Language=Language;
        Set(captionButtons[0],"最小化");
        Set(captionButtons[1],WindowState==FormWindowState.Maximized?"还原":"最大化");
        Set(captionButtons[2],"关闭");
        Set(tabs[0],"常规");Set(tabs[1],"动作");
        Set(groups[0],"日常互动");Set(groups[1],"待机与睡眠");
        Set(play,Playing?"暂停":"继续");Set(replay,"重播");
        RefreshActionCards();
    }

    void PaintHeader(Graphics g)
    {
        int h=LeftPane.Top,w=ClientSize.Width;
        using var title=new SolidBrush(SettingsArt.Title);
        g.FillRectangle(title,0,0,w,h);
        using var edge=new Pen(SettingsArt.Border);
        g.DrawLine(edge,0,h-1,w,h-1);
        int logoWidth=(int)(h*.86f);
        int x=P(Math.Clamp(w/UiScale*.022f,15,34));
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.DrawImage(logo,new Rectangle(x,(h-logoWidth)/2,logoWidth,logoWidth));
        Label(g,Local("Doro 与欧润吉"),23,SettingsArt.Dark,
            new Rectangle(x+logoWidth+P(2),0,tabs[0].Left-x-logoWidth-P(6),h),true,StringAlignment.Near);
    }

    void Label(Graphics g,string text,float size,Color color,Rectangle bounds,bool bold=false,
        StringAlignment align=StringAlignment.Center,bool wrap=false)
    {
        if(bounds.Width<=0||bounds.Height<=0)return;
        var fit=TypeFit.Fit(Language,text,size*UiScale,bold,bounds.Width,bounds.Height,wrap);
        fit.Draw(g,Language,text,bold,color,bounds,align,wrap);
    }

    void PaintGeneralLabels(Graphics g)
    {
        bool resting=paused();
        int space=LeftPane.Bottom-SceneArea.Bottom;
        int mid=LeftPane.Width/2;
        int hints=Math.Clamp(space-P(102),P(36),P(49));
        var area=new Rectangle(0,SceneArea.Bottom,LeftPane.Width,hints);
        PaintSceneHints(g,area,ActualSize);
        int y=area.Bottom+P(17);
        string status=Local(resting?"已暂停":"运行中");
        string caption=Local(ActualSize?"实际大小":resting?"设置预览":"实时预览");
        float a=Language==UiLanguage.Chinese?21:19,b=Language==UiLanguage.Chinese?18:17;
        int l=(int)MathF.Ceiling(TypeFit.Measure(Language,status,a*UiScale,true).Width)+P(6);
        int r=(int)MathF.Ceiling(TypeFit.Measure(Language,caption,b*UiScale,false).Width)+P(6);
        int x=mid-(P(52)+l+r)/2;
        using var dot=new SolidBrush(resting?SettingsArt.Muted:Color.FromArgb(72,148,51));
        g.FillEllipse(dot,x,y-P(6),P(12),P(12));
        Label(g,status,a,SettingsArt.Dark,new(x+P(18),y-P(15),l,P(30)),true);
        int line=x+P(35)+l;
        using var divider=new Pen(Color.FromArgb(237,126,149),UiScale);
        g.DrawLine(divider,line,y-P(10),line,y+P(10));
        Label(g,caption,b,SettingsArt.Dark,new(line+P(17),y-P(15),r,P(30)));
        var message=Local(resting?"关闭窗口后，仍会保持暂停。":"关闭窗口后，桌面互动会继续。")+"\n"+
            Local(resting?"在任务栏托盘里可恢复或退出。":"在任务栏托盘里可暂停或退出。");
        var text=Rectangle.FromLTRB(P(13),y+P(16),LeftPane.Width-P(13),LeftPane.Bottom-P(7));
        Label(g,message,16,SettingsArt.Dark,text,wrap:true);
    }
}
