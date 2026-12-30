using System.Numerics;
namespace DoroCursor;

// Measure cursor winding about Doro's position when the user began the gesture.
// Measuring about a moving pursuer instead changes the angle even for straight strokes.
internal sealed class OrbitTracker
{
    struct Arc
    {
        public Vector2 Center, Previous;
        public float Angle, Area, Travel, Low, High;
        public double Start;
        public bool Pursuit;

        public Arc(Vector2 anchor,Vector2 pointer,double time,bool chasing)
        {
            Center=anchor;
            Previous=pointer-anchor;
            Low=High=Previous.Length();
            Start=time;
            Pursuit=chasing;
        }

        // Only a substantial, curved half-turn can plant the paws. A radial
        // crossing or a long straight swipe just past the pet cannot qualify.
        public bool Advance(Vector2 pointer,float minimum,float maximum)
        {
            Vector2 next=pointer-Center;
            float radius=next.Length();
            float delta=Bearing(Previous,next);
            if(radius<minimum || radius>maximum || MathF.Abs(delta)>1.1f) return false;
            Low=MathF.Min(Low,radius);
            High=MathF.Max(High,radius);
            if(Low<High*.30f) return false;
            Travel+=Vector2.Distance(next,Previous);
            Area+=Cross(Previous,next);
            Angle+=delta;
            Previous=next;
            return true;
        }

        // A fast zigzag can contain a rounded hairpin near a running pet.
        // Wait for a longer arc when the candidate started mid-chase.
        public bool Ready(double time)=>time-Start>=.105 && MathF.Abs(Angle)>=MathF.PI*(Pursuit?1.70f:.97f) &&
            Travel>2*High && MathF.Abs(Area)>.34f*Travel*High;
    }

    // Each anchor starts a little later so a straight approach to the first
    // arc can age out without needing a pause first. No allocations per tick.
    readonly Arc[] paths=new Arc[16];
    int count;
    double seeded,lastMove;
    float angle,peak,outer,inner;
    Vector2 vector,last,center;
    public float Spin {get;private set;}
    public float Turns=>Math.Clamp(peak/MathF.Tau,0,3);
    public bool Active=>Spin!=0;
    public bool Complete=>Active && peak>=MathF.Tau*3-.038f;
    static float Cross(Vector2 a,Vector2 b)=>a.X*b.Y-a.Y*b.X;
    static float Bearing(Vector2 a,Vector2 b)=>MathF.Atan2(Cross(a,b),Vector2.Dot(a,b));

    public void Reset()
    {
        count=0;
        angle=peak=Spin=0;
        lastMove=seeded=double.NegativeInfinity;
    }

    public void Sample(Vector2 p,Vector2 body,double now,int h,int w,Vector2? previous=null,bool chasing=false)
    {
        float minimum=MathF.Max(16,MathF.Max(.32f*h,.60f*w));
        // While running, only start nearby arcs. Once planted the pet may
        // stand off-centre. Keep testing the same circle, including its far side.
        float maximum=h*2.1f;
        if(now-lastMove>1) Reset();
        if(Vector2.DistanceSquared(p,Active?center:body)>maximum*maximum ||
            Active && Vector2.DistanceSquared(body,center)>outer*outer)
        {
            Reset();
            return;
        }
        bool first=!Active && count==0;
        if(!first && Vector2.DistanceSquared(p,last)<3.9f && (peak<2.95f*MathF.Tau || p==last)) return;
        last=p;
        lastMove=now;
        if(Active)
        {
            var next=p-center;
            float radius=next.Length();
            float delta=Bearing(vector,next)*Spin;
            // Keep validating the same annulus after planting. A figure eight
            // can look like a loop around one lobe for half a turn, then leave
            // its center for the other lobe and artificially earn full turns.
            inner=MathF.Min(inner,radius);
            outer=MathF.Max(outer,radius);
            if(radius<minimum*.70f || inner<outer*.30f || MathF.Abs(delta)>1.15f)
            {
                Reset();
                return;
            }
            vector=next;
            angle+=delta;
            peak=Math.Max(peak,angle);
            // Ignore tiny retracing and quantisation. On a real reversal keep
            // full revolutions and count the new arc from its turning point.
            if(peak-angle>.24f)
            {
                angle=peak=MathF.Floor((peak+.032f)/MathF.Tau)*MathF.Tau+peak-angle;
                Spin=-Spin;
            }
            return;
        }
        int keep=0;
        for(int i=0;i<count;i++)
        {
            ref Arc path=ref paths[i];
            if(now-path.Start>4 || Vector2.DistanceSquared(body,path.Center)>maximum*maximum ||
                !path.Advance(p,minimum,maximum)) continue;
            // Reject a stale anchor if the pet has already run outside the loop.
            if(path.Ready(now) && Vector2.Distance(path.Center,body)<=path.High)
            {
                center=path.Center;
                Spin=MathF.Sign(path.Angle);
                peak=angle=MathF.Abs(path.Angle);
                vector=path.Previous;
                inner=path.Low;
                outer=path.High;
                count=0;
                return;
            }
            paths[keep++]=path;
        }
        count=keep;
        if((count==0 || now-seeded>.14) && Vector2.DistanceSquared(p,body)>=minimum*minimum)
        {
            if(count==paths.Length)
            {
                Array.Copy(paths,1,paths,0,--count);
            }
            // A tiny first step can mean the resting fruit was already on
            // the circle. Include that first arc but never count a long jump.
            Arc arc=new(body,p,now,chasing);
            if(first && previous is Vector2 start && Vector2.Distance(start,p)<.36f*arc.Low &&
               MathF.Abs(Vector2.Distance(start,body)-arc.Low)<1.5f &&
               Vector2.DistanceSquared(start,body)>=minimum*minimum && Vector2.DistanceSquared(start,body)<=maximum*maximum)
            {
                Arc candidate=new(body,start,now,chasing);
                if(candidate.Advance(p,minimum,maximum)) arc=candidate;
            }
            paths[count++]=arc;
            seeded=now;
        }
    }
}
