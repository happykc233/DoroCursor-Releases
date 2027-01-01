using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace DoroCursor;

internal static class SettingsArt
{
    internal static readonly Color Dark=Color.FromArgb(70,19,40);
    internal static readonly Color Muted=Color.FromArgb(139,91,103);
    internal static readonly Color Accent=Color.FromArgb(219,23,78);
    internal static readonly Color Berry=Color.FromArgb(243,25,87);
    internal static readonly Color Orange=Color.FromArgb(249,125,48);
    internal static readonly Color Border=Color.FromArgb(243,188,199);
    internal static readonly Color Paper=Color.FromArgb(255,249,246);
    internal static readonly Color StageBase=Color.FromArgb(255,223,228);
    internal static readonly Color Title=Color.FromArgb(255,243,241);
    internal static readonly Color TabBase=Color.FromArgb(252,229,229);
    internal static void Label(Graphics g,string text,float size,Color c,float x,float y,bool bold=false,bool alignRight=false)
    {
        using var f=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
        using var brush=new SolidBrush(c);
        using var format=new StringFormat(StringFormat.GenericTypographic)
        {
            Alignment=alignRight?StringAlignment.Far:StringAlignment.Near,
            FormatFlags=StringFormatFlags.NoWrap
        };
        g.DrawString(text,f,brush,new PointF(x,y),format);
    }
    internal static void Caption(Graphics g,string text,float size,Color color,float x,float centerY,
        StringAlignment align=StringAlignment.Center,bool bold=true,UiLanguage language=UiLanguage.Chinese)
    {
        using var font=TypeFit.Font(language,size,bold);
        using var brush=new SolidBrush(color);
        using var format=new StringFormat(StringFormat.GenericTypographic)
        {
            Alignment=align, LineAlignment=StringAlignment.Center, FormatFlags=StringFormatFlags.NoWrap
        };
        g.DrawString(text,font,brush,new PointF(x,centerY),format);
    }
    internal static GraphicsPath Round(float x,float y,float w,float h,float r)
    {
        var p=new GraphicsPath();
        float d=Math.Min(2*r,Math.Min(w,h));
        p.AddArc(x,y,d,d,180,90); p.AddArc(x+w-d,y,d,d,270,90);
        p.AddArc(x+w-d,y+h-d,d,d,0,90); p.AddArc(x,y+h-d,d,d,90,90);
        p.CloseFigure();
        return p;
    }
    internal static void Fill(Graphics g,Color color,float x,float y,float w,float h,float radius)
    {
        using var shape=Round(x,y,w,h,radius);
        using var brush=new SolidBrush(color);
        g.FillPath(brush,shape);
    }
    internal static void FocusRing(Graphics g,float w,float h,float radius,bool light=false)
    {
        using var outline=new Pen(light?Color.White:Dark,1.4f){DashPattern=[2,2],DashCap=DashCap.Round};
        using var ring=Round(4,4,w-8,h-8,radius);
        g.DrawPath(outline,ring);
    }
    internal static void ReplayIcon(Graphics g,float x,float y,float size,Color color)
    {
        var state=g.Save();
        g.TranslateTransform(x,y);
        g.ScaleTransform(size/20,size/20);
        using var pen=new Pen(color,2.65f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
        g.DrawArc(pen,-7.6f,-7.6f,15.2f,15.2f,201,310);
        g.DrawLines(pen,[new PointF(-8,-8),new PointF(-8,-2),new PointF(-2,-2)]);
        g.Restore(state);
    }
}

// Layout is in logical pixels. The parent sets one scale for both axes and
// supplies the actual bounds. Track endpoints are shared by drawing and input.
internal sealed class SettingsField : Control
{
    public const int Dot=5, Startup=6, Reset=7, Autorun=8, FrameRate=9, Span=358;
    const string Marker="显示点击小白点",MarkerHint="（拉长时在叶子端）";
    internal static readonly string[] Names=["Doro 大小","橘子大小","橘子不透明度","追赶速度","Doro 不透明度",Marker+MarkerHint,"开机自启动","恢复默认设置"];
    internal static readonly int[] Order=[0,4,1,2,Dot,3,Startup,Reset];
    readonly int index;
    string LabelKey=>Names[index==Autorun?Startup:index];
    readonly Action<int,int> change;
    bool hover,pressed;
    internal int Index=>index;
    internal bool Adjusting=>pressed&&index<Dot;
    int value;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal float UiScale {get;set;}=1;
    float W=>Width/UiScale;
    float H=>Height/UiScale;
    UiLanguage language;
    string Local(string key)=>TextCatalog.Fmt(language,key);
    internal void Apply(UiLanguage current)
    {
        language=current;
        Text=AccessibleName=index==Dot?DotTitle+(language==UiLanguage.Chinese?"":" ")+DotHint:Local(LabelKey);
        AccessibleDescription=Display;
        Invalidate();
    }
    internal float LabelSize=>index switch
    {
        Dot when SplitDotLabel=>TypeFit.Fit(language,DotTitle,20,true,W-62,H*.54f).Size,
        Dot or Startup or Autorun=>TypeFit.Fit(language,index==Dot?DotTitle:Text,Math.Clamp(H*.41f,16,21),true,W-63,H-4).Size,
        Reset=>TypeFit.Fit(language,Text,19,true,W-46,H-6).Size,
        _=>Math.Clamp(MathF.Round(H*.28f),16,21)
    };
    internal float HintSize=>SplitDotLabel?TypeFit.Fit(language,DotHint,17,false,W-62,H*.46f).Size:LabelSize-2;
    internal string DotTitle=>Local(Marker);
    internal string DotHint=>language==UiLanguage.Chinese?MarkerHint:Local("拉长时在叶子端");
    internal bool SplitDotLabel=>index==Dot&&(language!=UiLanguage.Chinese||W<360);
    internal float TrackMargin=>15;
    internal float TrackY=>Math.Min(H-15,MathF.Round(H*.73f));
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal int Value
    {
        get=>value;
        set
        {
            if(this.value==value) return;
            this.value=value;
            AccessibleDescription=Display;
            Invalidate();
        }
    }
    internal string Display=>index switch
    {
        0 or 1=>string.Format(CultureInfo.InvariantCulture,Local("{0} 像素"),value), 2 or 4=>value+"%",
        3=>string.Format(CultureInfo.InvariantCulture,Local("{0} 倍"),(value/100f).ToString("0.0#",CultureInfo.InvariantCulture)),
        Startup or Autorun or Dot=>Local(value!=0?"已开启":"已关闭"), _=>""
    };
    internal SettingsField(int index,Action<int,int> change)
    {
        this.index=index;
        this.change=change;
        Text=AccessibleName=LabelKey;
        AccessibleRole=index is Startup or Autorun or Dot?AccessibleRole.CheckButton:index==Reset?AccessibleRole.PushButton:AccessibleRole.Slider;
        AccessibleDescription=Display;
        Cursor=Cursors.Hand;
        BackColor=SettingsArt.Paper;
        TabStop=true;
        TabIndex=index==Reset?10:2+Array.IndexOf(Order,index);
        SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|
            ControlStyles.Selectable|ControlStyles.ResizeRedraw,true);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if(W<20||H<20)return;
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.ScaleTransform(UiScale,UiScale);
        if(index<Dot) DrawSlider(g);
        else if(index is Startup or Autorun or Dot) DrawSwitch(g);
        else DrawReset(g);
        if(Focused && ShowFocusCues)SettingsArt.FocusRing(g,W,H,9);
    }
    void DrawSlider(Graphics g)
    {
        float start=TrackMargin,end=W-TrackMargin,y=TrackY;
        float labelY=(y-10)*.5f;
        SettingsArt.Caption(g,Text,LabelSize,SettingsArt.Dark,4,labelY,StringAlignment.Near,language:language);
        SettingsArt.Caption(g,Display,LabelSize,SettingsArt.Accent,W-4,labelY,StringAlignment.Far,language:language);
        float x=start+(end-start)*(value-CursorPreferences.Low[index])/
            (CursorPreferences.High[index]-CursorPreferences.Low[index]);
        using var track=new Pen(Color.FromArgb(248,196,209),7){StartCap=LineCap.Round,EndCap=LineCap.Round};
        g.DrawLine(track,start,y,end,y);
        if(x>start)
        {
            using var filled=new Pen(SettingsArt.Berry,7){StartCap=LineCap.Round,EndCap=LineCap.Round};
            g.DrawLine(filled,start,y,x,y);
        }
        using var glow=new SolidBrush(Color.FromArgb(pressed||hover?65:21,SettingsArt.Berry));
        g.FillEllipse(glow,x-14,y-13,28,28);
        g.FillEllipse(Brushes.White,x-12,y-12,24,24);
        using var knob=new SolidBrush(pressed?SettingsArt.Accent:SettingsArt.Berry);
        g.FillEllipse(knob,x-11,y-11,22,22);
        g.FillEllipse(Brushes.White,x-7,y-7,14,14);
    }
    void DrawSwitch(Graphics g)
    {
        float y=H/2;
        if(index==Dot)
        {
            bool split=SplitDotLabel;
            SettingsArt.Caption(g,DotTitle,LabelSize,SettingsArt.Dark,4,split?H*.27f:y,StringAlignment.Near,language:language);
            SettingsArt.Caption(g,DotHint,HintSize,SettingsArt.Muted,split?4:4+DotTitle.Length*LabelSize,split?H*.77f:y,StringAlignment.Near,false,language:language);
        }
        else SettingsArt.Caption(g,Text,LabelSize,SettingsArt.Dark,4,y,StringAlignment.Near,language:language);
        bool on=value!=0;
        Color track=on?(hover?SettingsArt.Accent:SettingsArt.Berry):
            hover?Color.FromArgb(187,161,163):Color.FromArgb(213,193,193);
        SettingsArt.Fill(g,track,W-52,y-13,48,26,13);
        float x=W-(on?17:39);
        using var shadow=new SolidBrush(Color.FromArgb(28,SettingsArt.Dark));
        g.FillEllipse(shadow,x-11,y-10,22,22);
        g.FillEllipse(Brushes.White,x-10,y-10,20,20);
    }
    void DrawReset(Graphics g)
    {
        using var shape=SettingsArt.Round(1,1,W-2,H-2,14);
        using var fill=new SolidBrush(hover?Color.FromArgb(255,231,236):Color.FromArgb(255,246,244));
        using var rim=new Pen(hover?SettingsArt.Berry:Color.FromArgb(251,158,178));
        g.FillPath(fill,shape);
        g.DrawPath(rim,shape);
        float x=(W-TypeFit.Measure(language,Text,LabelSize,true).Width-28)/2;
        SettingsArt.ReplayIcon(g,x+10,H/2,19,SettingsArt.Berry);
        SettingsArt.Caption(g,Text,LabelSize,SettingsArt.Accent,x+28,H/2,StringAlignment.Near,language:language);
    }
    internal void FromPointer(int x)
    {
        float t=Math.Clamp((x/UiScale-TrackMargin)/(W-2*TrackMargin),0,1);
        int lo=CursorPreferences.Low[index],hi=CursorPreferences.High[index],step=CursorPreferences.Increment[index];
        change(index,lo+step*(int)MathF.Round(t*(hi-lo)/step));
    }
    protected override bool IsInputKey(Keys keyData) => (keyData & Keys.KeyCode) is
        Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End ||
        index>=Dot && keyData is Keys.Enter or Keys.Space || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if(index<Dot)
        {
            int step=CursorPreferences.Increment[index];
            int next=e.KeyCode switch
            {
                Keys.Left or Keys.Down=>value-step, Keys.Up or Keys.Right=>value+step,
                Keys.Home=>CursorPreferences.Low[index], Keys.End=>CursorPreferences.High[index],
                _=>value
            };
            if(next!=value)
            {
                change(index,Math.Clamp(next,CursorPreferences.Low[index],CursorPreferences.High[index]));
                e.SuppressKeyPress=true;
            }
        }
        else if(e.KeyCode is Keys.Space or Keys.Enter)
        {
            change(index,1-value);
            e.SuppressKeyPress=true;
        }
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left) return;
        Focus();
        if(index<Dot && MathF.Abs(e.Y/UiScale-TrackY)>16)return;
        pressed=true;
        Capture=true;
        if(index<Dot)FromPointer(e.X);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if(index<Dot && pressed && Capture && e.Button==MouseButtons.Left) FromPointer(e.X);
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if(e.Button!=MouseButtons.Left || !pressed) return;
        pressed=false;
        Capture=false;
        if(index<Dot)FromPointer(e.X);
        if(index>=Dot && ClientRectangle.Contains(e.Location)) change(index,1-value);
        Invalidate();
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if(!Capture&&pressed) { pressed=false;Invalidate(); }
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover=true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover=false; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e)
    {
        if(pressed) { pressed=false; Capture=false; }
        base.OnLostFocus(e);
        Invalidate();
    }
}
