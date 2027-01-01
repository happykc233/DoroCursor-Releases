using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace DoroCursor;

// Private preview only. All coordinates come from this form's client messages.
// No cursor replacement, input hooks, desktop session, settings store or tray.
internal static partial class HandTrial
{
    internal static int Run()
    {
        using var window=new TrialWindow();
        Application.Run(window);
        return 0;
    }

    sealed partial class TrialWindow:Form
    {
        readonly Renderer renderer=new(){Studio=true};
        readonly PetCanvas canvas=new();
        readonly PointerTrack track=new();
        readonly Stopwatch clock=new();
        readonly System.Windows.Forms.Timer tick=new(){Interval=16};
        readonly HashSet<Keys> down=new();
        readonly Dictionary<int,Font> fonts=new();
        readonly Rectangle[] buttons=new Rectangle[6];
        HandTimeline timeline=new();
        CursorPreferences prefs=new();
        PointerFrame sample;
        Frame frame;
        MouseButtons held;
        Rectangle stage;
        Point tip;
        bool paused,inside,ready,resetOnEntry;
        int mode,hot=-1,armed=-1;
        float scale;
        Bitmap? background;

        const int Ink=0x402c40,Muted=0x796476,Rose=0xac375d;
        static Color C(int rgb)=>Color.FromArgb(rgb>>16,(rgb>>8)&255,rgb&255);
        int P(float value)=>(int)MathF.Round(value*scale);
        int WidthPx=>ClientSize.Width;
        int HeightPx=>ClientSize.Height;
        int Edge=>stage.Width/5;

        public TrialWindow()
        {
            Text="Doro 与欧润吉  ·  小手光标试玩";
            AccessibleName=Text;
            AutoScaleMode=AutoScaleMode.None;
            StartPosition=FormStartPosition.CenterScreen;
            DoubleBuffered=true;
            ResizeRedraw=true;
            BackColor=C(0xfffbf8);
            var work=SystemInformation.WorkingArea;
            float fit=Math.Min((work.Width-40)/1060f,(work.Height-76)/700f);
            float factor=Math.Min(DeviceDpi/96f,fit);
            MinimumSize=new(Math.Min(796,work.Width-24),Math.Min(562,work.Height-24));
            ClientSize=new((int)(1060*factor),(int)(700*factor));
            tick.Tick+=(_,_)=>{ if(clock.IsRunning) Sample(); };
            ready=true;
            LayoutStage();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if(!ready)return;
            if(WindowState==FormWindowState.Minimized)Park();
            else LayoutStage();
        }

        void LayoutStage()
        {
            if(WidthPx<300||HeightPx<250)return;
            scale=Math.Min(WidthPx/1060f,HeightPx/700f);
            stage=Rectangle.FromLTRB(P(26),P(156),WidthPx-P(26),HeightPx-P(93));
            for(int i=0;i<4;i++)buttons[i]=new(P(124+109*i),P(102),P(103),P(36));
            buttons[4]=new(WidthPx-P(263),P(31),P(120),P(42));
            buttons[5]=new(WidthPx-P(132),P(31),P(106),P(42));
            prefs=new(Height:Math.Clamp(P(126),64,180),Width:Math.Clamp(P(42),22,60),Opacity:100);
            foreach(var font in fonts.Values)font.Dispose();
            fonts.Clear();
            ResetStage();
        }

        void ResetStage()
        {
            tick.Stop();
            clock.Reset();
            paused=inside=resetOnEntry=false;
            held=MouseButtons.None;
            armed=-1;
            timeline=new();
            track.Reset();
            tip=new(stage.Left+stage.Width*56/100,stage.Top+stage.Height*49/100);
            // A still at the centre shows what can be tried before the first mouse move.
            Sample();
            RefreshPlate();
        }

        PointerKind Kind=>mode switch {
            1=>PointerKind.Hand,2=>PointerKind.Arrow,3=>PointerKind.Text,
            _=>tip.X<stage.Left+Edge?PointerKind.Arrow:
                tip.X>=stage.Right-Edge?PointerKind.Text:PointerKind.Hand
        };

        void Sample(int wheel=0,double? at=null)
        {
            var kind=Kind;
            bool left=(held&MouseButtons.Left)!=0,right=(held&MouseButtons.Right)!=0;
            var input=new PointerSample(new(tip.X,tip.Y),stage,at??clock.Elapsed.TotalSeconds,left,right,
                kind.ShowsPet(),(held&~(MouseButtons.Left|MouseButtons.Right))!=0);
            sample=track.Record(input,kind,prefs.Height,prefs.Width,wheel);
            frame=timeline.Step(sample,prefs);
            Invalidate();
        }

        // Do not let a click or a drag complete as a side effect of losing focus.
        void Park(bool leaving=true)
        {
            resetOnEntry|=leaving;
            tick.Stop();
            clock.Stop();
            inside=false;
            if(held!=MouseButtons.None){
                held=MouseButtons.None;
                track.Reset();
                timeline.Reset(false);
                Sample();
            }
            Invalidate();
        }

        void MoveTo(Point p)
        {
            int hover=Array.FindIndex(buttons,b=>b.Contains(p));
            if(hot!=hover){hot=hover;Invalidate();}
            if(!stage.Contains(p)){if(inside)Park();return;}
            if(paused)return;
            if(resetOnEntry){
                resetOnEntry=false;
                track.Reset();
                timeline.Reset(false);
            }
            tip=p;
            if(!inside){
                inside=true;
                clock.Start();
                tick.Start();
                Sample();
            }
        }

        void Command(int index)
        {
            if(index==5){ResetStage();return;}
            if(index==4){
                if(!paused)Park(false);
                else if(lastPosition!=tip)resetOnEntry=true;
                paused=!paused;
                if(!paused && stage.Contains(lastPosition))MoveTo(lastPosition);
                Invalidate();
                return;
            }
            if(index is >=0 and <=3 && !paused){
                mode=index;
                Sample();
                RefreshPlate();
            }
        }

        Point lastPosition=new(-1,-1);
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            MoveTo(lastPosition=e.Location);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            MoveTo(lastPosition=e.Location);
            if(e.Button==MouseButtons.Left)armed=hot;
            if(!inside)return;
            held|=e.Button;
            Sample();
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            MoveTo(lastPosition=e.Location);
            if(e.Button==MouseButtons.Left){
                int command=armed;
                armed=-1;
                if(command>=0 && command==hot){Command(command);return;}
            }
            if((held&e.Button)==0)return;
            held&=~e.Button;
            if(inside)Sample();
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if(inside && stage.Contains(e.Location)){tip=e.Location;Sample(e.Delta);}
        }
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if(!Capture && held!=MouseButtons.None && IsHandleCreated)
                BeginInvoke(() => { if(!IsDisposed && !Capture && held!=MouseButtons.None)Park(); });
        }
        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            lastPosition=new(-1,-1);
            hot=armed=-1;
            Park();
        }
        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            down.Clear();
            lastPosition=new(-1,-1);
            hot=armed=-1;
            Park();
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if(e.Modifiers!=Keys.None || !down.Add(e.KeyCode))return;
            switch(e.KeyCode){
                case Keys.Escape:Close();break;
                case Keys.Space:Command(4);break;
                case Keys.R:Command(5);break;
                case >=Keys.D0 and <=Keys.D3:Command(e.KeyCode-Keys.D0);break;
                case >=Keys.NumPad0 and <=Keys.NumPad3:Command(e.KeyCode-Keys.NumPad0);break;
                default:return;
            }
            e.Handled=true;
        }
        protected override void OnKeyUp(KeyEventArgs e)
        {
            down.Remove(e.KeyCode);
            base.OnKeyUp(e);
        }

        static GraphicsPath Round(Rectangle r,int radius)
        {
            var p=new GraphicsPath();
            int d=Math.Min(2*radius,Math.Min(r.Width,r.Height));
            p.AddArc(r.Left,r.Top,d,d,180,90);
            p.AddArc(r.Right-d,r.Top,d,d,270,90);
            p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
            p.AddArc(r.Left,r.Bottom-d,d,d,90,90);
            p.CloseFigure();
            return p;
        }
        void Fill(Graphics g,Rectangle box,int radius,int color)
        {
            using var brush=new SolidBrush(C(color));
            using var shape=Round(box,P(radius));
            g.FillPath(brush,shape);
        }
        void Label(Graphics g,Rectangle box,string text,int size,int color=Ink,bool bold=false,bool center=false)
        {
            int key=bold?-size:size;
            if(!fonts.TryGetValue(key,out var font))
                fonts[key]=font=new Font("Microsoft YaHei UI",P(size),bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
            using var brush=new SolidBrush(C(color));
            using var format=new StringFormat{
                Alignment=center?StringAlignment.Center:StringAlignment.Near,LineAlignment=StringAlignment.Center,
                FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter};
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.DrawString(text,font,brush,box,format);
        }

        void RefreshPlate()
        {
            background?.Dispose();
            background=null;
            Invalidate();
        }

        Bitmap Plate()
        {
            var image=new Bitmap(WidthPx,HeightPx);
            using var g=Graphics.FromImage(image);
            g.Clear(BackColor);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var orange=new LinearGradientBrush(new Point(P(30),P(32)),new Point(P(71),P(77)),C(0xffce69),C(0xf37c31)))
                g.FillEllipse(orange,P(28),P(37),P(42),P(39));
            using(var leaf=new SolidBrush(C(0x679960)))g.FillPie(leaf,P(46),P(23),P(23),P(18),5,184);
            g.FillEllipse(Brushes.White,P(36),P(44),P(9),P(7));
            Label(g,new(P(86),P(14),P(430),P(43)),"Doro 的小手光标",27,Ink,true);
            Label(g,new(P(87),P(55),P(680),P(28)),"在粉色区域的中上方停几秒。等她抱住手腕，再试试移动或连点五下。",15,Muted);
            Label(g,new(P(28),P(102),P(94),P(36)),"模拟指针",16,Ink,true);
            var saved=g.Save();
            using var clip=Round(stage,P(24));
            g.SetClip(clip);
            void Zone(int id,Rectangle area,string title,string hint,int color,int shade)
            {
                using var wash=new LinearGradientBrush(area,C(shade),C(0xfffbf8),90);
                g.FillRectangle(wash,area);
                using var dot=new SolidBrush(Color.FromArgb(28,C(color)));
                int step=P(29),radius=Math.Max(1,P(2));
                for(int y=area.Top+P(90);y<area.Bottom;y+=step)
                    for(int x=area.Left+step/2;x<area.Right;x+=step)g.FillEllipse(dot,x,y,radius,radius);
                int middle=area.Left+area.Width/2;
                Label(g,new(area.Left,area.Top+P(15),area.Width,P(29)),title,18,color,true,true);
                Label(g,new(area.Left,area.Top+P(44),area.Width,P(23)),hint,14,color,false,true);
                if(id==1){
                    using var link=new Pen(C(color),Math.Max(1,P(1)));
                    g.DrawLine(link,middle-P(27),area.Top+P(42),middle+P(27),area.Top+P(42));
                }
            }
            if(mode is 0 or 2)Zone(2,mode==0?stage with { Width=Edge }:stage,"普通区","橘子跟着你走",0x925429,0xffe9c9);
            if(mode is 0 or 1)Zone(1,mode==0?Rectangle.Inflate(stage,-Edge,0):stage,"链接区","停一停，让 Doro 靠近",Rose,0xffddec);
            if(mode is 0 or 3)Zone(3,mode==0?stage with { X=stage.Right-Edge,Width=Edge }:stage,"文字区","小手和 Doro 隐藏",0x65538a,0xe9e2ff);
            if(mode==0){
                using var pen=new Pen(C(0xdccad6),Math.Max(1,P(1))){DashStyle=DashStyle.Dash};
                foreach(int x in new[]{stage.Left+Edge,stage.Right-Edge})g.DrawLine(pen,x,stage.Top,x,stage.Bottom);
            }
            g.Restore(saved);
            using var outline=new Pen(C(0xeddfe4),Math.Max(1,P(1)));
            g.DrawPath(outline,clip);
            return image;
        }

        void PaintModels(Graphics g)
        {
            var saved=g.Save();
            using var clip=Round(stage,P(24));
            g.SetClip(clip);
            if(sample.Kind.ShowsPet()){
                bool hand=sample.Kind==PointerKind.Hand;
                Bitmap? finger=hand?renderer.DrawFinger(frame,sample.Yaw,sample.Input.Left):null;
                var actor=timeline.Scene is Shot shot?canvas.Actor(renderer,shot):canvas.Render(renderer,Presentation.ForDisplay(frame));
                bool behind=timeline.Scene is {Hanging:>=.75f};
                if(finger!=null && behind)Renderer.PaintAt(g,finger,renderer.Finger.Centre);
                Renderer.PaintAt(g,actor,frame.Doro);
                if(finger!=null && !behind)Renderer.PaintAt(g,finger,renderer.Finger.Centre);
                if(!hand)Renderer.PaintAt(g,renderer.Orange(frame),frame.Orange);
                if(sample.Input.Left||sample.Input.Right){
                    using var ring=new Pen(C(sample.Input.Right?0x7751b3:0xce4573),P(2));
                    int radius=P(13);
                    g.DrawEllipse(ring,(int)sample.Tip.X-radius,(int)sample.Tip.Y-radius,2*radius,2*radius);
                }
            }else{
                var p=sample.Tip;
                using var pen=new Pen(C(0x695183),P(3)){StartCap=LineCap.Round,EndCap=LineCap.Round};
                g.DrawLine(pen,p.X,p.Y-P(14),p.X,p.Y+P(14));
                foreach(int y in new[]{-14,14})g.DrawLine(pen,p.X-P(6),p.Y+P(y),p.X+P(6),p.Y+P(y));
            }
            g.Restore(saved);
        }

        string Status=>paused?"已暂停":!inside?"等你移入":sample.Kind==PointerKind.Text?"文字指针":
            timeline.Scene is {Scramble:true}?"努力爬回去":timeline.Scene?.Cue switch {
                Cue.Wait=>"正在观察",Cue.Approach or Cue.Follow=>"追上小手",Cue.Brake=>"急刹车",
                Cue.Search=>"寻找橘子",Cue.Probe=>"伸爪试探",Cue.Load or Cue.OrangeLoad=>"准备起跳",
                Cue.Repounce when sample.Kind!=PointerKind.Hand=>"收爪落地",
                Cue.Leap or Cue.OrangeLeap or Cue.Repounce=>"扑过去",Cue.Miss=>"扑空了",Cue.Cheer=>"发现橘子",
                Cue.Hold=>"抱住手腕",Cue.Drop=>"松爪落下",Cue.Touchdown=>"落地",Cue.Retake=>"再次靠近",
                Cue.Return=>"回到橘子",_=>sample.Kind==PointerKind.Hand?"小手出现":"跟随橘子"
            };

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if(!ready || stage.IsEmpty)return;
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.DrawImageUnscaled(background??=Plate(),0,0);
            for(int i=0;i<buttons.Length;i++){
                bool active=i==mode || (i==4&&paused);
                string text=i switch {0=>"0   分区",1=>"1   小手",2=>"2   箭头",3=>"3   文字",
                    4=>paused?"继续   空格":"暂停   空格",_=>"重来   R"};
                Fill(g,buttons[i],13,active?Rose:i==hot?0xf6d9e4:0xf4eaf0);
                Label(g,buttons[i],text,15,active?0xffffff:Ink,true,true);
            }
            void KeyBox(int x,bool held,string name)
            {
                var area=new Rectangle(WidthPx-P(x),P(103),P(105),P(34));
                Fill(g,area,16,held?0x624975:0xf4eef3);
                Label(g,area,name+(held?"按下":"松开"),14,held?0xffffff:Muted,held,true);
            }
            KeyBox(245,sample.Input.Left,"左键");
            KeyBox(131,sample.Input.Right,"右键");
            PaintModels(g);
            var state=new Rectangle(P(26),HeightPx-P(68),P(120),P(42));
            Fill(g,state,15,0xffe5ed);
            Label(g,state,Status,17,Rose,true,true);
            string hint=paused?"按空格继续。暂停时可以查看当前姿势。":
                !inside?"把鼠标移到上方彩色区域，开始互动。":
                sample.Kind==PointerKind.Text?"回到链接区或普通区，Doro 就会重新出现。":
                sample.Kind==PointerKind.Hand?timeline.Scene?.Cue==Cue.Hold?"试试轻点五下，或向左甩到普通区。":"停住等她扑上来。抓住后左右移动，或连点五下。":
                "移动橘子，等 Doro 追上来。试试按住左键拖动。";
            if(!paused && mode!=0)hint="当前固定一种指针，按 0 恢复分区切换。";
            Label(g,new(P(165),HeightPx-P(71),P(525),P(47)),hint,15);
            Label(g,new(WidthPx-P(363),HeightPx-P(71),P(337),P(47)),"仅在窗口内模拟  ·  保留系统箭头  ·  Esc 退出",14,Muted,false,true);
        }

        protected override void Dispose(bool disposing)
        {
            if(disposing && ready){
                ready=false;
                tick.Dispose();
                background?.Dispose();
                foreach(var font in fonts.Values)font.Dispose();
                canvas.Dispose();
                renderer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
