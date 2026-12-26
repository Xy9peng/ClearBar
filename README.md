<!-- 2026/12/25 12:13:22  Xy9peng  同步 .11 消息卡、断线重试、固定窗口和反馈交互。 -->
<!-- 2026/12/25 10:28:39  Xy9peng  说明 .10 的自愿安装统计和卸载范围，保留原下载量徽章。 -->
<!-- 2026/12/25 09:48:08  Xy9peng  从首页导航直达源码与工程目录。 -->
<!-- 2026/12/24 15:21:18  Xy9peng  ClearBar .07 · zh-CN · 界面预览、配色与反馈诊断。 -->
<!-- 2026/12/24 14:08:48  Xy9peng  仓库展示名统一为 ClearBar / 澄栏。 -->
<!-- 2026/12/24 13:13:01  Xy9peng  增加多语言切换与本地化面板预览，许可和安全策略独立展示。 -->
<!-- 2026/12/24 12:58:16  Xy9peng  重录前四种模式，每段只展示一种稳定的任务栏外观。 -->
<!-- 2026/12/24 12:51:25  Xy9peng  更新仓库首页，补充面板预览、下载入口与六种模式实录导航。 -->
<div align="center">

<img src="docs/media/logo.png" width="104" height="104" alt="ClearBar">

# ClearBar / 澄栏

**仅支持 Windows 11 x64，提供透明、磨砂、照片与动画等任务栏效果。**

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
[![下载量](https://img.shields.io/github/downloads/Xy9peng/ClearBar/total?label=%E4%B8%8B%E8%BD%BD%E9%87%8F&color=23956D)](https://github.com/Xy9peng/ClearBar/releases)
[![Windows 11 x64](https://img.shields.io/badge/%E5%B9%B3%E5%8F%B0-Windows%2011%20x64-0078D4)](#download)
[![定制许可 · 非商业使用 + NO CLAUDE](https://img.shields.io/badge/%E5%AE%9A%E5%88%B6%E8%AE%B8%E5%8F%AF-%E9%9D%9E%E5%95%86%E4%B8%9A%E4%BD%BF%E7%94%A8%20%2B%20NO%20CLAUDE-6659A8)](LICENSE)

[**下载最新版**](https://github.com/Xy9peng/ClearBar/releases/latest)　·　[六种效果](#effects)　·　[源码目录](src/)　·　[构建与隐私](docs/DESKTOP.md)　·　[问题反馈](https://github.com/Xy9peng/ClearBar/issues)

<br>

<img src="docs/media/panel.png" width="46%" alt="主面板 · 亚克力">　<img src="docs/media/console.png" width="44%" alt="控制台 · 简体中文">

[**界面预览 · 1.0.20261224.07**](https://github.com/Xy9peng/ClearBar/releases/tag/1.0.20261224.07)<br>
在「控制台」开启液态玻璃，卡片边缘的高光会跟随指针移动。

</div>

## ✨ 功能亮点

- **任务栏外观**　六种模式可直接预览。默认优先使用原生 XAML，退出澄栏时恢复系统外观。
- **任务栏配色**　时钟、日期等支持的文字可跟随系统或设为黑色、白色。图片和动画可分别搭配全透明或亚克力背景。
- **多屏适配**　按每块屏幕的任务栏尺寸排布，图片和动画分别记住缩放比例与水平位置。
- **界面语言**　在「控制台」切换 12 种语言，也可调节面板透明度和液态玻璃效果。
- **更新与公告**　首页有空间时显示公告摘要和版本状态，托盘菜单也可打开。两类提醒可分别关闭，收到新公告会联查更新。
- **问题与反馈**　支持图片和文本附件，邮箱选填。可预览诊断、取消等待，未确认送达时保留草稿。关闭日志后只附本次快照。

<a name="download"></a>

## 📦 下载与安装

**Windows 11 x64**　从 [GitHub Releases](https://github.com/Xy9peng/ClearBar/releases/latest) 下载以 `win-x64-Setup.exe` 结尾的安装包。安装包尚未签名，发布页提供 SHA-256 校验值。

从 `.06` 起，可在「控制台 → 检查更新」检查并安装新版本，便携版可保留便携方式。从 .11 起，下载遇到临时网络错误时最多重试两次。更新后仅重新打开澄栏，电脑不会重启。手动升级前请先在托盘选择「退出 · ClearBar」，关闭面板后程序仍在运行。

首次安装可取消默认勾选的登录自启和快速启动。升级保留原有选择，安装版会补齐缺失的桌面快捷方式。

**卸载**　从「控制台 → 问题与反馈 → 卸载澄栏」进入。再次确认后，安装版移除程序、快捷方式、启动项、卸载登记和本地数据，保留个人素材及其他文件。

**隐私**　首次使用 .10 或更新版本时，可自愿参加[安装统计](docs/DESKTOP.md#安装统计与卸载)。只提交随机编号，拒绝不影响任何功能。页面上方的下载量仍按 GitHub 附件下载次数显示。

<a name="effects"></a>

## 🎬 任务栏实录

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

**图片**　导入 PNG、JPEG 或 BMP，等比缩放并左右移动。

![任务栏实录 · 图片](docs/media/picture.png)

## ❤️ 特别鸣谢

### 功能创意提供者

<table>
  <tr>
    <td align="center" width="112">
      <a href="https://github.com/EnderBull">
        <img src="https://avatars.githubusercontent.com/u/92931682?v=4" width="64" height="64" alt="EnderBull 的头像"><br>
        <strong>EnderBull</strong>
      </a>
    </td>
    <td>感谢 EnderBull 提交 <a href="https://github.com/Xy9peng/ClearBar/pull/1">PR #1</a>，分享按显示器独立切换任务栏样式的思路。按这一方案，窗口最大化时，只有所在屏幕的任务栏切换为无着色亚克力，其他屏幕保持原样。</td>
  </tr>
</table>

<div align="center">

[公告与发布指南](docs/RELEASING.md)　·　[更新记录](https://github.com/Xy9peng/ClearBar/releases)　·　[安全策略](SECURITY.md)　·　[联系维护者](https://github.com/Xy9peng)

<sub>澄栏 ClearBar · © 2026 Xy9peng</sub>

</div>
