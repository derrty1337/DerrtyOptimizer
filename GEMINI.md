Контекст проекта: консольная утилита «Optimizer by DERRTY» (текущая версия 0.6v) на русском языке в папке C:\\optimizer (файлы Optimizer.cs и build.bat).



Жёсткие технические требования:

1\. Компиляция: строго штатным csc.exe из .NET Framework 4.8 (C# 5) без внешних NuGet-пакетов. ЗАПРЕЩЁН синтаксис C# 6+ (интерполяция $"...", оператор ?., nameof, expression-bodied члены => и т. д.).

2\. Сборка: через build.bat (/target:exe /platform:x64 /optimize+ /codepage:65001 /r:System.Management.dll /out:Optimizer.exe Optimizer.cs). После правок проверяй компиляцию, но НИКОГДА не запускай Optimizer.exe самостоятельно.

3\. Принцип твиков: только 100% проверенные и безопасные настройки Windows 10/11. Без плацебо и рискованных правок (не добавлять MMCSS Games, SystemResponsiveness=0, NetworkThrottlingIndex, авто-включение HAGS, вырезание служб). Сохранять защиту Modern Standby (S0ix) для ноутбуков и ПК.

4\. Архитектура и безопасность:

&#x20;  - Управление схемами питания и Turbo Boost — через нативный Win32 API (powrprof.dll), а не парсинг текста powercfg.

&#x20;  - Системные утилиты вызывать строго по полным путям из System32; для PowerShell фиксировать системный PSModulePath.

&#x20;  - Бэкап и откат — строго в %ProgramData%\\DerrtyOptimizer\\derrty\_backup.txt с проверкой ACL (Administrators/SYSTEM), типов RegistryValueKind, Base64 для строк, маркера ABSENT и контрольной суммы записей.

&#x20;  - Все неуправляемые ресурсы (WMI, Process, RegistryKey, Ping, WaitHandle, потоки) оборачивать в using / Dispose.

5\. Интерфейс: сохранять текущий объёмный ASCII-дизайн с рамками (BOX\_INNER = 74), цветовые акценты (DESKTOP/LAPTOP/BENCHMARKS), блок «СОВЕТ» и использовать unicode-escape для char-литералов псевдографики (\\u2588, \\u2591, \\u2550, \\u2500).



Стиль работы: отвечай прямо и без воды. Перед крупными правками сначала кратко согласуй план, потом аккуратно правь Optimizer.cs точечными изменениями и проверяй сборку через build.bat.

