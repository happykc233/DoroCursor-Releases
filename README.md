# Doro 与欧润吉 🍊 Doro & Orange · Doro とオレンジ 2.2.0

**[简体中文](#简体中文)　·　[English](#english)　·　[日本語](#日本語)**

## 简体中文

**鼠标变成小橘子，Doro 追着它满桌面跑。** 停下来等她靠近，轻点左键，她就会咬一口，头顶冒出小爱心。

**[下载 Windows 64 位正式版 · DoroCursor.exe](https://github.com/happykc233/DoroCursor-Releases/releases/download/v2.2.0/DoroCursor.exe)**　·　[版本说明与校验值](https://github.com/happykc233/DoroCursor-Releases/releases/tag/v2.2.0)

免费，免安装。请先阅读下方使用许可。升级时，先右键任务栏右下角的小橘子，选 **退出软件**。双击新版即可运行。开过自启动时，请在原位置替换旧文件。想换目录，先在旧版关闭自启动，再从新版开启。

**想看代码或自己编译？** [浏览源码](./src/) · [下载完整源码 ZIP](https://github.com/happykc233/DoroCursor-Releases/archive/refs/tags/v2.2.0.zip) · [编译与测试](./BUILDING.md#简体中文)

原创程序和脚本按 [MIT 许可](./LICENSE) 开源，允许修改、分发和商用，请保留版权声明和许可全文。构建所需的三个模型、图标和动作图集已包含在仓库里，适用[单独的素材说明](./assets/README.md#简体中文)。

### 2.2.0 新玩法

追橘子时，把鼠标移到会出现手形的链接上。Doro 会刹住脚，歪头冒出问号，再一步步走近。多停留一会儿，看她伸爪、起跳、抱住手腕。也可以打开 **动作 → 小手光标 → 追到抱腕**，随时暂停或重播。

[![小手光标的动作展览，Doro 正在伸爪试探](./docs/hand-cursor.png)](./docs/hand-cursor.png)

- **常规 → 帧率** 默认跟随显示器刷新率。桌面跟随鼠标所在的屏幕，展览跟随设置窗口。也可以手选 30、60、90、120、144、165、180、240、360 FPS。实际帧率会随负载变化。
- 手动启动会启用桌面光标并打开设置。「启用桌面光标」只管本次运行。「开机自启动」开启后，登录 Windows 时只在托盘运行。用过测试版自启动的用户请在测试版中单独关闭。
- 置顶面板挡住角色时，可以右键托盘橘子，试试 **强制面板兼容模式**。首次启动会在本机解包约 100 MiB。[查看完整更新](./CHANGELOG.md#简体中文)

### 和 Doro 玩一会儿

| 试试这个 | 怎么做 |
| --- | --- |
| 🍊 拔河冒汗 | 按住左键拖动，等她咬住，再快速拖远、往回收一点，松开左键。橘子拉得越长，弹回来时就越有劲。 |
| 💫 绕圈坐晕 | 松开鼠标按键，在她身边连续画三个小圈。她会晕乎乎地坐下，站起来后先小跑几步。 |
| 💤 打个盹 | 等 Doro 停稳，松开按键，静置 90 秒。她睡着后，慢慢移动超过一个橘子的宽度，就能叫醒她。 |

点击和拖动依然会传给下面的窗口，请在桌面空白处试。指针变成链接手形时，橘子换成小手，Doro 仍在。进入文字输入区或调整窗口大小时，她和橘子会让开。

- **设置和语言**　双击右下角的小橘子，找不到时点时钟旁的 **∧**。在 **常规** 调大小、透明度、追赶速度和点击白点。点地球图标切换语言。**动作** 里有 36 个演示和触发方法。
- **暂停和退出**　右键小橘子，点 **暂停** 恢复系统指针，点 **恢复** 继续。设置窗口的 **×** 只收起窗口。彻底关闭请选 **退出软件**。删除程序前请先关掉自启动。
- **隐私**　程序在内存中短暂处理鼠标位置和按键状态，不把鼠标轨迹写入文件或上传。设置保存在当前 Windows 用户下。开机自启动默认关闭。两个同名进程中，一个负责在主程序异常退出时恢复系统鼠标。
- **成品使用许可**　免费使用。使用或分发内置运行组件前，请阅读并同意适用的 [Microsoft .NET 库许可](https://dotnet.microsoft.com/en-us/dotnet_library_license.htm) 和[组件许可](https://github.com/dotnet/core/blob/main/license-information-windows.md)，对可再分发组件提供至少与原条款同等的保护。如不同意，请勿使用或分发。[第三方声明](./assets/ThirdPartyNotices.txt)已内置。程序未签名，请核对下载来源和 SHA-256，保留系统防护。

---

## English

**Your pointer turns into an orange, and Doro chases it across your desktop.** Wait for her to catch up, then left-click. She takes a bite and little hearts float up.

**[Download for Windows x64 · DoroCursor.exe](https://github.com/happykc233/DoroCursor-Releases/releases/download/v2.2.0/DoroCursor.exe)**　·　[Release notes & checksum](https://github.com/happykc233/DoroCursor-Releases/releases/tag/v2.2.0)

Free to use. No installation needed. Read the terms below first. To update, right-click the orange in the system tray and choose **Quit**. Double-click the new EXE to run it. If you use **Start with Windows**, replace the old file in the same folder. To move it, turn startup off in the old version first, then turn it back on in the new one.

**Want to build it yourself?** [Browse the code](./src/) · [Download source ZIP](https://github.com/happykc233/DoroCursor-Releases/archive/refs/tags/v2.2.0.zip) · [Build and test](./BUILDING.md#english)

The original code and scripts are available under the [MIT License](./LICENSE). You can modify, share and use the code commercially. Keep the copyright and license notices. All three models, the icon and the action thumbnails are included under [separate asset terms](./assets/README.md#english).

### New in 2.2.0

Move the orange over a link while Doro is chasing it. When the pointer turns into a hand, she stops, tilts her head in surprise and walks closer. Wait for her to reach out and leap onto the wrist. Try **Actions → Hand cursor → The full chase** to pause or replay the sequence. [Preview](./docs/hand-cursor.png)

- **General → Frame rate** follows the display by default. The desktop follows the pointer and the gallery follows the settings window. You can also choose a target of 30, 60, 90, 120, 144, 165, 180, 240 or 360 FPS. Actual rates depend on load.
- Opening the EXE enables the cursor and opens settings. **Desktop cursor** controls the current session. **Start with Windows** starts quietly in the tray at sign-in. Disable any beta startup entry in the beta itself.
- If an overlay covers Doro, try **Force panel compatibility** in the tray menu. The first launch unpacks about 100 MiB locally. [Full release notes](./CHANGELOG.md#english)

### Play with Doro

| Try this | How it works |
| --- | --- |
| 🍊 Tug of war | Hold the left button and drag until she bites. Pull away quickly, ease back a little, then release. The farther you stretch the orange, the harder it bounces back. |
| 💫 Dizzy spell | With all buttons released, move the orange in three tight circles around Doro. She’ll sit down in a daze and take a few slow steps when she gets up. |
| 💤 Nap time | Wait for Doro to stop. Release all buttons and keep still for 90 seconds. To wake her, slowly move the pointer more than one orange width. |

Clicks and drags still reach the window underneath. Try these on an empty part of your desktop. Doro stays visible on links that show the hand cursor. She steps aside for text and resize cursors.

- **Settings & language**　Double-click the orange in the system tray. If it’s hidden, select **∧** next to the clock. In **General**, adjust size, opacity, chase speed and the white click marker. Use the globe to switch languages. **Actions** shows 36 demos and how to trigger them.
- **Pause & quit**　Right-click the orange and choose **Pause** to bring back the system pointer or **Resume** to keep playing. **×** hides the settings window. Choose **Quit** to exit. Turn off **Start with Windows** before removing the app.
- **Privacy**　The app briefly holds mouse positions and button states in memory. It never saves mouse trails to disk or uploads them. Settings stay in your Windows account. Startup is off by default. A second process helps restore your pointer if the main app stops unexpectedly.
- **Bundled components**　Before using or distributing the bundled runtime, read and accept the applicable [Microsoft .NET Library terms](https://dotnet.microsoft.com/en-us/dotnet_library_license.htm) and [component licenses](https://github.com/dotnet/core/blob/main/license-information-windows.md). Provide at least the same protections for redistributable components. If you disagree, do not use or distribute the app. [Third-party notices](./assets/ThirdPartyNotices.txt) are included. The EXE is unsigned. Check the source and SHA-256, and keep system protection on.

---

## 日本語

**マウスポインターがオレンジに変わると、Doro がデスクトップを駆け回り、追いかけてきます。** 追いついたところで左クリック。オレンジをパクッとかじると、小さなハートがふわっと浮かびます。

**[Windows x64 版をダウンロード · DoroCursor.exe](https://github.com/happykc233/DoroCursor-Releases/releases/download/v2.2.0/DoroCursor.exe)**　·　[更新内容とチェックサム](https://github.com/happykc233/DoroCursor-Releases/releases/tag/v2.2.0)

無料で使えます。インストールは不要です。先に下記の利用条件をご確認ください。更新する場合は、通知領域のオレンジを右クリックして **「終了」** を選びます。新しい EXE をダブルクリックすると起動します。自動起動を使っている場合は、元の場所でファイルを置き換えてください。保存先を変えるときは、旧版で自動起動をオフにしてから、新版でオンにします。

**ソースコードを見てみませんか？** [コードを見る](./src/) · [ソース一式をダウンロード](https://github.com/happykc233/DoroCursor-Releases/archive/refs/tags/v2.2.0.zip) · [ビルドとテスト](./BUILDING.md#日本語)

本プロジェクト独自のコードとスクリプトは [MIT ライセンス](./LICENSE) で公開しています。著作権表示と許諾文を残せば、変更・再配布・商用利用ができます。ビルドに必要な 3 つのモデル、アイコン、アクションのサムネイルは同梱しています。[素材の利用条件](./assets/README.md#日本語) は別途ご確認ください。

### 2.2.0 の新機能

オレンジを追いかけているときに、カーソルが手の形になるリンクへ移動してみてください。Doro は立ち止まり、頭に「？」を浮かべて首をかしげ、そっと近づきます。そのまま待つと、前足を伸ばし、手首に飛びつきます。**「アクション → 手のカーソル → 追ってつかむ」** で一時停止やリプレイもできます。[画面を見る](./docs/hand-cursor.png)

- **「一般 → フレームレート」** は標準で画面のリフレッシュレートに合わせます。デスクトップではポインターがある画面、プレビューでは設定ウィンドウがある画面を使います。目標値は 30、60、90、120、144、165、180、240、360 FPS からも選べます。実際の値は負荷により変わります。
- 手動で起動するとカーソルが有効になり、設定が開きます。カーソルのオン・オフは今回の起動中だけ有効です。**「Windows と一緒に起動」** をオンにすると、サインイン時に通知領域で起動します。ベータ版の自動起動はベータ版でオフにしてください。
- 最前面のパネルで隠れる場合は、通知領域の **「パネル互換モードを強制」** をお試しください。初回起動時は約 100 MiB のファイルを展開します。[更新内容](./CHANGELOG.md#日本語)

### Doro と遊ぼう

| 遊び方 | 操作 |
| --- | --- |
| 🍊 汗だく綱引き | 左ボタンを押したままドラッグし、かじりついたら素早く引っ張ります。少し戻してからボタンを離します。長く伸ばすほど、勢いよく跳ね返ります。 |
| 💫 目が回ってぺたん | ボタンを押さずに、Doro を囲むように小さな円を続けて 3 回描きます。目を回して座り込み、立ち上がるとゆっくり走り出します。 |
| 💤 お昼寝 | Doro が止まったらボタンを離し、そのまま 90 秒待ちます。眠ったらオレンジ 1 個分の幅を超えてゆっくり動かすと、目を覚まします。 |

クリックやドラッグは下のウィンドウにも届きます。デスクトップの何もない場所でお試しください。リンク上で手の形に変わっても Doro はそのまま残ります。文字入力やサイズ変更のときは一時的に姿を消します。

- **設定と言語**　通知領域のオレンジをダブルクリックします。見当たらないときは時計の横の **∧** を押してください。**「一般」** では大きさ、不透明度、追いかける速さ、クリック位置の白い点を調整できます。地球のアイコンで言語を切り替えられます。**「アクション」** では 36 種類の動きと操作方法を確認できます。
- **一時停止と終了**　オレンジを右クリックし、**「一時停止」** で通常のポインターに戻し、**「再開」** で遊びを続けられます。**×** は設定画面だけを閉じます。アプリを閉じるには **「終了」** を選びます。削除前に **「Windows と一緒に起動」** をオフにしてください。
- **プライバシー**　マウスの位置やボタンの状態はメモリ上で一時的に処理します。移動の軌跡をファイルに保存したり、外部に送信したりしません。設定は現在の Windows ユーザーごとに保存され、自動起動は初期状態でオフです。もう一つのプロセスは、アプリが異常終了したときにポインターを元に戻すためのものです。
- **利用条件**　同梱のランタイムを使用または配布する前に、適用される [Microsoft .NET ライブラリの使用許諾条件](https://dotnet.microsoft.com/en-us/dotnet_library_license.htm) と[各コンポーネントのライセンス](https://github.com/dotnet/core/blob/main/license-information-windows.md) を確認し、同意してください。再配布可能なコンポーネントには元の条件と同等以上の保護が必要です。同意できない場合は使用・配布をお控えください。[第三者の権利に関する表記](./assets/ThirdPartyNotices.txt) は同梱されています。EXE は未署名です。配布元と SHA-256 を確認し、セキュリティ保護は有効にしておいてください。

---

© 2026 happykc233 · 角色、模型和第三方组件的权利归各自权利人所有。 · Characters, models and third-party components belong to their respective rights holders. · キャラクター、モデル、第三者のコンポーネントに関する権利は、各権利者に帰属します。
