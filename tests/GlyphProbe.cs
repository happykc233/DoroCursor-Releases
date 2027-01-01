using System.Runtime.InteropServices;
namespace DoroCursor;

internal static class GlyphProbe
{
    [DllImport("gdi32.dll")] static extern nint SelectObject(nint dc,nint obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint obj);
    [DllImport("gdi32.dll",CharSet=CharSet.Unicode)] static extern uint GetGlyphIndices(nint dc,string text,int count,[Out] ushort[] glyphs,uint flags);
    internal static void Report(TextWriter log)
    {
        using var surface=new Bitmap(1,1);
        using var g=Graphics.FromImage(surface);
        foreach(UiLanguage language in Enum.GetValues<UiLanguage>())
        foreach(bool bold in new[]{true,false})
        {
            string text=string.Concat(TextCatalog.Translations.Keys.Select(k=>TextCatalog.Fmt(language,k)));
            for(int i=0;i<HandGallery.First+ActionDemo.PerGroup;i++)
            {
                var item=ActionCatalog.Get(language,i);
                text+=item.Name+item.How+item.Detail;
            }
            string chars=new(text.Distinct().Where(c=>!char.IsWhiteSpace(c)).ToArray());
            using var font=TypeFit.Font(language,16,bold);
            var glyphs=new ushort[chars.Length];
            nint native=font.ToHfont(),dc=g.GetHdc(),old=SelectObject(dc,native);
            try
            {
                uint count=GetGlyphIndices(dc,chars,chars.Length,glyphs,1);
                string missing=new(chars.Where((_,i)=>glyphs[i]==0xffff).ToArray());
                WindowQA.Check(count==chars.Length&&missing.Length==0,$"Missing glyphs in {font.Name}: {missing}");
                log.WriteLine($"{language} {font.Name} {(bold?"bold":"regular")}: {count} chars, unmapped in primary font: {missing.Length} {missing}");
            }
            finally
            {
                SelectObject(dc,old);
                g.ReleaseHdc(dc);
                DeleteObject(native);
            }
        }
    }
}
