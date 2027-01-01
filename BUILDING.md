# 编译与测试 · Build and test · ビルドとテスト

[简体中文](#简体中文)　·　[English](#english)　·　[日本語](#日本語)

Windows x64　·　[PowerShell 7](https://learn.microsoft.com/powershell/scripting/install/installing-powershell-on-windows)　·　[.NET SDK 10.0.405 x64](https://dotnet.microsoft.com/download/dotnet/10.0)　·　[global.json](./global.json)

## 简体中文

只想使用软件可以[直接下载正式版](https://github.com/happykc233/DoroCursor-Releases/releases/latest/download/DoroCursor.exe)。要自己编译，请安装上面指定的工具，克隆仓库或[下载并解压源码](https://github.com/happykc233/DoroCursor-Releases/archive/refs/tags/v2.2.0.zip)。从能看到 `build.ps1` 的目录打开 PowerShell 7，依次运行下方[命令](#commands)。

首次运行 `Restore` 会联网从 NuGet.org 下载依赖，之后测试和打包都能使用本地缓存。不需要原始 GLB、Blender 或其他项目。成品在 `out/publish/release/DoroCursor.exe`。双击前，请先从系统托盘退出旧版。

每次运行都请指定新输出目录，例如 `./out/test-2`。三个步骤共用默认的 `.packages` 缓存，也可以用 `-Packages` 指定同一个位置。测试使用模拟输入和隔离窗口，不会运行桌面鼠标。分享日志前请检查其中的本机路径。

## English

[Download the EXE](https://github.com/happykc233/DoroCursor-Releases/releases/latest/download/DoroCursor.exe) to use the app directly. To build from source, install the tools above, clone the repository or extract the [source ZIP](https://github.com/happykc233/DoroCursor-Releases/archive/refs/tags/v2.2.0.zip), then run the [commands](#commands) in PowerShell 7 from the folder containing `build.ps1`.

Only the initial restore needs NuGet.org. The remaining steps use the same local cache (`.packages` by default, or the path you supply with `-Packages`). The prepared assets are included. You do not need the original GLBs or Blender. Use a fresh output folder for each run. Quit any running copy from the tray before opening `out/publish/release/DoroCursor.exe`.

Tests use simulated input and isolated windows. They do not activate the desktop cursor. Check logs for local paths before sharing them.

## 日本語

アプリを使うだけなら [EXE をダウンロード](https://github.com/happykc233/DoroCursor-Releases/releases/latest/download/DoroCursor.exe) してください。ビルドする場合は上記のツールを用意し、リポジトリをクローンするか、[ソース ZIP](https://github.com/happykc233/DoroCursor-Releases/archive/refs/tags/v2.2.0.zip) を展開します。`build.ps1` があるフォルダーで PowerShell 7 を開き、下の[コマンド](#commands)を実行してください。

初回の復元時のみ NuGet.org に接続します。全手順で同じキャッシュ（既定の `.packages` または `-Packages` で指定した場所）を使い、出力先には毎回新しいフォルダーを指定してください。元の GLB や Blender は不要です。旧版を通知領域から終了してから `out/publish/release/DoroCursor.exe` を開きます。

テストには模擬入力と独立したウィンドウを使用し、デスクトップ用ポインターは起動しません。ログを共有する前にローカルパスをご確認ください。

## 2.2.0

- 构建请保留整个 `tests` 目录。正式版的隔离自检使用其中的测试代码和三份模拟轨迹。公开工程使用 `Publish` 或 `Release` 都会生成正式版。
- Keep the entire `tests` directory. The EXE includes checks and three simulated replay files for isolated tests. Both `Publish` and `Release` build the stable version.
- `tests` ディレクトリは丸ごと残してください。分離テスト用のコードと 3 つの模擬データを EXE に組み込みます。`Publish` と `Release` はどちらも正式版を生成します。

## Commands

```powershell
.\build.ps1 -Task Restore -Output ./out/restore
.\build.ps1 -Task Test -Output ./out/test
.\build.ps1 -Task Publish -Output ./out/publish
Get-FileHash -Algorithm SHA256 ./out/publish/release/DoroCursor.exe
```

### 2.2.0 · Windows x64

| Check | Expected |
| --- | --- |
| SDK | 10.0.405 |
| .NET runtime | 10.0.16 |
| Size | 56,910,520 bytes |
| SHA-256 | `63071618FC26A447CE72D2DDD64C586BBA87E216CA93A5C237E287484DB4F71B` |

### 代码导览 · Source map · コード案内

| Files | 简体中文 | English | 日本語 |
| --- | --- | --- | --- |
| [Program.cs](./src/Program.cs) · [Desktop.cs](./src/Desktop.cs) | 桌面循环 | Desktop loop | 描画ループ |
| [PointerFeed.cs](./src/PointerFeed.cs) · [DesktopCursor.cs](./src/DesktopCursor.cs) | 输入与指针恢复 | Input and cursor restoration | 入力とポインターの復元 |
| [Interaction.cs](./src/Interaction.cs) · [OrbitTracker.cs](./src/OrbitTracker.cs) · [ReturnTrot.cs](./src/ReturnTrot.cs) | 点击、绕圈与起步 | Clicks, circling and recovery | クリック、回転、起き上がり |
| [Renderer.cs](./src/Renderer.cs) · [Rig.cs](./src/Rig.cs) | 3D 绘制与动作 | Rendering and animation | 3D 描画と動き |
| [SettingsWindow.cs](./src/SettingsWindow.cs) · [SettingsStore.cs](./src/SettingsStore.cs) | 设置与保存 | Settings and persistence | 設定と保存 |
| [HandEngine.cs](./src/HandEngine.cs) · [HandGallery.cs](./src/HandGallery.cs) | 小手动作和展览 | Hand interactions and gallery | 手の動きとプレビュー |
| [FrameRates.cs](./src/FrameRates.cs) · [FramePulse.cs](./src/FramePulse.cs) | 刷新率与帧调度 | Display rates and frame timing | リフレッシュレートと描画タイミング |
| [tests](./tests/) | 独立测试程序 | Standalone tests | 独立テスト |
| [assets](./assets/) | 运行资源与权属 | Assets and licenses | 同梱素材とライセンス |
| [tools](./tools/) | 可选素材工具 | Optional asset tools | 素材作成ツール |
