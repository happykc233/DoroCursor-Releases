using System.Numerics;
using static System.MathF;
using static DoroCursor.HandEngine;
namespace DoroCursor;

internal sealed record Chapter(string Title,string Hint,float Zoom,Vector2 Focus,List<Shot> Frames);
internal static class Story
{
    // A chapter is a recording of inputs, with the exact same clock as the live player.
    // Warm-up frames are simulated, not scripted poses. The idle bag and search time
    // use reproducible seeds so a replay always shows the same gesture at the same time.
    public static List<Chapter> Build()
    {
        List<Chapter> result=[];
        List<Shot> frames=[];
        HandEngine e=new();
        Vector2 w=Home;
        void Start(string title,string hint,float zoom=1.27f,float x=620,float y=366,int seed=20,Vector2? start=null){
            e=new HandEngine(seed,start);
            w=Home;frames=[];
            result.Add(new(title,hint,zoom,new(x,y),frames));
        }
        void Step(bool hand=true,bool left=false,bool special=false,bool right=false)
            =>frames.Add(e.Tick(new(w-Palm,hand,left,special,right)));
        void Stay(float seconds,bool hand=true,bool left=false,bool special=false,bool right=false)
        {
            for(int i=0;i<(int)Round(seconds/Dt);i++)Step(hand,left,special,right);
        }
        void Go(Vector2 dest,float seconds,bool hand=true,bool left=false,bool linear=false)
        {
            int n=(int)Round(seconds/Dt);
            var origin=w;
            for(int i=1;i<=n;i++){
                float t=(float)i/n;
                w=Vector2.Lerp(origin,dest,linear?t:t*t*(3-2*t));
                Step(hand,left);
            }
        }
        void Until(Cue cue,bool hand=true)
        {
            for(int i=0;i<1440;i++){if(e.State==cue)return;Step(hand);}
            throw new Exception(result[^1].Title+" / "+e.State+" -> "+cue);
        }
        // The reference holds a stationary arrow after the last flick/move.
        // Keep those exact input ticks even though ordinary pursuit starts sooner.
        void FinishArrow(int totalTicks)
        {
            if(frames.Count>=totalTicks)throw new InvalidDataException("Arrow tail length");
            while(frames.Count<totalTicks)Step(false);
        }
        void BeginAt(Cue cue){
            Until(cue);frames.Clear();Step();
        }
        void Five(){
            for(int i=0;i<5;i++){Stay(.18f,true,true);Stay(.37f);}
            Stay(1.12f);
        }
        void Flick(){
            Go(Home-new Vector2(246,0),.72f);
            Go(Home+new Vector2(152,0),.208f,true,false,true);
        }
        // A few action close-ups open at the grip with the front of the
        // hand visible. The other chapters show the complete approach.
        void GripStart(){e.ForceCatch(w);Step();}
        int longSeed=1;
        while(new HandEngine(longSeed).Duration<3.24f)longSeed++;
        Start("橘子去哪儿了？","抱住小手，被甩开后又看见橘子。看她跳起来，再追上去。",1.42f,616,376,longSeed);
        Stay(.95f,false);Until(Cue.Hold);Stay(1.06f);
        Go(Home+new Vector2(158,0),.83f);Go(Home-new Vector2(152,0),.77f);
        Go(Home,.76f);Stay(.60f);Five();
        Go(Home+new Vector2(-202,-41),.82f,true,true);
        Go(Home+new Vector2(170,10),.61f,true,true);
        Go(Home,.85f);Stay(.68f);Flick();FinishArrow(2854);

        Start("快速经过与急刹车","小手一闪而过，Doro 继续跑。慢下来满 0.3 秒才开始找。",1.09f,640,330,20,new(166,302));
        w=new(315,379);Stay(.42f,false);
        Go(new(405,379),.12f,false,false,true);Go(new(668,379),.21f,true,false,true);
        Go(new(822,379),.13f,false,false,true);Go(new(1054,379),.18f);
        Until(Cue.Search);Stay(.88f);Stay(1.05f,false);

        Start("一边走，一边找","小幅挪动时只用眼神跟随，慢移时边走边找，快速拉远则暂停寻找。",1.19f,649,351,longSeed,new(368,318));
        w=new(487,373);Until(Cue.Search);
        Go(new(503,370),.33f);Go(new(583,371),.67f);
        Go(new(967,360),.21f);Until(Cue.Search);Until(Cue.Probe);Stay(.28f);
        Go(new(973,369),.18f);Go(new(526,373),.21f);Until(Cue.Hold);Stay(.87f);

        string[] replies=["瞥了一眼","突然发现橘子","蓄力扑向橘子"];
        for(int j=0;j<3;j++){
            Start("橘子回来啦 · "+replies[j],new[]{"刚开始找就发现了，立刻跟上。","已经找了一会儿，问号变成感叹号，开心地跳一下。","找了超过 1.5 秒，压低身体再扑过去。"}[j],1.56f,568,308,longSeed);
            Stay(.35f,false);Until(Cue.Search);Stay(new[]{.37f,1.02f,1.72f}[j]);
            Stay(new[]{.23f,.97f,1.45f}[j],false);Go(new(822,390),.60f,false);Stay(.36f,false);
        }
        Start("扑空了，再来！","飞扑时突然移开。趴地滑行，蹬腿眨眼，再追上去扑一次。",1.16f,680,369);
        w=new(506,344);BeginAt(Cue.Probe);Until(Cue.Leap);
        Stay(.058f);Go(new(948,351),.21f,true,false,true);
        Until(Cue.Hold);Stay(1.12f);

        Start("试探时变回橘子","刚伸出爪子就看见了橘子，马上改变目标。",1.49f,566,318);
        BeginAt(Cue.Search);Until(Cue.Probe);Stay(.62f);Stay(2.18f,false);
        Start("半空中变回橘子","已经起跳就顺势落地，再跟着橘子跑。",1.36f,633,350);
        BeginAt(Cue.Probe);Until(Cue.Leap);Stay(.196f);
        Go(new(854,382),.57f,false);Stay(.86f,false);

        Start("抱紧手腕，荡起来","慢移、加速、急停、反向，再上下甩动。留意头发和后腿的延迟。",1.10f,635,389);
        GripStart();Stay(.42f);Go(new(775,370),1.32f);Go(new(490,360),.85f);
        Go(new(956,378),.36f);Stay(.64f);Go(new(331,376),.46f);Go(new(822,377),.39f);
        Go(Home,.63f);Go(Home-new Vector2(0,96),.39f);Go(Home+new Vector2(0,36),.32f);
        Go(Home,.48f);Stay(1.1f);
        Start("靠边也抱得住","遇到屏幕底边或角落，Doro 会往里靠。回到中间再自然垂下。",1,640,373);
        BeginAt(Cue.Hold);Stay(.35f);
        Go(new(242,536),1.19f);Go(new(104,599),.92f);Stay(.68f);
        Go(Home,1.35f);Stay(.7f);Go(new(1196,585),1.63f);Stay(.65f);Go(Home,1.18f);Stay(.81f);

        Start("点一下，连点五下","按下时抱紧，松开弹两下。越点越往下滑，第五次赶快爬回来。",1.56f,650,423);
        GripStart();Stay(.5f);Stay(.23f,true,true);Stay(.90f);
        Stay(.37f,true,false,false,true);Stay(.66f);Stay(.85f,true,true);Stay(.6f);Five();
        Start("按住拖着走","长按或拖动不算连点。松开左键还挂着，离开小手才脱手。",1.18f,642,397);
        GripStart();Stay(.41f);Stay(.62f,true,true);Go(new(917,355),.68f,true,true);
        Go(new(380,388),.56f,true,true);Go(Home,.86f,true,true);Stay(1.18f);

        Start("抱着小手转一圈","指尖不动，20 秒转一圈。Doro 每隔 3～6 秒还会做一个小动作。",1.56f,640,430);
        GripStart();Stay(20.85f);
        string[] land=["静止松爪","轻摆落地","甩飞后发现橘子","猛甩后抱小手"];
        for(int j=0;j<4;j++){
            Start("脱手 "+(j+1)+" / 4 · "+land[j],new[]{"在空中抱空一瞬间，屁股着地，呆呆眨眼。","顺着摆动落脚，往前滑一小步。","落地站稳，头顶冒出感叹号。原地开心一跳，再跑去追橘子。","小手在落地前回来了。锁定它的新位置，追近就扑！"}[j],new[]{1.48f,1.38f,1.12f,1.11f}[j],j==2?663:637,j==3?373:406);
            BeginAt(Cue.Hold);Stay(.63f);
            if(j==1){Go(Home-new Vector2(128,0),.8f);Go(Home+new Vector2(95,0),.83f,true,false,true);}
            if(j==2){Go(Home-new Vector2(238,0),.74f);Go(Home+new Vector2(170,0),.33f,true,false,true);}
            if(j==3)Flick();
            if(j==2){
                Stay(.53f,false);Go(new(451,531),.76f,false);
                FinishArrow(776);
            }
            else if(j==3){
                Stay(.89f,false);Go(new(510,361),.63f,false);
                Stay(.51f);Go(new(462,338),.61f);Until(Cue.Hold);
                Stay(1.05f);
            }
            else {Until(Cue.Orange,false);Stay(.35f,false);}
        }
        Start("回到普通光标","进入其他特殊指针区域时，一起暂时隐身。离开后重新追赶橘子。",1.39f,655,369);
        BeginAt(Cue.Hold);Stay(.76f);Stay(1.24f,false,false,true);
        Go(new(838,402),.92f,false);Stay(1.12f,false);
        foreach(var chapter in result){
            if(chapter!=result[13])FrameCamera(chapter);
            else for(int i=0;i<chapter.Frames.Count;i++){
                // Use a locked camera during the full turn to show that the
                // fingertip does not move, even while Doro climbs the hand.
                chapter.Frames[i]=chapter.Frames[i] with { Lens=chapter.Zoom,Pan=chapter.Focus.Y,PanX=chapter.Focus.X };
            }
        }
        return result;
    }
    static void FrameCamera(Chapter ch)
    {
        // A smooth vertical track in the recorded demonstration only. Compute
        // the visible envelope across a full swing before moving the lens.
        var a=ch.Frames;
        int n=a.Count;
        var limits=new (float top,float bottom)[n];
        for(int i=0;i<n;i++){
            var s=a[i];
            var p=s.Model.Doro;
            float up=s.Hanging>.9f?.735f:s.Mark!=0?1.03f:.855f;
            float bottom=s.Hanging>.9f?.69f:s.Cue==Cue.Drop?.77f:.58f;
            limits[i]=(Min(s.Input.Tip.Y-38,p.Y-up*H),Max(p.Y+H*bottom,s.Input.Tip.Y+110));
        }
        for(int i=0;i<n;i++){
            var s=a[i];
            if(ch.Zoom==1)continue;
            var (top,bottom)=limits[i];
            float left=s.Model.Doro.X-.86f*H,right=s.Model.Doro.X+.86f*H;
            for(int j=Math.Max(i-116,0);j<=Math.Min(n-1,i+116);j++){
                top=Min(top,limits[j].top);
                left=Min(left,Min(a[j].Model.Doro.X-.86f*H,a[j].Wrist.X-72));
                right=Max(right,Max(a[j].Model.Doro.X+.86f*H,a[j].Wrist.X+72));
                bottom=Max(bottom,limits[j].bottom);
            }
            float z=Min(ch.Zoom,Min(1200/Max(1,right-left),540/Max(1,bottom-top)));
            float y=(bottom+top)*.5f;
            a[i]=s with {Lens=z,Pan=y,PanX=float.Clamp(ch.Focus.X,right-608/z,left+608/z)};
        }
        var track=a.ToArray();
        for(int i=0;i<n;i++){
            if(ch.Zoom==1)break;
            float y=0,z=0,sum=0,x=0;
            for(int d=-89;d<=89;d++){
                var f=track[Math.Clamp(i+d,0,n-1)];
                float k=1+Cos(PI*d/90);
                x+=k*f.PanX;y+=k*f.Pan;z+=k*f.Lens;sum+=k;
            }
            a[i]=a[i] with {Lens=z/sum,Pan=y/sum,PanX=x/sum};
        }
    }
}
