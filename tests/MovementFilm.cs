using System.Numerics;
using System.Drawing.Drawing2D;
using static DoroCursor.HandEngine;
namespace DoroCursor;

// Render the actual actor surfaces. No capture, polling, system settings or desktop cursor.
internal static partial class MovementFilm
{
    internal static int Run(string folder)
    {
        using var renderer=new Renderer();
        using var canvas=new PetCanvas();
        using var image=new Bitmap(960,600);
        using var title=new Font("Microsoft YaHei UI",23,FontStyle.Bold,GraphicsUnit.Pixel);
        using var small=new Font("Microsoft YaHei UI",16,FontStyle.Regular,GraphicsUnit.Pixel);
        using var ink=new SolidBrush(Color.FromArgb(72,42,63));
        using var rose=new SolidBrush(Color.FromArgb(171,52,86));
        using var card=new SolidBrush(Color.FromArgb(255,248,241));
        using var grid=new SolidBrush(Color.FromArgb(240,220,212));
        using var line=new Pen(Color.FromArgb(214,118,83),2);
        using var g=Graphics.FromImage(image);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        void Paint(Shot s,string heading,string note,Vector2[]? path=null)
        {
            g.Clear(Color.FromArgb(252,236,229));
            g.FillRoundedRectangle(card,new RectangleF(18,72,924,468),new SizeF(22,22));
            for(int x=40;x<925;x+=24)for(int y=88;y<532;y+=24)g.FillEllipse(grid,x,y,2,2);
            g.DrawString(heading,title,ink,29,23);
            g.DrawString("DORO   /   小手光标",small,rose,778,28);
            g.DrawString(note,small,ink,30,556);
            g.DrawString($"{s.Clock:F2} 秒",small,rose,840,556);
            g.TranslateTransform(-135,-50);
            if(path?.Length>1)g.DrawLines(line,path.Select(v=>new PointF(v.X,v.Y)).ToArray());
            var f=s.Model;
            var hand=s.Input.Hand?renderer.DrawFinger(f,s.FingerYaw,s.Input.Left):null;
            if(hand!=null && s.Hanging>=.75f)Renderer.PaintAt(g,hand,renderer.Finger.Centre);
            Renderer.PaintAt(g,canvas.Actor(renderer,s),f.Doro);
            if(hand!=null && s.Hanging<.75f)Renderer.PaintAt(g,hand,renderer.Finger.Centre);
            if(!s.Input.Hand)Renderer.PaintAt(g,renderer.Orange(f),f.Orange);
            g.ResetTransform();
            g.Flush();
        }
        using(var film=new ReplayEncoder(Path.Combine(folder,"pounce.mp4"),960,600,30))
        foreach(bool miss in new[]{false,true})
        {
            var sim=new HandEngine();
            Vector2 tip=Home-Palm;
            bool moved=false,slid=false;
            for(int i=0;i<1800;i++)
            {
                if(miss && !moved && sim.State==Cue.Leap && sim.T>.16f){tip.X+=151;moved=true;}
                var s=sim.Tick(new(tip));
                if(s.Cue==Cue.Miss)slid=true;
                if(s.Cue<=Cue.Search || (i%2!=0 && s.Cue!=Cue.Hold))continue;
                string note=s.Cue switch {
                    Cue.Probe=>"先试着碰两下手腕", Cue.Load=>"压低身子，准备起跳",
                    Cue.Leap=>"扑向旋转中的手腕",Cue.Miss=>"手指移开，扑空以后贴地滑行",
                    Cue.Follow=>"追近后直接蓄力",_=>"接触手腕"};
                Paint(s,miss?"02    /    扑空再追    ·    半速":"01    /    两次试探    ·    半速",note);
                film.Write(image);
                if(s.Cue==Cue.Hold){
                    if(miss!=slid)throw new InvalidDataException("Miss");
                    break;
                }
            }
            if(sim.State!=Cue.Hold)throw new InvalidDataException("No catch");
        }
        using(var film=new ReplayEncoder(Path.Combine(folder,"turn.mp4"),960,600,30))
        {
            var sim=new HandEngine();
            sim.ForceCatch(Home);
            for(int i=0;i<2400;i++){
                var s=sim.Tick(new(Home-Palm));
                if(i%4!=0)continue;
                Paint(s,"03    /    抱紧手腕    ·    实时",$"保持指尖不动，观察双爪、发尾与翅膀    {i*.15f:F1}°");
                film.Write(image);
            }
        }
        using(var film=new ReplayEncoder(Path.Combine(folder,"swing.mp4"),960,600,30))
        {
            var sim=new HandEngine();
            sim.ForceCatch(Home);
            var trail=new Queue<Vector2>();
            bool climbed=false;
            for(int i=0;i<1440;i++){
                float t=i*Dt;
                var v=t<4?new Vector2(MathF.Sin(t*MathF.Tau*.75f)*220,0):
                    t<6?new(0,MathF.Sin(t*MathF.Tau)*56):
                    t<9?new(65*MathF.Sin(t*MathF.Tau),65*(1-MathF.Cos(t*MathF.Tau))*.62f):Vector2.Zero;
                var tip=Home-Palm+v;
                bool left=i>=1104 && i<1224 && i%24<9;
                var s=sim.Tick(new(tip,true,left));
                climbed|=s.Scramble;
                if(i%4!=0)continue;
                trail.Enqueue(tip);
                if(trail.Count>30)trail.Dequeue();
                Paint(s,"04    /    摆动与五连点    ·    实时",
                    t<4?"左右换向，身体随惯性荡起":t<6?"上下移动，观察身体伸缩":t<9?"绕圈时手掌仍匀速转身":
                    s.Scramble?"第 5 下，蹬腿爬回去":climbed?"回到腕心":$"已松开 {s.Clicks} 次",trail.ToArray());
                film.Write(image);
            }
            if(!climbed)throw new InvalidDataException("No scramble");
        }
        return 0;
    }
}
