using System.Numerics;
namespace DoroCursor;

// Uses only physical screen samples (also while gestures are hidden). A brief
// flick should not be averaged together with the preceding minutes at rest.
internal sealed class PointerHistory
{
    readonly PointerSample[] samples=new PointerSample[40];
    int next,count;
    bool held,invalidTap;
    double downTime;
    public bool Held=>held;
    public bool ReleasedTap {get;private set;}
    public bool NewPress {get; private set;}
    public bool Dragged {get; private set;}
    public Vector2 Origin {get; private set;}

    public void Reset()
    {
        next=count=0;
        held=NewPress=Dragged=invalidTap=ReleasedTap=false;
    }

    public void Record(PointerSample s,bool allowTap=true)
    {
        samples[next]=s;
        next=(next+1)%samples.Length;
        count=Math.Min(count+1,samples.Length);
        NewPress=s.Left && !held;
        if(NewPress)
        {
            Origin=s.Position;
            downTime=s.Time;
            invalidTap=false;
        }
        var offset=Vector2.Abs(s.Position-Origin);
        var size=Interaction.DragThreshold;
        bool moved=Dragged || offset.X>=size.Width || offset.Y>=size.Height;
        invalidTap|=!allowTap || !s.Visible || s.Right || s.OtherButton || moved;
        ReleasedTap=!s.Left && held && !invalidTap && s.Time-downTime<=.350000001;
        Dragged=s.Left && moved;
        held=s.Left;
    }

    public float Speed(double seconds)
    {
        if(count<2)return 0;
        var end=samples[(next+samples.Length-1)%samples.Length];
        var first=end;
        for(int i=2;i<=count;i++)
        {
            var sample=samples[(next+samples.Length-i)%samples.Length];
            var step=first.Position-sample.Position;
            var span=end.Position-first.Position;
            if(step==Vector2.Zero && span.LengthSquared()>=16 || Vector2.Dot(step,span)<0)break;
            first=sample;
            if(end.Time-first.Time>=seconds)break;
        }
        return Vector2.Distance(end.Position,first.Position)/(float)Math.Max(.003,end.Time-first.Time);
    }
}
