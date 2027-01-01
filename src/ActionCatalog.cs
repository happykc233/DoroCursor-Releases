namespace DoroCursor;

// Index is the action ID (0–11 daily, 12–23 idle/sleep, 24–35 hand).
internal static class ActionCatalog
{
    internal static (string Name,string How,string Detail) Get(UiLanguage language,int index)=>
        index>=HandGallery.First ? HandGalleryCopy.Get(language,index-HandGallery.First) : language switch
    {
        UiLanguage.English=>English[index],
        UiLanguage.Japanese=>Japanese[index],
        _=>index switch
        {
            21=>("起床气","熟睡后，以平常速度移动超过一个橘子宽，或在 3 秒内原地轻点左键 5 次。","她把眼睛挤成 > <，气呼呼地起身。"),
            23=>("完整入睡","等她停稳，松开按键，第 90 秒睡着。","原速演示，桌面保持原来的运行或暂停状态。"),
            _=>ActionDemo.Items[index]
        }
    };

    static readonly (string Name,string How,string Detail)[] English=
    [
        ("Breathe & turn","Stop the orange, then move it a little.","Doro breathes gently and turns just her head."),
        ("Quick steps","Move slowly, then speed up without pressing a button.","Her little steps get faster and faster."),
        ("Dash & brake","Move fast, then quickly reverse direction.","She overshoots, skids to a stop and turns to chase."),
        ("Heart bite","Left-click once Doro catches up.","She bites the orange and closes her eyes as hearts appear."),
        ("Missed bite","Left-click before she catches up.","She snaps at thin air and the orange gets away."),
        ("Tug of war","Hold the left button, drag fast, then pull back a little.","She hangs on as the orange stretches and springs back."),
        ("Spin & reverse","Hold the left button, drag until she bites, circle, then reverse.","She keeps spinning for a moment before swinging back."),
        ("Side to side","Drag quickly side to side, then stop with the left button held.","She swings like a pendulum before settling."),
        ("Soft bounce","Drag gently with the left button. Release before the orange doubles in length.","The orange springs back and Doro wobbles a little."),
        ("Stumble","Drag with the left button. Release at 2–3 times the orange’s length.","She takes a few wobbly steps to regain her balance."),
        ("Tumble & rise","Drag with the left button. Release past 3 times the orange’s length.","She tumbles, rolls, shakes her head and trots back."),
        ("Dizzy spell","Draw three small circles around Doro without pressing a button.","She sits down dizzy, with stars spinning around her head."),
        ("Chin rest","Stay still for 10–30 seconds.","She blinks twice and rests her chin on a paw to think."),
        ("Yawn","Stay still for 30–60 seconds.","She yawns, showing her little pink tongue."),
        ("Stretch","Stay still for 30–60 seconds.","She stretches her front paws out and lifts her rump."),
        ("Fighting sleep","Stay still for 60–70 seconds.","Just as she nods off, she lifts her head and opens her eyes."),
        ("Drift off","Stay still for 70–90 seconds.","She sits, then lies down as her eyelids grow heavy."),
        ("Floating Zzz","Stay still for 90 seconds, then let her sleep.","Every so often a Zzz floats up and fades away."),
        ("Orange dreams","While she sleeps, wait a bit or left-click once without moving.","She chews twice and sometimes smiles."),
        ("Belly up","Let her sleep a little longer.","She sometimes rolls onto her back, shows her tummy and rolls back."),
        ("Sleepy eyes","While she sleeps, slowly move more than one orange width.","She rubs her eyes, stretches and gets up to chase."),
        ("Grumpy wake-up","As she sleeps, move over one orange width at normal speed, or left-click in place 5 times in 3 seconds.","She squints (> <) and gets up grumpily."),
        ("Startled awake","While she sleeps, flick the mouse more than one orange width.","She jumps in surprise and chases as soon as she lands."),
        ("90s to sleep","When she stops, release all buttons. She falls asleep at 90 seconds.","The preview runs in real time. Desktop play stays running or paused."),
    ];

    static readonly (string Name,string How,string Detail)[] Japanese=
    [
        ("呼吸と振り向き","オレンジを止めてから少し動かします。","体がふわっと上下し、顔だけがオレンジを追います。"),
        ("ちょこちょこ走り","ボタンを押さずに、ゆっくり動かしてから加速します。","小さな歩幅でどんどん速く追いかけます。"),
        ("ダッシュ急停止","素早く動かし、急に逆方向へ戻します。","行きすぎて急ブレーキ。振り向いて追いかけます。"),
        ("パクッとハート","追いついたら左クリックします。","オレンジにかじりつき、目を細めるとハートが浮かびます。"),
        ("パクッと空振り","追いつく前に左クリックします。","パクッと空振り。オレンジは無事です。"),
        ("汗だく綱引き","左ボタンを押したまま素早くドラッグし、少し戻します。","かじりついたまま、オレンジが伸び縮みします。"),
        ("くるっと逆回転","左ドラッグでかじりつかせ、円を描いてから逆回りにします。","勢いで少し回ってから逆方向に振られます。"),
        ("左右にゆらゆら","左右に素早くドラッグし、左ボタンを押したまま止めます。","振り子のように何度か揺れて止まります。"),
        ("ポンと弾む","軽く左ドラッグし、長さが 2 倍になる前に離します。","オレンジが縮み、Doro が少し揺れます。"),
        ("よろよろ歩き","左ドラッグで 2～3 倍の長さに伸ばして離します。","よろけながらも何とか踏ん張ります。"),
        ("転んで起きる","左ドラッグで 3 倍を超える長さに伸ばして離します。","転がって頭を振り、小走りで戻ります。"),
        ("目が回ってぺたん","ボタンを押さず、Doro の周りに小さな円を続けて 3 回描きます。","目が回って座り込み、星がくるくる回ります。"),
        ("首を傾げてほおづえ","止まってから 10～30 秒待ちます。","2 回まばたきをして、ほおづえをついて考えます。"),
        ("あくび","止まってから 30～60 秒待ちます。","大きなあくびでピンクの舌がのぞきます。"),
        ("伸び","止まってから 30～60 秒待ちます。","前足を伸ばしておしりを上げます。"),
        ("眠気と格闘","止まってから 60～70 秒待ちます。","眠りかけては、はっと顔を上げて目を開けます。"),
        ("伏せてうとうと","止まってから 70～90 秒待ちます。","座ってから伏せ、目を開けたり閉じたりします。"),
        ("すやすや（Zzz）","止まって 90 秒たったら、そのまま寝かせておきます。","時々頭の上に Zzz が浮かんで、ゆっくり消えます。"),
        ("オレンジの夢","熟睡したら、少し待つか、その場で 1 回左クリックします。","口を 2 回もぐもぐさせ、時々にっこりします。"),
        ("ごろんと仰向け","熟睡したら、もう少し待ちます。","時々寝返りを打ち、おなかを見せてから元に戻ります。"),
        ("目をこすって起床","熟睡中に、オレンジ 1 個分の幅を超えてゆっくり動かします。","目をこすり、伸びをしてから起きて追いかけます。"),
        ("寝起きは不機嫌","熟睡中に普通の速さでオレンジ 1 個分の幅を超えて動かすか、その場で 3 秒以内に左クリックを 5 回。","目を > < と細め、不機嫌そうに起き上がります。"),
        ("びっくり飛び起き","熟睡中に、オレンジ 1 個分の幅を超えて素早く動かします。","びっくりして飛び上がり、着地するとすぐに追いかけます。"),
        ("眠るまでの90秒","止まったらボタンを離します。90 秒で眠ります。","等速で再生します。デスクトップの動作中・一時停止の状態は変わりません。"),
    ];

}
