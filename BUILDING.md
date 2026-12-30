# 编译与测试 · Build and test · ビルドとテスト

[简体中文](#简体中文)　·　[English](#english)　·　[日本語](#日本語)

Windows x64　·　[PowerShell 7](https://learn.microsoft.com/powershell/scripting/install/installing-powershell-on-windows)　·　[.NET SDK 10.0.405 x64](https://dotnet.microsoft.com/download/dotnet/10.0)　·　[global.json](./global.json)

## 简体中文

只想使用软件可以[直接下载正式版](https://github.com/happykc233/DoroCursor-Releases/releases/latest/download/DoroCursor.exe)。要自己编译，请安装上面指定的工具，克隆仓库或[下载并解压源码](https://github.com/happykc233/DoroCursor-Releases/archive/refs/heads/main.zip)。从能看到 `build.ps1` 的目录打开 PowerShell 7，依次运行下方[命令](#commands)。

首次运行 `Restore` 会联网从 NuGet.org 下载依赖，之后测试和打包都能使用本地缓存。不需要原始 GLB、Blender 或其他项目。成品在 `out/publish/release/DoroCursor.exe`。双击前，请先从系统托盘退出旧版。

每次运行都请指定新输出目录，例如 `./out/test-2`。三个步骤共用默认的 `.packages` 缓存，也可以用 `-Packages` 指定同一个位置。测试使用模拟输入和隔离窗口，不会运行桌面鼠标。分享日志前请检查其中的本机路径。

## English

[Download the EXE](https://github.com/happykc233/DoroCursor-Releases/releases/latest/download/DoroCursor.exe) to use the app directly. To build from source, install the tools above, clone the repository or extract the [source ZIP](https://github.com/happykc233/DoroCursor-Releases/archive/refs/heads/main.zip), then run the [commands](#commands) in PowerShell 7 from the folder containing `build.ps1`.

Only the initial restore needs NuGet.org. The remaining steps use the same local cache (`.packages` by default, or the path you supply with `-Packages`). The prepared assets are included. You do not need the original GLBs or Blender. Use a fresh output folder for each run. Quit any running copy from the tray before opening `out/publish/release/DoroCursor.exe`.

Tests use simulated input and isolated windows. They do not activate the desktop cursor. Check logs for local paths before sharing them.

## 日本語

アプリを使うだけなら [EXE をダウンロード](https://github.com/happykc233/DoroCursor-Releases/releases/latest/download/DoroCursor.exe) してください。ビルドする場合は上記のツールを用意し、リポジトリをクローンするか、[ソース ZIP](https://github.com/happykc233/DoroCursor-Releases/archive/refs/heads/main.zip) を展開します。`build.ps1` があるフォルダーで PowerShell 7 を開き、下の[コマンド](#commands)を実行してください。

初回の復元時のみ NuGet.org に接続します。全手順で同じキャッシュ（既定の `.packages` または `-Packages` で指定した場所）を使い、出力先には毎回新しいフォルダーを指定してください。元の GLB や Blender は不要です。旧版を通知領域から終了してから `out/publish/release/DoroCursor.exe` を開きます。

テストには模擬入力と独立したウィンドウを使用し、デスクトップ用ポインターは起動しません。ログを共有する前にローカルパスをご確認ください。

## Commands

```powershell
.\build.ps1 -Task Restore -Output ./out/restore
.\build.ps1 -Task Test -Output ./out/test
.\build.ps1 -Task Publish -Output ./out/publish
Get-FileHash -Algorithm SHA256 ./out/publish/release/DoroCursor.exe
```

### 2.1.3 · Windows x64

| Check | Expected |
| --- | --- |
| SDK | 10.0.405 |
| .NET runtime | 10.0.16 |
| Size | 53,274,296 bytes |
| SHA-256 | `C7D1DE5B5ED81A4228932F86553D6EB226CE1E5526B4CA4C230478B480509F2C` |

### 代码导览 · Source map · コード案内

| Files | 简体中文 | English | 日本語 |
| --- | --- | --- | --- |
| [Program.cs](./src/Program.cs) · [Desktop.cs](./src/Desktop.cs) | 桌面循环 | Desktop loop | 描画ループ |
| [PointerFeed.cs](./src/PointerFeed.cs) · [DesktopCursor.cs](./src/DesktopCursor.cs) | 输入与指针恢复 | Input and cursor restoration | 入力とポインターの復元 |
| [Interaction.cs](./src/Interaction.cs) · [OrbitTracker.cs](./src/OrbitTracker.cs) · [ReturnTrot.cs](./src/ReturnTrot.cs) | 点击、绕圈与起步 | Clicks, circling and recovery | クリック、回転、起き上がり |
| [Renderer.cs](./src/Renderer.cs) · [Rig.cs](./src/Rig.cs) | 3D 绘制与动作 | Rendering and animation | 3D 描画と動き |
| [SettingsWindow.cs](./src/SettingsWindow.cs) · [SettingsStore.cs](./src/SettingsStore.cs) | 设置与保存 | Settings and persistence | 設定と保存 |
| [tests](./tests/) | 独立测试程序 | Standalone tests | 独立テスト |
| [assets](./assets/) | 运行资源与权属 | Assets and licenses | 同梱素材とライセンス |
| [tools](./tools/) | 可选素材工具 | Optional asset tools | 素材作成ツール |
