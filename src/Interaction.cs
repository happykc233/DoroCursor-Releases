using System.Numerics;
namespace DoroCursor;

internal sealed partial class Chase
{
    bool turningAfterWake;
    public static Chase AfterWake(Frame held,PointerSample input)
    {
        var c=AfterRelease(held,input);
        c.turningAfterWake=true;
        return c;
    }

    // Recreate the mover from the exact last rendered hold. Clear any old braking and gait state.
    public static Chase AfterRelease(Frame held, PointerSample up, bool retreat=false)
    {
        var c = new Chase
        {
            ready=true, lastTime=up.Time, lastChange=up.Time, bounds=up.Bounds,
            body=held.Doro, yaw=held.Pose.Yaw, head=held.Pose.HeadYaw,
            height=held.DoroHeight, width=held.OrangeWidth,
            Orange=up.Position, RestOrange=held.Orange, Chasing=true,
            Mouth=Bite.Lips(held)
        };
        bool near=Vector2.DistanceSquared(held.Orange,up.Position)<=c.width*c.width;
        if (near && retreat) (c.retreatFrom,c.retreatTime)=(held.Doro,up.Time);
        var delta=up.Position-c.body-new Vector2(0,AxisHeight*c.height);
        (c.destination,c.targetYaw)=c.PlanStop(near ? c.yaw : Camera.Facing(delta));
        return c;
    }
}

/// <summary>Left gestures start as clicks. After exceeding the drag threshold only the drag can complete.</summary>
internal sealed partial class Interaction
{
    public static readonly Size DragThreshold = SystemInformation.DragSize;
    readonly IdleTimeline idle;
    readonly PointerHistory history=new();
    public int TapCount=>idle.Cycle?.TapCount??0;
    public float WakeSpeed=>idle.Cycle?.Speed??0;
    internal float PointerSpeed(double seconds)=>history.Speed(seconds);
    public Interaction(int? seed=null,float initialYaw=.95f)
    {
        Chase=new Chase { InitialYaw=initialYaw };
        idle=new IdleTimeline(seed);
    }

    public Chase Chase { get; private set; }
    public Bite Click { get; } = new();
    public bool Dragging { get; private set; }
    public bool Attached { get; private set; }
    public int GripCount { get; private set; }
    public int HeartCount { get; private set; }
    public int ReleaseLevel { get; private set; }
    public bool Recovering => ReleaseLevel>=2;

    bool down, closing, onHand;
    double pressedAt, previous;
    Vector2 pressOrigin;
    Frame carried,lastVisible;
    bool hidden, rejoin, interrupted, ignoreUntilUp;
    double gripAt,heartAt=double.NegativeInfinity,previousHeart=double.NegativeInfinity;
    readonly Queue<double> pending=new();

    void Heart(double time)
    {
        HeartCount++;
        if(time>previous) pending.Enqueue(time);
        else (previousHeart,heartAt)=(heartAt,time);
    }

    void ClearActions()
    {
        orbit.Reset();
        Chase.ClearReturn();
        Sitting=false;
        down=Dragging=Attached=closing=false;
        ReleaseLevel=0;
        catchBase=null;
        pending.Clear();
        releaseTime=heartAt=previousHeart=double.NegativeInfinity;
        Click.Cancel(false);
    }

    public void Cancel(bool held=false)
    {
        idle.Stop();
        history.Reset();
        if(Attached || Recovering || Orbiting || Sitting) Chase=new Chase();
        ClearActions();
        hidden=rejoin=interrupted=onHand=false;
        ignoreUntilUp=held;
        lastVisible=default;
    }

    public Frame Step(PointerSample input, int doroHeight=90, int orangeWidth=30, float speed=1, float opacity=.7f,
        bool hand=false)
    {
        bool crossedPress=onHand && !hand && history.Held;
        if(onHand && !hand)history.Reset();
        if(hand && !onHand)
        {
            // Keep the last painted position on release. Ordinary pursuit retains its gait.
            if(Attached || Recovering || Orbiting || Sitting)Chase=Chase.AfterRelease(lastVisible,input);
            ClearActions();
            if(idle.Cycle==null)idle.Stop();
        }
        onHand=hand;
        history.Record(input,allowTap:!hand && !crossedPress);
        if(!input.Visible)
        {
            idle.Cycle?.Expire(input.Time);
            if(!hidden)
            {
                idle.CheckSleep(input.Time,lastVisible.Orange,lastVisible.Orange);
                idle.Hide(input.Time);
                interrupted=Dragging || Recovering || Orbiting || Sitting;
                rejoin=down && input.Left && (Dragging || BeyondThreshold(input.Position));
                ClearActions();
                hidden=true;
            }
            if(!input.Left) rejoin=false;
            ignoreUntilUp=input.Left && !rejoin;
            return new Frame(lastVisible.Doro,input.Position,new Pose(Yaw:lastVisible.Pose.Yaw),
                doroHeight,orangeWidth,opacity);
        }
        bool returned=hidden && idle.Cycle==null && (rejoin || history.Dragged);
        if(returned) ignoreUntilUp=false;
        if(hidden)
        {
            idle.Show(input.Time);
            // Return from a special cursor with no cached grip or other outstanding gesture.
            hidden=rejoin=false;
            if((interrupted || returned) && lastVisible.DoroHeight!=0)
            {
                Chase=Chase.AfterRelease(lastVisible,input);
                down=Dragging=returned && input.Left;
                previous=input.Time;
                pressedAt=input.Time;
            }
            interrupted=false;
        }
        if(idle.CheckSleep(input.Time,lastVisible.Orange,input.Position) is SleepCycle cycle)
        {
            var rest=cycle.Step(input.Time-idle.Started,input,history,orangeWidth);
            if(rest is SleepPose pose)
                return lastVisible=new Frame(lastVisible.Doro,input.Position,lastVisible.Pose with {Sleep=pose},
                    doroHeight,orangeWidth,opacity,FxBounds:input.Bounds);

            // Waking is indivisible. Only a still-active drag can cross its end.
            idle.Stop();
            orbit.Reset();
            ignoreUntilUp=input.Left && !history.NewPress && !history.Dragged;
            down=Dragging=history.Dragged;
            if(Dragging) (pressOrigin,pressedAt)=(history.Origin,input.Time);
            returned=true;
            previous=input.Time;
            // The fruit in the last wake frame already follows the pointer. Plan
            // the stop from the sleeping origin, even if the user has stopped moving.
            var upright=lastVisible with {Orange=cycle.Origin,Pose=lastVisible.Pose with {Sleep=default}};
            if(Vector2.DistanceSquared(input.Position,cycle.Origin)>orangeWidth*orangeWidth || Dragging)
                Chase=Chase.AfterWake(upright,input);
            else
                Chase.RestAt(input.Position);
        }
        if(hand)
        {
            // The hand's buttons stay in PointerFrame. No orange gestures here.
            down=Dragging=false;
            ignoreUntilUp=input.Left;
            previous=input.Time;
            return lastVisible=Chase.Step(input,doroHeight,orangeWidth,speed,opacity) with {FxBounds=input.Bounds};
        }
        // A press carried across the boundary is a drag, never a new click.
        // Give the chase one visible sample before allowing jaw contact.
        if(crossedPress && input.Left){
            FollowHeld(input);
            returned=true;
        }
        if(!input.Left) ignoreUntilUp=false;
        if(ignoreUntilUp) input=input with {Left=false};
        Frame value=Advance(input,doroHeight,orangeWidth,speed,opacity,returned);
        while(pending.TryPeek(out var due) && input.Time>=due)
            (previousHeart,heartAt)=(heartAt,pending.Dequeue());
        float Age(double time) => input.Time-time is >=0 and <.70 ? (float)(input.Time-time) : -1;
        float first=Age(heartAt),second=Age(previousHeart);
        if(first<0 && second>=0) (first,second)=(second,-1);
        if(input.Left || input.Right || input.OtherButton || ignoreUntilUp || Chase.Chasing ||
            Attached || Dragging || Sitting || Orbiting || ReleaseLevel!=0 || Click.InProgress(input.Time) ||
            first>=0 || pending.Count!=0)
            idle.Stop();
        else
        {
            if(!idle.Active)
            {
                Chase.RestHere();
                idle.Begin(input.Time);
            }
            var rest=idle.Sample(input.Time);
            value=value with {Pose=value.Pose with {Sleep=rest,Breath=idle.Breath(input.Time)}};
        }
        return lastVisible=value with
        {
            HeartAge=first,PrevHeartAge=second,
            GripAge=Attached ? (float)(input.Time-gripAt) : -1,
            FxBounds=input.Bounds,
            ReleaseAge=ReleaseLevel>0 ? (float)(input.Time-releaseTime) : -1,
            ReleaseForce=ReleaseLevel>0 ? releasePower : 0,
            GripDuration=ReleaseLevel>0 ? (float)(releaseTime-gripAt) : 0
        };
    }

    bool BeyondThreshold(Vector2 p)
    {
        Vector2 delta=Vector2.Abs(p-pressOrigin);
        return delta.X>=DragThreshold.Width || delta.Y>=DragThreshold.Height;
    }

    Frame Advance(PointerSample input,int doroHeight,int orangeWidth,float speed,float opacity,bool returned)
    {
        Vector2 p=input.Position;
        float dt=Math.Clamp((float)(input.Time-previous),0,.08f);
        previous=input.Time;
        bool start=input.Left && !down;
        bool end=!input.Left && down;
        down=input.Left;
        if(start)
        {
            pressOrigin=p;
            pressedAt=input.Time;
        }
        if(Recovering || Sitting)
        {
            // A click entirely within a tumble or dizzy sit never becomes a delayed bite.
            Dragging=down && (Dragging || BeyondThreshold(p));
            float age=(float)(input.Time-(Sitting?satAt:releaseTime));
            float duration=Sitting ? OrbitPose.Duration : RecoveryDuration;
            Frame upright=Sitting ? Seated(input,age,doroHeight,orangeWidth,opacity)
                : Recover(input,MathF.Min(age,duration),doroHeight,orangeWidth,opacity);
            if(age<duration) return upright;
            Chase=Chase.AfterRelease(upright,input);
            if(Sitting)Chase.EaseAfterDizzy();
            else if(ReleaseLevel==3)Chase.EaseAfterFall();
            Sitting=false;
            ReleaseLevel=0;
            ignoreUntilUp=down && !Dragging;
            down=down && Dragging;
            returned=true;
            pressedAt=input.Time;
            start=end=false;
            input=input with {Left=down};
        }

        if(TryOrbit(input,dt,doroHeight,orangeWidth,opacity,end||returned,out Frame special))
            return special;
        if(end && Attached)
        {
            // Raw button-up can arrive between timer ticks at a new position.
            // Include this last stretch or pull-back before grading the bounce.
            if(p!=carried.Orange)
                carried=Carry(carried with {Orange=p,OrangeWidth=orangeWidth,DoroHeight=doroHeight,Opacity=opacity},
                    Math.Max(dt,.001f),input);
            BeginRelease(input);
            if(Recovering) return Recover(input,0,doroHeight,orangeWidth,opacity);
            Chase=Chase.AfterRelease(carried,input,true);
        }
        if(!down) closing=false;
        Frame f=Attached ? carried with {Orange=p,OrangeWidth=orangeWidth,DoroHeight=doroHeight,Opacity=opacity}
            : Chase.Step(input,doroHeight,orangeWidth,speed,opacity,closing);
        if(start)
        {
            releaseTime=double.NegativeInfinity;
            ReleaseLevel=0;
        }
        if((down || end) && !Dragging) Dragging=BeyondThreshold(p);
        if(Dragging)
        {
            Click.Cancel(down);
            if(end) Dragging=false;
            else
            {
                if(!returned && !Attached && (!Chase.Chasing || Bite.Reaches(f))) closing=true;
                if(!returned && !Attached && Bite.Reaches(f,touching:true))
                {
                    GripCount++;
                    gripAt=input.Time;
                    Heart(gripAt);
                    BeginGrip(f);
                    Attached=true;
                }
                if(!Attached) return f with {Pose=f.Pose with {Jaw=Bite.Open(input.Time-pressedAt)}};
                return carried=Carry(f,dt,input);
            }
        }
        int before=Click.Hits;
        f=Click.Step(input,f);
        // The model takes 88ms to close the gap, so start the burst at contact.
        if(Click.Hits!=before) Heart(input.Time+.088);
        float elapsed=(float)(input.Time-releaseTime);
        if(elapsed<0 || elapsed>=.6f)
        {
            ReleaseLevel=0;
            return f;
        }
        if(ReleaseLevel==1 && elapsed<.32f)
            f=f with {Pose=Stunt.Release(releasePose,1,elapsed,releasePower)};
        return Bounce(f,elapsed);
    }
}
