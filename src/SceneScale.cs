using System.Drawing.Drawing2D;
namespace DoroCursor;

internal sealed partial class SettingsWindow
{
    internal bool ActualSize=>scene.Actual;
    internal Control ScaleButton {get;private set;}=null!;
    partial void CameraLayout()
    {
        ScaleButton.SetBounds(LeftPane.Right-P(83),LeftPane.Top+P(11),P(70),P(36));
        ScaleButton.AccessibleName=Local("实际大小");
        ScaleButton.AccessibleDescription=Local("再点 1:1 返回放大预览");
    }

    internal void ToggleScale()
    {
        if(ActionsVisible)return;
        EndOrbit();
        scene.Toggle();
        ScaleButton.Invalidate();
        Invalidate(LeftPane);
    }

    sealed class SceneScaleButton : Button
    {
        readonly SettingsWindow owner;
        bool hover;
        internal SceneScaleButton(SettingsWindow owner)
        {
            this.owner=owner;
            Text="1:1";
            AccessibleRole=AccessibleRole.CheckButton;
            TabIndex=12;
            TabStop=true;
            Cursor=Cursors.Hand;
            FlatStyle=FlatStyle.Flat;
            SetStyle(ControlStyles.Opaque|ControlStyles.UserPaint|ControlStyles.ResizeRedraw|
                ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
        }
        protected override AccessibleObject CreateAccessibilityInstance()=>new ToggleState(this);
        sealed class ToggleState(SceneScaleButton button) : ControlAccessibleObject(button)
        {
            public override AccessibleStates State=>base.State|(button.owner.ActualSize?AccessibleStates.Checked:0);
            public override void DoDefaultAction()=>button.PerformClick();
        }
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            owner.ToggleScale();
            AccessibilityNotifyClients(AccessibleEvents.StateChange,-1);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.Clear(SettingsArt.StageBase);
            if(!owner.layoutReady)return;
            var state=g.Save();
            g.TranslateTransform(-Left,-Top);
            owner.PaintBackdrop(g);
            g.Restore(state);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            float s=owner.UiScale;
            g.ScaleTransform(s,s);
            bool selected=owner.ActualSize;
            SettingsArt.Fill(g,Color.FromArgb(46,168,49,74),3,4,64,31,16);
            SettingsArt.Fill(g,selected?SettingsArt.Berry:hover?SettingsArt.Title:Color.White,3,1,64,31,16);
            using var edge=new Pen(hover?SettingsArt.Accent:Color.White,1);
            using var outline=SettingsArt.Round(3,1,64,31,16);
            g.DrawPath(edge,outline);
            SettingsArt.Caption(g,"1:1",18,selected?Color.White:SettingsArt.Dark,35,16,StringAlignment.Center);
            if(Focused&&ShowFocusCues)SettingsArt.FocusRing(g,70,33,16,selected);
        }
    }

    void PaintRegistration(Graphics g)
    {
        float t=scene.Fraction;
        int centerX=LeftPane.Width/2,centerY=Stage.Y+(int)(Stage.Height*.545f);
        int rx=Math.Min(LeftPane.Width/2-P(11),(int)(.66f*Preferences.Height+.59f*Preferences.Width)+P(10));
        int ry=Math.Min((int)(Stage.Height*.43f),(int)(.63f*Preferences.Height)+P(8));
        int h=P(28);
        int y=Math.Max(centerY+ry+P(6),Stage.Bottom-P(48));
        if(y+h>Stage.Bottom-P(6))y=Stage.Bottom+P(6);
        y=Math.Min(SceneArea.Bottom-h-P(2),y);
        using var ink=new Pen(Color.FromArgb((int)(250*t),SettingsArt.Berry),Math.Max(1,UiScale*2));
        foreach(int x in new[]{-1,1})
        foreach(int v in new[]{-1,1})
        {
            int a=centerX+x*rx,b=centerY+v*ry;
            g.DrawLines(ink,[new PointF(a-P(11)*x,b),new PointF(a,b),new PointF(a,b-P(11)*v)]);
        }
        Label(g,Local("再点 1:1 返回放大预览"),15,Color.FromArgb((int)(255*t),SettingsArt.Dark),
            new Rectangle(P(5),y,LeftPane.Width-P(10),h));
    }

    void PaintSceneHints(Graphics g,Rectangle area,bool actual)
    {
        string[] labels=actual?[Local("拖动旋转"),Local("双击复位")]:
            [Local("拖动旋转"),Local("滚轮缩放"),Local("双击复位")];
        if(Language==UiLanguage.Japanese)labels=labels.Select(l=>l.Replace("で","で\n")).ToArray();
        float s=Math.Min(UiScale,Math.Min(area.Width/308f,area.Height/20f));
        if(s<=0)return;
        var state=g.Save();
        g.TranslateTransform(area.Left+area.Width*.5f,area.Top+area.Height*.5f);
        g.ScaleTransform(s,s);
        using var pen=new Pen(SettingsArt.Dark,1.6f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
        float step=Math.Clamp((area.Width/s-12)/labels.Length,101,138);
        for(int i=0;i<labels.Length;i++)
        {
            float cx=(i-(labels.Length-1)*.5f)*step;
            if(i!=0)g.DrawLine(pen,cx-step/2,-5,cx-step/2,5);
            float x=cx-step/2+15;
            if(i==0)
            {
                g.DrawArc(pen,x-8,-4,18,9,-150,305);
                g.DrawLines(pen,[new PointF(x-8,-5),new PointF(x-8,-1),new PointF(x-4,-2)]);
                g.DrawLine(pen,x,-7,x,7);
            }
            else if(!actual&&i==1)
            {
                using var mouse=SettingsArt.Round(x-5,-8,11,16,5.5f);
                g.DrawPath(pen,mouse);
                g.DrawLine(pen,x,-5,x,-2);
            }
            else
            {
                g.DrawLines(pen,[new PointF(x-3,-3),new PointF(x+7,1),new PointF(x+3,3),new PointF(x+1,7),new PointF(x-3,-3)]);
                g.DrawLine(pen,x-5,-5,x-7,-7);
                g.DrawLine(pen,x-6,0,x-8,0);
                g.DrawLine(pen,x,-6,x,-8);
            }
            float h=Math.Min(38,area.Height/s);
            var text=new RectangleF(x+14,-h/2,step-33,h);
            var fit=TypeFit.Fit(Language,labels[i],14,false,text.Width,text.Height,true);
            fit.Draw(g,Language,labels[i],false,SettingsArt.Dark,text,StringAlignment.Near,true);
        }
        g.Restore(state);
    }
}
