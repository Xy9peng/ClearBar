<!-- 2026/12/25 12:13:22  Xy9peng  同步 .11 首页信息和升级提示。 -->
<!-- 2026/12/25 10:30:00  Xy9peng  同步 .10 安装统计与卸载说明。 -->
<!-- 2026/12/24 15:21:18  Xy9peng  ClearBar .07 · zh-TW · 界面预览、配色与反馈诊断。 -->
<!-- 2026/12/24 13:13:01  Xy9peng  ClearBar · 繁體中文（台灣） · README -->
<div align="center">

<img src="../../docs/media/logo.png" width="104" height="104" alt="ClearBar">

# 澄欄 ClearBar

**自訂 Windows 11 工作列，讓背景透明、呈現霧面效果，或顯示相片與動畫。**

<a name="languages"></a>
<p align="center">
  <a href="../../README.md"><picture><source media="(prefers-color-scheme: dark)" srcset="zh-CN/dark.svg"><img src="zh-CN/light.svg" height="32" alt="简体中文"></picture></a>
  <a href="#languages"><img src="zh-TW/active.svg" height="32" alt="繁體中文（台灣）"></a>
  <a href="zh-HK.md"><picture><source media="(prefers-color-scheme: dark)" srcset="zh-HK/dark.svg"><img src="zh-HK/light.svg" height="32" alt="繁體中文（香港）"></picture></a>
  <a href="yue-HK.md"><picture><source media="(prefers-color-scheme: dark)" srcset="yue-HK/dark.svg"><img src="yue-HK/light.svg" height="32" alt="粵語"></picture></a>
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
[![自訂授權 · 非商業使用 + NO CLAUDE](https://img.shields.io/badge/%E8%87%AA%E8%A8%82%E6%8E%88%E6%AC%8A-%E9%9D%9E%E5%95%86%E6%A5%AD%E4%BD%BF%E7%94%A8%20%2B%20NO%20CLAUDE-6659A8)](../../LICENSE)

[**下載最新版**](https://github.com/Xy9peng/ClearBar/releases/latest)　·　[六種效果](#effects)　·　[建置與隱私](../../docs/DESKTOP.md)　·　[回報問題](https://github.com/Xy9peng/ClearBar/issues)

<br>

<img src="zh-TW/panel.png" width="31%" alt="首頁 · 動畫"> <img src="zh-TW/presets.png" width="31%" alt="動畫方案"> <img src="zh-TW/console.png" width="31%" alt="控制台 · 繁體中文（台灣）">

[**介面預覽 · 1.0.20261227.13**](https://github.com/Xy9peng/ClearBar/releases/tag/1.0.20261227.13)<br>
在「圖片」或「動畫」中按「選擇方案」，看縮圖就能切換最近用過的檔案。

</div>

## ✨ 功能特色

- **透明與霧面效果**　依模式採用原生 XAML 或即時合成。結束澄欄後，工作列會恢復系統外觀。
- **圖片與動畫方案**　圖片和動畫各記住最近 30 個檔案的位置。移除記錄不會刪除原始檔案。
- **滑鼠提示**　將滑鼠指標停在選項上約半秒，就能看到功能說明。
- **公告歷史**　預設只顯示最新公告，展開清單即可閱讀過往公告。
- **無著色壓克力**　開啟後只模糊背景，不額外疊加色彩。關閉後會沿用原先設定的顏色與透明度。
- **視窗與工作列**　在首頁選擇視窗最大化時的工作列樣式。六種一般模式會分別記住你的選擇。
- **全螢幕**　所有模式共用一項設定，也適用於無邊框全螢幕。你可以維持效果、暫停繪製以保留播放進度，或停止繪製以釋放資源。
- **工作列配色**　文字可跟隨系統或選用黑色、白色。圖片和動畫可分別搭配全透明或壓克力背景。
- **多螢幕**　畫面會配合各螢幕的工作列尺寸。圖片和動畫可分別儲存縮放比例與水平位置。
- **介面語言**　在「控制台 → 語言」可選擇 12 種介面語言。這裡也能調整面板透明度、登入時啟動及當機後自動重啟。
- **更新與公告**　兩種通知可以分別開關。發現新版本時，可在程式內更新或到 GitHub 手動下載。在首頁向下捲動即可查看公告和檢查更新。更新後只會重新開啟澄欄，電腦不會重新啟動。
- **回復至上一版**　在更新頁面選擇「回復至上一版」並手動確認後，才會回到上一個正式版。舊版可能缺少近期的修正，也可能無法保留新版專屬的設定。
- **問題與回饋**　送出前可在「控制台 → 問題與回饋」預覽診斷資料。關閉記錄後僅附上本次快照。

- **隱私與移除**　安裝統計採自願參加，只傳送隨機編號。可在「控制台 → 問題與意見回饋」底部解除安裝，經兩次確認後清除本機資料並保留個人素材。

<a name="download"></a>

## 📦 下載與安裝

前往 [GitHub Releases](https://github.com/Xy9peng/ClearBar/releases/latest) 下載檔名以 `win-x64-Setup.exe` 結尾的安裝程式，適用於 **Windows 11 x64**。目前尚無數位簽章。

關閉面板後，澄欄會留在系統匣執行。手動更新前，請先在系統匣選單選取「結束 · ClearBar」。

<a name="effects"></a>

## 🎬 工作列實錄

以下錄自主要螢幕的工作列，每段 4 秒，每秒 60 影格。前四段使用 `.06`，動畫與圖片使用 `.05`。按一下即可檢視原始大小。

**全透明**　透出工作列後方的視窗或桌布。

![工作列實錄 · 全透明](../../docs/media/clear.png)

**壓克力**　自選霧面顏色，拖曳滑桿調整透明度。

![工作列實錄 · 壓克力](../../docs/media/acrylic.png)

**深色**　可從螢幕取色或輸入色碼，單獨設定深色背景。圖中為深藍色。

![工作列實錄 · 深色](../../docs/media/dark.png)

**分段透明**　中間透明，兩端可保留系統背景或套用壓克力效果。

![工作列實錄 · 分段透明](../../docs/media/split.png)

**動畫**　播放本機 GIF 或靜音影片，支援 MP4、M4V 和 WMV。

![工作列實錄 · 動畫](../../docs/media/motion.png)

**圖片**　匯入 PNG、JPEG 或 BMP，等比例縮放並左右移動。

![工作列實錄 · 圖片](../../docs/media/picture.png)

<div align="center">

[公告與發行指南](../../docs/RELEASING.md)　·　[更新紀錄](https://github.com/Xy9peng/ClearBar/releases)　·　[安全性原則](../../SECURITY.md)　·　[聯絡維護者](https://github.com/Xy9peng)

<sub>澄欄 ClearBar · © 2026 Xy9peng</sub>

</div>
