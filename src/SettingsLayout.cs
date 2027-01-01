namespace DoroCursor;

internal sealed partial class SettingsWindow
{
    // All exported rectangles and input hit tests use physical client pixels.
    // Scale fonts and glyphs uniformly. Gutters, rows and columns reflow.
    internal Rectangle LeftPane { get; private set; }
    internal Rectangle RightPane { get; private set; }
    internal Rectangle LanguageSlot { get; private set; }
    internal float UiScale { get; private set; }=1;
    internal int ActionColumns { get; private set; }
    Rectangle content,actionTitle,actionHow,actionDetail;
    int triggerTop;
    int P(float units)=>(int)MathF.Round(units*UiScale);

    partial void CameraLayout();
    void Reflow()
    {
        if(WindowState==FormWindowState.Minimized||ClientSize is {Width:<1} or {Height:<1})return;
        int width=ClientSize.Width,height=ClientSize.Height;
        // Preserve monitor DPI where possible. Collapse whitespace first, then
        // fit a compact layout to work areas below the logical minimum.
        float large=Math.Min(width/1480f,height/820f);
        UiScale=Math.Min(Math.Max(windowDpi/96f,large),Math.Min(width/768f,height/550f));
        float w=width/UiScale,h=height/UiScale;
        int header=P(Math.Clamp(h*.088f,54,66));
        float share=Math.Clamp(.4f-(w-1040)/8000f,.35f,.4f);
        LeftPane=new(0,header,(int)Math.Round(width*share),height-header);
        RightPane=Rectangle.FromLTRB(LeftPane.Right,header,width,height);
        int gutter=Math.Max(P(Math.Clamp((w-600)*.075f,18,40)),(RightPane.Width-P(1024))/2);
        int inset=Math.Max(P(Math.Clamp((h-430)*.065f,11,27)),(RightPane.Height-P(790))/2);
        content=Rectangle.Inflate(RightPane,-gutter,-inset);

        SuspendLayout();
        try
        {
            int tabWidth=P(Math.Clamp(w*.136f,109,150)),tabHeight=header-P(16);
            int button=P(Math.Clamp(w*.051f,46,56));
            for(int i=0;i<2;i++)
                tabs[i].SetBounds(width/2+tabWidth*(i-1),P(8),tabWidth,tabHeight);
            for(int i=0;i<3;i++)
                captionButtons[i].SetBounds(width-P(9)-button*(3-i),P(7),button,header-P(14));
            string zoom=WindowState==FormWindowState.Maximized?"还原":"最大化";
            captionButtons[1].Text=captionButtons[1].AccessibleName=Local(zoom);
            foreach(var field in fields)field.UiScale=UiScale;
            foreach(var command in Controls.OfType<SettingsCommand>())command.UiScale=UiScale;
            LayoutGeneral();
            LayoutActions();
            CameraLayout();
        }
        finally {ResumeLayout();}
        Invalidate(true);
    }

    void LayoutGeneral()
    {
        int x=content.Left,w=content.Width;
        float extra=RatePicker==null?0:.9f;
        int Row(float t)=>content.Top+(int)MathF.Round(content.Height*t/(8.5f+extra));
        void Place(int index,float t,float units,int width)=>
            fields[index].SetBounds(x,Row(t),width,Row(t+units)-Row(t));
        Place(0,0,1,w);
        Place(4,1.05f,1,w);
        Place(1,2.28f,1,w);
        Place(2,3.33f,1,w);
        Place(SettingsField.Dot,4.36f,.77f,w);
        Place(3,5.40f,1,w);
        int languageWidth;
        int bottom=Row(7.28f),top=Row(6.48f);
        if(RatePicker!=null)
        {
            int gap=P(28),half=(w-gap)/2;
            Place(SettingsField.Startup,6.48f,.80f,half);
            fields[SettingsField.Autorun].SetBounds(x+half+gap,top,w-half-gap,bottom-top);
            top=Row(6.48f+extra);
            bottom=Row(7.28f+extra);
            languageWidth=Math.Clamp(w/3,P(144),P(200));
            int left=x+P(Language switch {UiLanguage.English=>110,UiLanguage.Japanese=>137,_=>62});
            RatePicker.Arrange(new(left,top,content.Right-languageWidth-P(20)-left,bottom-top),UiScale);
            UpdateRate();
        }
        else
        {
            Place(SettingsField.Startup,6.48f,.80f,Math.Min(w-P(178),P(Language==UiLanguage.Chinese?205:282)));
            languageWidth=Math.Min(w-fields[SettingsField.Startup].Width-P(26),P(200));
        }
        LanguageSlot=new(content.Right-languageWidth,top,languageWidth,bottom-top);
        Picker.Arrange(LanguageSlot,UiScale);
        int resetWidth=Math.Clamp((int)(w*.38f),P(160),P(214));
        int resetHeight=Math.Clamp(Row(8.36f+extra)-Row(7.60f+extra),P(42),P(54));
        fields[SettingsField.Reset].SetBounds(content.Right-resetWidth,Row(8+extra)-resetHeight/2,resetWidth,resetHeight);
    }

    void LayoutActions()
    {
        int x=content.Left,y=content.Top,w=content.Width,h=content.Height;
        ActionColumns=w>=P(636)?4:3;
        int groupWidth=Math.Min(P(220),w/groups.Length);
        int groupHeight=Math.Clamp(h/12,P(40),P(56));
        for(int i=0;i<groups.Length;i++)
            groups[i].SetBounds(x+groupWidth*i,y,groupWidth,groupHeight);
        int gap=Math.Clamp(w/56,P(7),P(13));
        int gridTop=y+groupHeight+gap+P(5);
        triggerTop=content.Bottom-Math.Clamp(h/7,P(94),P(106));
        int rows=cards.Length/ActionColumns,gridHeight=triggerTop-gridTop-gap;
        for(int i=0;i<cards.Length;i++)
        {
            int col=i%ActionColumns,row=i/ActionColumns;
            int l=x+(w+gap)*col/ActionColumns,t=gridTop+(gridHeight+gap)*row/rows;
            int r=x+(w+gap)*(col+1)/ActionColumns-gap,b=gridTop+(gridHeight+gap)*(row+1)/rows-gap;
            cards[i].SetBounds(l,t,r-l,b-t);
        }

        int controlWidth=Math.Min(LeftPane.Width*41/100,P(202));
        int controlHeight=Math.Clamp(LeftPane.Height/12,P(42),P(58));
        int buttonsY=LeftPane.Bottom-controlHeight-Math.Clamp(LeftPane.Height/25,P(18),P(31));
        play.SetBounds(LeftPane.Width/2-P(6)-controlWidth,buttonsY,controlWidth,controlHeight);
        replay.SetBounds(LeftPane.Width/2+P(6),buttonsY,controlWidth,controlHeight);

        int titleWidth=Math.Min(P(242),LeftPane.Width-P(94));
        actionTitle=new((LeftPane.Width-titleWidth-P(72))/2,buttonsY-P(85),titleWidth,P(42));
        int methodLeft=x+P(112);
        actionHow=Rectangle.FromLTRB(methodLeft,triggerTop+P(6),content.Right,triggerTop+P(34));
        actionDetail=Rectangle.FromLTRB(methodLeft,actionHow.Bottom,content.Right,content.Bottom);
    }

    internal (Rectangle Area,float FontSize,bool Bold) ActionText(int row)=>row switch
    {
        0=>(actionTitle,25*UiScale,true),
        1=>(actionHow,16*UiScale,true),
        2=>(actionDetail,15*UiScale,false),
        _=>throw new ArgumentOutOfRangeException(nameof(row))
    };
}
