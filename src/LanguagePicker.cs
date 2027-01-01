using System.Drawing.Drawing2D;
namespace DoroCursor;

internal sealed class LanguagePicker(Action<UiLanguage> choose) : SettingsPicker
{
    protected override int Count=>TextCatalog.Names.Length;
    protected override int Selected=>(int)Current;
    protected override string ItemText(int index)=>TextCatalog.Names[index];
    protected override UiLanguage ItemLanguage(int index)=>(UiLanguage)index;
    protected override void Choose(int index)=>choose((UiLanguage)index);
    internal void Apply(UiLanguage language)=>ApplySelection(language,"语言");
}

internal sealed class FrameRatePicker(Action<int> choose) : SettingsPicker
{
    internal int Hertz {get;private set;}
    int value;
    protected override int Count=>FrameRates.Options.Length;
    protected override int Selected=>Math.Max(0,Array.IndexOf(FrameRates.Options,value));
    protected override string ItemText(int index)=>index==0
        ? string.Format(Local("自动跟随显示器 · {0} Hz"),Hertz) : FrameRates.Options[index]+" FPS";
    internal override string Caption(int index)=>index==0&&Width<P(230)
        ? string.Format(Local("自动 · {0} Hz"),Hertz) : ItemText(index);
    protected override void Choose(int index)=>choose(FrameRates.Options[index]);
    internal void Apply(UiLanguage language,int rate,int hz)
    {
        value=rate;
        Hertz=hz;
        ApplySelection(language,"帧率");
    }
}

// The list is a child of the settings window, so it stays within the pane,
// follows a moving window and never creates another top-level HWND.
internal abstract class SettingsPicker : Control
{
    protected abstract int Count {get;}
    protected abstract int Selected {get;}
    protected abstract string ItemText(int index);
    protected abstract void Choose(int index);
    protected virtual UiLanguage ItemLanguage(int index)=>Current;
    internal virtual string Caption(int index)=>ItemText(index);
    internal event Action? Opening;
    internal UiLanguage Current {get;private set;}
    internal bool Expanded {get;private set;}
    internal int Highlight {get;private set;}
    int pressed=-1,hover=-1;
    Rectangle slot;
    float scale=1;
    protected int P(float v)=>(int)MathF.Round(v*scale);
    Rectangle button,list;
    int RowHeight=>Math.Clamp((int)(slot.Height*.56f),P(25),P(35));
    internal Rectangle Row(int index)=>new(list.Left+P(5),list.Top+P(5)+index*RowHeight,
        list.Width-P(10),RowHeight);
    protected SettingsPicker()
    {
        TabIndex=9;
        TabStop=true;
        Cursor=Cursors.Hand;
        BackColor=SettingsArt.Paper;
        AccessibleRole=AccessibleRole.ComboBox;
        SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|
            ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.Selectable,true);
    }
    protected string Local(string key)=>TextCatalog.Fmt(Current,key);
    protected void ApplySelection(UiLanguage language,string title)
    {
        Current=language;
        Text=ItemText(Selected);
        AccessibleName=Local(title);
        AccessibleDescription=Text;
        Invalidate();
    }
    internal void Arrange(Rectangle target,float uiScale)
    {
        slot=target;
        scale=uiScale;
        var whole=target;
        if(Expanded)
        {
            int height=Count*RowHeight+P(10);
            bool above=(Parent?.ClientSize.Height??0)-target.Bottom<height+P(10);
            list=new(target.X,above?target.Top-height:target.Bottom,target.Width,height);
            whole=Rectangle.Union(target,list);
            list.Offset(-whole.X,-whole.Y);
        }
        button=target;
        button.Offset(-whole.X,-whole.Y);
        Bounds=whole;
        Invalidate();
    }
    void Open()
    {
        if(Expanded)return;
        Opening?.Invoke();
        Expanded=true;
        Highlight=Selected;
        BringToFront();
        Arrange(slot,scale);
        if(IsHandleCreated)AccessibilityNotifyClients(AccessibleEvents.StateChange,-1);
    }
    internal void Close()
    {
        if(!Expanded)return;
        Expanded=false;
        hover=pressed=-1;
        Arrange(slot,scale);
        if(IsHandleCreated)AccessibilityNotifyClients(AccessibleEvents.StateChange,-1);
    }
    void Activate(int i)
    {
        if(i==Count)
        {
            if(Expanded)Close();else Open();
            return;
        }
        if(i>=0&&i<Count)
        {
            Close();
            Choose(i);
        }
    }
    internal bool Command(Keys key)
    {
        if(!Expanded)
        {
            if(key is not (Keys.Enter or Keys.Space or Keys.Down or Keys.Up or (Keys.Alt|Keys.Down)))return false;
            Open();
            return true;
        }
        switch(key)
        {
            case Keys.Enter:case Keys.Space: Activate(Highlight);return true;
            case Keys.Escape:case Keys.Alt|Keys.Up: Close();return true;
            case Keys.Up:case Keys.Left:Highlight=(Highlight+Count-1)%Count;break;
            case Keys.Down:case Keys.Right:Highlight=(Highlight+1)%Count;break;
            case Keys.Home:Highlight=0;break;
            case Keys.End:Highlight=Count-1;break;
            default:Close();return false;
        }
        hover=-1;
        Invalidate();
        if(IsHandleCreated)AccessibilityNotifyClients(AccessibleEvents.Focus,Highlight);
        return true;
    }
    protected override void OnLostFocus(EventArgs e)
    {
        Close();
        base.OnLostFocus(e);
        Invalidate();
    }
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
    int Hit(Point location)
    {
        if(button.Contains(location))return Count;
        if(Expanded)
            for(int i=0;i<Count;i++)if(Row(i).Contains(location))return i;
        return -1;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int row=Hit(e.Location);
        if(row==hover)return;
        hover=row;
        Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=-1;Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left)return;
        Focus();
        pressed=Hit(e.Location);
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if(e.Button!=MouseButtons.Left)return;
        int was=pressed;
        pressed=-1;
        if(was>=0&&was==Hit(e.Location))Activate(was);
    }
    protected override AccessibleObject CreateAccessibilityInstance()=>new PickerObject(this);
    sealed class PickerObject(SettingsPicker picker) : ControlAccessibleObject(picker)
    {
        public override AccessibleStates State=>base.State|(picker.Expanded?AccessibleStates.Expanded:AccessibleStates.Collapsed);
        public override string? Value {get=>picker.Text;set{}}
        public override string DefaultAction=>picker.Local("选择");
        public override void DoDefaultAction()=>picker.Activate(picker.Count);
        public override int GetChildCount()=>picker.Expanded?picker.Count:0;
        public override AccessibleObject? GetChild(int index)=>
            picker.Expanded&&index>=0&&index<picker.Count?new Option(picker,index):null;
    }
    sealed class Option(SettingsPicker picker,int index) : AccessibleObject
    {
        public override string? Name {get=>picker.ItemText(index);set{}}
        public override AccessibleRole Role=>AccessibleRole.ListItem;
        public override AccessibleObject Parent=>picker.AccessibilityObject;
        public override Rectangle Bounds=>picker.RectangleToScreen(picker.Row(index));
        public override string DefaultAction=>picker.Local("选择");
        public override void DoDefaultAction()=>picker.Activate(index);
        public override AccessibleStates State=>AccessibleStates.Selectable|AccessibleStates.Focusable|
            (index==picker.Selected?AccessibleStates.Selected:0)|
            (index==picker.Highlight?AccessibleStates.Focused:0);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if(slot.Width<30||slot.Height<10)return;
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var rim=new Pen(hover==Count?SettingsArt.Berry:Color.FromArgb(231,142,169),Math.Max(1,scale));
        using var ink=new Pen(SettingsArt.Dark,2*scale)
            {StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
        int b=Math.Min(P(42),button.Height-P(3)),y=button.Top+button.Height/2;
        using var outline=SettingsArt.Round(1,y-b/2,Width-3,b,b*.47f);
        g.FillPath(Brushes.White,outline);
        g.DrawPath(rim,outline);
        float textSize=Math.Min(18*scale,button.Height*.43f);
        bool globe=this is LanguagePicker;
        if(globe)
        {
            float x=P(25),r=P(9);
            g.DrawEllipse(ink,x-r,y-r,2*r,2*r);
            g.DrawEllipse(ink,x-.43f*r,y-r,.86f*r,2*r);
            g.DrawLine(ink,x-r,y,x+r,y);
        }
        float t=Expanded?1:-1;
        g.DrawLines(ink,[new PointF(Width-P(28),y+P(2)*t),new PointF(Width-P(22),y-P(3)*t),new PointF(Width-P(16),y+P(2)*t)]);
        var label=new Rectangle(P(globe?40:12),button.Top,Width-P(globe?76:48),button.Height);
        string text=Caption(Selected);
        TypeFit.Fit(Current,text,textSize,true,label.Width,label.Height).Draw(g,Current,text,true,SettingsArt.Dark,label);
        if(Focused&&ShowFocusCues)
        {
            using var dash=new Pen(SettingsArt.Dark,1.25f*scale){DashStyle=DashStyle.Dot};
            using var ring=SettingsArt.Round(P(5),y-b/2+P(4),Width-P(10),b-P(8),b/2);
            g.DrawPath(dash,ring);
        }
        if(!Expanded)return;
        using var menu=SettingsArt.Round(list.X+1,list.Y+1,list.Width-3,list.Height-3,P(12));
        g.FillPath(Brushes.White,menu);
        g.DrawPath(rim,menu);
        using var check=new Pen(SettingsArt.Berry,2.5f*scale)
            {StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
        for(int i=0;i<Count;i++)
        {
            var row=Row(i);
            string name=Caption(i);
            bool chosen=i==Selected;
            using var bg=SettingsArt.Round(row.X,row.Y,row.Width,row.Height,P(8));
            if(chosen||i==hover)SettingsArt.Fill(g,chosen?Color.FromArgb(255,225,235):SettingsArt.Title,
                row.X,row.Y,row.Width,row.Height,P(8));
            var box=Rectangle.FromLTRB(row.Left+P(14),row.Top,row.Right-P(35),row.Bottom);
            var language=ItemLanguage(i);
            TypeFit.Fit(language,name,textSize,true,box.Width,box.Height).Draw(g,language,name,true,SettingsArt.Dark,box,StringAlignment.Near);
            if(chosen)
            {
                int cx=row.Right-P(20),cy=row.Top+row.Height/2;
                g.DrawLines(check,[new PointF(cx-P(7),cy),new PointF(cx-P(2),cy+P(5)),new PointF(cx+P(7),cy-P(5))]);
            }
            if(Highlight==i&&ShowFocusCues)
            {
                using var focus=new Pen(SettingsArt.Dark,1.15f*scale){DashStyle=DashStyle.Dot};
                g.DrawPath(focus,bg);
            }
        }
    }
}
