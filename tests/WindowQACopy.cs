using static DoroCursor.WindowQA;
namespace DoroCursor;

// Fixed acceptance copy from 设计稿/奶油粉手办风-定稿/三语文案.md.
// The final PRD supersedes English drag instructions 07–11 (left button)
// and all three versions of sleep 10 (two wake paths), 12 (90s, normal
// speed and unchanged desktop pause). No design files are read at runtime.
internal static class WindowQACopy
{
    static readonly (string Name,string How,string Detail)[] Expected=[
        // Daily 01
        ("呼吸转头","让橘子停下，再轻轻挪一点","身体轻轻起伏，只有脑袋跟着转。"),
        ("Breathe & turn","Stop the orange, then move it a little.","Doro breathes gently and turns just her head."),
        ("呼吸と振り向き","オレンジを止めてから少し動かします。","体がふわっと上下し、顔だけがオレンジを追います。"),
        // Daily 02
        ("小步快跑","不按键，先慢移再加快","迈着小碎步，越追越快。"),
        ("Quick steps","Move slowly, then speed up without pressing a button.","Her little steps get faster and faster."),
        ("ちょこちょこ走り","ボタンを押さずに、ゆっくり動かしてから加速します。","小さな歩幅でどんどん速く追いかけます。"),
        // Daily 03
        ("冲刺急刹","快速移动鼠标，突然往回拉","冲过头，刹住脚再回头追。"),
        ("Dash & brake","Move fast, then quickly reverse direction.","She overshoots, skids to a stop and turns to chase."),
        ("ダッシュ急停止","素早く動かし、急に逆方向へ戻します。","行きすぎて急ブレーキ。振り向いて追いかけます。"),
        // Daily 04
        ("一口爱心","等她追到旁边，单击左键","咬中橘子，眯起眼冒爱心。"),
        ("Heart bite","Left-click once Doro catches up.","She bites the orange and closes her eyes as hearts appear."),
        ("パクッとハート","追いついたら左クリックします。","オレンジにかじりつき、目を細めるとハートが浮かびます。"),
        // Daily 05
        ("扑个空","趁她还没追上，单击左键","小嘴咬了个空，橘子安然无恙。"),
        ("Missed bite","Left-click before she catches up.","She snaps at thin air and the orange gets away."),
        ("パクッと空振り","追いつく前に左クリックします。","パクッと空振り。オレンジは無事です。"),
        // Daily 06
        ("拔河冒汗","按住左键快拖，再往回收一点","咬紧不放，橘子拉长又缩短。"),
        ("Tug of war","Hold the left button, drag fast, then pull back a little.","She hangs on as the orange stretches and springs back."),
        ("汗だく綱引き","左ボタンを押したまま素早くドラッグし、少し戻します。","かじりついたまま、オレンジが伸び縮みします。"),
        // Daily 07
        ("转圈反甩","按住左键拖到咬住，画圈再反着画","先顺势多转一点，再往反方向甩。"),
        ("Spin & reverse","Hold the left button, drag until she bites, circle, then reverse.","She keeps spinning for a moment before swinging back."),
        ("くるっと逆回転","左ドラッグでかじりつかせ、円を描いてから逆回りにします。","勢いで少し回ってから逆方向に振られます。"),
        // Daily 08
        ("左右摇摆","按住左键左右快拖，停住不松手","像钟摆一样荡几下才停。"),
        ("Side to side","Drag quickly side to side, then stop with the left button held.","She swings like a pendulum before settling."),
        ("左右にゆらゆら","左右に素早くドラッグし、左ボタンを押したまま止めます。","振り子のように何度か揺れて止まります。"),
        // Daily 09
        ("轻轻弹开","按住左键轻拖，不到两倍长就松手","橘子弹回来，Doro 轻轻一晃。"),
        ("Soft bounce","Drag gently with the left button. Release before the orange doubles in length.","The orange springs back and Doro wobbles a little."),
        ("ポンと弾む","軽く左ドラッグし、長さが 2 倍になる前に離します。","オレンジが縮み、Doro が少し揺れます。"),
        // Daily 10
        ("踉跄几步","按住左键，拉到两三倍长再松手","踉跄几步，努力站稳。"),
        ("Stumble","Drag with the left button. Release at 2–3 times the orange’s length.","She takes a few wobbly steps to regain her balance."),
        ("よろよろ歩き","左ドラッグで 2～3 倍の長さに伸ばして離します。","よろけながらも何とか踏ん張ります。"),
        // Daily 11
        ("撞翻起身","按住左键拖到超过三倍长，再松手","弹翻、打滚，甩甩头再慢跑回来。"),
        ("Tumble & rise","Drag with the left button. Release past 3 times the orange’s length.","She tumbles, rolls, shakes her head and trots back."),
        ("転んで起きる","左ドラッグで 3 倍を超える長さに伸ばして離します。","転がって頭を振り、小走りで戻ります。"),
        // Daily 12
        ("绕圈坐晕","不按键，绕着 Doro 连画三个小圈","晕得坐下来，眼前直冒星星。"),
        ("Dizzy spell","Draw three small circles around Doro without pressing a button.","She sits down dizzy, with stars spinning around her head."),
        ("目が回ってぺたん","ボタンを押さず、Doro の周りに小さな円を続けて 3 回描きます。","目が回って座り込み、星がくるくる回ります。"),
        // Sleep 01
        ("歪头托腮","停稳后等 10～30 秒","她会眨两下眼，托着下巴想一想。"),
        ("Chin rest","Stay still for 10–30 seconds.","She blinks twice and rests her chin on a paw to think."),
        ("首を傾げてほおづえ","止まってから 10～30 秒待ちます。","2 回まばたきをして、ほおづえをついて考えます。"),
        // Sleep 02
        ("打哈欠","停稳后等 30～60 秒","张嘴打个哈欠，露出粉色小舌头。"),
        ("Yawn","Stay still for 30–60 seconds.","She yawns, showing her little pink tongue."),
        ("あくび","止まってから 30～60 秒待ちます。","大きなあくびでピンクの舌がのぞきます。"),
        // Sleep 03
        ("伸懒腰","停稳后等 30～60 秒","前爪往前伸，屁股翘起来。"),
        ("Stretch","Stay still for 30–60 seconds.","She stretches her front paws out and lifts her rump."),
        ("伸び","止まってから 30～60 秒待ちます。","前足を伸ばしておしりを上げます。"),
        // Sleep 04
        ("强撑瞌睡","停稳后等 60～70 秒","快睡着时，她会突然抬头睁眼。"),
        ("Fighting sleep","Stay still for 60–70 seconds.","Just as she nods off, she lifts her head and opens her eyes."),
        ("眠気と格闘","止まってから 60～70 秒待ちます。","眠りかけては、はっと顔を上げて目を開けます。"),
        // Sleep 05
        ("趴下闭眼","停稳后等 70～90 秒","先坐下再趴好，眼睛一开一合。"),
        ("Drift off","Stay still for 70–90 seconds.","She sits, then lies down as her eyelids grow heavy."),
        ("伏せてうとうと","止まってから 70～90 秒待ちます。","座ってから伏せ、目を開けたり閉じたりします。"),
        // Sleep 06
        ("熟睡飘字（Zzz）","停稳满 90 秒后，让她继续睡","头顶偶尔会飘出 Zzz，慢慢散去。"),
        ("Floating Zzz","Stay still for 90 seconds, then let her sleep.","Every so often a Zzz floats up and fades away."),
        ("すやすや（Zzz）","止まって 90 秒たったら、そのまま寝かせておきます。","時々頭の上に Zzz が浮かんで、ゆっくり消えます。"),
        // Sleep 07
        ("梦里吃橘子","熟睡后等一等，或原地轻点左键","小嘴吧唧两下，有时还会笑。"),
        ("Orange dreams","While she sleeps, wait a bit or left-click once without moving.","She chews twice and sometimes smiles."),
        ("オレンジの夢","熟睡したら、少し待つか、その場で 1 回左クリックします。","口を 2 回もぐもぐさせ、時々にっこりします。"),
        // Sleep 08
        ("翻身露肚","熟睡后再等一会儿","偶尔翻个身，露出肚子，再翻回来。"),
        ("Belly up","Let her sleep a little longer.","She sometimes rolls onto her back, shows her tummy and rolls back."),
        ("ごろんと仰向け","熟睡したら、もう少し待ちます。","時々寝返りを打ち、おなかを見せてから元に戻ります。"),
        // Sleep 09
        ("揉眼醒来","熟睡后，慢移超过一个橘子宽","揉揉眼，伸个懒腰，再爬起来追。"),
        ("Sleepy eyes","While she sleeps, slowly move more than one orange width.","She rubs her eyes, stretches and gets up to chase."),
        ("目をこすって起床","熟睡中に、オレンジ 1 個分の幅を超えてゆっくり動かします。","目をこすり、伸びをしてから起きて追いかけます。"),
        // Sleep 10
        ("起床气","熟睡后，以平常速度移动超过一个橘子宽，或在 3 秒内原地轻点左键 5 次。","她把眼睛挤成 > <，气呼呼地起身。"),
        ("Grumpy wake-up","As she sleeps, move over one orange width at normal speed, or left-click in place 5 times in 3 seconds.","She squints (> <) and gets up grumpily."),
        ("寝起きは不機嫌","熟睡中に普通の速さでオレンジ 1 個分の幅を超えて動かすか、その場で 3 秒以内に左クリックを 5 回。","目を > < と細め、不機嫌そうに起き上がります。"),
        // Sleep 11
        ("受惊弹起","熟睡后，快速甩动超过一个橘子宽","吓得跳起来，一落地就去追。"),
        ("Startled awake","While she sleeps, flick the mouse more than one orange width.","She jumps in surprise and chases as soon as she lands."),
        ("びっくり飛び起き","熟睡中に、オレンジ 1 個分の幅を超えて素早く動かします。","びっくりして飛び上がり、着地するとすぐに追いかけます。"),
        // Sleep 12
        ("完整入睡","等她停稳，松开按键，第 90 秒睡着。","原速演示，桌面保持原来的运行或暂停状态。"),
        ("90s to sleep","When she stops, release all buttons. She falls asleep at 90 seconds.","The preview runs in real time. Desktop play stays running or paused."),
        ("眠るまでの90秒","止まったらボタンを離します。90 秒で眠ります。","等速で再生します。デスクトップの動作中・一時停止の状態は変わりません。"),
    ];
    internal static void Verify(string folder)
    {
        UiLanguage[] languages=[UiLanguage.Chinese,UiLanguage.English,UiLanguage.Japanese];
        string[][] prompts=[
            ["3 秒内轻点 5 次","原地轻点 · 第 {n} 下","第 5 下 · 起床了","原速 {t} / 90 秒","暂停","继续","重播"],
            ["Click 5 times in 3 seconds","Click in place · {n} of 5","Click 5 · Awake!","Real time · {t} / 90 s","Pause","Resume","Replay"],
            ["3 秒以内に 5 回クリック","その場でクリック · {n} 回目","5 回目 · 起きた！","等速 · {t} / 90 秒","一時停止","再開","最初から再生"]
        ];
        Check(Expected.Length==72&&ActionDemo.Items.Length==24,"Catalog size");
        using var log=new StreamWriter(Path.Combine(folder,"copy.tsv"));
        log.WriteLine("language\tgroup\tposition\tname\ttrigger\tresult");
        for(int k=0;k<languages.Length;k++)
        {
            var language=languages[k];
            for(int j=0;j<prompts[k].Length;j++)
                Check(TextCatalog.Fmt(language,prompts[0][j])==prompts[k][j],$"Wrong prompt {language} {j}");
            for(int i=0;i<24;i++)
            {
                var want=Expected[i*3+k];
                var actual=ActionCatalog.Get(language,i);
                Check(want.Name==actual.Name,$"Name {language} {i+1}: {actual.Name}");
                Check(want.How==actual.How,$"Trigger {language} {want.Name}: {actual.How}");
                Check(want.Detail==actual.Detail,$"Result {language} {want.Name}: {actual.Detail}");
                log.WriteLine($"{language}\t{i/12+1}\t{i%12+1:00}\t{actual.Name}\t{actual.How}\t{actual.Detail}");
            }
        }
    }
}
