using System.Numerics;

namespace DoroCursor;

// Each clip runs a private copy of the desktop input controller. Idle clips are
// selected by their actual states, so a change in the random plan can't shift
// the displayed action. No desktop clock or preferences are involved.
internal static class SleepDemo
{
    internal const int Rate=60;
    internal static readonly (string Name,string How,string Detail)[] Items=
    [
        ("歪头托腮","停稳后等 10～30 秒","她会眨两下眼，托着下巴想一想。"),
        ("打哈欠","停稳后等 30～60 秒","张嘴打个哈欠，露出粉色小舌头。"),
        ("伸懒腰","停稳后等 30～60 秒","前爪往前伸，屁股翘起来。"),
        ("强撑瞌睡","停稳后等 60～70 秒","快睡着时，她会突然抬头睁眼。"),
        ("趴下闭眼","停稳后等 70～90 秒","先坐下再趴好，眼睛一开一合。"),
        ("熟睡飘字（Zzz）","停稳满 90 秒后，让她继续睡","头顶偶尔会飘出 Zzz，慢慢散去。"),
        ("梦里吃橘子","熟睡后等一等，或原地轻点左键","小嘴吧唧两下，有时还会笑。"),
        ("翻身露肚","熟睡后再等一会儿","偶尔翻个身，露出肚子，再翻回来。"),
        ("揉眼醒来","熟睡后，慢移超过一个橘子宽","揉揉眼，伸个懒腰，再爬起来追。"),
        ("起床气","熟睡后，以平常速度移过一个橘子宽","也可以在 3 秒内原地轻点左键 5 次。"),
        ("受惊弹起","熟睡后，快速甩动超过一个橘子宽","吓得跳起来，一落地就去追。"),
        ("完整入睡","等她停稳，松开按键，静候 90 秒","这里按原速播放，桌面上的她照常活动。")
    ];

    internal static string Cue(int clip,Frame f)
    {
        var s=f.Pose.Sleep;
        return clip switch
        {
            9 when s.Act==SleepAct.Grumpy=>"第 5 下   ·   起床了",
            9 when s.Tap>0=>$"原地轻点   ·   第 {s.Tap} 下",
            9=>"3 秒内轻点 5 次",
            11=>$"原速   {Math.Min((int)s.Time,90)} / 90 秒",
            _=>"动作演示"
        };
    }

    internal static List<Frame> Record(int clip)
    {
        if((uint)clip>=Items.Length)throw new ArgumentOutOfRangeException(nameof(clip));
        if(clip is 8 or 9 or 10)return Wake(clip);
        const int h=180,w=60;
        var sim=new Interaction(seed:2026,initialYaw:clip switch{2=>.65f,7=>-.69f,11=>.44f,_=>.275f});
        Vector2 pointer=new(960,540);
        Rectangle screen=new(0,0,1920,1080);
        var frames=new List<Frame>(Rate*(clip switch{11=>91,4=>21,3=>11,_=>7}));
        bool asleep=clip is 5 or 6 or 7;
        var lead=new Queue<Frame>();
        int tail=0;
        if(asleep)sim.Step(new(pointer,screen,0,false),h,w,opacity:1);
        for(int tick=asleep?Rate*90:0;tick<Rate*(asleep?120:91);tick++)
        {
            double t=tick/(double)Rate;
            var f=sim.Step(new(pointer,screen,t,false),h,w,opacity:1);
            var s=f.Pose.Sleep;
            bool show=clip switch
            {
                0=>s.Act==SleepAct.Question,
                1=>s.Act==SleepAct.Yawn,
                2=>s.Act==SleepAct.Stretch,
                3=>s.Act==SleepAct.Nod,
                4=>s.Act is SleepAct.Lie or SleepAct.Eyelids || t>=90,
                5=>s.Zzz>0,
                6=>s.Dream>0,
                7=>s.Roll>0,
                11=>true,
                _=>throw new ArgumentOutOfRangeException(nameof(clip))
            };
            if(!asleep&&!show)
            {
                if(frames.Count>0)break;
                continue;
            }
            var pan=(clip switch{2=>new Vector2(138,207),7=>new Vector2(196,207),_=>new Vector2(158,211)})-f.Doro;
            var camera=f with {Doro=f.Doro+pan,Orange=f.Orange+pan,CenterDot=true,
                FxBounds=new(0,0,ActionDemo.Width,ActionDemo.Height)};
            // Show the complete roll and float with a short lead and tail.
            if(!show&&frames.Count==0)
            {
                if(lead.Count>=Rate/3)lead.Dequeue();
                lead.Enqueue(camera);
                continue;
            }
            if(frames.Count==0)frames.AddRange(lead);
            frames.Add(camera);
            if(!show&&++tail>=Rate/3)break;
        }
        return frames;
    }

    static List<Frame> Wake(int clip)
    {
        bool taps=clip==9;
        int h=taps?180:144,w=h/3;
        var sim=new Interaction(seed:2026,initialYaw:taps?.21f:.275f);
        Vector2 home=new(960,540);
        Rectangle screen=new(0,0,1920,1080);
        Frame first=sim.Step(new(home,screen,0,false),h,w,opacity:1);
        sim.Step(new(home,screen,90,false),h,w,opacity:1);
        // A fixed camera keeps the orange's immediate movement distinct from
        // Doro's delayed pursuit. The same translation is applied to both.
        var pan=(taps?new Vector2(158,211):new Vector2(124,216))-first.Doro;
        int length=Rate*(clip switch{8=>7,9=>8,_=>3});
        var frames=new List<Frame>(length);
        // Five real button-up samples in 2.9 seconds. Leave enough space for
        // the first pair of chews and the smile before the next press.
        ReadOnlySpan<int> releases=[36,88,130,166,210];
        for(int tick=0;tick<length;tick++)
        {
            double t=tick/(double)Rate;
            bool down=false;
            if(taps)foreach(int end in releases)down|=tick>=end-5&&tick<end;
            float dx=taps?0:(float)Math.Clamp((t-.9)*(clip==8?72:1700),0,86);
            var f=sim.Step(new(home+new Vector2(dx,0),screen,91.6+t,down),h,w,opacity:1);
            frames.Add(f with {Doro=f.Doro+pan,Orange=f.Orange+pan,CenterDot=true,
                FxBounds=new(0,0,ActionDemo.Width,ActionDemo.Height)});
        }
        return frames;
    }
}
