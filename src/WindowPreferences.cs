using System.Text.Json;

namespace DoroCursor;

// Deliberately separate from the legacy four/six numbers and the Run key.
// A test or preview with only ISettingsStore has no window storage at all.
internal interface IWindowStore
{
    WindowPreferences? ReadWindow();
    void WriteWindow(WindowPreferences value);
}

internal sealed record WindowPreferences(Rectangle Bounds,int Dpi,bool Maximized)
{
    internal string Serialize()=>JsonSerializer.Serialize(new[]{
        Bounds.X,Bounds.Y,Bounds.Width,Bounds.Height,Dpi,Maximized?1:0});

    internal static WindowPreferences? Parse(string? text)
    {
        if(string.IsNullOrWhiteSpace(text)||text.Length>256)return null;
        try
        {
            if(JsonSerializer.Deserialize<int[]>(text) is not [var x,var y,var w,var h,var dpi,var state] ||
               x is <-1000000 or >1000000 || y is <-1000000 or >1000000 ||
               w is <1 or >65536 || h is <1 or >65536 || dpi is <48 or >960 || state is not (0 or 1))
                return null;
            return new(new Rectangle(x,y,w,h),dpi,state==1);
        }
        catch(JsonException) { return null; }
    }

    internal static Size Minimum(Rectangle work,int dpi)=>
        new(Math.Min(work.Width,800*dpi/96),Math.Min(work.Height,600*dpi/96));

    // Positions are physical virtual-screen coordinates (including negative
    // origins). Preserve logical dimensions when the monitor DPI has changed.
    internal static Rectangle Fit(WindowPreferences? last,Rectangle work,int dpi)
    {
        var min=Minimum(work,dpi);
        Rectangle before=last?.Bounds??new Rectangle(0,0,1040,720);
        double ratio=dpi/(double)(last?.Dpi??96);
        int w=Math.Clamp((int)Math.Round(before.Width*ratio),min.Width,work.Width);
        int h=Math.Clamp((int)Math.Round(before.Height*ratio),min.Height,work.Height);
        if(last==null||!work.IntersectsWith(before))
            return new(work.X+(work.Width-w)/2,work.Y+(work.Height-h)/2,w,h);
        return new(Math.Clamp(before.X,work.Left,work.Right-w),Math.Clamp(before.Y,work.Top,work.Bottom-h),w,h);
    }
}
