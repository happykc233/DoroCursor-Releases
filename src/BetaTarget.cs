using System.Drawing.Drawing2D;

namespace DoroCursor;

// A normal, non-topmost target for the desktop build. The controls request
// standard Windows cursors. Only the desktop session draws the pet and hand.
internal sealed class BetaTarget : Form
{
    internal Control ArrowArea { get; }=new Zone("箭头区",Cursors.Arrow);
    internal Control HandArea { get; }=new Zone("手形区",Cursors.Hand);
    internal TextBox TextArea { get; }=new(){
        AccessibleName="文字区", Cursor=Cursors.IBeam, Multiline=true,
        BorderStyle=BorderStyle.None, BackColor=Color.White, ForeColor=Color.FromArgb(74,62,85),
        Text="试试选中这行字。移到文字上，Doro 和自定义指针会暂时隐藏。"
    };
    internal readonly Button Toggle=new(){
        FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(255,236,237),
        ForeColor=Color.FromArgb(129,40,68),Cursor=Cursors.Arrow,TabStop=true
    };
    internal event Action? ToggleRequested;
    bool paused;
    internal void SetPaused(bool value)
    {
        paused=value;
        Toggle.Text=Toggle.AccessibleName=value?"启用桌面光标":"暂停并恢复系统指针  (Esc)";
        Invalidate();
    }
    internal int LeftPresses {get;private set;}
    internal int RightPresses {get;private set;}
    internal int WheelDelta {get;private set;}

    sealed class Zone:Control
    {
        internal Zone(string title,Cursor cursor)
        {
            AccessibleName=title;
            AccessibleRole=AccessibleRole.Pane;
            Cursor=cursor;
            TabStop=false;
            DoubleBuffered=true;
            ResizeRedraw=true;
        }
    }

    static readonly Color Ink=Color.FromArgb(68,48,60),Dim=Color.FromArgb(110,91,103);
    float scale;
    int P(float units)=>(int)MathF.Round(units*scale);
    Font? editorFont;
    Rectangle field;
    bool ready;
    string feedback="试试左键、右键和滚轮";

    internal BetaTarget()
    {
        Text="Doro 与欧润吉  ·  小手光标测试";
        AccessibleName=Text;
        StartPosition=FormStartPosition.CenterScreen;
        AutoScaleMode=AutoScaleMode.None;
        DoubleBuffered=ResizeRedraw=KeyPreview=true;
        BackColor=Color.FromArgb(255,251,249);
        Cursor=Cursors.Arrow;
        foreach(var zone in new[]{ArrowArea,HandArea})
        {
            zone.Paint+=(_,e)=>DrawZone(e.Graphics,zone);
            zone.MouseDown+=(_,e)=>{
                if(e.Button==MouseButtons.Left)LeftPresses++;
                else if(e.Button==MouseButtons.Right)RightPresses++;
                else return;
                feedback=zone.AccessibleName+(e.Button==MouseButtons.Left?"  ·  左键按下":"  ·  右键按下");
                Invalidate();
            };
            zone.MouseWheel+=(_,e)=>{
                WheelDelta+=e.Delta;
                feedback=zone.AccessibleName+(e.Delta>0?"  ·  向上滚动":"  ·  向下滚动");
                Invalidate();
            };
        }
        Toggle.FlatAppearance.BorderColor=Color.FromArgb(224,177,187);
        Toggle.Click+=(_,_)=>ToggleRequested?.Invoke();
        Controls.AddRange([ArrowArea,HandArea,TextArea,Toggle]);
        SetPaused(false);
        ActiveControl=HandArea;
        var work=SystemInformation.WorkingArea.Size;
        MinimumSize=new(Math.Min(610,work.Width),Math.Min(430,work.Height));
        ClientSize=InitialClient(work,DeviceDpi);
        ready=true;
        Arrange();
    }

    internal static Size InitialClient(Size work,int dpi)
    {
        float factor=dpi/96f;
        float fit=Math.Min((work.Width-36*factor)/920f,(work.Height-66*factor)/620f);
        float size=Math.Min(factor,fit);
        return new(Math.Max(480,(int)(920*size)),Math.Max(320,(int)(620*size)));
    }

    internal void Open()
    {
        if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
        if(!Visible)Show();
        Activate();
        BringToFront();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}
        base.OnFormClosing(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if(e.KeyCode==Keys.Escape)
        {
            // Key repeat must never re-enable a paused cursor.
            if(!paused)ToggleRequested?.Invoke();
            e.SuppressKeyPress=true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if(ready && WindowState!=FormWindowState.Minimized)Arrange();
    }

    void Arrange()
    {
        int w=ClientSize.Width,h=ClientSize.Height;
        if(w<300||h<240)return;
        scale=Math.Min(w/920f,h/620f);
        int gap=P(28),top=P(106),bottom=h-P(159),split=gap+(w-2*gap)/3;
        ArrowArea.Bounds=Rectangle.FromLTRB(gap,top,split,bottom);
        HandArea.Bounds=Rectangle.FromLTRB(split,top,w-gap,bottom);
        field=Rectangle.FromLTRB(P(116),h-P(85),w-gap,h-P(26));
        Toggle.Bounds=new(w-gap-P(248),P(14),P(248),P(42));
        int size=Math.Max(10,P(16));
        if(editorFont?.Size!=size){
            var previous=editorFont;
            TextArea.Font=editorFont=new Font("Microsoft YaHei UI",size,GraphicsUnit.Pixel);
            Toggle.Font=editorFont;
            previous?.Dispose();
        }
        int pad=(field.Height-TextArea.Font.Height)/2;
        TextArea.Bounds=Rectangle.Inflate(field,-P(15),-Math.Max(0,pad-1));
        ArrowArea.Invalidate();
        HandArea.Invalidate();
    }

    void Label(Graphics g,Rectangle box,string text,int size,Color color,bool bold=false,bool right=false)
    {
        using var font=new Font("Microsoft YaHei UI",Math.Max(9,P(size)),bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
        TextRenderer.DrawText(g,text,font,box,color,TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|
            TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|(right?TextFormatFlags.Right:TextFormatFlags.Left));
    }

    void DrawZone(Graphics g,Control zone)
    {
        bool hand=zone==HandArea;
        int w=zone.Width,h=zone.Height;
        if(w==0||h==0)return;
        var color=hand?Color.FromArgb(160,47,91):Color.FromArgb(150,77,23);
        var tint=hand?Color.FromArgb(255,222,234):Color.FromArgb(255,234,199);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using var wash=new LinearGradientBrush(zone.ClientRectangle,tint,Color.FromArgb(255,247,242),85f);
        g.FillRectangle(wash,zone.ClientRectangle);
        Label(g,new(P(23),P(16),w-P(40),P(33)),zone.AccessibleName!,21,color,true);
        Label(g,new(P(23),P(51),w-P(40),P(27)),hand?"停一停，等 Doro 抱住手腕":"移动橘子，按住左键拖动",15,color);
        int x=w/2,y=h/2,r=P(45);
        using var edge=new Pen(Color.FromArgb(155,color),Math.Max(1,P(1.5f))){DashPattern=[3,4]};
        using var glow=new SolidBrush(Color.FromArgb(110,Color.White));
        using var dot=new SolidBrush(Color.FromArgb(155,color));
        g.FillEllipse(glow,x-r,y-r,2*r,2*r);
        g.DrawEllipse(edge,x-r,y-r,2*r,2*r);
        r=P(4);
        g.FillEllipse(dot,x-r,y-r,2*r,2*r);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if(!ready||field.IsEmpty)return;
        var g=e.Graphics;
        int w=ClientSize.Width,h=ClientSize.Height,x=P(28);
        Label(g,new(x,P(15),w-x*2,P(43)),"小手光标测试",26,Ink,true);
        Label(g,new(x,P(60),w-x*2,P(28)),paused
            ?"已暂停，系统指针已恢复。点击右上角按钮可继续测试。"
            :"停在粉色圆圈里，等 Doro 抱住手腕。快速甩到左边停住，看看她发现橘子时的感叹号！",16,Dim);
        int y=h-P(149);
        Label(g,new(x,y,P(151),P(48)),$"左键   {LeftPresses} 次",16,Ink,true);
        Label(g,new(P(186),y,P(151),P(48)),$"右键   {RightPresses} 次",16,Ink,true);
        Label(g,new(P(344),y,P(206),P(48)),$"滚轮   {WheelDelta/120f:+0.##;-0.##;0} 格",16,Ink,true);
        Label(g,new(w-x-P(300),y,P(300),P(48)),feedback,15,Dim,right:true);
        Label(g,new(x,field.Top,P(80),field.Height),"文字区",17,Ink,true);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using var border=new Pen(Color.FromArgb(218,204,214),Math.Max(1,P(1)));
        using var path=new GraphicsPath();
        path.AddRoundedRectangle(field,new Size(P(12),P(12)));
        g.FillPath(Brushes.White,path);
        g.DrawPath(border,path);
    }

    protected override void Dispose(bool disposing)
    {
        if(disposing){ready=false;editorFont?.Dispose();editorFont=null;}
        base.Dispose(disposing);
    }
}
