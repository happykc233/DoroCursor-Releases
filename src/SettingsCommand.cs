using System.ComponentModel;
using System.Drawing.Drawing2D;
namespace DoroCursor;

// Real focusable controls keep the page usable with Tab, arrows and Enter.
internal sealed class SettingsCommand : Control
{
    readonly Action activate;
    bool over,selected,down;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool Selected
    {
        get=>selected;
        set
        {
            if(selected==value)return;
            selected=value;
            if(IsHandleCreated)AccessibilityNotifyClients(AccessibleEvents.StateChange,-1);
            Invalidate();
        }
    }
    bool Tab=>TabIndex<2;
    bool Group=>TabIndex is 2 or 3 or 4;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal int ActionIndex { get;set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal float UiScale {get;set;}=1;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool Playing {get;set;}
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal UiLanguage Language {get;set;}
    float W=>Width/UiScale;
    float H=>Height/UiScale;
    bool Player=>TabIndex>=30;
    internal static int CardFontSize(string name)=>CardFontSize(name,114,60);
    internal static int CardFontSize(string name,float width,float height)
    {
        int size=Math.Clamp((int)MathF.Round(height*.185f),14,20);
        // The only long caption combines Chinese characters and narrow Latin letters.
        if(name.Length>6)size=Math.Min(size,(int)((width-10)/7.85f));
        return Math.Max(12,size);
    }
    internal float CardSize(string name)=>Language==UiLanguage.Chinese?CardFontSize(name,W,H):TypeFit.Fit(Language,name,Math.Clamp(H*.185f,14,20),true,W-12,H-ThumbnailBottom-2).Size;
    internal float LabelSize
    {
        get
        {
            if(!Tab&&!Group&&!Player)return CardSize(Text);
            float size=Math.Clamp(MathF.Round(H*(Player?.4f:.44f)),16,Tab?19:20);
            return TypeFit.Fit(Language,Text,size,true,W-size*1.72f-18,H-6).Size;
        }
    }
    float IconSpace=>LabelSize*1.72f;
    internal float LabelWidth=>Tab||Group||Player?W-IconSpace-16:W-10;
    protected override AccessibleObject CreateAccessibilityInstance()=>new CommandAccessibility(this);
    sealed class CommandAccessibility(SettingsCommand button) : ControlAccessibleObject(button)
    {
        public override string DefaultAction=>button.Player?button.Text:TextCatalog.Fmt(button.Language,"选择");
        public override AccessibleStates State=>base.State|(!button.Selected?AccessibleStates.None:
            button.Tab?AccessibleStates.Selected:AccessibleStates.Checked);
        public override void DoDefaultAction()=>button.OnClick(EventArgs.Empty);
    }
    internal SettingsCommand(string text,int order,Action activate)
    {
        this.activate=activate;
        TabIndex=order;
        Text=AccessibleName=text;
        AccessibleRole=Tab?AccessibleRole.PageTab:Player?AccessibleRole.PushButton:AccessibleRole.RadioButton;
        Cursor=Cursors.Hand;
        TabStop=true;
        SetStyle(ControlStyles.StandardClick|ControlStyles.StandardDoubleClick,false);
        SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|
            ControlStyles.Selectable|ControlStyles.ResizeRedraw,true);
        BackColor=Tab?SettingsArt.Title:Player?SettingsArt.StageBase:SettingsArt.Paper;
    }
    protected override bool IsInputKey(Keys keys)=>keys is Keys.Enter or Keys.Space||base.IsInputKey(keys);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if(e.KeyCode is Keys.Enter or Keys.Space)
        {
            e.SuppressKeyPress=true;
            OnClick(EventArgs.Empty);
        }
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if(e.Button==MouseButtons.Left) {Focus();down=true;Invalidate();}
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if(e.Button!=MouseButtons.Left)return;
        bool fire=down&&ClientRectangle.Contains(e.Location);
        down=false;
        Invalidate();
        if(fire)OnClick(EventArgs.Empty);
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if(!Capture&&down){down=false;Invalidate();}
    }
    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        activate();
    }
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);over=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);over=false;Invalidate();}
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
    protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}

    protected override void OnPaint(PaintEventArgs e)
    {
        if(W<20||H<20)return;
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.ScaleTransform(UiScale,UiScale);
        bool solid=(Tab&&Selected)||TabIndex==30;
        if(Tab||Player||Group) DrawCommand(g,solid);
        else DrawCard(g);
        if(Focused&&ShowFocusCues)SettingsArt.FocusRing(g,W,H,Tab?H/2:10,solid);
    }

    void DrawCommand(Graphics g,bool solid)
    {
        float size=LabelSize, y=H/2-(Group?2:0);
        float content=IconSpace+TypeFit.Measure(Language,Text,size,true).Width;
        float start=(W-content)/2;
        if(Group)
        {
            if(Selected)SettingsArt.Fill(g,SettingsArt.Berry,start-9,H-4,content+18,4,2);
        }
        else
        {
            // Extend each half-pill through the inner edge of its own client.
            // Both buttons meet without sending background paints to the preview.
            if(Tab)SettingsArt.Fill(g,SettingsArt.TabBase,TabIndex==0?0:-H,1,W+H,H-2,H/2);
            float radius=Tab?H/2:15;
            using var box=SettingsArt.Round(1,1,W-2,H-2,radius);
            if(solid)
            {
                using var fill=new LinearGradientBrush(new RectangleF(0,0,W,H),
                    down?SettingsArt.Accent:over?Color.FromArgb(255,84,128):Color.FromArgb(248,65,118),
                    down?Color.FromArgb(197,16,68):over?SettingsArt.Berry:Color.FromArgb(225,16,76),90f);
                g.FillPath(fill,box);
                g.DrawPath(Pens.White,box);
            }
            else if(Player||over||down)
            {
                using var fill=new SolidBrush(down?Color.FromArgb(255,218,226):over?Color.FromArgb(255,237,241):Color.White);
                g.FillPath(fill,box);
                if(Player)
                {
                    using var rim=new Pen(SettingsArt.Border);
                    g.DrawPath(rim,box);
                }
            }
        }
        Color ink=solid?Color.White:Selected||over||down?SettingsArt.Accent:SettingsArt.Dark;
        if(TabIndex==31)SettingsArt.ReplayIcon(g,start+size*.6f,y,size*1.12f,SettingsArt.Berry);
        else DrawIcon(g,start+size*.6f,y,size,ink);
        SettingsArt.Caption(g,Text,size,ink,start+IconSpace,y,StringAlignment.Near,language:Language);
    }

    void DrawIcon(Graphics g,float x,float y,float size,Color color)
    {
        var state=g.Save();
        g.TranslateTransform(x,y);
        g.ScaleTransform(size/18,size/18);
        using var pen=new Pen(color,2){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
        using var brush=new SolidBrush(color);
        switch(TabIndex)
        {
            case 0:
                for(int line=-1;line<=1;line+=2)
                {
                    float knob=line*4,level=line*5;
                    g.DrawLine(pen,-9,level,knob-3,level);
                    g.DrawLine(pen,knob+3,level,9,level);
                    g.DrawEllipse(pen,knob-3,level-3,6,6);
                }
                break;
            case 2:
                g.DrawEllipse(pen,-5.5f,-5.5f,11,11);
                for(int i=0;i<8;i++)
                {
                    var (dy,dx)=MathF.SinCos(MathF.Tau*i/8);
                    g.DrawLine(pen,dx*9,dy*9,dx*11,dy*11);
                }
                break;
            case 3:
                g.DrawBezier(pen,-1,-10,-18,-6,-5,18,9,4);
                g.DrawBezier(pen,9,4,2,6,-4,-3,-1,-10);
                g.DrawLine(pen,7,-9,7,-3);
                g.DrawLine(pen,4,-6,10,-6);
                break;
            case 4:
                g.DrawLines(pen,[new PointF(-5,5),new PointF(-9,-1),new PointF(-8,-3),new PointF(-4,0),new PointF(-4,-8)]);
                g.DrawArc(pen,-4,-10,4,4,180,180);
                g.DrawLines(pen,[new PointF(0,-8),new PointF(0,-2),new PointF(2,-3),new PointF(8,-1),new PointF(8,4),new PointF(5,9),new PointF(-2,9),new PointF(-5,5)]);
                break;
            case 30 when Playing:
                SettingsArt.Fill(g,color,-6,-7,4,14,2);
                SettingsArt.Fill(g,color,2,-7,4,14,2);
                break;
            default:
                if(Tab)g.DrawEllipse(pen,-9,-9,18,18);
                float k=Tab?1:1.35f;
                g.FillPolygon(brush,[new PointF(-3*k,-5*k),new PointF(5*k,0),new PointF(-3*k,5*k)]);
                break;
        }
        g.Restore(state);
    }

    float Lift=>over&&!down?2:0;
    // Reserve a fixed caption band per card size. Selection and language
    // never change the image scale. Only hover lifts the whole face by 2 px.
    internal float ThumbnailBottom=>H-Math.Clamp(H*.25f,24,34);
    internal RectangleF ThumbnailBounds=>new(7,6-Lift,Math.Max(1,W-14),Math.Max(1,ThumbnailBottom-6));

    void DrawCard(Graphics g)
    {
        float w=W,h=H,dy=Lift;
        bool hot=over||down;
        using var box=SettingsArt.Round(1.5f,3.5f-dy,w-3,h-5,14);
        using var fill=new SolidBrush(Selected?Color.FromArgb(255,222,231):hot?Color.FromArgb(255,239,243):Color.FromArgb(255,253,251));
        using var rim=new Pen(Selected?SettingsArt.Berry:hot?Color.FromArgb(245,118,149):SettingsArt.Border,Selected?2:1);
        if(dy>0)SettingsArt.Fill(g,Color.FromArgb(56,SettingsArt.Accent),2,5,w-4,h-5,14);
        g.FillPath(fill,box);
        g.DrawPath(rim,box);
        (Parent as SettingsWindow)?.Gallery.Draw(g,ActionIndex,ThumbnailBounds);
        SettingsArt.Caption(g,Text,LabelSize,SettingsArt.Dark,w/2,(ThumbnailBottom+h-3)*.5f-dy,language:Language);
        if(Selected)
        {
            float r=Math.Clamp(h*.115f,8,13);
            float x=w-r-8,y=9+r-dy;
            using var mark=new SolidBrush(SettingsArt.Accent);
            g.FillEllipse(mark,x-r,y-r,2*r,2*r);
            g.DrawEllipse(Pens.White,x-r,y-r,2*r,2*r);
            using var tick=new Pen(Color.White,r*.23f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
            g.DrawLines(tick,[new PointF(x-r*.4f,y),new PointF(x-r*.09f,y+r*.3f),new PointF(x+r*.47f,y-r*.3f)]);
        }
    }
}
