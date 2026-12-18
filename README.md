# 3D 穿搭试衣间

面向 Windows 的离线 3D 穿搭软件。用户从内置衣橱点击一件上衣或下装，系统围绕这件单品推荐最多三套搭配，并让当前模特直接试穿第一套。切换搭配时，选中的单品会保留，服装、鞋子和配饰随整套搭配更新。

**当前版本 0.3.0 · Windows x64 试用版**　启动和切换模特时只显示居中的正面全身像，头顶不显示方向标签。正视图、侧视图和后视图使用原有参考图与三维服装，拖动旋转时使用原有实时 3D 人物。

## 快速试用

工作区内可直接双击 `build/FittingStudio.exe`。复制到另一台电脑时，请完整解压 `build/FittingStudio-win-x64.zip`，保留同目录下的 `FittingStudio.pck` 和 `data_FittingStudio_windows_x86_64` 文件夹，再运行程序。便携包已包含 .NET 运行时。

1. 在「上衣」里选一件针织衫，查看自动试穿的第一套搭配。
2. 点击其他推荐行，对比裤装、鞋子和配饰。切换到「下装」并点击裤子，可以围绕裤子重新推荐。
3. 在试穿区按住鼠标左键左右拖动，松开后停在当前角度。滚轮缩放，换装保留视角。点击人物下方的「正视图」「侧视图」「后视图」可单独查看对应方向，并能从该方向继续拖动。点击「恢复视角」回到单人正面并保留搭配，点击「重置试穿」同时恢复默认穿搭。
4. 点击「男模特」切换角色。[查看男模特界面](docs/male-preview.png)。鞋子和配饰可以点开查看详情。

![实机换装预览](docs/preview.png)

## 首版体验

- 内置衣橱覆盖通勤、休闲和约会。推荐使用当前模特可试穿的单品，在本地计算。
- [女模特](docs/female-views.png)梳低马尾，穿白色吊带、高腰短裤和厚底白鞋。[男模特](docs/male-views.png)留深棕短发，穿白色圆领短袖、浅灰长裤和平底白鞋。
- [试穿衣橱套装](docs/outfit.png)时，三个视角同时替换全部衣物和鞋，移除上一套配饰。默认服装与试穿服装互斥。
- 支持查看整套 3D 搭配、拖动旋转、滚轮缩放和重置试穿。首版按离线使用设计。

人物规格、推荐规则、数据安全、性能目标及发布验收见 [产品需求文档](docs/3D穿搭试衣间-PRD.md)。

## 如何运行

### 开发版

1. 在 Windows x64 上安装 **Godot 4.8 .NET 版**和 **.NET 10 SDK**。安装 SDK 后可用 `dotnet --list-sdks` 检查是否列出 `10.0` 开头的版本。[Godot Windows 下载](https://godotengine.org/download/windows/) · [Godot C# 环境要求](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_basics.html)
2. 在 Godot 项目管理器中导入根目录的 `project.godot`，等待编辑器加载，构建 C# 项目。
3. 点击 **运行项目** 或按 F5。已提交的 `assets/` 场景可直接加载。

如果已把 Godot .NET 可执行文件配置为 `godot-mono` 命令，也可以在 `project.godot` 所在目录运行以下命令。[Godot 命令行文档](https://docs.godotengine.org/en/stable/tutorials/editor/command_line_tutorial.html)

```powershell
dotnet build FittingStudio.csproj
godot-mono --path .
```

### 构建和测试

使用 PowerShell 7，在项目根目录执行。下列脚本的 `-Godot` 参数接受 Godot .NET 控制台版可执行文件的完整路径，默认命令名为 `godot-mono`。此工作区已有本地工具时，可直接执行 `./tools/local.ps1` 启动调试版。

| 任务 | 命令或步骤 |
| --- | --- |
| 编译并检查模型、推荐与换装 | `./tools/windows.ps1 -CheckOnly` |
| 图形检查与截图 | `godot-mono --path . -- --check-studio` |
| 低画质旋转和换装性能采样 | `godot-mono --path . -- --check-studio --benchmark-studio` |
| 30 分钟跨角色换装 | `godot-mono --path . -- --check-studio --endurance` |
| 生成自包含 ZIP 和 SHA-256 | 安装匹配版本的 Godot .NET Windows 导出模板，执行 `./tools/windows.ps1` |
| 验证 MSIX 打包 | 安装 Windows SDK 后执行 `./tools/msix.ps1 -MakeAppx 'MakeAppx.exe'`，可传入实际的 `-Publisher` 和 `-Identity` |

图形检查会将截图及性能采样保存在 `.tools/`。脚本以 `STUDIO_CHECK_OK` 为通过标记。构建脚本使用 Godot 官方运行模板、PCKPacker 与自包含 .NET 发布。预览 MSIX 使用测试标识，正式分发前需用发行方身份重新打包、签名并验证升级和卸载。当前可运行的试用交付物为 ZIP。

### 新增衣物

在 `models/female/` 与 `models/male/` 准备所支持角色的 GLB，并在 [衣橱目录](data/catalog.json) 登记单品。文件名与 `model` 一致，角色标记与已适配版本一致。模型使用统一原点、Y 轴向上、正面朝 +Z 的固定姿态。按顺序执行以下命令后核对图形检查结果。

```powershell
godot-mono --headless --path . --script res://tools/prepare.gd
dotnet build FittingStudio.csproj
godot-mono --path . -- --check-studio --bake
```

### 本地数据

应用使用 `%APPDATA%\FittingStudio` 保存窗口、画质偏好和本地诊断。试穿状态随会话结束而清除。设置页支持导出诊断、恢复默认画质和清理应用设置与日志。手动导出的文件由用户管理。

## 当前技术栈

| 领域 | 方案 |
| --- | --- |
| 桌面客户端 | Godot 4.8 .NET、Godot `Control` 界面、Windows x64 |
| 渲染 | Godot Forward+、多重采样、后台加载、按数量限制模型缓存 |
| 搭配推荐 | C# / .NET 10，独立规则模块，带版本号的 JSON 衣橱目录 |
| 3D 资产 | GLB 固定姿态模型、Godot 压缩场景、WebP 实机缩略图。当前通过整件替换和角色专用网格换装 |
| 本地数据 | Godot `user://` 保存设置、缓存和诊断，试穿状态仅保留在当前会话 |
| 构建与交付 | PowerShell 7、.NET 自包含发布、Godot Windows x64 模板、MakeAppx |

人物的连续网格由程序建模。两张用户提供的 PNG 随本地试用包交付，同时用作固定视角的参考图和 3D 材质。正式分发前需确认原图和衍生资产的使用权限。引擎声明见「设置 → 许可」。[Godot 授权](https://godotengine.org/license/) · [PRD 第 9 节](docs/3D穿搭试衣间-PRD.md#9-技术方案与扩展要求)


## 仅更新衣橱

在项目根目录运行以下命令。服装生成器使用 Python、NumPy、SciPy 和 scikit-image。缩略图与试穿共用同一套服装网格和灯光。

```powershell
python tools/wardrobe.py
godot-mono --headless --path . --script res://tools/prepare.gd -- --clothes-only
dotnet build
godot-mono --path . -- --check-studio --bake
```

检查 `.tools/` 下的男女试穿截图和控制台中的 `STUDIO_CHECK_OK`。三视图按原图定位衣物，针对现有长袖、长裤和固定站姿处理袖口、手指与马尾遮挡。新增短袖、短裙或新站姿时需重新校准遮挡范围。

## 重建人物资产

运行和打包需要预生成场景以及 `data/reference/` 里的 female.png 和 male.png。两张原图尺寸为 2336 × 1056。旋转模式使用参考图投射材质与原有三维网格，和固定三视图有细节差异。以下命令会同时重建人物和服装。

```powershell
python tools/models.py
godot-mono --headless --path . --script res://tools/prepare.gd
dotnet build
godot-mono --path . -- --check-studio --bake --sheets
```

检查 `.tools/` 下的三视图、面部近景与试穿截图。新增服装时需同时检查 `tools/prepare.gd` 中的皮肤遮挡范围。当前规则适配默认服装和衣橱现有的长袖、长裤组合。
