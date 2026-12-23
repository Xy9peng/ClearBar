<!-- 2026/12/23 18:25:27  Xy9peng  更新第三版下载入口，链接维护者公告与版本推送指南。 -->
<!-- 2026/12/23 17:57:18  Xy9peng  说明语言、动画约束、通知策略与维护者公告发布步骤。 -->
<!-- 2026/12/23 16:41:53  Xy9peng  更新第二版下载链接、崩溃恢复说明与签名状态。 -->
<!-- 2026/12/23 16:27:55  Xy9peng  说明自动重启开关与关于窗口的仓库链接。 -->
# 澄栏 ClearBar

[下载澄栏 ClearBar 1.0.20261224.04](https://github.com/Xy9peng/ClearBar/releases/download/1.0.20261224.04/ClearBar-1.0.20261224.04-win-x64-Setup.exe) · [发布说明与 SHA-256](https://github.com/Xy9peng/ClearBar/releases/tag/1.0.20261224.04) · [Code signing policy](#code-signing-policy) · [公告与版本推送指南](docs/RELEASING.md)

`1.0.20261224.04` 新增可选的快速启动和实验性原生 XAML 模式。升级保留原来的外观和启动设置，两项新功能均需手动开启。

从 `1.0.20261223.03` 起支持十二种界面语言、动画任务栏和更新公告。使用 `.01` 或 `.02` 的用户请先手动升级一次，以后可从托盘接收更新提醒。

在 Windows 11 x64 上切换任务栏的透明、磨砂、深色与动画外观。安装后从开始菜单打开「澄栏 ClearBar」，从面板或托盘选择模式。关闭面板后程序会留在托盘，选择「退出澄栏」还原系统外观。

本版安装程序及主程序均未签名，Windows 可能提示发布者未知。可用 PowerShell 的 `Get-FileHash` 核对下载文件与发布页的 SHA-256。散列值用于比对文件，无法验证发布者身份。

安装前请先从托盘退出已运行的澄栏。安装程序只为当前用户创建开始菜单快捷方式，不自动启用登录启动。卸载前如曾为安装版开启登录启动，请先在面板中关闭，再退出澄栏。从 Windows「设置 → 应用 → 安装的应用」卸载后，个人外观偏好会保留。

<!-- 2026/12/23 15:19:38  Xy9peng  更新项目许可，说明首版签名状态、签名计划及隐私政策。 -->
<!-- 2026/12/23 16:19:17  Xy9peng  说明本地故障日志、崩溃后自动恢复及停止重试的条件。 -->
<!-- 2026/12/23 15:28:25  Xy9peng  补充手动构建与测试产物的范围。 -->
<!-- 2026/12/23 15:01:36  Xy9peng  首版安装、签名状态、版本编号与打包说明。 -->
<!-- 2026/12/23 14:30:44  Xy9peng  补充 1.6.1 的分段切换、原生两端和四种模式的退出保护。 -->
<!-- 2026/12/23 13:08:51  Xy9peng  说明 1.6.0 独立前景、双屏输入、还原边界、实机录制与本地签名。 -->
<!-- 2026/12/23 12:19:30  Xy9peng  双屏局部材质、点击恢复、实时调色与整条任务栏限制。 -->
<!-- 2026/12/23 11:32:26  Xy9peng  区分原生控件测试、分段中断恢复与系统任务栏效果。 -->
<!-- 2026/12/23 10:55:35  Xy9peng  四种效果全部在 Windows 主屏任务栏实测通过后，才开始统一录制。只录主屏完整任务栏的日常桌面状态，保留真实图标和托盘，不使用测试背景、试色窗或合成画面。文末按全透明、亚克力、深色、分段透明顺序放置四张 60 fps 动图。正式发布前核对仓库名称字符限制，About 和发布标题使用「澄栏 ClearBar」。 -->
## 语言和外观

### 登录启动选项

桌面版保留普通登录启动。Windows [可能延迟处理 Run 启动项](https://learn.microsoft.com/zh-cn/windows/win32/setupapi/run-and-runonce-registry-keys)。需要更早启动时，可以在面板「登录 Windows 后自动启动」旁勾选 **快速启动**。该操作会为当前用户创建一个可见的 [Windows 登录触发任务](https://learn.microsoft.com/zh-cn/windows/win32/taskschd/logontrigger)，直接运行当前路径的 `ClearBar.exe --login`。不设置额外延迟、不保存密码、不请求提升权限。如果普通启动项指向旧版程序，会先要求确认新旧路径。使用便携版时，请先将程序放在固定位置。

取消勾选「快速启动」恢复普通登录启动，关闭右侧总开关可取消当前版本的登录启动。安装、首次运行、修改外观、崩溃恢复都不会自动迁移启动项。系统策略、磁盘负载和 Explorer 初始化时间仍会影响结果。进入桌面后 10 秒内看到效果是实机验收目标。

### 原生 XAML 开关（实验功能）

从 `1.0.20261224.04` 起，Windows x64 桌面版可选择原生模式。首次尝试前请保存工作，建议在桌面可以中断时操作。

- **优先使用原生 XAML** 默认关闭。打开后，全透明、亚克力和深色尝试修改每块任务栏的背景和边线，图标、文字与点击仍由 Windows 处理。分段透明和动画继续使用原有实现。
- 只有所有屏幕都读回本次设置的画刷，开关旁边才会显示 **XAML**。连接失败或部分屏幕不可用时，澄栏会先撤销已做的修改，再使用实时合成。点击「重新应用」可重试。开关保存的是偏好，具体结果以旁边的状态和实际任务栏为准。
- 这是实验功能。打开后，[Windows XAML 诊断接口](https://learn.microsoft.com/zh-cn/windows/win32/api/xamlom/nf-xamlom-initializexamldiagnosticsex)会在当前用户的资源管理器中加载澄栏自带的原生组件。系统更新、其他外观组件或系统安全策略可能影响兼容性。首次测试前请保存工作。关闭开关会还原画刷，Windows 可能让诊断组件继续驻留至资源管理器退出。

### 界面与模式

首次启动按 Windows 显示语言选择，无法匹配时使用美式英语。面板下方的语言列表可即时切换简体中文、繁體中文（台灣）、繁體中文（香港）、粵語、English (US)、English (UK)、日本語、한국어、Русский、Deutsch、Tiếng Việt、Polski。安装向导使用 Inno Setup 随附的英语、简体中文、繁体中文、日语、韩语、俄语、德语和波兰语，系统文件对话框使用 Windows 的语言。

| 模式 | 任务栏效果 |
| --- | --- |
| 全透明 | 图标之间及周围都能直接看到后方活动窗口 |
| 亚克力 | 整条使用 Windows 的实时背景模糊，拖动滑块可调节覆盖在磨砂上的底色浓度 |
| 深色 | 整条使用不透明的深蓝色 `#18283D`，适合希望图标与背景保持稳定对比的场景 |
| 分段透明 | 仅在控件之间最大的空白区域透出后方窗口。图标和托盘两端由 Windows 按当前主题绘制，内侧保留圆角 |
| 动画 | 在深蓝底色上静音循环播放本机 GIF 或视频。图标和托盘位于动画前方，点击由 Windows 处理 |

只有「亚克力」显示任务栏透明度。调到 100% 会去掉底色，仍保留模糊。「面板透明度」只影响澄栏窗口。「实景试色」打开独立的材质样窗，效果以真实任务栏为准。

右上角显示当前外观及处理结果，下面一行给出检测到的任务栏数量。切换外观和播放媒体无需联网或额外宿主。面板收起后，重新运行程序可以唤回它。「关于澄栏」中提供项目主页链接，点击后用默认浏览器打开 GitHub 仓库。

切入分段时，澄栏先撤下自己的底色，再让 Windows 绘制两端。如果系统使用深色主题，保留区域也可能偏暗。切出时各屏同时读取新的图标画面，准备好后再撤销中间的裁剪。面板中的分段预览仅示意透明范围。

### 使用动画

选择「动画 → 选择文件」，打开本机磁盘上的 GIF、MP4、M4V 或 WMV。视频依赖系统解码器，建议使用 H.264 MP4。GIF 最大 24 MiB，画布最多 4,194,304 像素。文件丢失或格式不支持时保留深色背景，可重新选择文件或点「重新应用」重试。

「大小」在 5% 至 100% 之间调整。100% 表示在当前任务栏的宽高内按原比例放到最大。「左右位置」从左端 0% 到右端 100%，50% 居中。各屏共用播放器，按每屏任务栏的物理尺寸分别计算。面板中的山湖图按预览条自身的宽高示意，不代表实际屏幕比例。

低配置电脑建议先用短小的低分辨率素材。播放 GIF 时复用按任务栏尺寸缩小的帧缓存，绘制频率上限约为每秒 30 帧。视频使用 Windows 自带解码器。切回其他模式会关闭播放器。

### 更新与公告

默认开启「接收更新和公告」。运行约 30 秒后查询一次 [GitHub 最新正式版](https://github.com/Xy9peng/ClearBar/releases/latest)，之后运行期间约每 6 小时检查一次。关闭后停止自动查询，仍可手动点「检查更新」。离线或 GitHub 受限时不影响任务栏。Windows 可能隐藏托盘通知，面板里也有查看入口。下载和安装均由用户决定。

维护者可编辑最新正式版的发布说明发送公告，或发布更高版本提醒用户升级。操作步骤、可复制的公告模板和验证方法见[在 GitHub 发布公告和推送新版本](docs/RELEASING.md)。

## 适用范围

1.6.0 和 1.6.1 在 Windows 11 24H2（26100.3775）横向双任务栏上做过实测。主屏任务栏为 3072 × 72 像素，副屏为 1920 × 48 像素。1.6.0 已检查图标点击、空白处右键菜单等实际交互。1.6.1 重点复测分段切换、静止背景下的两端原色、双屏同步和退出还原。不同系统版本、其他桌面美化工具或系统透明效果设置可能影响结果。

- **实时合成**用澄栏自己的窗口合成系统任务栏前景。背景来自后方正在显示的窗口，程序不复制壁纸。系统的任务栏按钮仍负责点击。文字和图标的抗锯齿边缘可能有色差，动画更新可能略有延迟。高对比度或关闭系统透明效果时，磨砂可能无法启用。
- **分段显示**会改变任务栏内容子窗口的形状，保留父窗口的输入范围。指针进入空白区时，程序会在指针处保留一个原生像素供右键命中。快速点击可能早于指针位置刷新。
- **尚待验证**的场景包括自动隐藏、显示器热插拔、触摸、手写笔、不同系统主题和其他 Windows 版本。全透明模式在纯白背景上可能使白色时钟不易辨认。

## Privacy policy

澄栏在本机处理任务栏画面和外观偏好，不上传画面、设置或使用记录，不提供遥测。默认开启的更新和公告检查及用户主动检查会向 GitHub 请求公开发布信息。GitHub 可见请求的 IP 地址与应用名称。不会上传媒体文件、文件路径或用户标识。自动检查可在面板关闭。

ClearBar processes taskbar images and settings locally. Automatic checks (on by default, optional) and manual checks request the latest public release from GitHub. GitHub receives the request IP address and application name. No telemetry, media, file paths, taskbar images or preferences are uploaded.

## 本地数据和退出恢复

实时合成只在内存中读取 Windows 提供的任务栏窗口内容，分离图标、文字和监控数字，不采集任务栏以外的桌面图像，不保存任务栏画面。分段模式只需控件布局。文末实录由开发时的独立采集工具制作，便携版没有录制功能。

- 原生 XAML 模式不需要提取图标画面。桌面版将组件内嵌在 EXE 中，首次启用时按版本内容释放到 `%LOCALAPPDATA%\ClearBar\Xaml\<SHA-256>\ClearBar.Xaml.dll`，核对字节后连接。文件不注册为系统服务或登录启动项。`appearance.txt` 第十行存储原生偏好，旧配置按关闭处理。
- 正常切换和退出会移除原生画刷动画。控制窗口消失或心跳超过约 5 秒时，组件会在任务栏界面线程恢复后尝试自行撤销。系统进程卡死时无法保证立即恢复。

- `%LOCALAPPDATA%\ClearBar\appearance.txt` 保存面板透明度、任务栏透明度、上次选择的模式、「崩溃后自动重启」开关、界面语言、媒体路径、位置、比例与通知开关。`notifications.txt` 记录上次提示的版本和公告编号。开关修改后立即保存，与登录启动互相独立。切换模式和拖动滑块时立即更新面板，操作停止约 150 毫秒后合并保存偏好。正常退出前会写完最后一次选择。便携版只有在手动操作登录启动开关时才改写登录项。
- 五种模式共用同一份 EXE 启动的恢复进程。它等待主程序退出，不读取任务栏画面。切换外观时无需反复启动它。正常退出时主程序先还原两屏，恢复进程随后关闭。
- 主程序意外结束时，恢复进程会核对所属实例、窗口和当前样式，撤销澄栏的修改。`foreground.txt` 记录整条显示的窗口和进程编号，`segments.txt` 还记录分段区域和形状。若两个进程一起被结束，可以重新运行澄栏再正常退出。
- **崩溃恢复** 默认开启，旧配置也沿用此默认值。关闭「崩溃后自动重启」仍会尝试还原系统任务栏。开启后，在退出保护就绪时生效。主循环报错、意外结束或出现可识别的运行时崩溃时，保护进程先还原系统任务栏，成功后等待约 1.2 秒，再从同一路径重启至托盘，读取最后保存的模式和透明度。自动恢复后的前 5 分钟内若再次崩溃，只还原外观，不再自动重启。
- 选择「退出澄栏」、系统结束会话、未知终止码、还原失败或已有新实例时不会自动重启。程序卡住但进程未退出时不会强制结束进程。恢复过程不修改登录启动项，也不安装服务。
- `%LOCALAPPDATA%\ClearBar\recovery.log` 在本机记录启动、首次应用状态、退出、异常类型、调用方法、进程号和恢复结果，达到 128 KiB 后在下次写入时清空旧记录。日志不包含任务栏图像，不会上传。
- 看到「等待任务栏」或「正在重试」时，先等桌面就绪，再点「重新应用」。如有其他外观软件正在管理同一任务栏，先停止重叠操作。显示状态来自窗口和材质回读，仍需目视确认最终效果。

## 从源码构建

维护者可以在 [GitHub Actions](https://github.com/Xy9peng/ClearBar/actions/workflows/build.yml) 手动运行 **ClearBar Windows x64**。流程编译桌面版、运行常规测试，再生成未签名的主程序和安装包。构建产物附带许可证，不会自动签名或发布 Release。真实双屏效果和交互式 XAML 测试仍需在 Windows 桌面检查。

需要 Windows x64、PowerShell 7、系统自带的 .NET Framework 4.8、WPF 和 Windows 11 WinMetadata。原生桌面版另需 Visual Studio 2022 的 x64 C++ 工具和 Windows 11 SDK（含 C++/WinRT）。可使用 x64 开发者 PowerShell。仅构建原有合成方案可加 `-CompositeOnly`，MSIX 构建也仅包含该方案。进入仓库根目录后运行下列命令。

```powershell
.\build.ps1 -CandidateOnly
.\build.ps1 -CandidateOnly -TestXaml
.\build.ps1 -CandidateOnly -TestXaml -TestDiagnostics
```

第一条生成 `bin\ClearBar.exe` 并运行常规测试，第二条还会测试独立 XAML 窗口中的画刷、命中、像素和恢复。第三条会启动独立的测试进程和屏幕外的 XAML 宿主，验证诊断回调、分层子窗口和失联还原。测试组件只接受自有测试宿主，不连接系统任务栏。测试需要交互式桌面和可用的系统透明效果。退出正在运行的澄栏后，执行 `.\build.ps1` 可以在测试通过后更新根目录程序。

制作安装包时，先运行 `.\build.ps1 -CandidateOnly`，再使用 [Inno Setup](https://jrsoftware.org/inno-setup/downloads) 7.1.1 的 `ISCC.exe installer.iss` 编译，输出位于 `bin`。安装脚本读取主程序的产品版本。当前源码为 `1.0.20261224.04`，Windows 程序集、清单和 MSIX 采用数字构建号 `1.0.4.0`。构建 MSIX 会替换 `bin\ClearBar.exe`，打包桌面安装版前需重新构建桌面程序。

| 文件 | 职责 |
| --- | --- |
| [App.cs](App.cs) · [Panel.xaml](Panel.xaml) · [Icon.cs](Icon.cs) | 面板、托盘、图标、单实例唤醒和模式切换 |
| [Engine.cs](Engine.cs) · [Probe.cs](Probe.cs) · [Recovery.cs](Recovery.cs) | 偏好、系统窗口识别和传统外观恢复 |
| [TaskbarLayer.cs](TaskbarLayer.cs) · [TaskbarGuard.cs](TaskbarGuard.cs) | 整条任务栏实时前景、原生输入保留和异常退出恢复 |
| [NativeTaskbar.cs](NativeTaskbar.cs) · [native](native) | 原生模式、逐屏读回、画刷撤销和跨进程测试 |
| [LoginStartup.cs](LoginStartup.cs) | 普通启动项、当前用户登录任务和切换时的校验及回滚 |
| [GapMaterial.cs](GapMaterial.cs) · [Segments.cs](Segments.cs) | 逐屏实时模糊、共享色刷、分段布局和区域恢复 |
| [Locale.cs](Locale.cs) · [Languages.txt](Languages.txt) | 系统语言匹配、压缩词表与界面切换 |
| [Motion.cs](Motion.cs) | 本地媒体、共享解码、每屏定位和资源释放 |
| [Updates.cs](Updates.cs) | 正式版本比较、公告识别与去重 |
| [Tests.cs](Tests.cs) · [XamlAppearance.cs](XamlAppearance.cs) | 自动化检查及独立 XAML 窗口的原生画刷实验 |

测试宿主的通过结果仅覆盖自有控件。真实任务栏、BatteryHub、双屏点击和异常还原需要在 Windows 实机按[原生模式验收清单](docs/NATIVE-TESTING.md)另行验证。

## MSIX 与许可

运行 `.\package.ps1 -MakeAppx 'Windows SDK 中 MakeAppx.exe 的完整路径'` 可在 `bin` 生成本地未签名 MSIX。添加 `-TestSignature` 会另建一个临时自签名副本，验证 CMS 签名和文件块清单后删除临时私钥。脚本不会安装证书、安装程序或提交到商店。自签名副本仅用于本地检查，Windows 默认不信任此证书。

正式打包需要同时提供 Partner Center 分配的 `-Identity`、`-Publisher`、`-PublisherDisplayName`，不能与本地测试签名混用。包内不含便携版的登录启动开关和注册表逻辑。[Microsoft Store 的 MSIX 签名](https://learn.microsoft.com/windows/apps/package-and-deploy/code-signing-options)在通过商店认证后完成，单独分发的 EXE 仍需另行签名。

当前源码按 [MIT 许可证](LICENSE) 授权。已发布的 [1.0.20261223.01](https://github.com/Xy9peng/ClearBar/blob/1.0.20261223.01/LICENSE) 保留发布时附带的许可文本。

## Code signing policy

本版安装包和主程序均未签名。澄栏尚未获得 SignPath Foundation 的免费代码签名。

The installer and application for this release are unsigned. If the application is approved, future releases signed through the program will carry this credit:

> Free code signing provided by [SignPath.io](https://about.signpath.io/), certificate by [SignPath Foundation](https://signpath.org/).

- Source maintenance, code review and release approval: [Xy9peng](https://github.com/Xy9peng).
- Only builds traceable to this repository and manually approved by the maintainer will be submitted for signing.
- [Privacy policy](#privacy-policy)

计划中的功能见[后续开发清单](docs/ROADMAP.md)。

## 主屏任务栏实录

以下动图用 1.6.0 录制于 Windows 11 主屏任务栏，原始尺寸 3072 × 72，每段 4 秒、240 帧，按 60 fps 播放。画面保留日常桌面的图标、时钟和监控数字。静止时相邻帧可能相同。点击图片可查看原始尺寸。

**全透明**　从全透明切至深色，再切回全透明。

[![全透明模式下的主屏任务栏](docs/media/clear.png)](docs/media/clear.png)

**亚克力**　实际调节透明度，观察磨砂底色变浓、变淡再恢复。

[![亚克力模式下连续调节任务栏透明度](docs/media/acrylic.png)](docs/media/acrylic.png)

**深色**　从深蓝底色切到透明，再恢复深色。

[![深色模式下的主屏任务栏](docs/media/dark.png)](docs/media/dark.png)

**分段透明**　从分段切到深色，再恢复中间的透明区域。

[![分段模式下的主屏任务栏](docs/media/split.png)](docs/media/split.png)
