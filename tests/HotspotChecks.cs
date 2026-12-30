namespace DoroCursor;

// Independent length table for the rc.8 gesture assertions. No calls to
// movement, projection or PendulumRig. Verify the full 0.34 length transfer
// and the transition against a scan at 0.001 width intervals.
internal static class HotspotChecks
{
    static double Distance(double length)
    {
        double u=Math.Clamp((length-1)/2.5,0,1);
        return length*(.5+.34*(3*u*u-2*u*u*u));
    }

    public static float Expected(float before,int width,float back)
    {
        double target=Distance(before)-back/width;
        for(int i=1000;i<=5600;i++)
            if(Distance((i+.5)/1000)>=target)return i*.001f;
        throw new InvalidDataException("Expected pullback outside extension range");
    }
}
