# 可选的资源制作工具

编译和运行 DoroCursor 直接用仓库里的 `assets`。要复现发布版，请保留其中的三份模型、图标、动作缩略图和第三方声明。手指使用随附的 `assets/finger.bin`。小手页的 12 个缩略图由程序运行时绘制。下方工具仅处理原有的 Doro 和橘子。下面的两个工具各自独立，程序和测试都不会自动调用它们。

## 从运行版模型生成图标和动作缩略图

在 Windows x64 安装 .NET 10 SDK，在仓库根目录打开 PowerShell。以下示例用新的输出目录，重复运行时请换个名称。

```powershell
dotnet build .\tools\Artwork\Artwork.csproj -c Release -o .\artwork-build
dotnet .\artwork-build\Artwork.dll .\artwork-output
```

工具按默认布局读取 `src/` 的当前渲染和动作代码，将 `assets/doro.bin`、`assets/orange.bin` 编入工具。没有这两份文件时也能编译，运行生成步骤前须补齐并重新构建。若使用其他路径，在构建命令中传入 `-p:SourcePath=源码目录的绝对路径` 和 `-p:AssetsPath=模型目录的绝对路径`。

工具在内存里绘制，不启动桌面鼠标或托盘。输出目录必须事先不存在，里面会生成三个文件。

| 文件 | 内容 |
| --- | --- |
| `Orange.ico` | 从橘子网格直接绘制的 10 档图标，尺寸从 16 到 256 像素。 |
| `Gallery.png` | 由 24 个动作画面组成的透明缩略图，每行 6 张。 |
| `frames.csv` | 每张图的动作名称、取样时间、相机角度、裁剪范围与模型校验值。 |

2.1.3 的绕圈动作改为直接在当前身位坐下。用现在的动作代码重新取景，第 12 格会与随附的静态缩略图不同。运行时版本和像素舍入也可能影响其他格子的个别像素。工具不会自动替换发布版资源。

## 从原始 GLB 重新制作模型

仅供已持有原始两份 GLB 且有权使用它们的制作者使用。原件为外部输入。转换器按这两份网格的布局、姿态和拓扑制作，输入、输出均检查 SHA-256。其他来源的 GLB 即使改成相同文件名也无法直接使用。

本地验证环境为 Windows x64、Python 3.13.2 和 Node.js 24.24.0。首次准备依赖时需要网络，转换时可离线。请将两处示例路径换成自己持有的原件路径。

```powershell
python .\tools\models\prepare.py
python .\tools\models\convert.py --doro .\originals\doro.glb --orange .\originals\orange.glb --output .\models-output
```

`prepare.py` 只在本工具目录建立 `.deps`。它通过 pip 安装 NumPy 2.6.0、SciPy 1.18.1 和 Pillow 13.0.0，并下载 meshoptimizer 1.3.0、校验下载包的 SHA-512 后取出简化器及许可。已有同样结构的依赖目录可以跳过这一步，在转换命令中传 `--deps 依赖目录`。

转换时先校正 Doro 的朝向，重建尾根表面，再做网格减面、后半身圆弧调整和纹理缩放。转换器会检查翻面和拼接处，核对两份结果后才在新的目录里写入 `doro.bin` 和 `orange.bin`。输出目录的父目录须已存在。若环境差异导致校验不一致，请保留发布版原有资源并检查依赖版本。

## 许可范围

仓库中的工具源码沿用项目代码许可。角色形象、模型、纹理及其渲染图像的权利归各自权利人。制作工具使用的 [NumPy](https://numpy.org/)、[SciPy](https://scipy.org/)、[Pillow](https://python-pillow.org/) 和 [meshoptimizer](https://github.com/zeux/meshoptimizer) 由用户另行获取，各自许可随相应软件包提供。请勿把本地依赖目录或工具编译产物当作项目源码提交。
