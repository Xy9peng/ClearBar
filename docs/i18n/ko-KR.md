<!-- 2026/12/25 12:13:22  Xy9peng  同步 .11 首页信息和升级提示。 -->
<!-- 2026/12/25 10:30:00  Xy9peng  同步 .10 安装统计与卸载说明。 -->
<!-- 2026/12/24 15:21:18  Xy9peng  ClearBar .07 · ko-KR · 界面预览、配色与反馈诊断。 -->
<!-- 2026/12/24 13:13:01  Xy9peng  ClearBar · 한국어 · README -->
<div align="center">

<img src="../../docs/media/logo.png" width="104" height="104" alt="ClearBar">

# ClearBar

**Windows 11 작업 표시줄에 투명 효과나 반투명 유리 효과를 적용하고 사진과 애니메이션을 표시하세요.**

<a name="languages"></a>
<p align="center">
  <a href="../../README.md"><picture><source media="(prefers-color-scheme: dark)" srcset="zh-CN/dark.svg"><img src="zh-CN/light.svg" height="32" alt="简体中文"></picture></a>
  <a href="zh-TW.md"><picture><source media="(prefers-color-scheme: dark)" srcset="zh-TW/dark.svg"><img src="zh-TW/light.svg" height="32" alt="繁體中文（台灣）"></picture></a>
  <a href="zh-HK.md"><picture><source media="(prefers-color-scheme: dark)" srcset="zh-HK/dark.svg"><img src="zh-HK/light.svg" height="32" alt="繁體中文（香港）"></picture></a>
  <a href="yue-HK.md"><picture><source media="(prefers-color-scheme: dark)" srcset="yue-HK/dark.svg"><img src="yue-HK/light.svg" height="32" alt="粵語"></picture></a>
  <a href="en-US.md"><picture><source media="(prefers-color-scheme: dark)" srcset="en-US/dark.svg"><img src="en-US/light.svg" height="32" alt="English (US)"></picture></a>
  <a href="en-GB.md"><picture><source media="(prefers-color-scheme: dark)" srcset="en-GB/dark.svg"><img src="en-GB/light.svg" height="32" alt="English (UK)"></picture></a>
  <br>
  <a href="ja-JP.md"><picture><source media="(prefers-color-scheme: dark)" srcset="ja-JP/dark.svg"><img src="ja-JP/light.svg" height="32" alt="日本語"></picture></a>
  <a href="#languages"><img src="ko-KR/active.svg" height="32" alt="한국어"></a>
  <a href="ru-RU.md"><picture><source media="(prefers-color-scheme: dark)" srcset="ru-RU/dark.svg"><img src="ru-RU/light.svg" height="32" alt="Русский"></picture></a>
  <a href="de-DE.md"><picture><source media="(prefers-color-scheme: dark)" srcset="de-DE/dark.svg"><img src="de-DE/light.svg" height="32" alt="Deutsch"></picture></a>
  <a href="vi-VN.md"><picture><source media="(prefers-color-scheme: dark)" srcset="vi-VN/dark.svg"><img src="vi-VN/light.svg" height="32" alt="Tiếng Việt"></picture></a>
  <a href="pl-PL.md"><picture><source media="(prefers-color-scheme: dark)" srcset="pl-PL/dark.svg"><img src="pl-PL/light.svg" height="32" alt="Polski"></picture></a>
</p>

[![최신 버전](https://img.shields.io/github/v/release/Xy9peng/ClearBar?label=%EC%B5%9C%EC%8B%A0%20%EB%B2%84%EC%A0%84&color=087E91)](https://github.com/Xy9peng/ClearBar/releases/latest)
[![다운로드 수](https://img.shields.io/github/downloads/Xy9peng/ClearBar/total?label=%EB%8B%A4%EC%9A%B4%EB%A1%9C%EB%93%9C%20%EC%88%98&color=23956D)](https://github.com/Xy9peng/ClearBar/releases)
[![Windows 11 x64](https://img.shields.io/badge/%EC%A7%80%EC%9B%90%20%ED%99%98%EA%B2%BD-Windows%2011%20x64-0078D4)](#download)
[![사용자 정의 라이선스 · 비상업적 이용 + NO CLAUDE](https://img.shields.io/badge/%EC%82%AC%EC%9A%A9%EC%9E%90%20%EC%A0%95%EC%9D%98%20%EB%9D%BC%EC%9D%B4%EC%84%A0%EC%8A%A4-%EB%B9%84%EC%83%81%EC%97%85%EC%A0%81%20%EC%9D%B4%EC%9A%A9%20%2B%20NO%20CLAUDE-6659A8)](../../LICENSE)

[**최신 버전 다운로드**](https://github.com/Xy9peng/ClearBar/releases/latest)　·　[6가지 모드](#effects)　·　[빌드 및 개인정보](../../docs/DESKTOP.md)　·　[문제 신고](https://github.com/Xy9peng/ClearBar/issues)

<br>

<img src="ko-KR/panel.png" width="31%" alt="홈 · 애니메이션"> <img src="ko-KR/presets.png" width="31%" alt="애니메이션 프리셋"> <img src="ko-KR/console.png" width="31%" alt="설정 · 한국어">

[**화면 미리 보기 · 1.0.20261227.13**](https://github.com/Xy9peng/ClearBar/releases/tag/1.0.20261227.13)<br>
「사진」 또는 「애니메이션」 모드에서 「프리셋」을 열면 미리 보기로 최근 파일을 고를 수 있습니다.

</div>

## ✨ 주요 기능

- **투명 및 흐림 효과**　모드에 따라 네이티브 XAML 또는 실시간 합성을 사용합니다. ClearBar를 종료하면 작업 표시줄이 원래 모습으로 돌아옵니다.
- **사진 및 애니메이션 프리셋**　모드별로 최근 파일의 경로를 최대 30개까지 기억합니다. 목록에서 항목을 지워도 원본 파일은 그대로 유지됩니다.
- **도구 설명**　옵션 위에 마우스 포인터를 약 0.5초 동안 올려 두면 설명이 표시됩니다.
- **공지 내역**　처음에는 최신 공지만 표시됩니다. 목록을 펼치면 이전 공지를 볼 수 있습니다.
- **색조 없는 아크릴**　이 옵션을 켜면 색을 덧입히지 않고 배경을 흐리게 처리합니다. 끄면 이전에 저장한 색상과 투명도로 돌아갑니다.
- **창과 작업 표시줄**　홈에서 창을 최대화할 때 적용할 작업 표시줄 스타일을 선택하세요. 여섯 가지 기본 모드마다 선택한 스타일이 따로 저장됩니다.
- **전체 화면**　테두리 없는 전체 화면을 포함해 모든 모드에 하나의 규칙이 적용됩니다. 효과를 유지하거나, 렌더링을 일시 중지해 재생 위치를 유지하거나, 렌더링을 중지해 리소스를 해제할 수 있습니다.
- **작업 표시줄 색상**　글자색은 시스템 기본값, 검은색, 흰색 중에서 선택합니다. 사진과 애니메이션의 배경은 각각 투명 또는 아크릴로 설정할 수 있습니다.
- **여러 모니터 지원**　각 모니터의 작업 표시줄 크기에 맞춰 표시합니다. 사진과 애니메이션의 배율과 가로 위치를 따로 저장합니다.
- **12개 언어 지원**　**설정 → 언어**에서 표시 언어를 선택하세요. 패널 투명도, 로그인 시 시작, 비정상 종료 후 다시 시작도 설정할 수 있습니다.
- **업데이트 및 공지**　두 알림을 개별적으로 켜고 끌 수 있습니다. 앱에서 바로 업데이트하거나 GitHub에서 직접 내려받을 수 있습니다. 홈 화면을 아래로 스크롤하면 공지와 업데이트 여부를 확인할 수 있습니다. 업데이트 후 ClearBar만 다시 열립니다.
- **이전 정식 버전으로 되돌리기**　업데이트 화면에서 **이전 버전으로 되돌리기**를 선택하고 직접 확인해야 바로 이전 정식 버전으로 돌아갑니다. 이전 버전에는 최근 수정 사항이 빠져 있을 수 있으며 새 버전에서만 지원하는 설정이 사라질 수 있습니다.
- **피드백**　설정 → 피드백에서 첨부할 진단 정보를 미리 확인하세요. 로그를 끄면 현재 상태만 첨부됩니다.

- **개인정보 및 제거**　설치 수 집계는 선택 사항이며 무작위 ID만 전송합니다. 피드백 화면 하단에서 두 번 확인하면 프로그램과 설정이 삭제되고 개인 미디어는 유지됩니다.

<a name="download"></a>

## 📦 다운로드 및 설치

[GitHub Releases](https://github.com/Xy9peng/ClearBar/releases/latest)에서 파일 이름이 `win-x64-Setup.exe`로 끝나는 설치 파일을 내려받으세요. **Windows 11 x64**용이며 현재 코드 서명이 없습니다.

패널을 닫아도 ClearBar는 시스템 트레이에서 계속 실행됩니다. 수동으로 업데이트하기 전에 트레이 메뉴에서 **종료 · ClearBar**를 선택하세요.

<a name="effects"></a>

## 🎬 작업 표시줄 녹화

기본 모니터의 작업 표시줄을 초당 60프레임으로 4초씩 녹화했습니다. 앞의 네 개는 `.06`, 나머지 두 개는 `.05`에서 녹화했습니다. 클릭하면 원본 크기로 볼 수 있습니다.

**투명** · 작업 표시줄 뒤의 창이나 바탕 화면 배경이 보입니다.

![작업 표시줄 녹화 · 투명](../../docs/media/clear.png)

**아크릴** · 유리 효과의 색을 고르고 슬라이더로 투명도를 조절합니다.

![작업 표시줄 녹화 · 아크릴](../../docs/media/acrylic.png)

**어둡게**　화면에서 색을 고르거나 16진수 색상 코드를 입력하세요. 영상에서는 진한 파란색을 사용했습니다.

![작업 표시줄 녹화 · 어둡게](../../docs/media/dark.png)

**분할** · 가운데는 투명하게 두고 양쪽에는 시스템 배경이나 아크릴 효과를 적용합니다.

![작업 표시줄 녹화 · 분할](../../docs/media/split.png)

**애니메이션** · 로컬 GIF 또는 MP4, M4V, WMV 동영상을 소리 없이 재생합니다.

![작업 표시줄 녹화 · 애니메이션](../../docs/media/motion.png)

**사진** · PNG, JPEG, BMP 파일을 불러와 비율을 유지하며 크기를 조절하고 좌우로 옮깁니다.

![작업 표시줄 녹화 · 사진](../../docs/media/picture.png)

<div align="center">

[배포 안내](../../docs/RELEASING.md)　·　[변경 기록](https://github.com/Xy9peng/ClearBar/releases)　·　[보안 정책](../../SECURITY.md#english)　·　[개발자에게 문의](https://github.com/Xy9peng)

<sub>ClearBar · © 2026 Xy9peng</sub>

</div>
