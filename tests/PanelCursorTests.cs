using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using static DoroCursor.WindowQA;

namespace DoroCursor;

// Real but uninstalled cursors, drawn exclusively into local memory surfaces.
internal static class PanelCursorTests
{
    [DllImport("user32.dll")]
    static extern bool DrawIconEx(nint dc,int x,int y,nint icon,int w,int h,uint step,nint brush,int flags);
    [DllImport("gdi32.dll")] static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")] static extern nint SelectObject(nint dc,nint bitmap);
    [DllImport("gdi32.dll")] static extern uint GetPixel(nint dc,int x,int y);
    [DllImport("gdi32.dll")] static extern bool BitBlt(nint dst,int x,int y,int w,int h,nint src,int sx,int sy,uint op);

    // Cross several byte and WORD boundaries. Asymmetric shapes catch reflected masks.
    const int N=35;
    static uint Rgb(Color c)=>(uint)(c.R|(c.G<<8)|(c.B<<16));
    static void Classic(nint dst,DesktopCursor.Shape shape,int side)
    {
        const uint SrcAnd=0x008800c6,SrcInvert=0x00660046;
        nint src=DesktopCursor.Check(CreateCompatibleDC(dst));
        try
        {
            nint original=DesktopCursor.Check(SelectObject(src,shape.Mask));
            try
            {
                Check(BitBlt(dst,0,0,side,side,src,0,0,SrcAnd),"AND plane");
                DesktopCursor.Check(SelectObject(src,shape.Color));
                Check(BitBlt(dst,0,0,side,side,src,0,0,SrcInvert),"XOR plane");
            }
            finally { SelectObject(src,original); }
        }
        finally { DeleteDC(src); }
    }

    static uint[] Render(nint cursor,DesktopCursor.Shape shape,Color background,bool classic,int side)
    {
        using var canvas=new Bitmap(side,side,PixelFormat.Format32bppArgb);
        using(var g=Graphics.FromImage(canvas))g.Clear(background);
        nint dst=DesktopCursor.Check(CreateCompatibleDC(0));
        try
        {
            nint surface=DesktopCursor.Surface(canvas,false);
            try
            {
                nint original=DesktopCursor.Check(SelectObject(dst,surface));
                try
                {
                    if(classic)Classic(dst,shape,side);
                    else Check(DrawIconEx(dst,0,0,cursor,0,0,0,0,3),"DI_NORMAL");
                    uint[] pixels=new uint[side*side];
                    for(int i=0;i<pixels.Length;i++)
                    {
                        pixels[i]=GetPixel(dst,i%side,i/side);
                        Check(pixels[i]!=uint.MaxValue,"Memory pixel");
                    }
                    return pixels;
                }
                finally { SelectObject(dst,original); }
            }
            finally { DesktopCursor.DeleteObject(surface); }
        }
        finally { DeleteDC(dst); }
    }

    internal static int Run(string folder)=>InstanceTests.OnPrivateDesktop((_,_)=>{
        using var log=new StreamWriter(Path.Combine(folder,"panel-cursor.csv")){AutoFlush=true};
        log.WriteLine("format,cursor,path,background,hotX,hotY,transparentPixels,transparentChanged,blackInTransparent,semiPixels,semiChanged,opaquePixels,opaqueExact,semiBgr");
        foreach(var format in new[]{PixelFormat.Format32bppArgb,PixelFormat.Format32bppPArgb})
        {
            using var image=new Bitmap(N,N,format);
            image.SetPixel(0,0,Color.FromArgb(0,161,57,203));
            for(int y=3;y<=10;y++)
            for(int x=6;x<N;x++)image.SetPixel(x,y,Color.FromArgb(128,176,64,132));
            for(int y=15;y<=27;y++)
            for(int x=0;x<=23;x++)image.SetPixel(x,y,Color.FromArgb(255,218,79,34));
            foreach(string mode in new[]{"original","unaligned","panel"})
            {
                bool panel=mode!="original";
                int side=mode=="panel"?128:N,pad=side/2-N/2;
                nint cursor=mode switch {
                    "panel"=>PanelCursor.Make(image),"unaligned"=>PanelCursor.Unpadded(image),
                    _=>DesktopCursor.Make(image)
                };
                try
                {
                    Check(DesktopCursor.GetIconInfo(cursor,out var shape),"Panel cursor inspection");
                    try
                    {
                        Check(shape.Icon==0 && shape.HotX==side/2 && shape.HotY==side/2 &&
                            shape.Color!=0 && shape.Mask!=0,"Panel cursor hotspot / planes");
                        foreach(bool classic in new[]{false,true})
                        {
                            uint? whiteSample=null;
                            foreach(var bg in new[]{Color.White,Color.FromArgb(29,36,55)})
                            {
                                var pixels=Render(cursor,shape,bg,classic,side);
                                int clear=0,changed=0,black=0,semi=0,tinted=0,solid=0,exact=0;
                                for(int i=0;i<pixels.Length;i++)
                                {
                                    int x=i%side-pad,y=i/side-pad;
                                    var source=(uint)x<N && (uint)y<N ? image.GetPixel(x,y) : Color.Transparent;
                                    if(source.A==0){
                                        clear++;
                                        if(pixels[i]!=Rgb(bg))changed++;
                                        if(pixels[i]==0)black++;
                                    }else if(source.A==255){
                                        solid++;
                                        if(pixels[i]==Rgb(source))exact++;
                                    }else{
                                        semi++;
                                        if(pixels[i]!=Rgb(bg))tinted++;
                                    }
                                }
                                uint sample=pixels[(pad+5)*side+pad+9];
                                log.WriteLine($"{format},{mode},{(classic?"AND-XOR":"DI_NORMAL")},{(bg==Color.White?"white":"dark")},{shape.HotX},{shape.HotY},{clear},{changed},{black},{semi},{tinted},{solid},{exact},{sample:X6}");
                                if(panel)Check(changed==0 && black==0,"Panel cursor modified transparent pixels");
                                if(!panel && classic)Check(black>0,"Original fallback did not reproduce black pixels");
                                Check(clear==side*side-544 && semi==232 && tinted==semi && solid==312 && exact==solid,"Lost cursor artwork");
                                if(panel && !classic)
                                {
                                    static int Blend(int c,int b)=>(128*c+127*b+127)/255;
                                    Check(Math.Abs((int)(sample&255)-Blend(176,bg.R))<=2 &&
                                        Math.Abs((int)(sample>>8&255)-Blend(64,bg.G))<=2 &&
                                        Math.Abs((int)(sample>>16&255)-Blend(132,bg.B))<=2,"Unexpected alpha blend");
                                }
                                if(whiteSample.HasValue && panel && !classic)
                                    Check(sample!=whiteSample.Value,"Semi-transparent artwork lost alpha");
                                whiteSample=sample;
                            }
                        }
                    }
                    finally
                    {
                        if(shape.Mask!=0)DesktopCursor.DeleteObject(shape.Mask);
                        if(shape.Color!=0)DesktopCursor.DeleteObject(shape.Color);
                    }
                }
                finally { DesktopCursor.DestroyIcon(cursor); }
            }
        }
    });
}
