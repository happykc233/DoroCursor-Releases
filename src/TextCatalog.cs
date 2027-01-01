namespace DoroCursor;

internal enum UiLanguage { Chinese,English,Japanese }

internal static partial class TextCatalog
{
    static UiLanguage? desktop;
    internal static event Action<UiLanguage>? DesktopLanguageChanged;
    internal static UiLanguage DesktopLanguage
    {
        get
        {
            if(desktop!=null)return desktop.Value;
            // A launch error can happen before the settings window exists.
            try { return Parse(new WindowsSettings().ReadLanguage()); }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException)
            { return UiLanguage.Chinese; }
        }
    }
    internal static void SetDesktopLanguage(UiLanguage value)
    {
        if(desktop==value)return;
        desktop=value;
        DesktopLanguageChanged?.Invoke(value);
    }

    internal static string ErrorMessage(UiLanguage language,Exception error)
    {
        string L(string key)=>Fmt(language,key);
        // Only show known product messages. OS exception text may be in a
        // different language or contain internal paths; retain the error code.
        if(error.Message is "无法启动指针保护。" or "无法确认指针恢复保护，已保留原指针。" or
            "指针保护已停止，已还原鼠标。" or "找不到任务栏通知区域，已保留原指针。")
            return L(error.Message);
        string summary=L("启动失败，请检查程序是否完整。");
        return error switch
        {
            {Message:"模型资源格式有误"}=>summary+"\n"+L(error.Message),
            System.ComponentModel.Win32Exception w=>summary+"\n"+string.Format(L("Windows 错误 {0}"),w.NativeErrorCode),
            _=>summary
        };
    }
    internal static void Error(Exception error)
    {
        var language=DesktopLanguage;
        MessageBox.Show(ErrorMessage(language,error),Fmt(language,"Doro 与欧润吉"),
            MessageBoxButtons.OK,MessageBoxIcon.Error);
    }

    internal static readonly string[] Names=["简体中文","English","日本語"];
    static readonly string[] Codes=["zh-CN","en","ja"];
    internal static string Code(UiLanguage language)=>Codes[(int)language];
    internal static UiLanguage Parse(string? code)=>Array.IndexOf(Codes,code) switch
    {
        1=>UiLanguage.English,2=>UiLanguage.Japanese,_=>UiLanguage.Chinese
    };

    // Canonical Chinese labels are stable lookup keys. Values are for
    // display only, never used to identify a command or persisted setting.
    internal static string Fmt(UiLanguage language,string key)
    {
        if(language==UiLanguage.Chinese||!Translations.TryGetValue(key,out var pair))return key;
        return language==UiLanguage.English?pair.English:pair.Japanese;
    }

    internal static readonly Dictionary<string,(string English,string Japanese)> Translations=new()
    {
        ["Doro 与欧润吉"]=("Doro & Orange","Doro とオレンジ"),
        ["鼠标设置"]=("Mouse settings","マウス設定"),
        ["常规"]=("General","一般"),
        ["动作"]=("Actions","アクション"),
        ["语言"]=("Language","言語"),
        ["Doro 大小"]=("Doro size","Doro の大きさ"),
        ["Doro 不透明度"]=("Doro opacity","Doro の不透明度"),
        ["橘子大小"]=("Orange size","オレンジの大きさ"),
        ["橘子不透明度"]=("Orange opacity","オレンジの不透明度"),
        ["显示点击小白点"]=("Show white click marker","クリック位置を白い点で表示"),
        ["拉长时在叶子端"]=("At the leafy end when stretched","伸びたときは葉のついた先端に表示"),
        ["追赶速度"]=("Chase speed","追いかける速さ"),
        ["帧率"]=("Frame rate","フレームレート"),
        ["自动跟随显示器 · {0} Hz"]=("Match display · {0} Hz","画面に合わせる · {0} Hz"),
        ["自动 · {0} Hz"]=("Auto · {0} Hz","自動 · {0} Hz"),
        ["设置读取失败，请检查权限。"]=("Couldn’t read settings. Check permissions.","設定を読み取れません。権限を確認してください。"),
        ["开机自启动"]=("Start with Windows","Windows と一緒に起動"),
        ["恢复默认设置"]=("Restore defaults","初期設定に戻す"),
        ["更改自动保存"]=("Changes saved automatically","変更は自動で保存されます"),
        ["无法保存，请检查系统权限"]=("Couldn’t save. Check your permissions.","保存できません。権限を確認してください。"),
        ["拖动旋转"]=("Drag to rotate","ドラッグで回転"),
        ["滚轮缩放"]=("Scroll to zoom","ホイールで拡大縮小"),
        ["双击复位"]=("Double-click to reset","ダブルクリックでリセット"),
        ["运行中"]=("Running","動作中"),
        ["已暂停"]=("Paused","一時停止中"),
        ["实时预览"]=("Live preview","ライブプレビュー"),
        ["设置预览"]=("Settings preview","設定プレビュー"),
        ["实际大小"]=("Actual size","実寸表示"),
        ["再点 1:1 返回放大预览"]=("Click 1:1 again to return to the enlarged view.","もう一度 1:1 を押すと拡大表示に戻ります。"),
        ["关闭窗口后，桌面互动会继续。"]=("Doro stays active when you close this window.","閉じても Doro は動き続けます。"),
        ["在任务栏托盘里可暂停或退出。"]=("Use the tray icon to pause or quit.","トレイアイコンから一時停止・終了できます。"),
        ["关闭窗口后，仍会保持暂停。"]=("Doro stays paused when you close this window.","閉じても一時停止のままです。"),
        ["在任务栏托盘里可恢复或退出。"]=("Use the tray icon to resume or quit.","トレイアイコンから再開・終了できます。"),
        ["打开设置"]=("Open settings","設定を開く"),
        ["暂停"]=("Pause","一時停止"),
        ["恢复"]=("Resume","再開"),
        ["退出软件"]=("Quit","終了"),
        ["找不到任务栏通知区域，已保留原指针。"]=("System tray unavailable. Your original pointer is still active.","通知領域が見つかりません。元のマウスポインターを維持します。"),
        ["日常互动"]=("Everyday play","いつもの遊び"),
        ["待机与睡眠"]=("Idle & sleep","待機と睡眠"),
        ["动作演示"]=("Action preview","アクションプレビュー"),
        ["触发方法"]=("How to trigger","きっかけ"),
        ["继续"]=("Resume","再開"),
        ["重播"]=("Replay","最初から再生"),
        ["3 秒内轻点 5 次"]=("Click 5 times in 3 seconds","3 秒以内に 5 回クリック"),
        ["原地轻点 · 第 {n} 下"]=("Click in place · {n} of 5","その場でクリック · {n} 回目"),
        ["第 5 下 · 起床了"]=("Click 5 · Awake!","5 回目 · 起きた！"),
        ["原速 {t} / 90 秒"]=("Real time · {t} / 90 s","等速 · {t} / 90 秒"),
        ["选择"]=("Select","選択"),
        ["已开启"]=("On","オン"),
        ["已关闭"]=("Off","オフ"),
        ["最小化"]=("Minimize","最小化"),
        ["最大化"]=("Maximize","最大化"),
        ["还原"]=("Restore","元に戻す"),
        ["关闭"]=("Close","閉じる"),
        ["启动失败，请检查程序是否完整。"]=("Couldn’t start. Check that the app file is intact.","起動できません。アプリのファイルが破損していないか確認してください。"),
        ["无法启动指针保护。"]=("Couldn’t start pointer protection. Your original pointer is still active.","ポインター保護を開始できません。元のポインターを維持しています。"),
        ["无法确认指针恢复保护，已保留原指针。"]=("Couldn’t verify pointer protection. Your original pointer is still active.","ポインター保護を確認できないため、元のポインターを維持しています。"),
        ["指针保护已停止，已还原鼠标。"]=("Pointer protection stopped. Your original pointer has been restored.","ポインター保護が停止したため、元のポインターに戻しました。"),
        ["自启动已指向其他程序"]=("Another app uses this startup entry.","別のアプリがこの起動項目を使用中です。"),
        ["保存失败，请检查权限后重试。"]=("Couldn’t save. Check permissions and retry.","保存できません。権限を確認して再試行してください。"),
        ["语言保存失败，请检查权限后重试。"]=("Couldn’t save language. Check permissions and retry.","言語を保存できません。権限を確認して再試行してください。"),
        ["窗口保存失败，请检查权限后重试。"]=("Couldn’t save window. Check permissions and retry.","ウィンドウを保存できません。権限を確認して再試行してください。"),
        ["{0} 像素"]=("{0} px","{0} px"),
        ["{0} 倍"]=("{0}×","{0} 倍"),
        ["已选择"]=("Selected","選択中"),
        ["语言选项"]=("Language options","言語の選択肢"),
        ["模型资源格式有误"]=("The model file has an invalid format.","モデルファイルの形式が正しくありません。"),
        ["启动失败，无法读取模型文件。"]=("Couldn’t start. The model file can’t be read.","モデルを読み込めないため起動できません。"),
        ["语言读取失败，请检查权限。"]=("Can’t read language. Check permissions.","言語を読み取れません。権限を確認してください。"),
        ["Windows 错误 {0}"]=("Windows error {0}","Windows エラー {0}"),
    };
}
