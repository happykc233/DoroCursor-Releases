using System.Numerics;
using System.Drawing.Imaging;
using static System.MathF;

namespace DoroCursor;

internal static class ContrastTests
{
    static void Check(bool ok,string text)
    {
        if(!ok)throw new InvalidDataException("09 "+text);
    }
    public static int Run(string folder)
    {
        using var renderer=new Renderer();
        using var info=new StreamWriter(Path.Combine(folder,"contrast.txt")){AutoFlush=true};
        void Report(string message){Console.WriteLine(message);info.WriteLine(message);}
        CheckContrast(folder,renderer,Report);
        CheckGrip(folder,renderer,Report);
        return 0;
    }

    static double Contrast(Color pixel,bool white)
    {
        static double Channel(double x)=>x<=.04045?x/12.92:Math.Pow((x+.055)/1.055,2.4);
        double y=.2126*Channel(pixel.R/255d)+.7152*Channel(pixel.G/255d)+.0722*Channel(pixel.B/255d);
        return white?1.05/(.05+y):(.05+y)/.05;
    }

    static void CheckContrast(string folder,Renderer r,Action<string> report)
    {
        using var csv=new StreamWriter(Path.Combine(folder,"contrast.csv"));
        csv.WriteLine("width,opacityPercent,angleDeg,pressed,background,variant,tipAlpha,tipContrast,contrastAtYPlus2");
        using var sheet=new Bitmap(1390,992);
        using var g=Graphics.FromImage(sheet);
        g.Clear(Color.FromArgb(245,239,241));
        using var font=new Font("Microsoft YaHei UI",16,FontStyle.Bold,GraphicsUnit.Pixel);
        using var ink=new SolidBrush(Color.FromArgb(86,47,65));
        g.DrawString("小手可见度    |    左侧白底，右侧黑底。每组从左至右为指针宽 16、30、64，旁边为同一指尖的 5 倍放大。",font,ink,22,19);
        string[] names=["A   沿用设置","B   整体至少 70%","C   保护指尖"];
        using var sample=new Bitmap(156,138);
        using var back=Graphics.FromImage(sample);
        int[] widths=[16,30,64];
        foreach(int alpha in new[]{20,70,100}){
            float opacity=alpha/100f;
            double[,] min=new double[3,2],max=new double[3,2];
            for(int j=0;j<3;j++)for(int k=0;k<2;k++)min[j,k]=double.PositiveInfinity;
            for(int col=0;col<widths.Length;col++)
            for(int i=0;i<16;i++)
            foreach(bool pressed in new[]{false,true}){
                int width=widths[col],h=HandAnchors.Size(width);
                var f=new Frame(default,default,default,h,width,opacity);
                float yaw=Tau*i/16;
                using var a=(Bitmap)r.Finger.Draw(f,yaw,r.FrontHeight,pressed,opacity:opacity).Clone();
                using var b=(Bitmap)r.Finger.Draw(f,yaw,r.FrontHeight,pressed,opacity:Max(opacity,.7f)).Clone();
                using var c=(Bitmap)r.DrawFinger(f,yaw,pressed).Clone();
                var full=r.Finger.Draw(f,yaw,r.FrontHeight,pressed);
                int x=a.Width/2,y=a.Height/2-(int)r.Finger.Centre.Y;

                Check(c.GetPixel(x,y).A==full.GetPixel(x,y).A && c.GetPixel(x,y+7)==a.GetPixel(x,y+7),"local protection");
                Bitmap[] variants=[a,b,c];
                for(int j=0;j<3;j++)
                for(int k=0;k<2;k++){
                    bool white=k==0;
                    back.Clear(white?Color.White:Color.Black);
                    back.DrawImageUnscaled(variants[j],55-x,9-y);
                    double ratio=Contrast(sample.GetPixel(55,9),white);
                    double inner=Contrast(sample.GetPixel(55,11),white);
                    min[j,k]=Math.Min(min[j,k],ratio);
                    max[j,k]=Math.Max(max[j,k],ratio);
                    csv.WriteLine(FormattableString.Invariant($"{width},{alpha},{i*22.5f},{pressed},{(white?"white":"black")},{(char)('A'+j)},{variants[j].GetPixel(x,y).A},{ratio:F5},{inner:F5}"));
                    if(i!=0 || pressed || alpha==100)continue;
                    int top=63+((alpha==20?0:3)+j)*153;
                    int left=182+600*k+197*col;
                    if(k==0 && col==0){
                        g.DrawString(names[j],font,ink,22,top+37);
                        g.DrawString($"设置 {alpha}%",font,ink,22,top+68);
                    }
                    g.FillRectangle(white?Brushes.White:Brushes.Black,left,top,197,141);
                    g.DrawImageUnscaled(sample,left,top);
                    for(int py=0;py<11;py++)
                    for(int px=0;px<11;px++){
                        using var brush=new SolidBrush(sample.GetPixel(50+px,7+py));
                        g.FillRectangle(brush,left+132+5*px,top+14+5*py,5,5);
                    }
                    g.DrawRectangle(Pens.Gray,left+131,top+13,56,56);
                }
            }
            for(int j=0;j<3;j++)
                report(FormattableString.Invariant($"alpha {alpha}% {(char)('A'+j)} hotspot ratio white {min[j,0]:F3}..{max[j,0]:F3}, black {min[j,1]:F3}..{max[j,1]:F3}"));
            for(int k=0;k<2;k++)Check(min[2,k]>=min[1,k] && min[1,k]>=min[0,k],"contrast regression");
        }
        sheet.Save(Path.Combine(folder,"contrast.png"),ImageFormat.Png);
    }

    static void CheckGrip(string folder,Renderer r,Action<string> report)
    {
        using var log=new StreamWriter(Path.Combine(folder,"paws.csv"));
        log.WriteLine("height,width,fingerSize,angleDeg,pressed,paw0GapPx,paw1GapPx,wristErrorPx");
        using var canvas=new PetCanvas();
        using var sheet=new Bitmap(5*255,4*376);
        using var g=Graphics.FromImage(sheet);
        g.Clear(Color.FromArgb(255,241,228));
        using var title=new Font("Microsoft YaHei UI",15,FontStyle.Bold,GraphicsUnit.Pixel);
        using var ink=new SolidBrush(Color.FromArgb(95,52,72));
        int column=0;
        foreach(var (h,w) in new[]{(48,16),(48,64),(90,30),(180,16),(180,64)}){
            int size=HandAnchors.Size(w);
            var prefs=new CursorPreferences(Height:h,Width:w,Opacity:100);
            var track=new PointerTrack();
            var timeline=new HandTimeline(20);
            Vector2 tip=new(-480,320);
            Rectangle bounds=new(-1200,-100,1440,1000);
            Shot s=default;
            float error=0;
            for(int i=0;i<1280;i++){
                var sample=track.Record(new(tip,bounds,i/120d,false),PointerKind.Hand,h,w);
                var model=timeline.Step(sample,prefs);
                Check(model.Orange==tip && model.DoroHeight==h && model.OrangeWidth==w,"size or hotspot");
                if(timeline.Scene is { Cue:Cue.Hold } shot){
                    error=Max(error,Vector2.Distance(shot.Wrist,model.Doro-shot.Grip.Offset*h));
                    if(shot.Elapsed>.85f){s=shot;break;}
                }
            }
            Check(s.Cue==Cue.Hold && error<.001f,"catch or wrist");
            float gap=0;
            int detached=0;
            for(int i=0;i<16;i++)
            foreach(bool pressed in new[]{false,true}){
                float yaw=Tau*i/16;
                var wrist=tip+HandAnchors.Offset(yaw,size);
                var f=s.Model with { Doro=wrist+s.Grip.Offset*h };
                var sample=s with { Model=f,Input=s.Input with {Left=pressed},Wrist=wrist,BodyYaw=yaw,FingerYaw=yaw };
                var hand=r.DrawFinger(f,yaw,pressed);
                var pet=canvas.Actor(r,sample);
                var distances=r.PawDistance(f);
                float worst=Max(distances.L,distances.R);
                gap=Max(gap,worst);
                if(worst>1)detached++;
                log.WriteLine(FormattableString.Invariant($"{h},{w},{size},{i*22.5f},{pressed},{distances.L:F4},{distances.R:F4},{error:F6}"));
                if(pressed || i%4!=0)continue;
                int x=255*column,y=376*(i/4);
                var offset=new Vector2(x+127-Round(wrist.X),y+46-tip.Y);
                g.DrawString($"Doro {h}   指针 {w}   {i*22.5f}°",title,ink,x+16,y+8);
                Renderer.PaintAt(g,hand,r.Finger.Centre+offset);
                Renderer.PaintAt(g,pet,f.Doro+offset);
            }
            report(FormattableString.Invariant($"Doro {h}, width {w}, size {size}, wrist error {error:F6} px, max projected gap {gap:F3} px, >1px {detached}/32"));
            Check(gap<=1,"detached front paw");
            column++;
        }
        sheet.Save(Path.Combine(folder,"sizes.png"),ImageFormat.Png);
    }
}

internal sealed partial class Renderer
{
    // Compare projected vertices on each original front sole with the visible
    // hand silhouette. A positive separation is a screen-space warning, not
    // a claim about physical contact between two triangulated surfaces.
    internal (float L,float R) PawDistance(Frame f)
    {
        var hand=Finger.Buffer.Image;
        var spans=new List<(int L,int R,int Y)>();
        int x0=(int)Round(Finger.Centre.X)-hand.Width/2;
        int y0=(int)Round(Finger.Centre.Y)-hand.Height/2;
        for(int y=0;y<hand.Height;y++)
        {
            int start=-1;
            for(int x=0;x<=hand.Width;x++){
                bool visible=x<hand.Width && hand.GetPixel(x,y).A>=64;
                if(visible && start<0)start=x;
                if(!visible && start>=0){
                    spans.Add((x0+start,x0+x-1,y0+y));
                    start=-1;
                }
            }
        }
        float[] min=[float.PositiveInfinity,float.PositiveInfinity];
        float scale=bodyRaster.Samples,c=(bodyRaster.Side*scale-1)*.5f;
        for(int i=0;i<weights.Length;i++){
            var joint=weights[i];
            if(joint.Paw>=2 || joint.Sole<.70f || min[joint.Paw]==0)continue;
            var point=bodyRaster.Screen[i].Point;
            float x=Round(f.Doro.X)+(point.X-c)/scale,y=Round(f.Doro.Y)+(point.Y-c)/scale;
            foreach(var row in spans){
                float dx=Max(0,Max(row.L-.5f-x,x-row.R-.5f)),dy=Max(0,Abs(y-row.Y)-.5f);
                min[joint.Paw]=Min(min[joint.Paw],dx*dx+dy*dy);
            }
        }
        return(Sqrt(min[0]),Sqrt(min[1]));
    }
}
