<div align="center">

<img src="docs/media/logo.png" width="104" height="104" alt="ClearBar">

# ClearBar / 澄栏

**Windows 11 x64 任务栏有八种外观可选，包括全透明、液态玻璃、高斯模糊、图片和动画。每块屏幕都能单独设置。**

<a name="languages"></a>
<p align="center">
  <a href="#languages"><img src="docs/i18n/zh-CN/active.svg" height="32" alt="简体中文"></a>
  <a href="docs/i18n/zh-TW.md"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/i18n/zh-TW/dark.svg"><img src="docs/i18n/zh-TW/light.svg" height="32" alt="繁體中文（台灣）"></picture></a>
  <a href="docs/i18n/zh-HK.md"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/i18n/zh-HK/dark.svg"><img src="docs/i18n/zh-HK/light.svg" height="32" alt="繁體中文（香港）"></picture></a>
  <a href="docs/i18n/yue-HK.md"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/i18n/yue-HK/dark.svg"><img src="docs/i18n/yue-HK/light.svg" height="32" alt="粵語"></picture></a>
  <a href="docs/i18n/en-US.md"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/i18n/en-US/dark.svg"><img src="docs/i18n/en-US/light.svg" height="32" alt="English (US)"></picture></a>
  <a href="docs/i18n/en-GB.md"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/i18n/en-GB/dark.svg"><img src="docs/i18n/en-GB/light.svg" height="32" alt="English (UK)"></picture></a>
  <br>
  <a href="docs/i18n/ja-JP.md"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/i18n/ja-JP/dark.svg"><img src="docs/i18n/ja-JP/light.svg" height="32" alt="日本語"></picture></a>
  <a href="docs/i18n/ko-KR.md"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/i18n/ko-KR/dark.svg"><img src="docs/i18n/ko-KR/light.svg" height="32" alt="한국어"></picture></a>
  <a href="docs/i18n/ru-RU.md"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/i18n/ru-RU/dark.svg"><img src="docs/i18n/ru-RU/light.svg" height="32" alt="Русский"></picture></a>
  <a href="docs/i18n/de-DE.md"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/i18n/de-DE/dark.svg"><img src="docs/i18n/de-DE/light.svg" height="32" alt="Deutsch"></picture></a>
  <a href="docs/i18n/vi-VN.md"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/i18n/vi-VN/dark.svg"><img src="docs/i18n/vi-VN/light.svg" height="32" alt="Tiếng Việt"></picture></a>
  <a href="docs/i18n/pl-PL.md"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/i18n/pl-PL/dark.svg"><img src="docs/i18n/pl-PL/light.svg" height="32" alt="Polski"></picture></a>
</p>

[![最新版本](https://img.shields.io/github/v/release/Xy9peng/ClearBar?label=%E6%9C%80%E6%96%B0%E7%89%88%E6%9C%AC&color=087E91)](https://github.com/Xy9peng/ClearBar/releases/latest)
[![下载量](https://raw.githubusercontent.com/Xy9peng/ClearBar/download-badges/zh-CN.svg)](https://github.com/Xy9peng/ClearBar/releases)
[![Windows 11 x64](https://img.shields.io/badge/%E5%B9%B3%E5%8F%B0-Windows%2011%20x64-0078D4)](#download)
[![定制许可 · 非商业使用 + NO CLAUDE](https://img.shields.io/badge/%E5%AE%9A%E5%88%B6%E8%AE%B8%E5%8F%AF-%E9%9D%9E%E5%95%86%E4%B8%9A%E4%BD%BF%E7%94%A8%20%2B%20NO%20CLAUDE-6659A8)](LICENSE)

[**GitHub 桌面版**](https://github.com/Xy9peng/ClearBar/releases/latest)　·　[**国内直连 .24**](https://clearbar-release-1317448774.cos.ap-shanghai.myqcloud.com/v1/desktop/1.0.20261231.24/ClearBar-1.0.20261231.24-win-x64-Setup.exe)　·　[**Microsoft Store 商店版**](https://apps.microsoft.com/detail/9pcf1f2sv5dp)　·　[任务栏效果](#effects)　·　[源码目录](src/)　·　[构建与隐私](docs/DESKTOP.md)　·　[问题反馈](https://github.com/Xy9peng/ClearBar/issues)

<br>

<img src="docs/media/panel-1.0.20261231.23.png" width="31%" alt="首页，主屏全透明"> <img src="docs/media/displays-1.0.20261231.23.png" width="31%" alt="选屏图，主屏全透明、副屏亚克力"> <img src="docs/media/menus-1.0.20261231.23.png" width="31%" alt="任务栏与菜单 · 同步任务栏背景 · 实验">

[**界面预览 · 1.0.20261231.23**](https://github.com/Xy9peng/ClearBar/releases/tag/1.0.20261231.23)<br>
主屏用全透明，副屏用亚克力。点屏幕位置图即可切换编辑对象，★ 标记主屏。

</div>

## ✨ 功能亮点

- **任务栏外观**　八种模式可直接预览。默认优先使用原生 XAML，退出澄栏时恢复系统外观。
- **图片与动画方案**　图片和动画各记住最近 30 个文件的位置。移除记录不会删除原文件。
- **悬停说明**　鼠标停在选项上约半秒，即可查看它的用途。
- **图标与文字**　实时合成会区分图标内部和边缘，减少偏色。面板文字随系统缩放，使用键盘时保留圆角焦点提示。
- **窗口最大化**　首页「窗口与任务栏」为八种模式分别记住最大化时的样式。窗口还原后，任务栏自动切回常规样式。
- **全屏与无边框全屏**　八种模式共用一项设置。默认保持效果，也可以暂停绘制并保留播放进度，或停止绘制并释放资源。
- **无着色亚克力**　保留背景模糊，去掉额外着色。关闭后恢复原先的颜色和透明度。
- **任务栏配色**　托盘箭头、输入法、系统图标和任务栏文字可单独选黑色、白色或跟随系统。图片和动画可分别搭配全透明或亚克力背景。
- **开始按钮**　可更换开始图标，让开始按钮靠左，应用组独立居中。任务栏在屏幕两侧时，开始按钮靠上。导入过的 PNG、ICO 可直接从记录中选用，请保留原文件。
- **同步任务栏背景 · 实验**　在「任务栏与菜单」里，可以分别让开始菜单和托盘「∧」展开的面板跟随本屏任务栏背景。图片和动画只同步底色。需要原生 XAML 和 Windows 透明效果。
- **面板主题**　简洁面板可调透明度，拟态面板可调层次度。液态玻璃实时折射面板后方的画面。硬件加速默认开启。如果硬件加速异常，请关闭。
- **隐藏澄栏托盘图标**　澄栏会在后台运行。再次打开快捷方式或运行 ClearBar.exe 即可重新打开面板。
- **多屏适配**　默认统一设置。开启「分屏设置」后，每块屏幕可单独选择模式、图片、动画、位置、大小和最大化样式。单屏时入口自动隐藏，接回副屏保留原设置。
- **获取来源**　中国大陆默认优先使用国内镜像，其他地区使用 GitHub。清单过期、验签失败或连接异常时自动回退 GitHub。
- **界面语言**　在「控制台 → 语言」切换 12 种界面语言。
- **更新与公告**　首页下方可查看公告和版本状态，空间不足时下滑即可。托盘菜单也可打开，两类提醒可分别关闭。公告默认显示最新一条，点「展开历史公告」查看往期内容。
- **版本回滚**　在「控制台 → 检查更新」中选择「回滚到上一版」，确认后联网下载安装上一正式版。旧版可能缺少最近的修复，重新保存时也可能丢失新版专属设置。
- **问题与反馈**　支持图片和文本附件，邮箱选填。开启日志时默认附上诊断日志，可预览或取消勾选。关闭日志后不附带诊断日志。未确认送达时保留草稿。　[反馈页与附件上限](docs/media/feedback-1.0.20261231.23.png)　可添加最多 20 个文件，处理后合计不超过 16 MiB。安装器会重试暂时被占用的文件，覆盖失败时尝试恢复原程序。
- 仅在需要反馈时运行安装目录中的 `特殊情况日志上传反馈点这个.exe`。它会立即发送最近一次运行的脱敏诊断日志，不再询问。若想先预览，请用反馈页。

<a name="download"></a>

## 📦 下载与安装

**GitHub 桌面版 · Windows 11 x64（内部版本 22000 或更新）**　从 [GitHub Releases](https://github.com/Xy9peng/ClearBar/releases/latest) 下载以 `win-x64-Setup.exe` 结尾的安装包。安装包尚未签名，发布页提供 SHA-256 校验值。　[任务栏诊断](docs/RENDER-DIAGNOSTICS.md)

**国内直连 · 桌面版 .24**　中国大陆新用户也可直接[下载安装包 1.0.20261231.24](https://clearbar-release-1317448774.cos.ap-shanghai.myqcloud.com/v1/desktop/1.0.20261231.24/ClearBar-1.0.20261231.24-win-x64-Setup.exe)。与 GitHub 同版本安装包一致；在[此版本发布页](https://github.com/Xy9peng/ClearBar/releases/tag/1.0.20261231.24)核对 SHA-256。此链接固定指向 `.24`，不是自动更新的最新版入口。

**Microsoft Store 商店版**　从 [Microsoft Store](https://apps.microsoft.com/detail/9pcf1f2sv5dp) 安装，要求 Windows 11 x64（内部版本 22621 或更新）。商店版由商店独立更新，版本和部分功能与 GitHub 桌面版不同。截至 2027-01-01，桌面版为 `.24`，商店版为 `.22`（`1.0.22.0`）。

以下安装、更新、卸载和安装统计说明适用于 GitHub 桌面版。

从 `.06` 起，可在「控制台 → 检查更新」检查并安装新版本，便携版可保留便携方式。从 .11 起，下载遇到临时网络错误时最多重试两次。更新后仅重新打开澄栏，电脑不会重启。手动升级前请在托盘选择「退出 · ClearBar」。若已隐藏托盘图标，可双击快捷方式打开面板，点「退出」。关闭面板后程序仍在运行。

首次安装可取消默认勾选的登录自启和快速启动。升级保留原有选择，安装版会补齐缺失的桌面快捷方式。

**卸载**　从「控制台 → 问题与反馈 → 卸载澄栏」进入。再次确认后，安装版移除程序、快捷方式、启动项、卸载登记和本地数据，保留个人素材及其他文件。

**隐私**　首次使用 .10 或更新版本时，可自愿参加[安装统计](docs/DESKTOP.md#安装统计与卸载)。只提交随机编号，拒绝不影响任何功能。页面上方的下载量仍按 GitHub 附件下载次数显示。

<a name="effects"></a>

## 🎬 任务栏效果

### 同一背景下的材质对比

[内置预览 · 1.0.20261231.23](src/UI/GlassPreview.cs)　液态玻璃和高斯模糊都可用于整条任务栏或分段背景。

| 液态玻璃 · 边缘折射 | 高斯模糊 · 均匀柔化 |
| :---: | :---: |
| ![液态玻璃 · 边缘折射](docs/media/liquid.png) | ![高斯模糊 · 均匀柔化](docs/media/gaussian.png) |

### 任务栏实录

主屏任务栏实录，每段 4 秒，每秒 60 帧。前四段录自 `.06`，动画和图片录自 `.05`。点击动图可查看原尺寸。

**全透明**　透出任务栏后方的窗口或桌面壁纸。

![任务栏实录 · 全透明](docs/media/clear.png)

**亚克力**　从屏幕取色或输入十六进制色值，拖动滑块实时调节透明度。

![任务栏实录 · 亚克力](docs/media/acrylic.png)

**深色**　可用屏幕取色器或输入色值，单独设置深色背景。图中为深蓝色。

![任务栏实录 · 深色](docs/media/dark.png)

**分段透明**　中间透明，两端保留系统背景，也可换成亚克力。

![任务栏实录 · 分段透明](docs/media/split.png)

**动画**　在任务栏内播放本地 GIF 或静音视频，支持 MP4、M4V 和 WMV。

![任务栏实录 · 动画](docs/media/motion.png)

**图片**　导入 PNG、JPEG 或 BMP，等比缩放并沿任务栏移动。

![任务栏实录 · 图片](docs/media/picture.png)

## 💬 澄栏 QQ 交流群

<div align="center">

用手机 QQ 扫描下方二维码，或搜索群号 `139354205` 加入交流群。

<a href="docs/media/clearbar-qq-group.jpg"><img src="docs/media/clearbar-qq-group.jpg" width="288" alt="澄栏 ClearBar QQ 交流群二维码，群号 139354205"></a>

</div>

---

<div align="center">

[更新与公告](docs/RELEASING.md)　·　[更新记录](https://github.com/Xy9peng/ClearBar/releases)　·　[安全策略](SECURITY.md)　·　[联系维护者](https://github.com/Xy9peng)

<sub>澄栏 ClearBar · © 2026 Xy9peng</sub>

</div>
