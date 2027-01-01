using System.Numerics;

namespace DoroCursor;

/// <summary>Plays synthetic pointer samples through the same interaction code as the desktop.</summary>
internal sealed class ActionDemo
{
    public const int Width=360, Height=400;
    public const int PerGroup=12;
    const int Rate=120;
    public static readonly (string Name,string How,string Detail)[] Items=
    [
        ("呼吸转头","让橘子停下，再轻轻挪一点","身体轻轻起伏，只有脑袋跟着转。"),
        ("小步快跑","不按键，先慢移再加快","迈着小碎步，越追越快。"),
        ("冲刺急刹","快速移动鼠标，突然往回拉","冲过头，刹住脚再回头追。"),
        ("一口爱心","等她追到旁边，单击左键","咬中橘子，眯起眼冒爱心。"),
        ("扑个空","趁她还没追上，单击左键","小嘴咬了个空，橘子安然无恙。"),
        ("拔河冒汗","按住左键快拖，再往回收一点","咬紧不放，橘子拉长又缩短。"),
        ("转圈反甩","按住左键拖到咬住，画圈再反着画","先顺势多转一点，再往反方向甩。"),
        ("左右摇摆","按住左键左右快拖，停住不松手","像钟摆一样荡几下才停。"),
        ("轻轻弹开","按住左键轻拖，不到两倍长就松手","橘子弹回来，Doro 轻轻一晃。"),
        ("踉跄几步","按住左键，拉到两三倍长再松手","踉跄几步，努力站稳。"),
        ("撞翻起身","按住左键拖到超过三倍长，再松手","弹翻、打滚，甩甩头再慢跑回来。"),
        ("绕圈坐晕","不按键，绕着 Doro 连画三个小圈","晕得坐下来，眼前直冒星星。"),
        ..SleepDemo.Items
    ];

    public int Index {get;private set;}=-1;
    public double Duration {get;private set;}
    List<Frame> frames=[];
    internal HandGallery? Hand {get;private set;}

    public ActionDemo(int index=3)=>Restart(index);

    // Only the selected clip is kept. Replaying it starts the caller's clock at zero.
    public void Restart(int index)
    {
        if(index==Index) return;
        Hand=null;
        if(index>=HandGallery.First)
        {
            Hand=new HandGallery(index-HandGallery.First);
            Duration=Hand.Duration;
            frames=[];
            Index=index;
            return;
        }
        if(index>=PerGroup)
        {
            frames=SleepDemo.Record(index-PerGroup);
            Duration=frames.Count/(double)SleepDemo.Rate;
            Index=index;
            return;
        }
        var (h,w,playback)=index switch
        {
            0=>(164,56,1d),
            1=>(106,30,.88),
            2=>(88,24,.45),
            3=>(156,48,.65),
            4=>(110,32,.54),
            5=>(118,32,.8),
            6=>(60,16,.91),
            7=>(82,22,.85),
            8=>(144,44,.7),
            9=>(114,36,.74),
            10=>(100,30,.88),
            11=>(112,34,1d),
            _=>throw new ArgumentOutOfRangeException(nameof(index))
        };
        frames=new ScriptedMotion(h,w).Record(index);
        Duration=frames.Count/(Rate*playback);
        Index=index;
    }

    // Preserve the exact recorded samples for deterministic exports and tests.
    // Interactive playback reads the pose at the actual presentation time.
    internal Frame Preview(double seconds)
    {
        if(Hand!=null)return Hand.Sample(seconds).Model;
        double cursor=(Math.Max(0,seconds)%Duration)/Duration*frames.Count;
        int i=Math.Min((int)cursor,frames.Count-1);
        return i==frames.Count-1?frames[i]:PreviewMotion.Between(frames[i],frames[i+1],(float)(cursor-i));
    }

    public Frame Sample(double seconds)
    {
        if(Hand!=null)return Hand.Sample(seconds).Model;
        double t=Math.Max(0,seconds)%Duration;
        // Sample exact sleep boundaries even when t/Duration rounds down.
        int i=Index>=PerGroup?(int)(t*SleepDemo.Rate+1e-8):(int)(t/Duration*frames.Count);
        return frames[Math.Min(frames.Count-1,i)];
    }

    sealed class ScriptedMotion(int h,int w)
    {
        readonly List<Frame> frames=[];
        readonly Interaction sim=new(seed:2026);
        static readonly Rectangle Screen=new(0,0,960,960);
        Vector2 pointer=new(410,430);

        void Step(Vector2 p,bool left)
        {
            pointer=p;
            var input=new PointerSample(p,Screen,frames.Count/(double)Rate,left);
            frames.Add(sim.Step(input,h,w,opacity:1));
        }

        void Hold(int ticks,bool left=false)
        {
            for(int i=0;i<ticks;i++) Step(pointer,left);
        }

        void Move(Vector2 delta,int ticks,bool left=false)
        {
            var start=pointer;
            for(int i=1;i<=ticks;i++) Step(start+delta*(i/(float)ticks),left);
        }

        void Grip()
        {
            Hold(8,true);
            Move(new(Math.Max(6,Interaction.DragThreshold.Width),0),1,true);
            Hold(44,true);
        }

        public List<Frame> Record(int index)
        {
            Hold(14);
            Vector2 start=pointer;
            var direction=new Vector2(.6f,.8f);
            switch(index)
            {
                case 0:
                    Hold(76);
                    for(int i=1;i<=240;i++)
                        Step(start+new Vector2(-.48f,.82f)*(w*MathF.Sin(MathF.Tau*i/240)),false);
                    Hold(30);
                    break;
                case 1:
                    Move(new(65,37),123);
                    Move(new(90,88),70);
                    Hold(50);
                    break;
                case 2:
                    Move(new(198,52),23);
                    Move(new(-266,12),1);
                    Hold(77);
                    break;
                case 3:
                    Hold(22,true);
                    Hold(122);
                    break;
                case 4:
                    Move(new(130,52),4);
                    Hold(8,true);
                    Hold(89);
                    break;
                case 5:
                    Grip();
                    Move(165*direction,12,true);
                    Hold(78,true);
                    Move(-112*direction,30,true);
                    Hold(58,true);
                    break;
                case 6:
                    Grip();
                    Move(new(70,0),12,true);
                    var center=pointer+new Vector2(0,22);
                    for(int i=1;i<=364;i++)
                    {
                        float a=-MathF.PI/2+Math.Min(i,364-i)*7.3f/Rate;
                        Step(center+22*new Vector2(MathF.Cos(a),MathF.Sin(a)),true);
                    }
                    Hold(179,true);
                    break;
                case 7:
                    Grip();
                    var pivot=pointer;
                    for(int i=1;i<=252;i++)
                        Step(pivot+new Vector2(92*MathF.Sin(i*MathF.Tau/84),0),true);
                    Hold(186,true);
                    break;
                case 8:
                case 9:
                case 10:
                    Grip();
                    if(index==8) Move(42*direction,36,true);
                    if(index==9) Move(144*direction,32,true);
                    if(index==10) Move(165*direction,12,true);
                    Hold(30,true);
                    Hold(index==10?393:index==9?143:99);
                    break;
                case 11:
                    Vector2 doro=frames[^1].Doro;
                    for(int i=0;i<=285;i++)
                    {
                        float a=.53f+MathF.Tau*i/92;
                        Step(doro+1.14f*h*new Vector2(MathF.Cos(a),MathF.Sin(a)),false);
                    }
                    Hold(402);
                    break;
            }

            // A single stationary camera per trace. Both models, their contact and
            // the leaf-end pointer share exactly the same screen translation.
            Vector2 lo=new(float.MaxValue),hi=new(float.MinValue);
            foreach(Frame f in frames)
            {
                lo=Vector2.Min(lo,Vector2.Min(f.Doro-new Vector2(.73f*h),f.Orange-new Vector2(w*.62f)));
                hi=Vector2.Max(hi,Vector2.Max(f.Doro+new Vector2(.73f*h),f.Orange+new Vector2(w*.62f)));
            }
            Vector2 pan=(new Vector2(Width,Height)-hi-lo)*.5f;
            // Allow for the heart burst above the bun and the extra reach of
            // the stretched fruit and paws beyond the neutral silhouettes.
            pan+=index switch
            {
                1 or 5 or 8=>new Vector2(-12,0),
                2=>new Vector2(-8,0),
                3=>new Vector2(0,34),
                6=>new Vector2(3,0),
                11=>new Vector2(0,4),
                _=>Vector2.Zero
            };
            for(int i=0;i<frames.Count;i++)
            {
                Frame f=frames[i];
                frames[i]=f with {Doro=f.Doro+pan,Orange=f.Orange+pan,CenterDot=true,FxBounds=new(0,0,Width,Height)};
            }
            return frames;
        }
    }
}
