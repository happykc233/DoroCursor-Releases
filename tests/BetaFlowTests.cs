using System.Numerics;
using System.Drawing.Imaging;
using static DoroCursor.WindowQA;

namespace DoroCursor;

internal static partial class HandTests
{
    readonly record struct Preview(string Label,double Seconds,Frame Model,PointerFrame Input,Shot? Scene);

    internal static int BetaFlow(string folder)=>InstanceTests.OnPrivateDesktop((_,_)=>
    {
        using var renderer=new Renderer();
        using var target=new Target();
        using var receiver=new Receiver(target.Handle);
        using var pet=new DesktopLayer("DoroCursor.Tests.BetaPet");
        using var fruit=new DesktopLayer("DoroCursor.Tests.BetaFinger");
        var output=new DesktopOutput(renderer,target.Cursor,pet,fruit);
        var session=new DesktopSession(output,20);
        Rectangle area=new(0,0,760,500);
        Point tip=new(410,205);
        var memory=new BetaSettings(id=>session.Command(id,false));
        memory.Write(new(144,48,90),memory.Read());
        using var settings=new SettingsWindow(renderer,()=>session.State.Paused,memory,area);
        using var log=new StreamWriter(Path.Combine(folder,"beta-flow.csv")){AutoFlush=true};
        log.WriteLine("step,seconds,event,enabled,source,actual,action,tipX,tipY,wristX,wristY,left,right,wheel,clicks,climb,petVisible,secondLayer,slotChanged,armed,receiverCount");
        var pictures=new List<Preview>();
        double time=0;
        int count=0,delivered=0;
        static nint Pack(Point p)=>(p.Y<<16)|(p.X&65535);
        void Save(string label)=>pictures.Add(new(label,time,session.Model,session.Current,session.Scene));
        void Restored(string label)
        {
            Check(!target.Changed && !target.Armed && !pet.Visible && !fruit.Visible &&
                !IsWindowVisible(pet.Handle) && !IsWindowVisible(fruit.Handle),label+" did not restore");
        }
        void Transparent(DesktopLayer layer,Point point)
        {
            Check(IsWindowVisible(layer.Handle) && SendMessage(layer.Handle,0x84,0,Pack(point))==-1 &&
                SendMessage(layer.Handle,0x21,0,0)==3,"overlay captured input or focus");
            Check(WindowFromPoint(point)==target.Handle,"overlay hid private receiver");
        }
        void Sample(string label,string shape,PointerKind expected,double seconds=.05,
            bool left=false,bool right=false,int message=0,int wheel=0)
        {
            time+=seconds;
            var cursor=Shape(shape,tip);
            bool over=settings.OwnsPointer(tip,left);
            void Read()=>session.Sample(cursor,area,time,left,right,false,over,settings.Preferences,wheel);
            // Exercise both the update guard and a queued sample arriving after a stop.
            bool enabled=session.State.Active;
            bool invoked=false;
            session.Update(()=>{invoked=true;Read();});
            Check(invoked==enabled,label+" update guard");
            if(!enabled)Read();
            var f=session.Current;
            var scene=session.Scene;
            var model=session.Model;
            bool visible=enabled && expected.ShowsPet();
            bool separate=visible && !(expected==PointerKind.Hand && scene is {Hanging:>=.75f});
            if(!enabled)Check(f==default && model==default && !scene.HasValue,label+" stale session");
            else
            {
                Check(f.Kind==expected && f.Tip==new Vector2(tip.X,tip.Y) && model.Orange==f.Tip,label+" hotspot");
                Check(f.Input.Left==left && f.Input.Right==right && f.Wheel==wheel,label+" buttons");
                Check(f.Wrist.HasValue==(expected==PointerKind.Hand),label+" wrist lifetime");
                if(expected==PointerKind.Hand)
                {
                    Check(scene.HasValue && scene.Value.Input.Tip==f.Tip && scene.Value.Wrist==f.Wrist,label+" hand anchors");
                    if(f.Previous!=PointerKind.Hand)Check(f.Yaw==0,label+" initial rotation");
                }
            }
            if(!visible)Restored(label);
            else
            {
                Check(target.Armed && target.Changed && pet.Visible==separate && fruit.Visible &&
                    IsWindowVisible(fruit.Handle) && IsWindowVisible(pet.Handle)==separate,label+" layer mismatch");
                Check(WindowFromPoint(tip)==target.Handle,label+" covered hotspot");
                if(separate)Transparent(pet,Point.Round(new PointF(model.Doro.X,model.Doro.Y)));
                Transparent(fruit,tip);
                target.CheckMasks();
            }
            if(message!=0)
            {
                // The only receiver is the HWND we created above. This is not OS input.
                Check(WindowFromPoint(tip)==target.Handle,"wrong receiver");
                int data=(left?1:0)|(right?2:0)|(wheel<<16);
                SendMessage(target.Handle,message,data,Pack(tip));
                Check(receiver.Events.Count==++delivered && receiver.Events[^1]==(message,tip.X,tip.Y,data),
                    label+" duplicated or shifted message");
            }
            log.WriteLine(FormattableString.Invariant($"{++count},{time:F4},{label},{enabled},{shape},{f.Kind},{scene?.Cue},{f.Tip.X},{f.Tip.Y},{f.Wrist?.X:F4},{f.Wrist?.Y:F4},{left},{right},{wheel},{scene?.Clicks},{scene?.Scramble},{pet.Visible},{fruit.Visible},{target.Changed},{target.Armed},{receiver.Events.Count}"));
        }

        try
        {
            session.Command(DesktopTray.Pause,false);
            Check(session.State.Paused,"initial pause");
            Sample("initial-pause","Arrow",PointerKind.Unknown);
            Sample("ignored-link","Hand",PointerKind.Unknown,left:true);
            session.Command(DesktopTray.Pause,false);
            settings.Show();
            Check(settings.Visible && settings.OwnsPointer(tip,false),"settings coverage");
            using(var picture=Capture(settings))picture.Save(Path.Combine(folder,"beta-settings.png"),ImageFormat.Png);
            Sample("settings","Hand",PointerKind.Settings);
            Sample("settings-down","Arrow",PointerKind.Settings,left:true);
            settings.Hide();
            Sample("drag-out","Hand",PointerKind.Settings,left:true);
            Sample("drag-release","Hand",PointerKind.Settings);
            Sample("arrow","Arrow",PointerKind.Arrow);
            Save("橘子对准点击点");
            Sample("link","Hand",PointerKind.Hand);
            Sample("early-down","Hand",PointerKind.Hand,left:true,message:0x201);
            Sample("early-up","Hand",PointerKind.Hand,message:0x202);
            Check(session.Scene is {Cue:Cue.Brake,Clicks:0},"pre-grip tap counted");
            bool tilt=false,tap=false,leap=false;
            for(int k=0;k<210 && session.Scene?.Cue!=Cue.Hold;k++)
            {
                Sample("approach","Hand",PointerKind.Hand);
                var scene=session.Scene!.Value;
                if(!tilt && scene.Cue==Cue.Brake && scene.Elapsed>=.48f)
                {
                    Save("刹住脚步，歪头找橘子");tilt=true;
                }
                if(!tap && HandAct.ProbeStar(scene) && scene.Elapsed>.47f)
                {
                    Save("试着碰一下手腕");tap=true;
                }
                if(!leap && scene.Cue==Cue.Leap && scene.Elapsed>.17f)
                {
                    Save("张开前爪，跃向手腕");leap=true;
                }
            }
            Check(tilt && tap && leap && session.Scene is {Cue:Cue.Hold,Clicks:0,Scramble:false},"grip sequence");
            Check(fruit.Visible && !pet.Visible,"grip layers not combined");
            for(int i=0;i<5;i++)Sample("settle","Hand",PointerKind.Hand);
            Save("双爪抱住手腕");
            // Complete a turn at a stationary tip, then exercise clicks as it faces front.
            float peak=0;
            const double beforeClicks=20-19*.05;
            while(session.Current.HandSeconds<beforeClicks-1e-6)
            {
                Sample("turn","Hand",PointerKind.Hand,Math.Min(.25,beforeClicks-session.Current.HandSeconds));
                peak=Math.Max(peak,session.Scene!.Value.Speed);
                Check(session.Scene is {Cue:Cue.Hold,Clicks:0,Speed:<.0001f} && session.Current.SpeedH==0,
                    "stationary turn created motion");
            }
            Console.WriteLine($"Peak normalized round-trip drift {peak:R} H/s, raw speed 0");
            Sample("right-down","Hand",PointerKind.Hand,right:true,message:0x204);
            Sample("right-up","Hand",PointerKind.Hand,message:0x205);
            Sample("scroll","Hand",PointerKind.Hand,message:0x20a,wheel:120);
            Check(session.Scene is {Clicks:0,Cue:Cue.Hold},"right / wheel counted");
            for(int i=1;i<=5;i++)
            {
                Sample("press-"+i,"Hand",PointerKind.Hand,left:true,message:0x201);
                Check(session.Scene?.Clicks==i-1 && session.Current.Pressed==PointerButtons.Primary,"count on press");
                Sample("release-"+i,"Hand",PointerKind.Hand,message:0x202);
                Check(session.Scene is {Cue:Cue.Hold} held && held.Clicks==i && held.Scramble==(i==5)
                    && session.Current.Released==PointerButtons.Primary,"tap count "+i);
            }
            for(int i=0;i<6;i++)Sample("climb","Hand",PointerKind.Hand);
            Check(session.Scene is {Scramble:true,Clicks:5} && Math.Abs(session.Current.HandSeconds-20)<.01,"fifth tap");
            Save("轻点五次，蹬腿爬回");
            Sample("text","Text",PointerKind.Text);
            Check(session.Scene==null,"hidden grip");
            Sample("back-to-arrow","Arrow",PointerKind.Arrow);
            Check(session.Motion.Click.Hits==0 && session.Motion.Click.Misses==0 && session.Motion.TapCount==0,
                "carried-over orange gesture");
            session.Command(DesktopTray.Pause,false);
            Restored("pause");
            Sample("paused","Hand",PointerKind.Unknown);
            session.Command(DesktopTray.Pause,false);
            Sample("resumed","Hand",PointerKind.Hand);
            Check(session.Scene is {Cue:Cue.Brake,Clicks:0,Search:0,FingerYaw:0},"stale hand after resume");
            session.Command(DesktopTray.Quit,false);
            Restored("quit");
            Sample("after-quit","Arrow",PointerKind.Unknown);
            Check(delivered==15 && receiver.Events.Count==delivered,"receiver count");
            BetaPicture(folder,pictures);
            Console.WriteLine($"PASS beta desktop: {count} samples, {delivered} exact messages, settings drag, wrist, five taps, text, pause / resume / quit");
        }
        finally { session.Stop(); }
    });

    // Repaint sampled poses and grip masks. Never read a desktop image.
    static void BetaPicture(string folder,List<Preview> shots)
    {
        using var sheet=new Bitmap(1350,896,PixelFormat.Format32bppRgb);
        using var g=Graphics.FromImage(sheet);
        using var renderer=new Renderer();
        using var canvas=new PetCanvas();
        using var headline=new Font("Microsoft YaHei UI",34,FontStyle.Bold,GraphicsUnit.Pixel);
        using var caption=new Font("Microsoft YaHei UI",22,FontStyle.Bold,GraphicsUnit.Pixel);
        using var subtitle=new Font("Microsoft YaHei UI",18,FontStyle.Regular,GraphicsUnit.Pixel);
        using var dark=new SolidBrush(Color.FromArgb(62,44,66));
        using var muted=new SolidBrush(Color.FromArgb(114,95,113));
        using var rose=new SolidBrush(Color.FromArgb(177,56,90));
        using var cream=new SolidBrush(Color.FromArgb(255,245,235));
        using var stripe=new SolidBrush(Color.FromArgb(255,249,246));
        g.Clear(Color.White);
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.FillRectangle(cream,0,0,1350,94);
        g.DrawString("小手光标  ·  Doro 的第一次飞扑",headline,dark,35,24);
        g.DrawString("隔离桌面测试  /  按采样时刻重绘模型",subtitle,muted,993,39);
        for(int i=0;i<shots.Count;i++)
        {
            var shot=shots[i];
            int x=450*(i%3),y=94+365*(i/3);
            if(i%2==0)g.FillRectangle(stripe,x,y,450,365);
            var f=shot.Model;
            var saved=g.Save();
            var centre=(f.Doro+f.Orange)*.5f;
            g.TranslateTransform(x+225-MathF.Round(centre.X),y+(shot.Scene?.Cue==Cue.Hold?103:166)-MathF.Round(centre.Y));
            bool hand=shot.Input.Kind==PointerKind.Hand;
            var pointer=hand?renderer.DrawFinger(f,shot.Input.Yaw,shot.Input.Input.Left):renderer.Orange(f);
            var at=hand?renderer.Finger.Centre:f.Orange;
            bool paired=shot.Scene is {Hanging:>=.75f};
            if(paired)Renderer.PaintAt(g,pointer,at);
            var actor=shot.Scene is Shot s?canvas.Actor(renderer,s):canvas.Render(renderer,Presentation.ForDisplay(f));
            Renderer.PaintAt(g,actor,f.Doro);
            if(!paired)Renderer.PaintAt(g,pointer,at);
            g.Restore(saved);
            g.DrawString($"{i+1:00}",caption,rose,x+24,y+302);
            g.DrawString(shot.Label,caption,dark,x+70,y+302);
            g.DrawString($"{shot.Seconds:F2} 秒",subtitle,muted,x+348,y+306);
        }
        g.FillRectangle(cream,0,824,1350,72);
        g.DrawString("进入文字区立即隐藏。暂停时恢复原指针，继续后从头观察。退出后不再响应。",subtitle,dark,35,847);
        g.DrawString("模拟输入  ·  私有测试窗口",subtitle,muted,1080,847);
        sheet.Save(Path.Combine(folder,"beta-flow.png"),ImageFormat.Png);
    }
}
