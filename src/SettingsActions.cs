using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace DoroCursor;

internal sealed partial class SettingsWindow
{
    readonly Stopwatch actionTime=new();
    double actionOffset;
    partial void OnPageChanged();
    partial void LanguageKey(Keys key,ref bool handled);
    readonly FramePulse actionTimer=new();
    readonly SettingsCommand[] tabs=new SettingsCommand[2];
    readonly SettingsCommand[] groups=new SettingsCommand[3];
    readonly PetCanvas handCanvas=new();
    readonly SettingsCommand[] cards=new SettingsCommand[ActionDemo.PerGroup];
    SettingsCommand play=null!, replay=null!;
    ActionDemo? demo;
    internal ActionDemo? CurrentDemo=>demo;
    // Separate raster buffers keep the preview from invalidating desktop caches.
    Renderer? previewRenderer;
    internal bool ActionsVisible {get;private set;}
    bool requested;
    internal bool Playing=>ActionsVisible&&requested;
    internal double PlaybackSeconds=>actionOffset+actionTime.Elapsed.TotalSeconds;
    internal bool TimerRunning=>actionTimer.Enabled;
    internal int SelectedAction=>demo?.Index??3;
    int GroupStart=>SelectedAction/cards.Length*cards.Length;
    internal IEnumerable<Control> PageControls=>tabs.Cast<Control>().Concat<Control>(ActionsVisible?
        groups.Concat(cards).Append(play).Append(replay):GeneralControls);
    IEnumerable<Control> GeneralControls
    {
        get
        {
            var controls=fields.Cast<Control>().Append(ScaleButton).Append(Picker);
            return RatePicker==null?controls:controls.Append(RatePicker);
        }
    }

    void SetupActions()
    {
        tabs[0]=new("常规",0,()=>ShowActions(false)){Selected=true};
        tabs[1]=new("动作",1,()=>ShowActions(true));
        Controls.AddRange(tabs);
        groups[0]=new("日常互动",2,()=>SelectAction(3)){Visible=false};
        groups[1]=new("待机与睡眠",3,()=>SelectAction(cards.Length)){Visible=false};
        groups[2]=new("小手光标",4,()=>SelectAction(HandGallery.First)){Visible=false};
        Controls.AddRange(groups);
        for(int i=0;i<cards.Length;i++)
        {
            int index=i;
            cards[i]=new("",i+10,()=>SelectAction(GroupStart+index)){Visible=false};
        }
        play=new("暂停",30,TogglePlayback){Visible=false};
        replay=new("重播",31,Replay){Visible=false};
        Controls.AddRange(cards);
        Controls.Add(play);
        Controls.Add(replay);
        actionTimer.Target=()=>FrameRates.Target(Preferences.FrameRate,Screen.FromHandle(Handle).DeviceName);
        actionTimer.Tick+=()=>{
            if(!Visible || WindowState==FormWindowState.Minimized || !Playing)return;
            if(motionTimer.Enabled)StepActionCamera();
            Invalidate(LeftPane);
            Update();
        };
        motionTimer.Tick+=(_,_)=>{if(!actionTimer.Enabled)StepActionCamera();};
        VisibleChanged+=(_,_)=>UpdatePlayback();
        Resize+=(_,_)=>UpdatePlayback();
    }
    internal void ShowActions(bool show)
    {
        if(show==ActionsVisible)return;
        EndOrbit();
        SuspendLayout();
        ActionsVisible=show;
        ScaleButton.Visible=!show;
        OnPageChanged();
        tabs[0].Selected=!show;
        tabs[1].Selected=show;
        foreach(var field in fields)field.Visible=!show;
        foreach(var group in groups)group.Visible=show;
        foreach(var card in cards)card.Visible=show;
        play.Visible=replay.Visible=show;
        if(show&&demo==null)SelectAction(SelectedAction);
        else UpdatePlayback();
        ResumeLayout();
        Invalidate(true);
    }
    internal void SelectAction(int index)
    {
        if(!ActionsVisible)return;
        if(demo==null||index!=demo.Index)
        {
            EndOrbit();
            ActionCamera.Select(index,demo!=null&&Visible);
        }
        demo??=new ActionDemo(index);
        demo.Restart(index);
        RefreshActionCards();
        Replay();
    }

    // Translation only updates the existing controls. It must never call
    // SelectAction, restart the trace or move the camera.
    void RefreshActionCards()
    {
        for(int i=0;i<groups.Length;i++)groups[i].Selected=GroupStart==i*cards.Length;
        for(int i=0;i<cards.Length;i++)
        {
            var card=cards[i];
            int id=GroupStart+i;
            var item=LocalAction(id);
            card.ActionIndex=id;
            card.Text=card.AccessibleName=item.Name;
            card.AccessibleDescription=item.How+(Language==UiLanguage.Chinese&&!item.How.EndsWith('。')?"。":" ")+item.Detail;
            card.Selected=id==SelectedAction;
            card.Invalidate();
        }
    }
    internal void Replay()
    {
        if(!ActionsVisible)return;
        actionTime.Reset();
        actionOffset=0;
        requested=true;
        UpdatePlayback();
        Invalidate();
    }
    internal void SeekPaused(double seconds)
    {
        if(!ActionsVisible||demo==null||!double.IsFinite(seconds))throw new InvalidOperationException();
        actionTime.Reset();
        actionOffset=Math.Max(0,seconds)%demo.Duration;
        requested=false;
        UpdatePlayback();
        Invalidate(LeftPane);
    }
    internal void TogglePlayback()
    {
        if(!ActionsVisible)return;
        requested=!requested;
        UpdatePlayback();
        Invalidate();
    }
    void UpdatePlayback()
    {
        if(IsDisposed||Disposing)return;
        UpdateScenePlayback();
        if(Playing&&Visible&&WindowState!=FormWindowState.Minimized)
        {
            actionTime.Start();
            actionTimer.Start();
        }
        else
        {
            actionTimer.Stop();
            if(previewRenderer!=null)previewRenderer.ParallelBody=false;
            actionTime.Stop();
        }
        play.Playing=Playing;
        string caption=Local(Playing?"暂停":"继续");
        if(play.Text!=caption)
        {
            play.Text=play.AccessibleName=caption;
            play.Invalidate();
        }
    }
    protected override bool ProcessCmdKey(ref Message message,Keys keys)
    {
        bool handled=false;
        LanguageKey(keys,ref handled);
        if(handled)return true;
        if(keys==Keys.Escape) {Hide();return true;}
        if((keys&Keys.KeyCode) is Keys.Tab or Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End)
            RevealFocus();
        bool cycle=keys is (Keys.Control|Keys.Tab) or (Keys.Control|Keys.Shift|Keys.Tab);
        bool horizontal=keys is Keys.Left or Keys.Right;
        if(cycle||horizontal&&ActiveControl is SettingsCommand {TabIndex:0 or 1})
        {
            ShowActions(cycle?!ActionsVisible:ActiveControl!.TabIndex==0);
            tabs[ActionsVisible?1:0].Focus();
            return true;
        }
        if(ActionsVisible&&horizontal&&ActiveControl is SettingsCommand {TabIndex:2 or 3 or 4} groupTab)
        {
            int group=(groupTab.TabIndex-2+(keys==Keys.Left?-1:1)+groups.Length)%groups.Length;
            groups[group].Focus();
            if(group*cards.Length!=GroupStart)SelectAction(group==0?3:group*cards.Length);
            return true;
        }
        int i=ActionsVisible&&ActiveControl is SettingsCommand card?Array.IndexOf(cards,card):-1;
        if(i>=0)
        {
            int next=keys switch
            {
                Keys.Left=>i-1, Keys.Right=>i+1, Keys.Up=>i-ActionColumns, Keys.Down=>i+ActionColumns,
                Keys.Home=>0, Keys.End=>cards.Length-1, _=>int.MinValue
            };
            if(next!=int.MinValue)
            {
                if(next>=0&&next<cards.Length) {cards[next].Focus();SelectAction(GroupStart+next);}
                return true;
            }
        }
        return base.ProcessCmdKey(ref message,keys);
    }

    void PaintAction(Graphics g,double seconds)
    {
        var item=LocalAction(SelectedAction);
        Studio.ParallelBody=TimerRunning&&actionTimer.Target()>60;
        var frame=demo!.Preview(seconds);
        if(demo.Hand is HandGallery clip)
        {
            var sample=PreviewMotion.Hand(clip,seconds);
            var area=Rectangle.Inflate(SceneArea,-P(10),-P(10));
            clip.Paint(g,Studio,handCanvas,area,sample,ActionCamera.Yaw,ActionCamera.Zoom,shadow:true);
        }
        else PaintTrace(g,frame);

        if(SelectedAction is 21 or 23)
            Label(g,LocalCue(SelectedAction,frame),14,SettingsArt.Muted,new(0,actionTitle.Top-P(24),LeftPane.Width,P(24)));
        else PaintSceneHints(g,new(0,actionTitle.Top-P(37),LeftPane.Width,P(36)),false);
        int nameWidth=Math.Min(actionTitle.Width,(int)MathF.Ceiling(TypeFit.Measure(Language,item.Name,25*UiScale,true).Width)+P(4));
        int labelLeft=(LeftPane.Width-nameWidth-P(87))/2;
        Label(g,item.Name,ActionText(0).FontSize/UiScale,SettingsArt.Dark,
            new(labelLeft,actionTitle.Top,nameWidth,actionTitle.Height),true);
        Label(g,$"{SelectedAction-GroupStart+1:00} / {cards.Length:00}",18,SettingsArt.Muted,
            new(labelLeft+nameWidth+P(12),actionTitle.Top+P(2),P(75),actionTitle.Height));

        float progress=(float)(seconds%demo.Duration/demo.Duration);
        float barX=play.Left+P(8),barY=play.Top-P(26),width=LeftPane.Width-2*barX;
        SettingsArt.Fill(g,Color.White,barX-1,barY-1,width+2,P(8)+2,P(5));
        SettingsArt.Fill(g,Color.FromArgb(248,182,193),barX,barY,width,P(8),P(4));
        if(progress*width>1)SettingsArt.Fill(g,SettingsArt.Berry,barX,barY,width*progress,P(8),P(4));
    }

    internal (Rectangle How,Rectangle Detail,TypeFit Trigger,TypeFit Result) InstructionText(int index)
    {
        var item=LocalAction(index);
        int width=actionHow.Width;
        for(float units=16;;units-=.5f)
        {
            var a=TypeFit.Measure(Language,item.How,units*UiScale,true,width-2);
            var b=TypeFit.Measure(Language,item.Detail,(units-1)*UiScale,false,width-2);
            int h1=(int)MathF.Ceiling(a.Height)+2,h2=(int)MathF.Ceiling(b.Height)+2;
            int y=triggerTop+(content.Bottom-triggerTop-h1-h2-P(4))/2;
            if(y>=triggerTop+P(2)||units<=10)
                return (new(actionHow.X,y,width,h1),new(actionHow.X,y+h1+P(4),width,h2),a,b);
        }
    }

    void PaintInstructions(Graphics g)
    {
        var item=LocalAction(SelectedAction);
        var text=InstructionText(SelectedAction);
        int x=content.X,y=text.How.Top;
        using var divider=new Pen(SettingsArt.Border,Math.Max(1,UiScale));
        g.DrawLine(divider,x,groups[0].Bottom,content.Right,groups[0].Bottom);
        g.DrawLine(divider,x,triggerTop,content.Right,triggerTop);
        Color ink=Color.FromArgb(189,73,18);
        using var mouse=new Pen(ink,UiScale*2);
        using var outline=SettingsArt.Round(x+P(2),y+P(2),P(15),P(21),P(8));
        g.DrawPath(mouse,outline);
        g.DrawLine(mouse,x+P(9.5f),y+P(6),x+P(9.5f),y+P(11));
        string title=Local("触发方法");
        if(Language==UiLanguage.English)title=title.Replace("to ","to\n");
        int headHeight=P(Language==UiLanguage.English?43:25);
        Label(g,title,17,ink,new(x+P(22),y,P(72),headHeight),true,wrap:true);
        g.DrawLine(divider,x+P(101),y,x+P(101),y+headHeight);
        text.Trigger.Draw(g,Language,item.How,true,SettingsArt.Dark,text.How,StringAlignment.Near,true);
        text.Result.Draw(g,Language,item.Detail,false,SettingsArt.Muted,text.Detail,StringAlignment.Near,true);
    }
    void DisposeActions()
    {
        actionTimer.Dispose();
        motionTimer.Dispose();
        previewRenderer?.Dispose();
        handCanvas.Dispose();
    }
}
