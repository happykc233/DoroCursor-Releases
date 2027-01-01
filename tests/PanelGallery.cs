using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace DoroCursor;

// Draw the actual private handles over a neutral panel, never capture the screen.
internal sealed class PanelGallery : IDisposable
{
    [DllImport("user32.dll")] static extern bool DrawIconEx(nint dc,int x,int y,nint icon,int w,int h,uint step,nint brush,int flags);
    readonly Bitmap sheet=new(680,354,PixelFormat.Format32bppRgb);
    public void Add(nint icon,int index)
    {
        using var g=Graphics.FromImage(sheet);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var title=new Font("Microsoft YaHei UI",22,FontStyle.Bold,GraphicsUnit.Pixel);
        using var sub=new Font("Microsoft YaHei UI",16,FontStyle.Regular,GraphicsUnit.Pixel);
        using var bg=new SolidBrush(Color.FromArgb(31,33,42));
        using var card=new SolidBrush(Color.FromArgb(47,50,62));
        using var dim=new SolidBrush(Color.FromArgb(189,193,210));
        using var coral=new SolidBrush(Color.FromArgb(255,181,200));
        using var div=new Pen(Color.FromArgb(75,78,92),1);
        int x=340*index;
        string label=index==0?"橘子":"小手";
        g.FillRectangle(bg,x,0,340,354);
        g.DrawString("0"+(index+1),sub,coral,x+22,21);
        g.DrawString(label,title,Brushes.White,x+58,14);
        g.FillRectangle(card,x+20,64,300,232);
        for(int i=1;i<=3;i++)g.DrawLine(div,x+32,64+58*i,x+305,64+58*i);
        g.DrawString(index==0?"备用显示 · 普通区":"备用显示 · 链接区",sub,dim,x+22,311);
        g.DrawString("DORO   /   2.1.3",sub,dim,x+192,311);
        int px=x+174,py=174;
        nint dc=g.GetHdc();
        try{WindowQA.Check(DrawIconEx(dc,px-PanelSprite.Hotspot,py-PanelSprite.Hotspot,icon,0,0,0,0,3),"Preview cursor");}
        finally{g.ReleaseHdc(dc);}
    }
    public void Save(string folder)=>sheet.Save(Path.Combine(folder,"panel.png"),ImageFormat.Png);
    public void Dispose()=>sheet.Dispose();
}
