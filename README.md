# 澄栏 ClearBar

**为 Windows 11 打造的轻量任务栏美化工具。**

在全透明、亚克力和深色之间切换，选择适合当前壁纸的外观。澄栏会记住上次的选择。关掉窗口后，仍可在系统托盘中调整外观。

| 外观 | 效果 |
| --- | --- |
| 全透明 | 让桌面壁纸延伸到任务栏底部，隐藏背景和分隔线 |
| 亚克力 | 在图标下方叠加半透明的蓝灰色磨砂背景 |
| 深色 | 使用深蓝灰色背景，减少壁纸对图标的干扰 |

## 开始使用

1. 在 Windows 11 x64 上运行 `ClearBar.exe`。如果有其他任务栏外观工具正在运行，请先退出它们。
2. 点选外观。点击「收起到托盘」后，单击澄栏图标打开面板，右键可直接切换外观。
3. 希望每次登录都使用澄栏时，将程序放在固定目录，关闭其他同类工具的自启动，再勾选「登录 Windows 后自动启动」。

选择「退出」会关闭澄栏及其外观组件。移除前先取消自动启动，再退出。程序使用当前用户的 `%LOCALAPPDATA%\ClearBar\2026.4-x64` 存放组件与配置。无需管理员权限。

## 本地构建

在 Windows 11 x64 的 PowerShell 中运行以下命令。需要 .NET Framework 4.8 的 64 位 C# 编译器，以及 Microsoft.UI.Xaml 2.8 和 Microsoft.VCLibs.140.00 x64 运行库。

```powershell
git clone https://github.com/Xy9peng/ClearBar.git
Set-Location ClearBar
.\build.ps1
.\ClearBar.exe
```

构建脚本会从上游 GitHub Release 获取固定版本的便携包并检查 SHA-256，再生成图标、编译可执行文件并运行离线测试。也可事先将官方的 `TranslucentTB-portable-x64.zip` 放在源码目录。澄栏运行时无需下载组件。

## 工作方式

澄栏在主任务栏布局稳定后启动外观进程，正常连接后每 20 秒检查一次。检测到持续断开时，每轮最多请求三次刷新。「重新应用」可以手动重新加载外观。连接指示基于进程、窗口和已加载模块，无法直接判断屏幕像素。不同的 Windows 构建和多显示器布局可能影响效果。

## 组件与许可

澄栏的 C# 代码、界面和构建脚本采用 [MITNC-1.0](LICENSE)（MIT + NO CLAUDE），这是一份带有限制的源码可用许可。

外观由 Charles Milette 和贡献者开发的 [TranslucentTB 2026.4](https://github.com/TranslucentTB/TranslucentTB/tree/2026.4) 独立进程提供。构建产物包含其[官方 x64 便携包](https://github.com/TranslucentTB/TranslucentTB/releases/tag/2026.4)，保留原始文件及 [GPLv3](GPL-3.0.md) 许可。MITNC 条款不适用于该组件。本项目独立维护。
