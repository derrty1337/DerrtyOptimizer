Контекст проекта: консольная утилита «Optimizer by DERRTY» (текущая версия 0.9v) на русском языке в папке C:\optimizer (модульные исходники src\*.cs и build.bat).

Модульная структура (C:\optimizer\src\, общий namespace DerrtyOptimizer, partial class Program и static partial class UiCore):
- src\Program.cs — точка входа Main, константы (APP_VERSION) и глобальное состояние, общие модели данных, Start Hub, главные меню Desktop/Laptop/Benchmark Hub, хелперы ввода (ReadKeyFiltered, ReadLineOrEsc, Pause, IsYesInput), запуск процессов (RunCmd*, RunLive) и 64-битные хелперы реестра.
- src\UiCore.cs — UiCore, UiTheme, Rgb, AdviceItem, LOGO_LINES, палитра и темы, центрирование и тени BG_SHADOW, TrySetupWindowSize, DrawAdviceBox, DrawResultBox, DrawProgressBar и прочие UI-хелперы.
- src\NativeApi.cs — все P/Invoke объявления (kernel32.dll, user32.dll, powrprof.dll), Win32-константы и структуры (MEMORYSTATUSEX, SYSTEM_POWER_STATUS).
- src\Backup.cs — работа с %ProgramData%\DerrtyOptimizer\derrty_backup.txt (SHA-256, проверка и починка ACL, multi-scheme PWR|, формат MSI|<InstanceId>|<0/1/ABSENT>|<0-3/ABSENT> без перезаписи оригинала и откат в [10] с пропуском отсутствующих устройств, атомарная запись File.Replace/File.Move), точка восстановления и меню [10].
- src\Tweaks.cs — [1] Оптимизация ОС (Baseline / Pro Gaming), [5] Очистка временных файлов, [6] Сеть и DNS, [7] Менеджер автозагрузки (StartupApproved) и процессы, [8] интерактивный менеджер MSI Mode и DevicePriority, [9] Питание / Turbo Boost / таймер и нативные обёртки powrprof.dll.
- src\Diagnostics.cs — [2] Диски и SMART SSD, [3] Информация о системе и экспорт полного отчёта (.txt), [4] Проверка файлов (DISM/SFC), LoadQuickHwInfo, DetectLaptop, DetectModernStandby, PrintAuditResults, CheckExtraWarnings.
- src\Benchmarks.cs — все 5 бенчмарков (Интернет, CPU, ОЗУ, Диск NO_BUFFERING, живой GPU-монитор) и их вспомогательные ядра.

Жёсткие технические требования:
1. Компиляция: строго штатным csc.exe из .NET Framework 4.8 (C# 5) без внешних NuGet-пакетов. ЗАПРЕЩЁН синтаксис C# 6+ (интерполяция $"...", оператор ?., ?[, =>, inline out, nameof, кортежи, switch-выражения и т. д.).
2. Сборка: через build.bat (/target:exe /platform:x64 /optimize+ /codepage:65001 /r:System.Management.dll /out:Optimizer.exe src\*.cs, работает из любой текущей директории через %~dp0). После правок проверяй компиляцию (0 ошибок, 0 предупреждений), но НИКОГДА не запускай Optimizer.exe самостоятельно.
3. Принцип твиков: только 100% проверенные и безопасные настройки Windows 10/11. Без плацебо и рискованных правок (не добавлять MMCSS Games, SystemResponsiveness=0, NetworkThrottlingIndex, авто-включение HAGS, вырезание служб). Сохранять защиту Modern Standby (S0ix) для ноутбуков и ПК.
4. Архитектура и безопасность:
   - Управление схемами питания и Turbo Boost — через нативный Win32 API (powrprof.dll), а не парсинг текста powercfg.
   - Управление автозагрузкой в пункте [7] — без удаления ключей Run/ярлыков, строго через 12-байтные бинарные записи Explorer\StartupApproved (Run, Run32, StartupFolder для HKCU/HKLM) с защитой [СИСТЕМА] и подтверждением Y/Д.
   - Управление MSI Mode и DevicePriority в пункте [8] — запрет создания отсутствующей ветки MessageSignaledInterruptProperties ([НЕТ ПОДД.]), подтверждение Y/Д при отключении MSI у критических контроллеров (NVMe/SATA/USB xHCI), обработка ошибок доступа в try/catch с выводом [НЕТ ПРАВ], напоминание о перезагрузке ПК и автоматический бэкап исходного состояния перед первым изменением устройства.
   - Ввод с клавиатуры: использовать ReadKeyFiltered() / ReadLineOrEsc() (игнорируют Win, Applications, PrintScreen, Sleep, Volume*, Media*, Browser*), а Console.InputEncoding НЕ трогать (оставлять системную OEM для корректной кириллицы в .NET 4.8). Выставлять только Console.OutputEncoding = Encoding.UTF8.
   - Системные утилиты вызывать строго по полным путям из System32; для PowerShell фиксировать системный PSModulePath.
   - Бэкап и откат — строго в %ProgramData%\DerrtyOptimizer\derrty_backup.txt с проверкой ACL (Administrators/SYSTEM), типов RegistryValueKind, Base64 для строк, маркера ABSENT, multi-scheme PWR|, записей MSI|<InstanceId>|<0/1/ABSENT>|<0-3/ABSENT> (без перезаписи оригинала, с пропуском отсутствующих устройств при откате в [10]) и контрольной суммы SHA-256.
   - Все неуправляемые ресурсы (WMI, Process, RegistryKey, Ping, WaitHandle, потоки) оборачивать в using / Dispose.
5. Интерфейс (UiCore, сетка 84, TrueColor):
   - Версия задаётся единой константой Program.APP_VERSION ("0.9v"), в шапке объединена в один тег [ DERRTY • v0.9 ].
   - Подгонка окна при старте в try/catch до 94 x 34 с BufferWidth = 94 и сохранением BufferHeight >= 300 (чтобы длинные подэкраны и логи не обрезались).
   - TrueColor (VT100, ENABLE_VIRTUAL_TERMINAL_PROCESSING = 0x0004) с fallback-режимом (StripAnsi при TrueColorEnabled == false).
   - Однопроходный рендер (StringBuilder -> FlushFrame) в сетке 84 символа (внутри 82, широкие карточки 78, парные карточки 37 + 4 + 37) с динамическим центрированием (padLeft / padTop для главных экранов; padTop = 1 на длинных подэкранах).
   - Палитра поверхностей: BG_CANVAS (#0E121B), BG_SHADOW (#06080D), BG_PANEL (#131926), BG_CARD (#1A2233), BG_CARD_ACTIVE (тёмный тинт акцента). Гладкие тени рисуются только пробелами с фоном BG_SHADOW (2 пробела справа со сдвигом на 1 строку вниз и 84 пробела снизу со сдвигом на 2 символа вправо); символы ▓, ▒, ░ запрещены по всему файлу.
   - Рамки единые для Windows Terminal и conhost.exe: двойная внешняя рамка ╔═╗║╚╝ с разделителем железа ╟──[ SYS ]── ... ───╢, тонкие внутренние карточки ┌─┐│└┘ (активная/рекомендованная карточка — ╔═╗║╚╝ + левая грань ▌).
   - 5-строчный логотип OPTIMIZER шириной ровно 62 символа с 5-ступенчатым вертикальным градиентом 4 адаптивных тем (Start Hub Cyan, Desktop Orchid, Laptop Amber, Benchmark Hub Emerald), без боковых статус-блоков.
   - Внутри кадров НЕ использовать RESET (\u001b[0m) в конце строк — возвращать BG_CANVAS + \u001b[22m + \u001b[K; полный RESET и очистка экрана выполняются только в UiCore.ShutdownConsole() / ResetForExit() перед выходом.
   - Все псевдографические и спецсимволы в коде писать строго через Unicode-escape (\u2554, \u2550, \u2588 и т. д.), запрещены немоноширинные глифы (★, ❯, ◢ ◣ ◤ ◥, ►) и решётки ▓▒░.

Стиль работы: отвечай прямо и без воды. Перед крупными правками сначала кратко согласуй план, потом аккуратно правь нужные модули в src\ точечными изменениями и проверяй сборку через build.bat.
