using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.Versioning;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Microsoft.Win32;

[assembly: TargetFramework(".NETFramework,Version=v4.8")]

namespace DerrtyOptimizer
{
    enum RegReadStatus
    {
        Found,
        NotFound,
        Unsupported,
        Error
    }

    class CheckItem
    {
        public string Name;
        public bool Passed;
        public string CurrentState;
        public string FixDescription;
        public Action ApplyFix;
        public bool NeedsReboot;
    }

    class ProcMemInfo
    {
        public string Name;
        public long Bytes;
    }

    class RegSpec
    {
        public RegistryHive Hive;
        public string SubKey;
        public string ValueName;

        public RegSpec(RegistryHive hive, string subKey, string valueName)
        {
            Hive = hive;
            SubKey = subKey;
            ValueName = valueName;
        }
    }

    class PowerSpec
    {
        public Guid SubGuid;
        public Guid SetGuid;

        public PowerSpec(string subGuid, string setGuid)
        {
            SubGuid = new Guid(subGuid);
            SetGuid = new Guid(setGuid);
        }
    }

    partial class Program
    {
        public const string APP_VERSION = "0.8v";

        const char CH_BLOCK = '\u2588';
        const char CH_TRACK = '\u2500';

        static readonly string SystemDir = Environment.SystemDirectory;
        static readonly string SystemDriveRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\";
        static readonly string WindowsTempDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp");
        static readonly string SystemPsModulesDir = Path.Combine(SystemDir, @"WindowsPowerShell\v1.0\Modules");
        static readonly string BackupDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "DerrtyOptimizer");
        static readonly string BackupPath = Path.Combine(BackupDir, "derrty_backup.txt");

        static readonly string ExePowerCfg   = Path.Combine(SystemDir, "powercfg.exe");
        static readonly string ExeBcdEdit    = Path.Combine(SystemDir, "bcdedit.exe");
        static readonly string ExeFsUtil     = Path.Combine(SystemDir, "fsutil.exe");
        static readonly string ExeNetsh      = Path.Combine(SystemDir, "netsh.exe");
        static readonly string ExeIpConfig   = Path.Combine(SystemDir, "ipconfig.exe");
        static readonly string ExeDism       = Path.Combine(SystemDir, "DISM.exe");
        static readonly string ExeSfc        = Path.Combine(SystemDir, "sfc.exe");
        static readonly string ExePowerShell = Path.Combine(SystemDir, @"WindowsPowerShell\v1.0\powershell.exe");

        static bool IsLaptop = false;
        static bool DetectedLaptop = false;
        static bool ForceDesktopOverride = false;
        static bool HasModernStandby = false;
        static ConsoleColor Accent = ConsoleColor.Cyan;
        static string QuickHwLine = "";

        static volatile bool BenchRunning = false;
        static volatile bool BenchCancelled = false;

        const string SUB_USB_STR   = "2a737441-1930-4402-8d77-b2bebba308a3";
        const string SET_USB_STR   = "48e6b7a6-50f5-4782-a5d4-53bb8f07e226";
        const string SUB_PCIE_STR  = "501a4d13-42af-4429-9fd1-a8218c268e20";
        const string SET_PCIE_STR  = "ee12f906-d277-404b-b6da-e5fa1a576df5";
        const string SUB_HDD_STR   = "0012ee47-9041-4b5d-9b77-535fba8b1442";
        const string SET_HDD_STR   = "6738e2c4-e8a5-4a42-b16a-e040e769756e";
        const string SUB_CPU_STR   = "54533251-82be-4824-96c1-47b60b740d00";
        const string SET_BOOST_STR = "be337238-0d82-4146-a960-4f3749d470c7";

        static readonly Guid GUID_SUB_USB   = new Guid(SUB_USB_STR);
        static readonly Guid GUID_SET_USB   = new Guid(SET_USB_STR);
        static readonly Guid GUID_SUB_PCIE  = new Guid(SUB_PCIE_STR);
        static readonly Guid GUID_SET_PCIE  = new Guid(SET_PCIE_STR);
        static readonly Guid GUID_SUB_HDD   = new Guid(SUB_HDD_STR);
        static readonly Guid GUID_SET_HDD   = new Guid(SET_HDD_STR);
        static readonly Guid GUID_SUB_CPU   = new Guid(SUB_CPU_STR);
        static readonly Guid GUID_SET_BOOST = new Guid(SET_BOOST_STR);

        const string REG_BOOST   = @"SYSTEM\CurrentControlSet\Control\Power\PowerSettings\54533251-82be-4824-96c1-47b60b740d00\be337238-0d82-4146-a960-4f3749d470c7";
        const string REG_HAGS    = @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers";
        const string REG_FBOOT   = @"SYSTEM\CurrentControlSet\Control\Session Manager\Power";
        const string REG_FS      = @"SYSTEM\CurrentControlSet\Control\FileSystem";
        const string REG_GAMEBAR = @"Software\Microsoft\GameBar";
        const string REG_GDVR1   = @"System\GameConfigStore";
        const string REG_GDVR2   = @"Software\Microsoft\Windows\CurrentVersion\GameDVR";
        const string REG_PERS    = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        const string REG_CDM     = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
        const string REG_ADINFO  = @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo";
        const string REG_PRIVACY = @"Software\Microsoft\Windows\CurrentVersion\Privacy";

        static readonly string[] CdmKeys = new string[]
        {
            "SubscribedContent-338389Enabled",
            "SubscribedContent-338393Enabled",
            "SubscribedContent-353694Enabled",
            "SubscribedContent-353696Enabled",
            "SystemPaneSuggestionsEnabled"
        };

        static readonly PowerSpec[] ManagedPowerSpecs = new PowerSpec[]
        {
            new PowerSpec(SUB_USB_STR, SET_USB_STR),
            new PowerSpec(SUB_PCIE_STR, SET_PCIE_STR),
            new PowerSpec(SUB_HDD_STR, SET_HDD_STR),
            new PowerSpec(SUB_CPU_STR, SET_BOOST_STR)
        };

        static readonly RegSpec[] ManagedRegSpecs = new RegSpec[]
        {
            new RegSpec(RegistryHive.LocalMachine, REG_BOOST,   "Attributes"),
            new RegSpec(RegistryHive.LocalMachine, REG_FBOOT,   "HiberbootEnabled"),
            new RegSpec(RegistryHive.CurrentUser,  REG_GAMEBAR, "AutoGameModeEnabled"),
            new RegSpec(RegistryHive.CurrentUser,  REG_GDVR1,   "GameDVR_Enabled"),
            new RegSpec(RegistryHive.CurrentUser,  REG_GDVR2,   "AppCaptureEnabled"),
            new RegSpec(RegistryHive.CurrentUser,  REG_PERS,    "EnableTransparency"),
            new RegSpec(RegistryHive.CurrentUser,  REG_ADINFO,  "Enabled"),
            new RegSpec(RegistryHive.CurrentUser,  REG_PRIVACY, "TailoredExperiencesWithDiagnosticDataEnabled"),
            new RegSpec(RegistryHive.CurrentUser,  REG_CDM,     "SubscribedContent-338389Enabled"),
            new RegSpec(RegistryHive.CurrentUser,  REG_CDM,     "SubscribedContent-338393Enabled"),
            new RegSpec(RegistryHive.CurrentUser,  REG_CDM,     "SubscribedContent-353694Enabled"),
            new RegSpec(RegistryHive.CurrentUser,  REG_CDM,     "SubscribedContent-353696Enabled"),
            new RegSpec(RegistryHive.CurrentUser,  REG_CDM,     "SystemPaneSuggestionsEnabled")
        };

        static void Main(string[] args)
        {
            UiCore.EnableTrueColor();
            Console.Title = "Optimizer by DERRTY " + APP_VERSION;

            Console.CancelKeyPress += delegate(object sender, ConsoleCancelEventArgs e)
            {
                if (BenchRunning)
                {
                    BenchCancelled = true;
                    e.Cancel = true;
                }
                else
                {
                    UiCore.ResetForExit();
                }
            };

            TrySetupWindowSize();

            if (!IsAdmin())
            {
                try
                {
                    string exePath;
                    using (Process cur = Process.GetCurrentProcess())
                    {
                        exePath = cur.MainModule.FileName;
                    }
                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = exePath;
                    psi.UseShellExecute = true;
                    psi.Verb = "runas";
                    using (Process p = Process.Start(psi)) { }
                }
                catch
                {
                    UiCore.WriteLine("  Для работы оптимизатора нужны права Администратора.", UiCore.SEM_ERR, true);
                    ReadKeyFiltered();
                    UiCore.ShutdownConsole();
                }
                return;
            }

            try
            {
                LoadQuickHwInfo();
                DetectedLaptop = DetectLaptop();
                HasModernStandby = DetectModernStandby();

                while (true)
                {
                    int startChoice = SelectDeviceProfile();
                    if (startChoice == 0)
                    {
                        return;
                    }
                    if (startChoice == 3)
                    {
                        Accent = UiCore.ThemeBenchmark.FallbackAccent;
                        UiCore.SetTheme(UiCore.ThemeBenchmark);
                        Console.Title = "Optimizer by DERRTY " + APP_VERSION + "  //  BENCHMARKS";
                        MenuBenchmarks();
                        continue;
                    }

                    bool inMainMenu = true;
                    while (inMainMenu)
                    {
                        DrawMainMenu();
                        UiCore.WritePrompt("Выберите пункт [0-10]");
                        string rawChoice = Console.ReadLine();
                        if (rawChoice == null) return;
                        string choice = rawChoice.Trim();

                        switch (choice)
                        {
                            case "1":  MenuOptimizationModes(); break;
                            case "2":  MenuDisksAndSmart(); break;
                            case "3":  MenuSystemInfo(); break;
                            case "4":  MenuDismSfc(); break;
                            case "5":  MenuTempCleaner(); break;
                            case "6":  MenuNetworkCheck(); break;
                            case "7":  MenuStartupAndProcesses(); break;
                            case "8":  MenuMsiMode(); break;
                            case "9":  MenuPowerAndTimer(); break;
                            case "10": MenuBackupAndRollback(); break;
                            case "0":  inMainMenu = false; break;
                            default:
                                UiCore.WriteLine("  Неверный пункт. Введи число от 0 до 10.", UiCore.SEM_ERR, false);
                                Thread.Sleep(750);
                                break;
                        }
                    }
                }
            }
            finally
            {
                UiCore.ShutdownConsole();
            }
        }

        // ==================== СТАРТОВЫЙ ЭКРАН ====================
        static bool IsYesInput(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return false;
            string s = raw.Trim().ToUpperInvariant();
            return s == "Y" || s == "YES" || s == "Д" || s == "ДА";
        }

        static bool IsLaptopProtected()
        {
            return IsLaptop || (DetectedLaptop && !ForceDesktopOverride);
        }

        static int SelectDeviceProfile()
        {
            bool detectedLaptop = DetectedLaptop;
            ForceDesktopOverride = false;
            Accent = UiCore.ThemeStartHub.FallbackAccent;
            UiCore.SetTheme(UiCore.ThemeStartHub);
            Console.Title = "Optimizer by DERRTY " + APP_VERSION;

            while (true)
            {
                UiTheme theme = UiCore.ThemeStartHub;
                StringBuilder sb = new StringBuilder(6144);
                // 27 строк рамки + 1 строка нижней тени + 1 пустая + 1 промпт = 30 строк
                UiCore.BeginFrame(sb, 27, true);

                UiCore.AppendHudTop(sb, theme, theme.HudTitle);
                UiCore.AppendLogoBlock(sb, theme, QuickHwLine);

                string leftTitle = "  " + UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) + "ВЫБЕРИТЕ РЕЖИМ РАБОТЫ" + UiCore.Normal();
                string detectText = detectedLaptop
                    ? "Обнаружено: Ноутбук (рекомендуем 2)"
                    : "Обнаружено: ПК (рекомендуем 1)";
                string rightDetect = UiCore.Fg(theme.Accent) + UiCore.CH_SQ + " " + UiCore.Fg(UiCore.TEXT_SECONDARY) + detectText + "  ";
                int gapLen = UiCore.PANEL_INNER - UiCore.VisibleLength(leftTitle) - UiCore.VisibleLength(rightDetect);
                if (gapLen < 1) gapLen = 1;
                UiCore.AppendPanelRow(sb, theme, leftTitle + new string(' ', gapLen) + rightDetect);
                UiCore.AppendPanelEmpty(sb, theme);

                UiCore.AppendHalfCardPair(
                    sb, theme,
                    "1", "DESKTOP", !detectedLaptop ? "РЕКОМ." : "", !detectedLaptop,
                    "Настольный ПК \u2022 Максимум FPS",
                    "Питание AC, Game Mode, Твики",
                    "2", "LAPTOP", detectedLaptop ? "РЕКОМ." : "", detectedLaptop,
                    "Ноутбук \u2022 Защита S0ix и АКБ",
                    "Turbo Boost, холодный режим");

                UiCore.AppendPanelEmpty(sb, theme);

                UiCore.AppendWideCardTop(sb, theme, "3", "BENCHMARK HUB");
                UiCore.AppendWideCardRow(sb, theme, "");
                UiCore.AppendWideCardRow(sb, theme,
                    "  " + UiCore.Fg(UiCore.TEXT_PRIMARY) + "Тесты железа и сети: Интернет, CPU, ОЗУ, SSD и живые датчики GPU");
                UiCore.AppendWideCardRow(sb, theme,
                    "  " + UiCore.Fg(UiCore.TEXT_SECONDARY) + "Замеры до/после оптимизации \u2022 Телеметрия и стабильность системы");
                UiCore.AppendWideCardRow(sb, theme, "");
                UiCore.AppendWideCardBottom(sb, theme);

                UiCore.AppendPanelEmpty(sb, theme);

                string s0Tag = HasModernStandby ? "S0ix: ЗАЩИТА" : "S0ix: НЕТ";
                UiCore.AppendHudBottom(sb, theme, "0", "Выход", s0Tag);

                UiCore.FlushFrame(sb);
                UiCore.WritePrompt("Выберите режим [0-3]");

                string rawInput = Console.ReadLine();
                if (rawInput == null) return 0;
                string input = rawInput.Trim();

                if (input == "1")
                {
                    if (detectedLaptop)
                    {
                        UiCore.WriteEmptyLine();
                        UiCore.WriteLine("  [!] Система определена как НОУТБУК.", UiCore.SEM_WARN, true);
                        UiCore.WriteLine("      Режим DESKTOP снимает защиту сна USB, PCIe ASPM и Fast Startup.", UiCore.SEM_WARN, false);
                        UiCore.WriteInlinePrompt("Всё равно открыть режим DESKTOP? [Y/N]: ");
                        if (!IsYesInput(Console.ReadLine()))
                        {
                            continue;
                        }
                        ForceDesktopOverride = true;
                    }
                    else
                    {
                        ForceDesktopOverride = false;
                    }
                    IsLaptop = false;
                    Accent = UiCore.ThemeDesktop.FallbackAccent;
                    UiCore.SetTheme(UiCore.ThemeDesktop);
                    Console.Title = "Optimizer by DERRTY " + APP_VERSION + "  //  DESKTOP";
                    return 1;
                }
                if (input == "2")
                {
                    if (!detectedLaptop)
                    {
                        UiCore.WriteEmptyLine();
                        UiCore.WriteLine("  [!] Система определена как настольный ПК.", UiCore.SEM_WARN, true);
                        UiCore.WriteInlinePrompt("Всё равно открыть режим LAPTOP? [Y/N]: ");
                        if (!IsYesInput(Console.ReadLine()))
                        {
                            continue;
                        }
                    }
                    ForceDesktopOverride = false;
                    IsLaptop = true;
                    Accent = UiCore.ThemeLaptop.FallbackAccent;
                    UiCore.SetTheme(UiCore.ThemeLaptop);
                    Console.Title = "Optimizer by DERRTY " + APP_VERSION + "  //  LAPTOP";
                    return 2;
                }
                if (input == "3")
                {
                    return 3;
                }
                if (input == "0")
                {
                    return 0;
                }

                UiCore.WriteLine("  Введи 1, 2, 3 или 0.", UiCore.SEM_ERR, false);
                Thread.Sleep(700);
            }
        }

        // ==================== [3 НА СТАРТЕ] ЦЕНТР ТЕСТОВ И БЕНЧМАРКОВ ====================
        static void MenuBenchmarks()
        {
            while (true)
            {
                UiTheme theme = UiCore.ThemeBenchmark;
                UiCore.SetTheme(theme);
                Accent = theme.FallbackAccent;

                StringBuilder sb = new StringBuilder(5120);
                // 21 строка рамки + 1 строка нижней тени + 1 пустая + 1 промпт = 24 строки
                UiCore.BeginFrame(sb, 21, true);

                UiCore.AppendHudTop(sb, theme, theme.HudTitle);
                UiCore.AppendLogoBlock(sb, theme, QuickHwLine);

                UiCore.AppendWideCardTop(sb, theme, "", "ТЕСТЫ ПРОИЗВОДИТЕЛЬНОСТИ И ДАТЧИКИ");
                UiCore.AppendWideCardRow(sb, theme, "");
                AppendBenchRow(sb, theme, "[1] ", "Скорость интернета",       "Загрузка (Мбит/с) + пинг и джиттер");
                AppendBenchRow(sb, theme, "[2] ", "Процессор (CPU)",          "1 ядро + все потоки, масштаб");
                AppendBenchRow(sb, theme, "[3] ", "Оперативная память (RAM)", "Чтение / Запись / Копия + задержка");
                AppendBenchRow(sb, theme, "[4] ", "Диск / SSD",               "Скорость записи и чтения (256 МБ)");
                AppendBenchRow(sb, theme, "[5] ", "Видеокарта (GPU)",         "Живой монитор датчиков и частот");
                UiCore.AppendWideCardRow(sb, theme, "");
                UiCore.AppendWideCardBottom(sb, theme);

                UiCore.AppendPanelEmpty(sb, theme);
                UiCore.AppendHudBottom(sb, theme, "0", "Назад к стартовому экрану", "5 ТЕСТОВ");

                UiCore.FlushFrame(sb);
                UiCore.WritePrompt("Выберите тест [0-5]");

                string rawCh = Console.ReadLine();
                if (rawCh == null) return;
                string ch = rawCh.Trim();

                switch (ch)
                {
                    case "1": BenchInternet(); break;
                    case "2": BenchCpu(); break;
                    case "3": BenchRam(); break;
                    case "4": BenchDisk(); break;
                    case "5": BenchGpuMonitor(); break;
                    case "0": return;
                    default:
                        UiCore.WriteLine("  Введи число от 0 до 5.", UiCore.SEM_ERR, false);
                        Thread.Sleep(700);
                        break;
                }
            }
        }

        static void AppendBenchRow(StringBuilder sb, UiTheme theme, string key, string title, string desc)
        {
            string line =
                "  " +
                UiCore.Bold() + UiCore.Fg(theme.Accent) + PadFixed(key, 4) + UiCore.Normal() +
                " " + UiCore.Fg(UiCore.TEXT_PRIMARY) + PadFixed(title, 27) +
                "  " + UiCore.Fg(UiCore.BORDER_MUTED) + UiCore.CH_DASH + "  " +
                UiCore.Fg(UiCore.TEXT_SECONDARY) + UiCore.TruncatePlain(desc, 36);
            UiCore.AppendWideCardRow(sb, theme, line);
        }

        // ==================== ГЛАВНОЕ МЕНЮ ====================
        static void DrawMainMenu()
        {
            UiTheme theme = IsLaptop ? UiCore.ThemeLaptop : UiCore.ThemeDesktop;
            UiCore.SetTheme(theme);
            Accent = theme.FallbackAccent;

            StringBuilder sb = new StringBuilder(6144);
            // 27 строк рамки + 1 строка нижней тени + 1 пустая + 1 промпт = 30 строк
            UiCore.BeginFrame(sb, 27, true);

            UiCore.AppendHudTop(sb, theme, theme.HudTitle);
            UiCore.AppendLogoBlock(sb, theme, QuickHwLine);

            UiCore.AppendWideCardTop(sb, theme, "", "СИСТЕМА И ДИСКИ");
            AppendMainMenuRow(sb, theme, "[1] ", "Оптимизация ОС (2 режима)",   "Baseline и Pro Gaming");
            AppendMainMenuRow(sb, theme, "[2] ", "Диски, место и SMART SSD",    "TRIM, износ, температура");
            AppendMainMenuRow(sb, theme, "[3] ", "Система и отчёт (.txt)",      "Железо, драйверы, экспорт");
            AppendMainMenuRow(sb, theme, "[4] ", "Проверка файлов (DISM/SFC)",  "Целостность компонентов ОС");
            AppendMainMenuRow(sb, theme, "[5] ", "Очистка временных файлов",    "Безопасный фильтр >24 ч.");
            UiCore.AppendWideCardBottom(sb, theme);

            UiCore.AppendPanelEmpty(sb, theme);

            UiCore.AppendWideCardTop(sb, theme, "", "СЕТЬ, ПИТАНИЕ И ТЮНИНГ");
            AppendMainMenuRow(sb, theme, "[6] ", "Сеть, пинг и сброс DNS",      "Тест 1.1.1.1 и flushdns");
            AppendMainMenuRow(sb, theme, "[7] ", "Автозагрузка и процессы",     "Менеджер StartupApproved");
            AppendMainMenuRow(sb, theme, "[8] ", "Режим прерываний (MSI Mode)", "PCI: GPU, Сеть, USB, NVMe");
            AppendMainMenuRow(sb, theme, "[9] ", "Питание, буст ЦП и таймер",   "Turbo Boost и тест 1 мс");
            AppendMainMenuRow(sb, theme, "[10]", "Бэкап и откат настроек",      "SHA-256 откат и точка ОС");
            UiCore.AppendWideCardBottom(sb, theme);

            UiCore.AppendPanelEmpty(sb, theme);

            string s0Tag = HasModernStandby ? "S0ix: ЗАЩИТА" : "S0ix: НЕТ";
            UiCore.AppendHudBottom(sb, theme, "0", "Назад к выбору устройства", s0Tag);

            UiCore.FlushFrame(sb);
        }

        static void AppendMainMenuRow(StringBuilder sb, UiTheme theme, string key, string title, string hint)
        {
            string line =
                "  " +
                UiCore.Bold() + UiCore.Fg(theme.Accent) + PadFixed(key, 4) + UiCore.Normal() +
                " " + UiCore.Fg(UiCore.TEXT_PRIMARY) + PadFixed(title, 29) +
                "  " + UiCore.Fg(UiCore.BORDER_MUTED) + UiCore.CH_DASH + "  " +
                UiCore.Fg(UiCore.TEXT_SECONDARY) + UiCore.TruncatePlain(hint, 34);
            UiCore.AppendWideCardRow(sb, theme, line);
        }

        // ==================== СИСТЕМНЫЕ УТИЛИТЫ ====================
        static bool IsAdmin()
        {
            using (WindowsIdentity id = WindowsIdentity.GetCurrent())
            {
                WindowsPrincipal pr = new WindowsPrincipal(id);
                return pr.IsInRole(WindowsBuiltInRole.Administrator);
            }
        }

        static bool IsIgnoredSystemKey(ConsoleKey key)
        {
            switch (key)
            {
                case (ConsoleKey)0:
                case ConsoleKey.LeftWindows:
                case ConsoleKey.RightWindows:
                case ConsoleKey.Applications:
                case ConsoleKey.PrintScreen:
                case ConsoleKey.Print:
                case ConsoleKey.Sleep:
                case ConsoleKey.Pause:
                case ConsoleKey.Packet:
                case ConsoleKey.NoName:
                case ConsoleKey.VolumeMute:
                case ConsoleKey.VolumeDown:
                case ConsoleKey.VolumeUp:
                case ConsoleKey.MediaNext:
                case ConsoleKey.MediaPrevious:
                case ConsoleKey.MediaStop:
                case ConsoleKey.MediaPlay:
                case ConsoleKey.BrowserBack:
                case ConsoleKey.BrowserForward:
                case ConsoleKey.BrowserRefresh:
                case ConsoleKey.BrowserStop:
                case ConsoleKey.BrowserSearch:
                case ConsoleKey.BrowserFavorites:
                case ConsoleKey.BrowserHome:
                case ConsoleKey.LaunchMail:
                case ConsoleKey.LaunchMediaSelect:
                case ConsoleKey.LaunchApp1:
                case ConsoleKey.LaunchApp2:
                    return true;
                default:
                    return false;
            }
        }

        static ConsoleKeyInfo ReadKeyFiltered()
        {
            while (true)
            {
                ConsoleKeyInfo ki = Console.ReadKey(true);
                if (!IsIgnoredSystemKey(ki.Key))
                    return ki;
            }
        }

        static string ReadLineOrEsc(out bool escaped)
        {
            escaped = false;
            if (Console.IsInputRedirected)
            {
                return Console.ReadLine();
            }

            StringBuilder buf = new StringBuilder();
            while (true)
            {
                ConsoleKeyInfo ki = ReadKeyFiltered();
                if (ki.Key == ConsoleKey.Escape)
                {
                    escaped = true;
                    UiCore.WriteEmptyLine();
                    return null;
                }
                if (ki.Key == ConsoleKey.Enter)
                {
                    UiCore.WriteEmptyLine();
                    return buf.ToString();
                }
                if (ki.Key == ConsoleKey.Backspace)
                {
                    if (buf.Length > 0)
                    {
                        buf.Length = buf.Length - 1;
                        Console.Write("\b \b");
                    }
                    continue;
                }
                if (ki.KeyChar >= 32 && buf.Length < 96)
                {
                    buf.Append(ki.KeyChar);
                    Console.Write(ki.KeyChar);
                }
            }
        }

        static void Pause()
        {
            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  Нажми любую клавишу для возврата...", UiCore.TEXT_SECONDARY, false);
            if (!Console.IsInputRedirected)
            {
                ReadKeyFiltered();
            }
        }

        static Encoding GetSystemOemEncoding()
        {
            try
            {
                int cp = (int)GetOEMCP();
                if (cp > 0) return Encoding.GetEncoding(cp);
            }
            catch { }
            return Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage);
        }

        static string RunCmd(string exePath, string args)
        {
            int code;
            return RunCmdEx(exePath, args, 30000, out code);
        }

        static string RunCmdEx(string exePath, string args, int timeoutMs, out int exitCode)
        {
            string err;
            return RunCmdFull(exePath, args, timeoutMs, out exitCode, out err);
        }

        static string RunCmdFull(string exePath, string args, int timeoutMs, out int exitCode, out string stdErr)
        {
            exitCode = -1;
            stdErr = "";
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exePath, args);
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                Encoding oemEnc = GetSystemOemEncoding();
                psi.StandardOutputEncoding = oemEnc;
                psi.StandardErrorEncoding = oemEnc;

                if (exePath.Equals(ExePowerShell, StringComparison.OrdinalIgnoreCase))
                {
                    psi.EnvironmentVariables["PSModulePath"] = SystemPsModulesDir;
                }

                StringBuilder outBuf = new StringBuilder();
                StringBuilder errBuf = new StringBuilder();
                using (Process p = Process.Start(psi))
                {
                    if (p == null) return "";
                    p.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    {
                        if (e.Data != null) outBuf.AppendLine(e.Data);
                    };
                    p.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    {
                        if (e.Data != null) errBuf.AppendLine(e.Data);
                    };
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();

                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { p.Kill(); } catch { }
                        try { p.WaitForExit(2000); } catch { }
                        try { p.CancelOutputRead(); } catch { }
                        try { p.CancelErrorRead(); } catch { }
                        stdErr = errBuf.ToString();
                        return outBuf.ToString();
                    }

                    p.WaitForExit();
                    exitCode = p.ExitCode;
                    stdErr = errBuf.ToString();
                    return outBuf.ToString();
                }
            }
            catch { return ""; }
        }

        static string TrimLinesRight(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string[] lines = text.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.None);
            StringBuilder sb = new StringBuilder(text.Length);
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0) sb.AppendLine();
                sb.Append(lines[i].TrimEnd());
            }
            return sb.ToString().Trim();
        }

        static void RunLive(string exePath, string args)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exePath, args);
                psi.UseShellExecute = false;
                if (exePath.Equals(ExePowerShell, StringComparison.OrdinalIgnoreCase))
                {
                    psi.EnvironmentVariables["PSModulePath"] = SystemPsModulesDir;
                }
                using (Process p = Process.Start(psi))
                {
                    if (p != null) p.WaitForExit();
                }
                UiCore.RestoreCanvasState();
            }
            catch (Exception ex)
            {
                UiCore.RestoreCanvasState();
                UiCore.WriteLine("  Ошибка запуска " + Path.GetFileName(exePath) + ": " + ex.Message, UiCore.SEM_ERR, true);
            }
        }

        // ==================== РЕЕСТР (64-BIT, БЕЗ УТЕЧЕК) ====================
        static RegistryKey OpenBase(RegistryHive hive)
        {
            return RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
        }

        static bool RegKeyExists(RegistryHive hive, string sub)
        {
            try
            {
                using (RegistryKey root = OpenBase(hive))
                using (RegistryKey k = root.OpenSubKey(sub))
                {
                    return (k != null);
                }
            }
            catch { return false; }
        }

        static RegReadStatus TryReadRegTyped(RegistryHive hive, string sub, string name, out string kindStr, out string valStr)
        {
            kindStr = "SKIP";
            valStr = "";
            try
            {
                using (RegistryKey root = OpenBase(hive))
                using (RegistryKey k = root.OpenSubKey(sub))
                {
                    if (k == null) return RegReadStatus.NotFound;
                    object v = k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if (v == null) return RegReadStatus.NotFound;

                    RegistryValueKind kind = k.GetValueKind(name);
                    if (kind == RegistryValueKind.DWord)
                    {
                        kindStr = "DWord";
                        valStr = Convert.ToInt32(v).ToString(CultureInfo.InvariantCulture);
                        return RegReadStatus.Found;
                    }
                    if (kind == RegistryValueKind.QWord)
                    {
                        kindStr = "QWord";
                        valStr = Convert.ToInt64(v).ToString(CultureInfo.InvariantCulture);
                        return RegReadStatus.Found;
                    }
                    if (kind == RegistryValueKind.String || kind == RegistryValueKind.ExpandString)
                    {
                        kindStr = (kind == RegistryValueKind.ExpandString) ? "ExpandStringB64" : "StringB64";
                        valStr = Convert.ToBase64String(Encoding.UTF8.GetBytes(v.ToString() ?? ""));
                        return RegReadStatus.Found;
                    }
                    return RegReadStatus.Unsupported;
                }
            }
            catch { return RegReadStatus.Error; }
        }

        static int GetRegInt(RegistryHive hive, string sub, string name, int defVal)
        {
            try
            {
                using (RegistryKey root = OpenBase(hive))
                using (RegistryKey k = root.OpenSubKey(sub))
                {
                    if (k == null) return defVal;
                    object v = k.GetValue(name);
                    if (v == null) return defVal;
                    return Convert.ToInt32(v);
                }
            }
            catch { return defVal; }
        }

        static void SetRegInt(RegistryHive hive, string sub, string name, int val)
        {
            using (RegistryKey root = OpenBase(hive))
            using (RegistryKey k = root.CreateSubKey(sub))
            {
                if (k != null) k.SetValue(name, val, RegistryValueKind.DWord);
            }
        }

        static void SetRegQWord(RegistryHive hive, string sub, string name, long val)
        {
            using (RegistryKey root = OpenBase(hive))
            using (RegistryKey k = root.CreateSubKey(sub))
            {
                if (k != null) k.SetValue(name, val, RegistryValueKind.QWord);
            }
        }

        static string GetRegStr(RegistryHive hive, string sub, string name, string defVal)
        {
            try
            {
                using (RegistryKey root = OpenBase(hive))
                using (RegistryKey k = root.OpenSubKey(sub))
                {
                    if (k == null) return defVal;
                    object v = k.GetValue(name);
                    return v != null ? v.ToString() : defVal;
                }
            }
            catch { return defVal; }
        }

        static string GetRegRaw(RegistryHive hive, string sub, string name)
        {
            try
            {
                using (RegistryKey root = OpenBase(hive))
                using (RegistryKey k = root.OpenSubKey(sub))
                {
                    if (k == null) return "NotSet";
                    object v = k.GetValue(name);
                    return v != null ? v.ToString() : "NotSet";
                }
            }
            catch { return "NotSet"; }
        }

        static void SetRegStrKind(RegistryHive hive, string sub, string name, string val, RegistryValueKind kind)
        {
            using (RegistryKey root = OpenBase(hive))
            using (RegistryKey k = root.CreateSubKey(sub))
            {
                if (k != null) k.SetValue(name, val, kind);
            }
        }

        static void DeleteRegValue(RegistryHive hive, string sub, string name)
        {
            using (RegistryKey root = OpenBase(hive))
            using (RegistryKey k = root.OpenSubKey(sub, true))
            {
                if (k != null) k.DeleteValue(name, false);
            }
        }
    }
}
