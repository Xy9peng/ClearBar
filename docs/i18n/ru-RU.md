<div align="center">

<img src="../../docs/media/logo.png" width="104" height="104" alt="ClearBar">

# ClearBar

**Настройте панель задач Windows 11 с помощью прозрачности, матового стекла, фотографий и анимации.**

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
  <a href="ko-KR.md"><picture><source media="(prefers-color-scheme: dark)" srcset="ko-KR/dark.svg"><img src="ko-KR/light.svg" height="32" alt="한국어"></picture></a>
  <a href="#languages"><img src="ru-RU/active.svg" height="32" alt="Русский"></a>
  <a href="de-DE.md"><picture><source media="(prefers-color-scheme: dark)" srcset="de-DE/dark.svg"><img src="de-DE/light.svg" height="32" alt="Deutsch"></picture></a>
  <a href="vi-VN.md"><picture><source media="(prefers-color-scheme: dark)" srcset="vi-VN/dark.svg"><img src="vi-VN/light.svg" height="32" alt="Tiếng Việt"></picture></a>
  <a href="pl-PL.md"><picture><source media="(prefers-color-scheme: dark)" srcset="pl-PL/dark.svg"><img src="pl-PL/light.svg" height="32" alt="Polski"></picture></a>
</p>

[![Версия](https://img.shields.io/github/v/release/Xy9peng/ClearBar?label=%D0%92%D0%B5%D1%80%D1%81%D0%B8%D1%8F&color=087E91)](https://github.com/Xy9peng/ClearBar/releases/latest)
[![Загрузки](https://img.shields.io/github/downloads/Xy9peng/ClearBar/total?label=%D0%97%D0%B0%D0%B3%D1%80%D1%83%D0%B7%D0%BA%D0%B8&color=23956D)](https://github.com/Xy9peng/ClearBar/releases)
[![Windows 11 x64](https://img.shields.io/badge/%D0%9F%D0%BB%D0%B0%D1%82%D1%84%D0%BE%D1%80%D0%BC%D0%B0-Windows%2011%20x64-0078D4)](#download)
[![Своя лицензия · Некоммерческая + NO CLAUDE](https://img.shields.io/badge/%D0%A1%D0%B2%D0%BE%D1%8F%20%D0%BB%D0%B8%D1%86%D0%B5%D0%BD%D0%B7%D0%B8%D1%8F-%D0%9D%D0%B5%D0%BA%D0%BE%D0%BC%D0%BC%D0%B5%D1%80%D1%87%D0%B5%D1%81%D0%BA%D0%B0%D1%8F%20%2B%20NO%20CLAUDE-6659A8)](../../LICENSE)

[**Скачать**](https://github.com/Xy9peng/ClearBar/releases/latest)　·　[6 режимов](#effects)　·　[Сборка и конфиденциальность](../../docs/DESKTOP.md)　·　[Сообщить о проблеме](https://github.com/Xy9peng/ClearBar/issues)

<br>

<img src="ru-RU/panel.png" width="31%" alt="Главный экран с прозрачной панелью"> <img src="ru-RU/displays.png" width="31%" alt="Схема экранов с разными стилями"> <img src="ru-RU/console.png" width="31%" alt="Автоматический выбор источника">

[**Предпросмотр интерфейса · 1.0.20261228.15**](../../src/UI/Displays.cs)<br>
На главном экране панель прозрачная, на втором включён акрил. Выберите экран на схеме. Символ ★ отмечает главный экран.

</div>

## ✨ Возможности

- **Прозрачность и размытие** · В зависимости от режима ClearBar использует нативный XAML или композицию в реальном времени. При выходе из приложения панель задач принимает исходный вид.
- **Фото и анимация** · ClearBar хранит пути к 30 последним файлам для каждого режима. Удаление записи из списка не затрагивает сам файл.
- **Подсказки** · Наведите указатель на параметр и задержите его на полсекунды, чтобы увидеть описание.
- **Объявления** · Сначала видно последнее объявление. Разверните список, чтобы прочитать предыдущие.
- **Акрил без оттенка** · Включите этот параметр, чтобы размыть фон без добавления цвета. При отключении вернутся сохранённые цвет и прозрачность.
- **Окна и панель задач** · На главной странице выберите стиль панели задач для развёрнутых окон. Каждый из шести обычных режимов запоминает свой выбор.
- **Полноэкранный режим** · Во всех шести режимах действует одно правило для полноэкранных приложений, в том числе без рамки. Можно оставить эффекты включёнными, приостановить отрисовку с сохранением позиции воспроизведения или остановить её и освободить ресурсы.
- **Цвета панели задач** · Для текста можно выбрать системный цвет, чёрный или белый. Для изображений и анимации можно отдельно выбрать прозрачный или акриловый фон.
- **Несколько мониторов** · По умолчанию настройки общие. Включите «По экранам», чтобы отдельно выбрать режим, изображение, анимацию, размер, положение и стиль при развороте окна. С одним экраном выбор скрыт. Настройки сохраняются до повторного подключения.
- **Источник** · В материковом Китае сначала используется региональное зеркало, в остальных регионах — GitHub. Если зеркало недоступно, срок действия данных истёк или подпись неверна, ClearBar обращается к GitHub.
- **12 языков интерфейса** · Выберите язык интерфейса в меню «Настройки → Язык». Здесь же можно настроить прозрачность окна, запуск при входе и перезапуск после сбоя.
- **Обновления и объявления** · Уведомления включаются независимо друг от друга. Установить новую версию можно из приложения или вручную с GitHub. Прокрутите главную страницу вниз, чтобы прочитать объявления и проверить наличие обновлений. После обновления перезапускается только ClearBar.
- **Возврат к предыдущей стабильной версии** · На экране обновлений выберите «Откат на версию назад» и подтвердите действие. В предыдущей версии могут отсутствовать последние исправления. Настройки, доступные только в новой версии, могут быть потеряны.
- **Обратная связь** · В разделе «Настройки → Обратная связь» можно проверить диагностику перед отправкой. Если ведение журнала отключено, прилагаются только данные о текущем состоянии.

- **Конфиденциальность и удаление** · Подсчёт установок добровольный. Передаётся только случайный код. Удаление внизу страницы обратной связи требует двух подтверждений. Личные файлы сохраняются.

<a name="download"></a>

## 📦 Загрузка и установка

Скачайте установщик для **Windows 11 x64** со страницы [GitHub Releases](https://github.com/Xy9peng/ClearBar/releases/latest). Имя файла оканчивается на `win-x64-Setup.exe`. Установщик пока без цифровой подписи.

При закрытии окна ClearBar остаётся в области уведомлений. Перед ручным обновлением выберите «Выход · ClearBar» в меню значка.

<a name="effects"></a>

## 🎬 Записи панели задач

Панель задач основного монитора, по 4 секунды при 60 кадрах в секунду. Первые четыре записи сделаны в `.06`, последние две — в `.05`. Нажмите на запись, чтобы открыть её в полном размере.

**Прозрачная** · За панелью задач видны окна или обои рабочего стола.

![Записи панели задач · Прозрачная](../../docs/media/clear.png)

**Акрил** · Выберите оттенок матового стекла и настройте прозрачность ползунком.

![Записи панели задач · Акрил](../../docs/media/acrylic.png)

**Тёмная** · Выберите цвет с экрана пипеткой или введите код HEX. В записи показан тёмно-синий фон.

![Записи панели задач · Тёмная](../../docs/media/dark.png)

**Сегменты** · Центр остаётся прозрачным, а по краям можно оставить системный фон или выбрать акрил.

![Записи панели задач · Сегменты](../../docs/media/split.png)

**Анимация** · Воспроизводите локальные GIF или видео MP4, M4V и WMV без звука.

![Записи панели задач · Анимация](../../docs/media/motion.png)

**Фото** · Выберите PNG, JPEG или BMP, измените масштаб с сохранением пропорций и сдвиньте изображение вправо или влево.

![Записи панели задач · Фото](../../docs/media/picture.png)

<div align="center">

[Обновления и объявления](../../docs/RELEASING.md)　·　[История версий](https://github.com/Xy9peng/ClearBar/releases)　·　[Политика безопасности](../../SECURITY.md#english)　·　[Связаться с автором](https://github.com/Xy9peng)

<sub>ClearBar · © 2026 Xy9peng</sub>

</div>
