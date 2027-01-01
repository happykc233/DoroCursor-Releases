# 运行素材 · Runtime assets · 同梱素材

| File | 简体中文 | English | 日本語 |
| --- | --- | --- | --- |
| `doro.bin` | Doro 模型与贴图 | Doro mesh and texture | Doro のモデルとテクスチャ |
| `orange.bin` | 欧润吉模型与贴图 | Orange mesh and texture | オレンジのモデルとテクスチャ |
| `finger.bin` | 手指模型与贴图 | Hand cursor mesh and texture | 手のカーソルのモデルとテクスチャ |
| `Orange.ico` | 程序图标 | Application icon | アプリのアイコン |
| `Gallery.png` | 前 24 个动作的缩略图，另 12 个小手动作由程序绘制 | 24 thumbnails. The app renders the other 12 hand actions at runtime. | 24 種類のサムネイル。手の動き 12 種類は実行時に描画します。 |
| [ThirdPartyNotices.txt](./ThirdPartyNotices.txt) | 第三方许可与声明 | Third-party notices | 第三者のライセンスと表記 |

## 简体中文

这里的五个素材文件随软件提供，可以直接在本地编译和体验。它们以及角色形象的相关权利归各自权利人所有，项目代码的 [MIT 许可](../LICENSE) 不涵盖这些素材。如要将素材单独发布、用于其他项目或商业用途，请向相关权利人确认许可。第三方组件遵循各自的许可。

`Resources.props` 是项目的构建配置，适用代码许可。编译时不需要原始 GLB。模型读取逻辑见 [Mesh.cs](../src/Mesh.cs)。

## English

The five artwork files are supplied with the project so you can build and run it locally. The characters and artwork remain the property of their respective rights holders. The [MIT License](../LICENSE) for the code does not cover the artwork. Check with the relevant rights holders before distributing assets separately, reusing them in another project or using them commercially. Third-party components retain their own licenses.

`Resources.props` is build configuration and follows the code license. You do not need the original GLB files to build the app. See [Mesh.cs](../src/Mesh.cs) for the model reader.

## 日本語

5 つの素材ファイルを同梱しているため、そのままローカルでビルドして実行できます。キャラクターや素材の権利は各権利者に帰属し、コードの [MIT ライセンス](../LICENSE) の対象外です。素材の単独配布、別のプロジェクトでの再利用、商用利用については、各権利者にご確認ください。第三者のコンポーネントにはそれぞれのライセンスが適用されます。

`Resources.props` はビルド設定であり、コードと同じライセンスが適用されます。アプリのビルドに元の GLB ファイルは不要です。モデルの読み込み処理は [Mesh.cs](../src/Mesh.cs) をご覧ください。
