<!-- 2026/12/25 12:13:22  Xy9peng  同步 .11 首页信息和升级提示。 -->
<!-- 2026/12/25 10:30:00  Xy9peng  同步 .10 安装统计与卸载说明。 -->
<!-- 2026/12/24 15:21:18  Xy9peng  ClearBar .07 · yue-HK · 界面预览、配色与反馈诊断。 -->
<!-- 2026/12/24 13:13:01  Xy9peng  ClearBar · 粵語 · README -->
<div align="center">

<img src="../../docs/media/logo.png" width="104" height="104" alt="ClearBar">

# 澄欄 ClearBar

**幫 Windows 11 工作列換個樣，揀透明、磨砂，或者擺張相、播段動畫。**

<a name="languages"></a>
<p align="center">
  <a href="../../README.md"><picture><source media="(prefers-color-scheme: dark)" srcset="zh-CN/dark.svg"><img src="zh-CN/light.svg" height="32" alt="简体中文"></picture></a>
  <a href="zh-TW.md"><picture><source media="(prefers-color-scheme: dark)" srcset="zh-TW/dark.svg"><img src="zh-TW/light.svg" height="32" alt="繁體中文（台灣）"></picture></a>
  <a href="zh-HK.md"><picture><source media="(prefers-color-scheme: dark)" srcset="zh-HK/dark.svg"><img src="zh-HK/light.svg" height="32" alt="繁體中文（香港）"></picture></a>
  <a href="#languages"><img src="yue-HK/active.svg" height="32" alt="粵語"></a>
  <a href="en-US.md"><picture><source media="(prefers-color-scheme: dark)" srcset="en-US/dark.svg"><img src="en-US/light.svg" height="32" alt="English (US)"></picture></a>
  <a href="en-GB.md"><picture><source media="(prefers-color-scheme: dark)" srcset="en-GB/dark.svg"><img src="en-GB/light.svg" height="32" alt="English (UK)"></picture></a>
  <br>
  <a href="ja-JP.md"><picture><source media="(prefers-color-scheme: dark)" srcset="ja-JP/dark.svg"><img src="ja-JP/light.svg" height="32" alt="日本語"></picture></a>
  <a href="ko-KR.md"><picture><source media="(prefers-color-scheme: dark)" srcset="ko-KR/dark.svg"><img src="ko-KR/light.svg" height="32" alt="한국어"></picture></a>
  <a href="ru-RU.md"><picture><source media="(prefers-color-scheme: dark)" srcset="ru-RU/dark.svg"><img src="ru-RU/light.svg" height="32" alt="Русский"></picture></a>
  <a href="de-DE.md"><picture><source media="(prefers-color-scheme: dark)" srcset="de-DE/dark.svg"><img src="de-DE/light.svg" height="32" alt="Deutsch"></picture></a>
  <a href="vi-VN.md"><picture><source media="(prefers-color-scheme: dark)" srcset="vi-VN/dark.svg"><img src="vi-VN/light.svg" height="32" alt="Tiếng Việt"></picture></a>
  <a href="pl-PL.md"><picture><source media="(prefers-color-scheme: dark)" srcset="pl-PL/dark.svg"><img src="pl-PL/light.svg" height="32" alt="Polski"></picture></a>
</p>

[![最新版本](https://img.shields.io/github/v/release/Xy9peng/ClearBar?label=%E6%9C%80%E6%96%B0%E7%89%88%E6%9C%AC&color=087E91)](https://github.com/Xy9peng/ClearBar/releases/latest)
[![下載次數](https://img.shields.io/github/downloads/Xy9peng/ClearBar/total?label=%E4%B8%8B%E8%BC%89%E6%AC%A1%E6%95%B8&color=23956D)](https://github.com/Xy9peng/ClearBar/releases)
[![Windows 11 x64](https://img.shields.io/badge/%E5%B9%B3%E5%8F%B0-Windows%2011%20x64-0078D4)](#download)
[![自訂授權 · 非商業用途 + NO CLAUDE](https://img.shields.io/badge/%E8%87%AA%E8%A8%82%E6%8E%88%E6%AC%8A-%E9%9D%9E%E5%95%86%E6%A5%AD%E7%94%A8%E9%80%94%20%2B%20NO%20CLAUDE-6659A8)](../../LICENSE)

[**下載最新版**](https://github.com/Xy9peng/ClearBar/releases/latest)　·　[六款效果](#effects)　·　[編譯同私隱](../../docs/DESKTOP.md)　·　[報告問題](https://github.com/Xy9peng/ClearBar/issues)

<br>

<img src="yue-HK/panel.png" width="31%" alt="主頁 · 動畫"> <img src="yue-HK/presets.png" width="31%" alt="動畫方案"> <img src="yue-HK/console.png" width="31%" alt="控制台 · 粵語">

[**介面預覽 · 1.0.20261227.13**](https://github.com/Xy9peng/ClearBar/releases/tag/1.0.20261227.13)<br>
喺「圖片」或者「動畫」撳「揀方案」，睇住縮圖就可以揀返之前用過嘅檔案。

</div>

## ✨ 主要功能

- **透明同磨砂**　澄欄會按模式用原生 XAML 或者即時合成。退出澄欄，工作列就會變返原本個樣。
- **圖片同動畫方案**　圖片同動畫各自記低最近 30 個檔案嘅位置。移除記錄唔會刪除原檔。
- **功能提示**　將滑鼠游標停喺選項上面約半秒，就會見到功能說明。
- **公告歷史**　預設只會顯示最新公告，展開清單就可以睇返之前嘅公告。
- **無着色壓克力**　開咗就有磨砂效果，唔會額外加色。熄返就會用返之前揀嘅顏色同透明度。
- **視窗同工作列**　喺主頁揀視窗最大化嗰陣工作列用咩樣式。六種一般模式會分開記住你嘅選擇。
- **全螢幕**　所有模式都用同一個設定，無邊框全螢幕都適用。你可以保留效果、暫停繪製嚟保留播放進度，或者停止繪製嚟釋放資源。
- **工作列配色**　文字可以跟系統，亦可以揀黑色或者白色。圖片同動畫可以分開揀全透明或者磨砂底。
- **多個螢幕**　畫面會就返每個螢幕嘅工作列大細。圖片同動畫嘅縮放比例同左右位置可以分開記低。
- **介面語言**　喺「控制台 → 語言」有 12 種介面語言畀你揀。你亦可以喺度較面板透明度、登入嗰陣啟動同閃退後自動重開。
- **更新同公告**　兩種通知可以分開開關。有新版嗰陣，可以喺程式入面更新，或者自己去 GitHub 下載。喺主頁向下捲就可以睇公告同埋睇吓有冇更新。更新後只會重開澄欄，唔會重啟電腦。
- **用返上一版**　喺更新頁面揀「用返上一版」，再撳確認先會轉返上個正式版。舊版可能未修正最近發現嘅問題，亦可能保留唔到新版先有嘅設定。
- **問題同意見**　喺「控制台 → 問題同意見」可以先睇吓會一齊交嘅診斷資料。熄咗記錄就只會附上今次嘅快照。

- **私隱同移除**　安裝統計自願參加，只會傳送隨機編號。喺控制台嘅意見回饋頁面可移除程式，確認兩次先清除本機資料，個人素材會保留。

<a name="download"></a>

## 📦 下載同安裝

去 [GitHub Releases](https://github.com/Xy9peng/ClearBar/releases/latest) 下載檔名以 `win-x64-Setup.exe` 結尾嘅安裝程式，適用於 **Windows 11 x64**。而家仲未有數碼簽署。

閂咗面板，澄欄仲會喺通知區運行。自己安裝新版之前，記得喺通知區選單揀「退出 · ClearBar」。

<a name="effects"></a>

## 🎬 工作列實錄

以下係主螢幕工作列嘅實錄，每段 4 秒，每秒 60 格。頭四段用 `.06` 錄，動畫同圖片就用 `.05`。撳一下可以睇原圖。

**全透明**　工作列後面嘅視窗同桌布都睇得到。

![工作列實錄 · 全透明](../../docs/media/clear.png)

**磨砂**　自己揀磨砂底色，拉動滑桿較透明度。

![工作列實錄 · 磨砂](../../docs/media/acrylic.png)

**深色**　可以喺螢幕取色或者輸入色碼，另外揀深色背景。圖中用咗深藍色。

![工作列實錄 · 深色](../../docs/media/dark.png)

**分段透明**　中間透明，兩邊可以保留系統背景，亦可以轉做磨砂。

![工作列實錄 · 分段透明](../../docs/media/split.png)

**動畫**　喺工作列播本機 GIF 或者靜音影片，支援 MP4、M4V 同 WMV。

![工作列實錄 · 動畫](../../docs/media/motion.png)

**圖片**　揀張 PNG、JPEG 或者 BMP，可以按比例放大縮細同左右移。

![工作列實錄 · 圖片](../../docs/media/picture.png)

<div align="center">

[點樣出公告同發佈版本](../../docs/RELEASING.md)　·　[更新記錄](https://github.com/Xy9peng/ClearBar/releases)　·　[安全政策](../../SECURITY.md)　·　[聯絡維護者](https://github.com/Xy9peng)

<sub>澄欄 ClearBar · © 2026 Xy9peng</sub>

</div>
