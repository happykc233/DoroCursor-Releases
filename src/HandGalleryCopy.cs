namespace DoroCursor;

internal static class HandGalleryCopy
{
    internal static string Title(UiLanguage lang)=>lang switch
    {
        UiLanguage.English=>"Hand cursor",UiLanguage.Japanese=>"手のカーソル",_=>"小手光标"
    };

    internal static (string Name,string How,string Detail) Get(UiLanguage lang,int i)=>
        (lang switch {UiLanguage.English=>English,UiLanguage.Japanese=>Japanese,_=>Chinese})[i];

    static readonly (string,string,string)[] Chinese=[
        ("追到抱腕","移动橘子，进入链接后停留。","她从追橘子到发现小手，最后扑上去抱住手腕。"),
        ("急刹歪头","让她追着橘子跑，再移入链接。","她刹住脚步，歪着脑袋想，橘子呢？"),
        ("小心靠近","趁她还在远处时，把小手停住。","她放慢脚步，小心地走到手腕旁。"),
        ("四处寻找","等她左右张望，再轻轻挪动小手。","她追上小手，接着寻找橘子。"),
        ("伸爪试探","让小手停在她身边。","她探过身子，用前爪轻轻碰一碰。"),
        ("蓄力飞扑","试探结束后继续停留。","她压低身子，蹬腿跃起，抱紧手腕。"),
        ("途中发现","她小心走近时，移出链接并停住。","她发现橘子，头顶冒出感叹号，开心地跳起来。"),
        ("找回橘子","她四处寻找时，让橘子重新出现。","她原地一跳，再跑向橘子。"),
        ("试探时回来","她伸爪时，移出链接超过 0.3 秒。","她把注意力转回橘子，准备扑过去。"),
        ("蓄力时回来","她压低身体时，移出链接超过 0.3 秒。","她对准重新出现的橘子，纵身一扑。"),
        ("跳到一半","她看见橘子跳起来时，再移入链接。","小手又出现了，看看她落地后的反应。"),
        ("连过链接","连续经过多个链接，每次间隔不到 0.3 秒。","小手和橘子交替出现，她继续观察。")
    ];
    static readonly (string,string,string)[] English=[
        ("The full chase","Move the orange onto a link and wait.","Doro spots the hand and leaps onto its wrist."),
        ("Sudden stop","Move onto a link as she runs after the orange.","She brakes and tilts her head. Where did it go?"),
        ("Careful steps","Keep the hand still while Doro is far away.","She approaches the wrist one step at a time."),
        ("Looking around","Move the hand as she looks around.","She catches up, then picks up her search."),
        ("A gentle tap","Keep the hand near her while she searches.","She leans in and taps it with a paw."),
        ("Leap & cling","Stay on the link after the tap.","She crouches, springs up and hugs the wrist."),
        ("On the way","Leave the link as she approaches and wait.","She spots the orange and jumps for joy."),
        ("Found it!","Bring back the orange during her search.","She hops in place and runs to the orange."),
        ("Mid-tap","Leave the link for over 0.3 s as she taps.","She turns to pounce on the orange."),
        ("New target","Leave the link for over 0.3 s as she crouches.","She springs toward the orange."),
        ("Mid-jump","Move onto a link during her happy hop.","The hand is back. Watch her as she lands."),
        ("Link to link","Cross links with gaps shorter than 0.3 s.","She keeps watching as the cursor changes.")
    ];
    static readonly (string,string,string)[] Japanese=[
        ("追ってつかむ","オレンジを動かし、リンクの上で止めます。","手に気づき、飛びついて手首をつかみます。"),
        ("急ブレーキ","追いかけている途中でリンクに入ります。","急に立ち止まり、首をかしげます。"),
        ("そっと近づく","まだ遠くにいる間に手を止めます。","一歩ずつ手首のそばまで近づきます。"),
        ("きょろきょろ","周りを探している間に手を動かします。","手に追いつくと、また探し始めます。"),
        ("前足で触る","手を近くで止めたままにします。","身を乗り出して前足でそっと触ります。"),
        ("飛びつく","手に触れた後もリンクの上で待ちます。","しゃがんでから飛び上がり、手首にしがみつきます。"),
        ("途中で発見","そっと歩いている間にリンクを離れます。","オレンジに気づいて、うれしそうに跳びます。"),
        ("見つけた！","探している間にオレンジを戻します。","その場で跳んでからオレンジを追います。"),
        ("触った瞬間","前足を出したらリンクを 0.3 秒以上離れます。","オレンジに向かって飛びかかろうとします。"),
        ("狙いを変える","しゃがんだらリンクを 0.3 秒以上離れます。","戻ってきたオレンジに飛びかかります。"),
        ("ジャンプ中","喜んで跳んでいる間にリンクに入ります。","再び手が現れます。着地した時の反応に注目。"),
        ("次のリンクへ","リンクの間を 0.3 秒未満で移動します。","手とオレンジが交互に現れても見続けます。")
    ];
}
