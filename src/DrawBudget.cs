namespace DoroCursor;

// At the normal icon size one worker can finish before the next refresh.
// Avoid waking extra cores unless repeated draws consume most of a frame.
// Only the division of work changes. Always render the full current pose.
internal struct DrawBudget
{
    double parallelUntil;
    int pressure;
    internal bool UseWorkers(double hz,CursorPreferences settings,bool preview,double now)
    {
        if(hz<=90)return false;
        return preview || hz>145 || settings.Height>110 || settings.Width>40 || now<parallelUntil;
    }
    internal void Observe(double hz,double begin,double end,bool parallel)
    {
        if(hz<=90 || parallel){pressure=0;return;}
        if((end-begin)*hz<.82){pressure=Math.Max(0,pressure-1);return;}
        if(++pressure<2)return;
        pressure=0;
        parallelUntil=end+2;
    }
}
