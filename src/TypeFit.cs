using System.Drawing.Text;
namespace DoroCursor;

internal readonly record struct TypeFit(float Size,float Width,float Height)
{
    // Values are pixel measurements, no font/brush/bitmap handles are cached.
    readonly record struct Key(UiLanguage Language,string Text,float Size,bool Bold,int Width);
    [ThreadStatic] static Dictionary<Key,TypeFit>? cache;
    internal static Font Font(UiLanguage language,float size,bool bold)
    {
        string family=language switch
        {
            UiLanguage.English=>"Segoe UI", UiLanguage.Japanese=>"Yu Gothic UI", _=>"Microsoft YaHei UI"
        };
        return new Font(family,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
    }

    internal static TypeFit Measure(UiLanguage language,string text,float size,bool bold,int wrapWidth=0)
    {
        var key=new Key(language,text,size,bold,wrapWidth);
        cache??=new();
        if(cache.TryGetValue(key,out var found))return found;
        using var surface=new Bitmap(1,1);
        using var g=Graphics.FromImage(surface);
        g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        using var font=Font(language,size,bold);
        using var format=new StringFormat(StringFormat.GenericTypographic)
            {FormatFlags=wrapWidth>0?StringFormatFlags.LineLimit:StringFormatFlags.NoWrap};
        var bounds=g.MeasureString(text,font,new SizeF(wrapWidth>0?wrapWidth:16384,16384),format);
        if(cache.Count>=1024)cache.Clear();
        return cache[key]=new(size,bounds.Width,bounds.Height);
    }

    internal static TypeFit Fit(UiLanguage language,string text,float size,bool bold,float width,float height,bool wrap=false)
    {
        int line=wrap?Math.Max(1,(int)width-2):0;
        var fit=Measure(language,text,size,bold,line);
        while((fit.Width>width-1||fit.Height>height-1)&&size>7)
        {
            size-=.5f;
            fit=Measure(language,text,size,bold,line);
        }
        return fit;
    }

    internal void Draw(Graphics g,UiLanguage language,string text,bool bold,Color color,RectangleF rect,
        StringAlignment align=StringAlignment.Center,bool wrap=false)
    {
        using var font=Font(language,Size,bold);
        using var brush=new SolidBrush(color);
        using var format=new StringFormat(StringFormat.GenericTypographic)
        {
            FormatFlags=wrap?StringFormatFlags.LineLimit:StringFormatFlags.NoWrap,
            Alignment=align, LineAlignment=StringAlignment.Center
        };
        g.DrawString(text,font,brush,rect,format);
    }
}
