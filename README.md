# DontBlink

[简体中文](#简体中文) | [English](#english)

## 简体中文

DontBlink 是一款免费、开源的 Windows 3D 游戏视觉舒适性辅助工具。它通过透明外部窗口在游戏画面上叠加稳定的视觉参照，帮助部分容易晕 3D 的用户减轻不适。

DontBlink 不注入游戏、不读取游戏内存，也不捕获或上传游戏画面。它不是医疗产品，实际效果因人而异。

### 工作原理

3D 晕动不适通常与视觉运动信息、身体平衡感觉及用户预期之间的不一致有关。固定锚点、参考线和稳定边界可以为视野提供额外的静态参照，从而帮助部分用户判断画面运动。

DontBlink 只提供可调节的视觉辅助层，不诊断、治疗或保证消除晕动症状。如出现持续或严重不适，请立即停止游戏并寻求专业医疗建议。

### 主要功能

- 覆盖任意显示器或普通、无边框窗口的客户区；
- 暗角、四边遮挡、视觉锚点、参考线和本地透明 PNG 图层；
- 单点、空心圆、圆圈套单点、短十字、长十字及四角折线包围空心十字；
- 参考线中央留白、七种端点及四个断口独立设置；
- 图层添加、复制、删除、排序、锁定、显隐和独立参数；
- 内嵌实时预览、拖拽、中心吸附及 PNG 缩放；
- 预设颜色、ARGB 输入和暗色 RGB 调色盘；
- 默认 `Alt+Y` 全局开关，可重新录入热键；
- 配置自动保存、损坏恢复、受控 JSON 导入导出与文本分享码；
- 系统托盘、可选开机启动以及简体中文/英文界面。

### 安装与运行

可从 [GitHub Releases](https://github.com/Achestnuts/DontBlink/releases) 获取：

- `DontBlink-Setup-<版本>-win-x64.exe`：当前用户安装包，无需管理员权限；
- `DontBlink-<版本>-win-x64-portable.zip`：解压后直接运行的便携包。

程序首次运行时会在程序目录创建 `data`。安装或解压位置必须允许当前用户写入。安装包尚未代码签名，Windows 可能显示未知发布者警告。

操作提示：

- 显示器模式下，控制面板位于目标屏幕前台时，覆盖层会临时隐藏；
- 窗口模式下，目标窗口只有在前台且未最小化时才显示覆盖；
- 非编辑模式完全鼠标穿透；
- 关闭控制面板会进入托盘，请从托盘菜单选择“退出”结束程序。

### 使用 VS Code 开发

要求：

- Windows 10 22H2 或更新版本，x64；
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)；
- Visual Studio Code 与推荐扩展；
- 生成安装包时需要 NSIS。

```powershell
dotnet restore .\DontBlink.slnx
dotnet build .\DontBlink.slnx -c Release
dotnet test .\DontBlink.slnx -c Release
dotnet run --project .\src\DontBlink.App\DontBlink.App.csproj
```

在 VS Code 中也可以使用：

- `Ctrl+Shift+B`：构建解决方案；
- “终端 → 运行任务 → 测试”：运行全部测试；
- `F5`：启动调试；
- “终端 → 运行任务 → 生成发布包”：生成安装包和便携包。

命令行发布：

```powershell
.\build\Publish.ps1
```

发布产物写入 `artifacts\release\<版本>`，该目录不会提交到 Git。

### 配置与安全边界

- 本地 PNG 会经过签名、尺寸和解码校验后复制到配置资源目录；
- 可分享 JSON 与分享码只包含声明式参数，自动移除本地图片及路径；
- 导入内容不会执行代码或脚本；
- 默认无遥测，不保存、记录或上传游戏画面；
- 日志只记录应用生命周期、配置操作、目标状态和错误。

### 兼容性与限制

- 支持 Windows 10 22H2、Windows 11 和 win-x64；
- 真正独占全屏、权限高于本程序的目标及部分反作弊环境不保证兼容；
- HDR、高刷新率、VRR、混合显卡和混合 DPI 仍需更多实机验证；
- 防晕效果存在个体差异，自定义视觉覆盖也可能受到游戏规则限制。

### 灵感致谢

DontBlink 的产品思路受到 Steam 软件 [[Mulmiyac] 缓解 3D 晕动症](https://store.steampowered.com/app/3873150/Mulmiyac_for_3D_Motion_Sickness/?l=schinese) 的启发。我们感谢其对“通过屏幕覆盖提供稳定视觉参照”这一方向的探索。

DontBlink 是独立实现的开源项目，没有复制 Mulmiyac 的代码或资源，也不代表与其开发者存在隶属、授权或合作关系。

### 贡献与许可证

欢迎通过 [Issues](https://github.com/Achestnuts/DontBlink/issues) 报告问题或提出建议。提交代码前请确保构建与测试通过，并遵守仓库中的中文注释约定。

本项目采用 [GPL-3.0-only](LICENSE) 许可证。第三方声明见 [NOTICE](NOTICE)。

---

## English

DontBlink is a free and open-source visual comfort utility for 3D games on Windows. It places stable visual references over a game through a transparent external window, which may help some people reduce discomfort associated with 3D motion sickness.

DontBlink does not inject into games, read game memory, capture gameplay, or upload screen content. It is not a medical product, and results vary between individuals.

### How it works

Discomfort in 3D games is often associated with a mismatch between visual motion, balance-related sensory input, and the motion a person expects. Fixed anchors, guide lines, and stable borders can provide additional stationary references that may make on-screen motion easier to interpret.

DontBlink only provides configurable visual aids. It does not diagnose, treat, or guarantee relief from motion sickness. Stop playing and seek professional medical advice if symptoms are persistent or severe.

### Features

- Overlay a display or the client area of a normal or borderless window;
- Vignettes, edge masks, visual anchors, guide lines, and local transparent PNG layers;
- Dot, hollow ring, ring with dot, short cross, full cross, and corner brackets with a hollow cross;
- Center gaps, seven endpoint shapes, and four independently configurable guide-line endpoints;
- Add, duplicate, delete, reorder, lock, show, and hide individual layers;
- Live embedded preview, dragging, center snapping, and PNG resizing;
- Color presets, ARGB input, and a dark RGB color picker;
- A configurable global toggle hotkey, defaulting to `Alt+Y`;
- Automatic saving, corruption recovery, controlled JSON exchange, and text share codes;
- System tray support, optional startup registration, and Chinese/English UI.

### Installation and usage

Download a package from [GitHub Releases](https://github.com/Achestnuts/DontBlink/releases):

- `DontBlink-Setup-<version>-win-x64.exe`: per-user installer; administrator rights are not required;
- `DontBlink-<version>-win-x64-portable.zip`: portable archive; extract and run.

On first launch, the application creates a `data` directory beside the executable. The installation or extraction directory must be writable by the current user. Releases are currently unsigned, so Windows may display an unknown-publisher warning.

Usage notes:

- In display mode, the overlay is temporarily hidden while the control panel is active on the target display;
- In window mode, the overlay is visible only while the target is in the foreground and not minimized;
- The overlay is fully click-through outside edit mode;
- Closing the control panel sends it to the system tray. Use “Exit” from the tray menu to stop the application.

### Development with VS Code

Requirements:

- Windows 10 22H2 or later, x64;
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0);
- Visual Studio Code and the recommended extensions;
- NSIS when building the installer.

```powershell
dotnet restore .\DontBlink.slnx
dotnet build .\DontBlink.slnx -c Release
dotnet test .\DontBlink.slnx -c Release
dotnet run --project .\src\DontBlink.App\DontBlink.App.csproj
```

Available VS Code workflows:

- `Ctrl+Shift+B`: build the solution;
- “Terminal → Run Task → Test”: run all tests;
- `F5`: start debugging;
- “Terminal → Run Task → 生成发布包”: build the installer and portable package.

Command-line publishing:

```powershell
.\build\Publish.ps1
```

Release artifacts are written to `artifacts\release\<version>` and are excluded from Git.

### Configuration and security boundaries

- Local PNG files are checked for signature, dimensions, and successful decoding before being copied into managed assets;
- Shareable JSON files and share codes contain declarative parameters only, with local images and paths removed automatically;
- Imported content never executes code or scripts;
- Telemetry is disabled by default; gameplay is never saved, logged, or uploaded;
- Logs contain application lifecycle events, configuration actions, target state, and errors only.

### Compatibility and limitations

- Supports Windows 10 22H2, Windows 11, and win-x64;
- True exclusive fullscreen, higher-privilege targets, and some anti-cheat environments are not guaranteed to work;
- HDR, high refresh rates, VRR, hybrid graphics, and mixed-DPI environments require further real-world testing;
- Effectiveness varies by individual, and custom visual overlays may be restricted by game rules.

### Inspiration and acknowledgement

The product direction of DontBlink was inspired by the Steam utility [[Mulmiyac] for 3D Motion Sickness](https://store.steampowered.com/app/3873150/Mulmiyac_for_3D_Motion_Sickness/?l=english). We appreciate its exploration of stable visual references delivered through an on-screen overlay.

DontBlink is an independently implemented open-source project. It does not copy Mulmiyac code or assets and is not affiliated with, endorsed by, or sponsored by its developers.

### Contributing and license

Issues and suggestions are welcome through [GitHub Issues](https://github.com/Achestnuts/DontBlink/issues). Before submitting code, make sure the solution builds, all tests pass, and repository comments follow the Chinese-comment convention.

This project is licensed under [GPL-3.0-only](LICENSE). See [NOTICE](NOTICE) for additional notices.
