# NightFlow

**A floating mini player for Windows 11** · **Мини-плеер поверх окон для Windows 11**

[Download / Скачать](https://github.com/Nayt1402/NightFlow/releases) · [Русский](#русский) · [Build / Сборка](#build--сборка) · [NAudio license](NAudio.txt)

## English

Keep the current track, album art and playback controls in reach while you work or play. NightFlow follows Windows media sessions. Move the widget by dragging an empty area, resize it from the edges and open lyrics when you want to follow a track.

**Getting started.** Quit the previous widget with **Ctrl+Q**. Run the 0.4.1 installer or keep the standalone EXE in a permanent folder. Requires .NET Framework 4.8 or later. Startup with Windows is enabled on first launch and can be changed in settings.

| Action | Control |
| --- | --- |
| Play or pause | Space while the widget has focus |
| Return to the player app | Click the album art, title or artist |
| Change app volume | Left-click the speaker or scroll on the player |
| Request the player's internal volume | Right-click the speaker. A dash means the control is unavailable. |
| Open settings | Right-click the widget or tray icon |
| Restore or exit | Left-click the tray icon to restore, middle-click to exit |

**Limits.** Windows mixer volume and the player's own slider are independent. If the internal slider fails, close the panel and left-click the speaker. Browser volume may affect other tabs. Some services group sessions or ignore media commands. The 0.3.0 Tray variant is also available for comparison.

**Privacy.** Opening lyrics sends the track title and artist to LRCLIB. The wave and square visualizers analyze the default output mix in memory, including other sounds. Audio is neither saved nor uploaded. Hiding the player stops capture. Settings and error details live in `%LOCALAPPDATA%\NightFlow`.

## Русский

NightFlow показывает обложку, исполнителя и название трека поверх других окон. Управляйте музыкой через медиасеансы Windows, перемещайте виджет за свободную область и меняйте размер за края. Откройте текст песни, чтобы следить за строками по ходу воспроизведения.

**Первый запуск.** Закройте старую версию через **Ctrl+Q**. Скачайте установщик 0.4.1 или сохраните отдельный EXE в постоянной папке. Нужен .NET Framework 4.8 или новее. При первом запуске включается автозагрузка. Её можно отключить в настройках.

| Действие | Управление |
| --- | --- |
| Воспроизведение и пауза | Пробел в окне виджета |
| Открыть приложение с музыкой | Нажмите на обложку, название или исполнителя |
| Громкость приложения | Левый клик по динамику или колесо на плеере |
| Внутренняя громкость плеера | Правый клик по динамику. Прочерк означает, что ползунок недоступен. |
| Настройки | Правый клик по виджету или значку у часов |
| Вернуть виджет или выйти | Левый клик по значку в трее возвращает окно, средний завершает работу |

**Ограничения.** Микшер Windows и внутренняя громкость проигрывателя регулируются отдельно. Если внутренний ползунок недоступен, закройте панель и откройте её левым кликом. В браузере громкость может меняться сразу у нескольких вкладок. Некоторые сервисы объединяют сеансы или игнорируют команды. В релизах также доступен вариант 0.3.0 Tray.

**Данные.** При открытии текста название и исполнитель передаются в LRCLIB. Визуализации «Волна» и «Квадрат» обрабатывают в памяти общий звук устройства вывода. Звук не записывается на диск и не отправляется. При скрытии плеера анализ останавливается. Настройки и сведения об ошибках хранятся в `%LOCALAPPDATA%\NightFlow`.

## Build / Сборка

Windows · .NET SDK 10 · NuGet · C# · Windows Forms

```bat
dotnet restore
dotnet build -c Release --no-restore
```

Output / Результат — `bin\Release\net48\NightFlow.exe`. The executable embeds NAudio and its license. Сборки без цифровой подписи.
