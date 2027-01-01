using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using static DoroCursor.WindowQA;
namespace DoroCursor;

internal static partial class HandTests
{
    [DllImport("user32.dll")]
    static extern bool DrawIconEx(nint dc,int x,int y,nint icon,int width,int height,uint step,nint brush,int flags);

    static void Replay(string folder,Renderer renderer,Target target,DesktopOutput output,DesktopLayer pet,DesktopLayer fruit)
    {
        var session=new DesktopSession(output,20);
        var prefs=new CursorPreferences(132,44);
        Rectangle bounds=new(0,0,760,500);
        using var trace=new StreamWriter(Path.Combine(folder,"frames.csv"));
        trace.WriteLine("ms,source,x,y,left,right,wheel,settings,command,expected,actual,previous,pressed,released,pxDeltaX,pxDeltaY,speedH,secondsInHand,yawRadians,wristX,wristY,petWindow,fruitWindow,replaced,bodyX,bodyY,screenX,screenY,screenWidth,screenHeight,H,orangeWidth");
        using var route=new StreamReader(typeof(HandTests).Assembly.GetManifestResourceStream("HandRoute.csv")!);
        route.ReadLine();
        using var canvas=new PetCanvas();
        var captures=new List<object>();
        while(route.ReadLine() is string line)
        {
            var col=line.Split(',');
            int ms=int.Parse(col[0]),x=int.Parse(col[2]),y=int.Parse(col[3]),wheel=int.Parse(col[6]);
            string source=col[1],command=col[8],expected=col[9];
            bool left=col[4]=="1",right=col[5]=="1",settings=col[7]=="1";
            var cursor=Shape(source,new(x,y));
            if(command!="-")session.Command(command switch {
                "Pause"=>DesktopTray.Pause,"Quit"=>DesktopTray.Quit,"Lock"=>DesktopTray.Lock,"Unlock"=>DesktopTray.Unlock,
                "Sleep"=>DesktopTray.Sleep,"Wake"=>DesktopTray.Wake,_=>throw new InvalidDataException(command)},left);
            session.Update(()=>session.Sample(cursor,bounds,ms*.001,left,right,false,settings,prefs,wheel));
            var f=session.Current;
            bool active=session.State.Active;
            var actual=active?f.Kind.ToString():"Inactive";
            bool visible=IsWindowVisible(pet.Handle),overlay=IsWindowVisible(fruit.Handle);
            Check(actual==expected && visible==(expected is "Hand" or "Arrow"),$"{ms} {actual} expected {expected}");
            Check(target.Changed==visible&&overlay==visible && target.Armed==target.Changed,"Stale fruit at "+ms);
            if(active)
            {
                Check(f.Input.Position==new Vector2(x,y) && session.Model.Orange==f.Tip && f.Input.Bounds==bounds,"Position");
                Check(f.Input.Left==left&&f.Input.Right==right&&f.Wheel==wheel,"Buttons");
                Check((f.Kind==PointerKind.Hand)==f.Wrist.HasValue,"Wrist lifetime");
                if(f.Kind==PointerKind.Hand && f.Previous!=f.Kind)
                    Check(f.HandSeconds==0&&f.Yaw==0,"Re-entry not facing forward");
                if(!visible)Check(!session.Motion.Attached&&!session.Motion.Click.Holding&&f.SpeedH==0,"Hidden state");
            }
            else Check(f==default&&f.SpeedH==0&&session.Model==default,"Inactive session resurrected");
            if(ms==400)Check(f.Previous==PointerKind.Hand&&f.Delta==new Vector2(42,-4)&&
                f.Released==PointerButtons.Primary&&f.SpeedH>15,"Lost last segment on simultaneous release");
            if(ms==510)Check(f.Released==PointerButtons.Secondary&&f.Wheel==-120,"Secondary edge lost");
            Check(session.Motion.Click.Hits+session.Motion.Click.Misses==0,"Stale click");
            var model=session.Model;
            trace.WriteLine($"{line},{actual},{f.Previous},{(int)f.Pressed},{(int)f.Released},{f.Delta.X},{f.Delta.Y},{f.SpeedH:F6},{f.HandSeconds:F6},{f.Yaw:F6},{f.Wrist?.X:F4},{f.Wrist?.Y:F4},{visible},{overlay},{target.Changed},{model.Doro.X:F3},{model.Doro.Y:F3},0,0,760,500,132,44");
            // Render the same surfaces into a local measuring grid. No desktop capture.
            using var image=new Bitmap(640,320,PixelFormat.Format32bppRgb);
            using(var g=Graphics.FromImage(image))
            {
                g.Clear(Color.FromArgb(250,248,242));
                using var grid=new SolidBrush(Color.FromArgb(219,217,205));
                for(int i=16;i<640;i+=24)for(int j=16;j<320;j+=24)g.FillRectangle(grid,i,j,2,2);
                void Place(Bitmap b,Vector2 centre)=>g.DrawImageUnscaled(b,(int)MathF.Round(centre.X)-b.Width/2,(int)MathF.Round(centre.Y)-b.Height/2);
                if(visible)Place(canvas.Render(renderer,Presentation.ForDisplay(model)),model.Doro);
                if(actual=="Hand"){
                    var img=renderer.DrawFinger(model,f.Yaw,f.Input.Left);
                    Place(img,renderer.Finger.Centre);
                }
                else if(target.Changed)
                {
                    var orange=renderer.Orange(model);
                    target.CheckMasks();
                    Place(orange,model.Orange);
                }
                else if(cursor.Flags==1&&cursor.Handle>0)
                {
                    if(source=="Text" || source=="Cross")
                    {
                        using var background=new SolidBrush(Color.FromArgb(61,84,90));
                        g.FillRectangle(background,x-62,y-28,124,56);
                    }
                    Check(DesktopCursor.GetIconInfo(cursor.Handle,out var info),"Read native hotspot");
                    try
                    {
                        nint dc=g.GetHdc();
                        try { Check(DrawIconEx(dc,x-info.HotX,y-info.HotY,cursor.Handle,0,0,0,0,3),"Native glyph"); }
                        finally { g.ReleaseHdc(dc); }
                    }
                    finally
                    {
                        DesktopCursor.DeleteObject(info.Mask);
                        if(info.Color!=0)DesktopCursor.DeleteObject(info.Color);
                    }
                }
            }
            using var png=new MemoryStream();
            image.Save(png,ImageFormat.Png);
            captures.Add(new {ms,source,x,y,left,right,wheel,command,actual,visible,
                orange=actual=="Arrow",wristX=f.Wrist?.X,wristY=f.Wrist?.Y,image=Convert.ToBase64String(png.ToArray())});
            if(ms is 160 or 210 or 560 or 2240)File.WriteAllBytes(Path.Combine(folder,$"frame-{ms}.png"),png.ToArray());
        }
        var data=JsonSerializer.Serialize(captures);
        File.WriteAllText(Path.Combine(folder,"replay.html"),ReplayPage.Replace("/*frames*/",data));
        Console.WriteLine($"PASS {captures.Count} switch frames, seed=20, H=132, width=44");
    }

    const string ReplayPage="""
<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>小手光标 · 切换回放</title>
<style>
*{box-sizing:border-box}body{margin:0;background:#f4f2eb;color:#30382f;font:16px/1.6 "Microsoft YaHei",sans-serif}
main{max-width:752px;padding:28px clamp(16px,4vw,44px);margin:2vh auto;background:white;border-radius:24px}
h1{font-size:28px;margin:2px 0}p{margin:6px 0 16px}small,footer{color:#606e63;font-size:14px}
section{position:relative;overflow:hidden;border-radius:16px;border:1px solid #e4e0d6}
img{display:block;width:100%}#mark{position:absolute;border:1px solid #d45023;border-radius:50%;width:16px;height:16px;transform:translate(-50%,-50%)}
#mark::after{content:"";position:absolute;top:5px;left:5px;width:4px;height:4px;background:#d45023;border-radius:50%}
header,nav{display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap}
nav{justify-content:start;margin:8px 0 16px}button{background:#edf2ec;border:none;border-radius:10px;padding:9px 14px;font:inherit;color:#284e3b;cursor:pointer}
button:hover{background:#e1ebdf}#play{color:white;background:#296048}button:focus-visible{outline:3px solid #e48029}
input[type=range]{width:100%;margin:18px 0 4px}input{accent-color:#296048}label{margin-left:auto;font-size:14px}
#note{min-height:3.2em}#count,#values{font-variant-numeric:tabular-nums}#values{font-size:14px;background:#f4f6f2;padding:10px 12px;border-radius:10px}
footer{margin-top:16px}b{color:#296048}
</style>
<main><noscript>请允许浏览器运行本地脚本来播放回放，或查看同目录的逐帧图片。</noscript><header><small>DORO　/　小手光标　01</small><small id="count"></small></header>
<h1 id="heading"></h1><p id="note"></p>
<section><img id="scene" alt="独立窗口的逐帧重绘"><span id="mark" hidden></span></section>
<input aria-label="选取帧" id="seek" type="range" min="0" value="3">
<nav><button id="play">慢放</button><button id="prev">上一帧</button><button id="next">下一帧</button>
<label><input type="checkbox" id="show"> 标出点击点</label></nav>
<div id="values"></div>
<footer>这是隔离测试数据的逐帧重绘。每帧停留约半秒，右上角显示原始时间。未知或模拟的拖放图标只标名称。回放不读取鼠标，也不更改 Windows 指针。</footer></main>
<script>
const frames=/*frames*/;
const by=id=>document.getElementById(id),seek=by("seek"),mark=by("mark"),play=by("play");
const names={Arrow:"箭头",Hand:"链接手形",Text:"文字",Cross:"十字",Wait:"等待",Busy:"忙碌",Resize:"调整大小",Hidden:"系统隐藏",Suppressed:"系统抑制",Missing:"读取失败",Unknown:"未知图标",Move:"文件移动",Copy:"文件复制",No:"禁止放下"};
let timer=null;seek.max=frames.length-1;
function draw(n){
 seek.value=n;let i=+seek.value,f=frames[i];by("scene").src="data:image/png;base64,"+f.image;
 by("count").textContent=(i+1)+" / "+frames.length+"　·　"+f.ms+" 毫秒";
 by("heading").textContent=names[f.source]+"　"+(f.orange?"橘子跟随":f.visible?"Doro 留在画面里":"交还系统");
 by("note").textContent=f.ms===400?"移动、松开和切回箭头发生在同一帧，保留向右 42、向上 4 像素的位移。":
 f.actual==="Inactive"?(f.ms>=2460?"退出后不会再出现。":"手动暂停中。解锁和唤醒都不会取消暂停。"):
 f.actual==="Settings"?"从设置窗口开始的拖动，移出后仍由设置窗口处理。":
 f.orange?"橘子中心对准系统点击点，Doro 沿用原来的追赶动作。":
 f.visible?"立体手指绕指尖转动，Doro 留在画面里。":"隐藏 Doro 和橘子，让系统处理当前指针。";
 by("values").textContent="点击点 ("+f.x+", "+f.y+")　"+(f.left?"主键按住":f.right?"副键按住":"按键松开")+(f.wheel?"　滚轮 "+f.wheel:"")+(f.wristX==null?"":"　参考腕点 ("+f.wristX.toFixed(1)+", "+f.wristY.toFixed(1)+")");
 mark.hidden=!by("show").checked;mark.style.left=(f.x/6.4)+"%";mark.style.top=(f.y/3.2)+"%";
}
function stop(){clearInterval(timer);timer=null;play.textContent="慢放"}
play.onclick=()=>{if(timer){stop();return}if(+seek.value===+seek.max)draw(0);play.textContent="暂停";timer=setInterval(()=>{draw(+seek.value+1);if(+seek.value===+seek.max)stop()},520)};
by("prev").onclick=()=>{stop();draw(+seek.value-1)};by("next").onclick=()=>{stop();draw(+seek.value+1)};
seek.oninput=()=>{stop();draw(+seek.value)};by("show").onchange=()=>draw(+seek.value);draw(3)
</script></html>
""";
}
