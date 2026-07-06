# DontBlink 静态 MVP 架构

## 1. 设计目标

本阶段建立可日常使用的静态覆盖垂直切片：控制面板管理配置和图层，覆盖窗口动态渲染视觉元素，Windows 平台层负责目标跟随、DPI、全局热键和启动项，基础设施负责可靠存储与日志。

核心约束是外部透明窗口方案：不注入游戏、不读取进程内存、不捕获画面。非编辑状态必须鼠标穿透且不激活。

## 2. 目录结构

```text
DontBlink/
├─ docs/
│  ├─ requirements/                 # 已确认的产品需求
│  ├─ architecture/                 # 架构、模块边界与技术决策
│  └─ testing/                      # 自动及人工对抗测试记录
├─ src/
│  ├─ DontBlink.Core/
│  │  ├─ Models/                    # 可序列化配置、图层和枚举
│  │  └─ Validation/                # 输入归一化与模型约束
│  ├─ DontBlink.Infrastructure/
│  │  ├─ Configuration/             # 原子保存、导入导出与资源复制
│  │  └─ Diagnostics/               # 本地滚动日志和崩溃记录
│  ├─ DontBlink.Platform.Windows/
│  │  ├─ Display/                   # 显示器枚举与 DPI
│  │  ├─ Windows/                   # 窗口枚举、客户区与前台状态
│  │  ├─ Input/                     # 全局热键注册
│  │  └─ Startup/                   # 当前用户启动项
│  ├─ DontBlink.Overlay.Windows/
│  │  ├─ Rendering/                 # 动态 WPF 图层渲染
│  │  └─ Interop/                   # 覆盖窗口样式与物理坐标定位
│  └─ DontBlink.App/
│     ├─ Localization/              # 简体中文和英文资源
│     ├─ Controls/                  # 参数编辑控件
│     └─ Services/                  # 应用生命周期、托盘与自动保存编排
├─ tests/
│  ├─ DontBlink.Core.Tests/         # 模型边界和复制测试
│  └─ DontBlink.Infrastructure.Tests/# 损坏输入、原子保存和恢复测试
├─ artifacts/                       # 本地构建与发布产物，不入库
├─ build/                           # 可复现的发布、校验与打包脚本
├─ installer/                       # NSIS 当前用户安装器定义
├─ .editorconfig                    # UTF-8、LF 与基础编辑器格式约束
├─ .gitattributes                   # Git 文本换行和二进制文件规则
├─ DontBlink.slnx
└─ global.json
```

新增文件必须进入上述职责目录。临时问卷与设计评审位于被 Git 忽略的 `.codex/`，不得进入产品构建。

## 3. 依赖方向

```text
DontBlink.App
  ├─> DontBlink.Core
  ├─> DontBlink.Infrastructure ──> DontBlink.Core
  ├─> DontBlink.Platform.Windows ──> DontBlink.Core
  └─> DontBlink.Overlay.Windows ──> DontBlink.Core
```

- `Core` 不引用 WPF、Win32、注册表或具体文件系统实现。
- `Infrastructure` 不引用界面或 Windows 覆盖实现。
- `Platform.Windows` 只暴露 Windows 目标、输入与系统集成能力。
- `Overlay.Windows` 只负责视觉渲染、交互拖拽和覆盖窗口行为。
- `App` 是组合根，负责将状态变化分发给各模块。

## 4. 关键技术决策

- 使用 WPF `Canvas` 按图层集合动态创建视觉元素，允许同类型图层重复和排序。
- 实际覆盖窗口与控制面板内嵌预览共用 `OverlayRenderer`；预览只通过渲染比例映射 DIP，不复制一套近似视觉实现。
- `DontBlink.App/Controls` 承担预览视口、数值编辑和图层列表交互；渲染几何与命中测试仍位于 `DontBlink.Overlay.Windows/Rendering`。
- 暗色颜色选择弹窗位于 `DontBlink.App/Controls`，只负责 RGB/HEX 交互；颜色归一化和图层透明度约束仍由核心模型负责。
- 锚点与参考线的声明式参数位于 `DontBlink.Core/Models`；所有复合几何及端点绘制统一位于 `DontBlink.Overlay.Windows/Rendering`，预览不得另建简化实现。
- 预览背景属于控制面板展示层，不进入覆盖层配置，也不会被实际覆盖窗口渲染。
- 配置使用带格式版本的 JSON；写入采用同目录临时文件后原子替换，读取失败先备份再恢复默认。
- 窗口目标使用 Win32 获取客户区物理坐标、前台和最小化状态；覆盖窗口按物理坐标跟随。
- 进程声明 `PerMonitorV2` DPI 感知，DIP 参数由 WPF 在目标显示器上换算。
- 全局热键使用 `RegisterHotKey`，不采用低级键盘 Hook；替换失败必须恢复旧注册。
- 托盘使用 Windows Forms `NotifyIcon`，控制面板关闭时隐藏，只有明确退出才结束进程。
- 若 WPF 静态合成经实测不满足性能目标，未来只替换渲染模块为 DirectComposition。

## 5. 数据与安全边界

- 所有可变数据写入程序目录的 `data`；目录不可写时阻止启动并明确报错。
- PNG 仅接受本地文件，校验签名、解码结果、文件大小和像素尺寸后复制到配置资源目录。
- 日志不记录屏幕内容，只记录生命周期、配置操作、目标状态和错误。
- 导入配置与图片均视为不可信输入，不执行脚本或附加数据。

## 6. 命名与扩展规则

- 程序集和公开类型使用英文 PascalCase，私有字段使用 `_camelCase`。
- 代码注释、异常说明、设计文档和测试说明使用中文。
- 每个文件承担一个主要职责；P/Invoke 声明按平台领域集中。
- 后续屏幕捕获和动态分析只能以新模块接入，不得反向污染静态核心模型。
- 配置交换由 `Infrastructure/Configuration` 中的独立交换服务负责；运行时完整配置与可分享的无图片配置不得混用。
- 发布脚本只将自包含发布结果、许可证和发布文档送入 `artifacts`，不得把本地 `data` 或 `.codex` 带入安装包。
- 新增视觉预设必须追加枚举值并提供旧格式默认值，不得重排或复用已有枚举的数值含义。
