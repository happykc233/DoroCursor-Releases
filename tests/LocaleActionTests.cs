using static DoroCursor.WindowQA;
namespace DoroCursor;

internal static partial class LocaleTests
{
    static readonly string[][] ExpectedNames=
    [
        ["呼吸转头","小步快跑","冲刺急刹","一口爱心","扑个空","拔河冒汗","转圈反甩","左右摇摆","轻轻弹开","踉跄几步","撞翻起身","绕圈坐晕","歪头托腮","打哈欠","伸懒腰","强撑瞌睡","趴下闭眼","熟睡飘字（Zzz）","梦里吃橘子","翻身露肚","揉眼醒来","起床气","受惊弹起","完整入睡"],
        ["Breathe & turn","Quick steps","Dash & brake","Heart bite","Missed bite","Tug of war","Spin & reverse","Side to side","Soft bounce","Stumble","Tumble & rise","Dizzy spell","Chin rest","Yawn","Stretch","Fighting sleep","Drift off","Floating Zzz","Orange dreams","Belly up","Sleepy eyes","Grumpy wake-up","Startled awake","90s to sleep"],
        ["呼吸と振り向き","ちょこちょこ走り","ダッシュ急停止","パクッとハート","パクッと空振り","汗だく綱引き","くるっと逆回転","左右にゆらゆら","ポンと弾む","よろよろ歩き","転んで起きる","目が回ってぺたん","首を傾げてほおづえ","あくび","伸び","眠気と格闘","伏せてうとうと","すやすや（Zzz）","オレンジの夢","ごろんと仰向け","目をこすって起床","寝起きは不機嫌","びっくり飛び起き","眠るまでの90秒"],
    ];
    static void CheckCopy(UiLanguage language,int index,(string Name,string How,string Detail) item)
    {
        Check(item.Name==ExpectedNames[(int)language][index],"Wrong action label "+index);
        string full=item.Name+" "+item.How+" "+item.Detail;
        Check(!full.Contains('�')&&item.How.Length>3&&item.Detail.Length>3,"Missing copy "+index);
        if(language==UiLanguage.English)
        {
            Check(!full.Any(c=>c>=0x3000&&c<=0x9fff),"Mixed English "+index);
            if(index is >=5 and <=10)Check(item.How.Contains("left button"),"Missing left-button condition");
        }
        if(index==21)
            Check(item.How.Contains('3')&&item.How.Contains('5')&&item.Detail.Contains("> <"),"Grumpy trigger/result");
        if(index==23)
            Check(item.How.Contains("90")&&item.Detail.Contains(language switch
            {
                UiLanguage.English=>"paused",UiLanguage.Japanese=>"一時停止",_=>"暂停"
            }),"Sleep timing or desktop state");
    }

    static void ActionLabels(Renderer renderer,string folder,StreamWriter log)
    {
        using var copy=File.CreateText(Path.Combine(folder,"action-copy.tsv"));
        copy.WriteLine("language\tid\tname\ttrigger\tresult\taccessible_label\taccessible_description");
        using var times=File.CreateText(Path.Combine(folder,"cues.tsv"));
        times.WriteLine("language\tid\tseconds\tpose\tvisible_cue");
        var memory=new Memory();
        using var w=new SettingsWindow(renderer,()=>true,memory,WorkAreas[2]);
        w.LayoutScreen(WorkAreas[0],120);
        foreach(var language in Enum.GetValues<UiLanguage>())
        {
            string L(string key)=>TextCatalog.Fmt(language,key);
            w.Choose(language);
            string code=TextCatalog.Code(language);
            w.ShowActions(true);
            var commands=w.PageControls.OfType<SettingsCommand>().OrderBy(b=>b.TabIndex).ToArray();
            var play=commands.Single(c=>c.TabIndex==30);
            Check(commands[2].Text==L("日常互动")&&commands[3].Text==L("待机与睡眠")&&
                commands[^1].Text==L("重播"),"Groups or replay");
            for(int i=0;i<24;i++)
            {
                w.SelectAction(i);
                var selected=commands.Single(b=>b.TabIndex is >=10 and <30&&b.Selected);
                var item=ActionCatalog.Get(language,i);
                CheckCopy(language,i,item);
                Check(selected.Text==item.Name&&selected.AccessibleName==item.Name&&
                    selected.AccessibleDescription!.Contains(item.How)&&selected.AccessibleDescription.Contains(item.Detail)&&
                    selected.ActionIndex==i&&w.SelectedAction==i,"Mismatched card, clip or screen-reader information");
                copy.WriteLine($"{code}\t{i:00}\t{item.Name}\t{item.How}\t{item.Detail}\t{selected.AccessibleName}\t{selected.AccessibleDescription}");
                Check(play.Playing&&play.Text==L("暂停")&&play.AccessibleName==play.Text,"Play status");
                w.TogglePlayback();
                Check(!play.Playing&&play.Text==L("继续")&&play.AccessibleName==play.Text,"Pause status");
                if(i is not (21 or 23))continue;
                string Cue(double s)
                {
                    var frame=w.CurrentDemo!.Sample(s);
                    string cue=w.LocalCue(i,frame);
                    times.WriteLine($"{code}\t{i}\t{s:F4}\t{frame.Pose.Sleep.Act}\t{cue}");
                    return cue;
                }
                if(i==21)
                {
                    Check(Cue(0)==L("3 秒内轻点 5 次"),"Missing grumpy opening");
                    int tap=0;
                    foreach(int tick in new[]{36,88,130,166,210})
                    {
                        string cue=Cue(tick/60d);
                        tap++;
                        Check(cue==(tap==5?L("第 5 下 · 起床了"):L("原地轻点 · 第 {n} 下").Replace("{n}",tap.ToString())),"Bad tap "+tap);
                    }
                    w.SeekPaused(3.62);
                    PreferenceTests.Save(w,folder,code+"-05-grumpy");
                }
                else
                {
                    foreach(int second in new[]{0,37,89,90})
                        Check(Cue(second)==L("原速 {t} / 90 秒").Replace("{t}",second.ToString()),"Elapsed time");
                    Check(w.CurrentDemo!.Sample(90).Pose.Sleep.Act==SleepAct.Asleep&&w.CurrentDemo.Sample(90-1d/60).Pose.Sleep.Act!=SleepAct.Asleep,"90 s boundary");
                    w.SeekPaused(90);
                    PreferenceTests.Save(w,folder,code+"-06-asleep");
                }
            }
            w.ShowActions(false);
        }
        log.WriteLine("72 action IDs matched names, gestures, results, accessible names and command states. Three languages checked at taps 1–5 and seconds 0, 37, 89 and 90.");
        w.LayoutScreen(WorkAreas[2],96);
        w.Choose(UiLanguage.Chinese);
        w.ShowActions(true);
        w.SelectAction(23);
        w.SeekPaused(37);
        var camera=w.ActionCamera;
        camera.Grab(0);
        camera.Drag(.86f,.2);
        camera.Drop(.4);
        camera.Wheel(120);
        var angle=camera.Yaw;
        var zoom=camera.Zoom;
        var guide=camera.Guide;
        var gallery=w.Gallery;
        var demo=w.CurrentDemo;
        var frame37=demo!.Sample(37);
        using var before=Capture(w);
        before.Save(Path.Combine(folder,"37-before.png"),System.Drawing.Imaging.ImageFormat.Png);
        w.ShowActions(false);
        w.Picker.Command(Keys.Enter);
        w.Picker.Command(Keys.End);
        w.Picker.Command(Keys.Enter);
        w.ShowActions(true);
        using var after=Capture(w);
        after.Save(Path.Combine(folder,"37-after.png"),System.Drawing.Imaging.ImageFormat.Png);
        Check(w.Language==UiLanguage.Japanese&&w.SelectedAction==23&&w.PlaybackSeconds==37&&!w.Playing&&
            w.PageControls.Single(c=>c.TabIndex==30).Text=="再開","Paused language change");
        Check(w.CurrentDemo==demo&&demo.Sample(37)==frame37&&w.Gallery==gallery&&camera.Guide==guide&&
            camera.Yaw==angle&&camera.Zoom==zoom,"Language changed clip, gallery, time, angle or zoom");
        var area=w.SceneArea;
        int pixels=0;
        for(int y=area.Top;y<area.Bottom-20;y++)
        for(int x=area.Left;x<area.Right;x++)
        {
            Check(before.GetPixel(x,y)==after.GetPixel(x,y),"Scene pixel changed across languages");
            pixels++;
        }
        w.TogglePlayback();
        Check(w.Playing&&w.PlaybackSeconds==37,"Resume from 37");
        w.ShowActions(false);
        w.Choose(UiLanguage.English);
        w.ShowActions(true);
        Check(w.Playing&&w.CurrentDemo==demo&&w.SelectedAction==23&&w.PlaybackSeconds==37&&
            w.PageControls.Single(c=>c.TabIndex==30).Text=="Pause","Playing language change");
        Check(memory.Writes==0,"Language or preview wrote preferences");
        log.WriteLine($"Pause 37.000 s, rotation {angle:F3} rad, zoom {zoom:F3}. Chinese to Japanese: {pixels} unchanged preview pixels; same clip and gallery. English returned playing. Hidden replay, no live desktop.");
    }
}
