# AuroraDock／流光 Dock

[繁體中文](README.md) · **简体中文** · [English](README.en.md) · [한국어](README.ko.md) · [日本語](README.ja.md)

AuroraDock v1.4.0 为 Windows 11 添加悬浮玻璃 Dock，方便启动程序、切换和还原窗口。玻璃底板带有壁纸折射、高光和阴影。Dock 会随项目数量改变宽度，运行指示颜色跟随 Windows 强调色。

[下载 v1.4.0 Windows x64 安装程序](https://github.com/Lii010-Cyrus/AuroraDock/releases/download/v1.4.0/AuroraDock-1.4.0-win-x64-Setup.exe) · [发行说明和 SHA-256](https://github.com/Lii010-Cyrus/AuroraDock/releases/tag/v1.4.0)

## 动画与实机截图

**图标放大、回弹和 Dock 伸缩**

![鼠标移到图标上时，当前图标及相邻图标会分级放大，移开后回弹。Dock 随项目数量伸缩。](images/dock-motion.gif)

**普通窗口 → 最大化时缩小 → 全屏时隐藏 → 恢复**

![Dock 在普通窗口下保持标准大小，窗口最大化时缩小，全屏时隐藏，退出全屏后恢复。](images/dock-window-modes.gif)

画面只保留本机 Dock 的区域。动画录制自本机 Dock 的绘制输出，全屏隐藏时画面留空。[正常显示时的实机截图](images/dock-normal.png) · [鼠标悬停时的放大画面](images/dock-hover.png)

![实机截图中，最小化窗口的实时缩略图显示在 Dock 右侧。](images/dock-minimized-window.png)

## 美化桌面与管理窗口

右键点击玻璃底板的空白处或 Dock 内的“开始”图标，即可打开设置。

| 目标 | 操作方法 |
|---|---|
| 放大或缩小图标 | 在“图标大小”中选择小、标准或大。将鼠标悬停在图标上，会放大当前图标及相邻图标，移开后回弹。 |
| 调整动画和显示位置 | 在“动画”中选择标准、节能或减少动态效果。连接多台显示器时，可通过“显示器”设置 Dock 的位置。 |
| 整理程序和窗口 | 固定项目及顺序跟随 Windows 设置。左键可启动程序、切换或还原窗口。一个程序有多个窗口时，可以打开窗口选择器。 |
| 单独显示最小化窗口 | 启用“单独显示最小化窗口”。Windows 提供 DWM 缩略图时，Dock 右侧会显示实时预览。 |
| 窗口最大化时缩小 | “窗口最大化时缩小 Dock”默认打开。同一台显示器上的前台窗口最大化后，Dock 会缩小到接近 Windows 任务栏的高度。 |
| 全屏时隐藏 | “全屏时隐藏 Dock”默认打开。检测到前台全屏窗口覆盖 Dock 所在显示器时，Dock 会完全隐藏。退出全屏、最小化或切换窗口后，Dock 会按当前窗口状态恢复。 |
| 切换界面语言 | 从“语言”里选择简体中文、繁體中文、English、한국어或日本語，也可以跟随 Windows 显示语言。选择立即生效并保存。 |

Windows 提供跳转列表时，右键点击程序会打开原生跳转列表。右键点击最小化预览会打开窗口菜单，按住 Ctrl 右键点击可打开该程序的跳转列表。原生菜单跟随 Windows 显示语言。时间、网络、音量、电源和通知区域继续由 Windows 提供。

**快捷键**　Ctrl+Alt+F11 打开窗口切换器。Ctrl+Alt+F12 退出 Dock 并恢复 Windows 任务栏。

## 安装、更新与恢复

1. 运行上方的 x64 安装程序，以当前 Windows 用户身份安装。默认路径为 `%LOCALAPPDATA%\Programs\AuroraDock`。
2. 如需自动启动，请在安装向导中选择“登录 Windows 时启动 AuroraDock”。安装后也能在 Dock 设置中切换。
3. 更新前按 Ctrl+Alt+F12 退出旧版。安装时沿用原路径即可保留 `settings.json` 中的偏好。

卸载时打开 Windows 设置 → 应用 → 已安装的应用 → AuroraDock。Dock 意外退出时，守护进程会尝试恢复任务栏。如果任务栏仍未恢复，可在任务管理器中重新启动 Windows 资源管理器。

## 兼容性与源代码

安装包面向使用原生资源管理器的 Windows 11 Intel／AMD x64。无法启用任务栏集成时，Dock 会作为悬浮启动器使用，原生任务栏仍然可用。无边框全屏已验证。独占全屏取决于 Windows 报告的状态，各个游戏的表现可能不同。

在 x64 Windows 上运行 `powershell -File .\source\Build.ps1` 可以构建程序。构建安装包时，将 Inno Setup 7 的 `ISCC.exe` 路径作为 `-InnoCompiler` 参数传给 `Build-Setup.ps1`，成品在 `dist` 中。源代码和安装脚本公开供查阅，再利用或分发请先取得作者许可。[Inno Setup](https://jrsoftware.org/inno-setup/downloads)
