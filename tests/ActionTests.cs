using System.Drawing.Imaging;
using System.Globalization;
using System.Text;
using static DoroCursor.WindowQA;
namespace DoroCursor;

internal static class ActionTests
{
    sealed class Memory : ISettingsStore
    {
        public CursorPreferences Read()=>new(48,16,71,50,false,20,true);
        public void Write(CursorPreferences current,CursorPreferences previous)=>throw new InvalidOperationException("Preview attempted to change settings.");
    }
    static void Layout(SettingsWindow w,string folder,StringBuilder log)
    {
        float minGap=float.MaxValue;
        int layouts=0;
        using var report=Report(folder);
        using var surface=new Bitmap(1,1);
        using var g=Graphics.FromImage(surface);
        void Fits(string text,float px,float width,float height,bool bold=true)
        {
            var size=Measure(g,text,px,bold);
            float gap=width-size.Width;
            Check(gap>=2&&size.Height<=height,$"Clipped {text}: {size} in {width}x{height}, client {w.ClientSize}");
            minGap=Math.Min(gap,minGap);
        }
        foreach(var area in WorkAreas)
        foreach(int dpi in Dpis)
        foreach(bool fill in new[]{false,true})
        {
            w.LayoutScreen(area,dpi,fill);
            Inspect(w,area,dpi,fill,report);
            Check(w.ActionsVisible&&w.SelectedAction==3&&w.Playing,"Layout reset selection or playback");
            if(area.Width==3840&&dpi==192&&fill)
            {
                Check(w.ActionColumns==4,"Wide layout should have four columns");
                using var large=Capture(w,.77);
                large.Save(Path.Combine(folder,"actions-4k.png"),ImageFormat.Png);
            }
            var controls=w.PageControls.OfType<SettingsCommand>().ToArray();
            var cards=controls.Where(c=>c.TabIndex is >=10 and <30).OrderBy(c=>c.TabIndex).ToArray();
            Check(controls.Select(c=>c.TabIndex).Order().SequenceEqual([0,1,2,3,4,..Enumerable.Range(10,12),30,31]),"Wrong action commands");
            foreach(var cmd in controls.Except(cards))
            {
                Fits(cmd.Text,cmd.LabelSize*cmd.UiScale,cmd.LabelWidth*cmd.UiScale,cmd.Height);
                if(cmd.TabIndex==30)Fits("继续",cmd.LabelSize*cmd.UiScale,cmd.LabelWidth*cmd.UiScale,cmd.Height);
            }
            for(int i=0;i<HandGallery.First+ActionDemo.PerGroup;i++)
            {
                var item=ActionCatalog.Get(w.Language,i);
                var card=cards[i%ActionDemo.PerGroup];
                float scale=card.UiScale;
                var px=card.CardSize(item.Name);
                Fits(item.Name,px*scale,card.LabelWidth*scale,card.Height);
                var title=w.ActionText(0);
                Check(w.LeftPane.Contains(title.Area)&&!controls.Any(c=>c.Bounds.IntersectsWith(title.Area)),"Title clipped "+item.Name);
                Fits(item.Name,title.FontSize,title.Area.Width,title.Area.Height,title.Bold);
                void Line(TypeFit text,Rectangle bounds)
                {
                    Check(w.RightPane.Contains(bounds)&&!controls.Any(c=>c.Bounds.IntersectsWith(bounds)),"Text outside its pane: "+item.Name);
                    Check(text.Width<=bounds.Width&&text.Height<=bounds.Height,"Clipped instructions "+item.Name);
                    minGap=Math.Min(minGap,bounds.Width-text.Width);
                }
                var instructions=w.InstructionText(i);
                Check(instructions.How.Bottom<=instructions.Detail.Top,"Instruction overlap "+item.Name);
                Line(instructions.Trigger,instructions.How);
                Line(instructions.Result,instructions.Detail);
                layouts++;
            }
        }
        log.AppendLine($"{layouts} item layouts, 4 work areas, 8 DPI values, default and full work-area bounds. Minimum horizontal text clearance {minGap:F1}px.");
    }
    static void Motion(ActionDemo demo,StringBuilder log)
    {
        int i=demo.Index;
        var frames=Enumerable.Range(0,(int)(120*demo.Duration)).Select(t=>demo.Sample(t/120d)).ToArray();
        Check(demo.Duration>.5&&demo.Sample(0)==demo.Sample(demo.Duration)&&frames.Distinct().Count()>8,"Frozen clip "+i);
        float peak=frames.Max(f=>f.Stretch);
        bool hit=frames.Any(f=>f.HeartAge>=0);
        bool moving=frames.Any(f=>f.Pose.Lift.Length()>0);
        bool released=frames.Any(f=>f.ReleaseAge>=0);
        bool correct=i switch
        {
            0=>frames.Any(f=>f.Pose.HeadYaw!=0&&f.Pose.Breath!=0),
            1=>moving,
            2=>moving&&frames.Any(f=>f.Pose.Lean<-.1f)&&frames.Max(f=>f.Orange.X)>frames[^1].Orange.X+120,
            3=>hit,
            4=>!hit&&frames.Any(f=>f.Pose.Jaw>0),
            5=>peak>3&&frames[^1].Stretch<peak,
            6=>frames.Max(f=>f.Pose.SpineTurn)>0&&frames.Min(f=>f.Pose.SpineTurn)<0,
            7=>frames.Max(f=>f.Orange.X)-frames.Min(f=>f.Orange.X)>120&&frames[^1].GripAge>=0,
            8 or 9 or 10=>released&&Interaction.Classify(peak)==i-7,
            11=>frames.Any(f=>OrbitPose.ShowStars(f.SitAge)),
            12=>frames.All(f=>f.Pose.Sleep.Act==SleepAct.Question)&&frames.Any(f=>SleepGlyph.Visible(f)),
            13=>frames.All(f=>f.Pose.Sleep.Act==SleepAct.Yawn),
            14=>frames.All(f=>f.Pose.Sleep.Act==SleepAct.Stretch),
            15=>frames.All(f=>f.Pose.Sleep.Act==SleepAct.Nod),
            16=>frames[0].Pose.Sleep.Act==SleepAct.Lie&&frames.Any(f=>f.Pose.Sleep.Act==SleepAct.Eyelids)
                &&frames[^1].Pose.Sleep.Act==SleepAct.Asleep,
            17=>frames.Any(f=>f.Pose.Sleep.Zzz>.85f),
            18=>frames.Any(f=>f.Pose.Sleep.Smile&&f.Pose.Sleep.Dream>0),
            19=>frames.Any(f=>f.Pose.Sleep.Roll==1)&&frames[0].Pose.Sleep.Roll==0&&frames[^1].Pose.Sleep.Roll==0,
            20=>frames.Any(f=>f.Pose.Sleep.Act==SleepAct.Rub)&&frames[^1].Doro!=frames[0].Doro,
            21=>frames.All(f=>f.Doro==frames[0].Doro&&f.Orange==frames[0].Orange)
                &&frames.Where(f=>f.Pose.Sleep.Tap>0).Select(f=>f.Pose.Sleep.Tap).Distinct().SequenceEqual(new[]{1,2,3,4})
                &&frames.Any(f=>f.Pose.Sleep.Act==SleepAct.Grumpy),
            22=>frames.Any(f=>f.Pose.Sleep.Act==SleepAct.Startle)&&frames[^1].Doro!=frames[0].Doro,
            23=>frames[0].Pose.Sleep.Time==0&&frames.Any(f=>f.Pose.Sleep.Blink>.6f)
                &&frames.Any(f=>f.Pose.Sleep.Act==SleepAct.Question)&&frames.Any(f=>f.Pose.Sleep.Act==SleepAct.Stretch)
                &&frames.Any(f=>f.Pose.Sleep.Act==SleepAct.Yawn)&&demo.Sample(60).Pose.Sleep.Act==SleepAct.Nod
                &&demo.Sample(70).Pose.Sleep.Act==SleepAct.Lie&&demo.Sample(80).Pose.Sleep.Act==SleepAct.Eyelids
                &&demo.Sample(90).Pose.Sleep.Act==SleepAct.Asleep,
            _=>false
        };
        if(i>=12)Check(!hit&&!released&&peak==1&&frames.All(f=>f.GripAge<0&&f.StunAge<0),"Stray interaction");
        Check(correct,"Wrong clip "+ActionDemo.Items[i].Name);
        log.AppendLine($"{i+1:00} {ActionDemo.Items[i].Name}  {demo.Duration:F3}s, {frames.Length} samples, max stretch {peak:F2}.");
    }
    internal static int Run(string folder)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        WindowQACopy.Verify(folder);
        using var renderer=new Renderer();
        Rectangle full=new(0,0,1920,1040);
        var memory=new Memory();
        using var form=new SettingsWindow(renderer,()=>false,memory,full);
        var log=new StringBuilder();
        void Press(int tab)=>form.PageControls.Single(c=>c.TabIndex==tab).AccessibilityObject.DoDefaultAction();
        Check(!form.ActionsVisible&&!form.TimerRunning&&form.PageControls.OfType<SettingsField>().Count()==SettingsField.Order.Length,"Invalid initial page");
        Press(1);
        Check(form.ActionsVisible&&form.Playing&&form.SelectedAction==3,"First preview");
        Layout(form,folder,log);
        form.LayoutScreen(full,96);
        Check(form.ActionColumns==3,"Default action layout should have three columns");
        using var board=new Bitmap(form.ClientSize.Width*3,form.ClientSize.Height*4);
        using var g=Graphics.FromImage(board);
        var demo=new ActionDemo();
        double[] moments=[1.4,1.52,.79,.77,.36,1.15,1.87,1.38,1.62,1.73,2.09,3.31,
            2.45,2.66,3.40,6.15,13.5,1.6,1.7,4.1,1.45,4.0,1.3,90];
        Check(ActionDemo.Items.Length==moments.Length,"Missing item");
        for(int i=0;i<moments.Length;i++)
        {
            if(i==12)
            {
                board.Save(Path.Combine(folder,"actions.png"),ImageFormat.Png);
                Press(3);
                Check(form.SelectedAction==12&&form.Playing,"First sleep action");
            }
            Press(i%12+10);
            var active=form.PageControls.OfType<SettingsCommand>().Single(c=>c.Selected&&c.TabIndex>=10);
            Check(active.TabIndex==i%12+10&&form.SelectedAction==i&&form.Playing,"Selection");
            Check(active.Text==ActionDemo.Items[i].Name&&active.AccessibleName==active.Text,"Action label");
            demo.Restart(i);
            Motion(demo,log);
            using var shot=Capture(form,moments[i]);
            g.DrawImageUnscaled(shot,shot.Width*(i%3),shot.Height*(i%12/3));
            shot.Save(Path.Combine(folder,$"action-{i+1:00}.png"),ImageFormat.Png);
            Press(30);
            Check(!form.Playing&&form.PageControls.Any(c=>c.Text=="继续"),"Pause");
            Press(30);
            Check(form.Playing&&form.PageControls.Any(c=>c.Text=="暂停"),"Resume");
            Press(30);Press(31);
            Check(form.Playing&&form.SelectedAction==i&&!form.TimerRunning,"Replay in hidden form");
        }
        board.Save(Path.Combine(folder,"sleep-actions.png"),ImageFormat.Png);
        form.LayoutScreen(new(0,0,800,560),288);
        Press(10);
        using(var small=Capture(form,moments[12]))small.Save(Path.Combine(folder,"sleep-small.png"),ImageFormat.Png);
        Press(2);
        Check(form.SelectedAction==3&&form.Playing,"Return to daily group");
        Press(20);
        using(var small=Capture(form,moments[10]))small.Save(Path.Combine(folder,"actions-small.png"),ImageFormat.Png);
        form.LayoutScreen(new(0,0,2560,1400),144);
        Press(13);
        using(var large=Capture(form,moments[3]))large.Save(Path.Combine(folder,"actions-150.png"),ImageFormat.Png);
        Press(0);
        Check(!form.Visible&&!form.Playing&&!form.TimerRunning&&!form.ActionsVisible&&form.Preferences==memory.Read(),"Exit or preferences changed");
        log.AppendLine("2 groups x 12 cards selected, previewed, paused, resumed and replayed. Default heart and question. No settings writes. Timers off while hidden and on General.");
        WindowQAInput.Run(log);
        File.WriteAllText(Path.Combine(folder,"actions.txt"),log.ToString());
        return 0;
    }
}
