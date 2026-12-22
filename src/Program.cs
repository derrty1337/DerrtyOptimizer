using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Microsoft.Win32;

[assembly: TargetFramework(".NETFramework,Version=v4.8")]
[assembly: AssemblyTitle("Optimizer by DERRTY")]
[assembly: AssemblyDescription("Windows 10/11 System & Gaming Optimizer")]
[assembly: AssemblyConfiguration("")]
[assembly: AssemblyCompany("DERRTY")]
[assembly: AssemblyProduct("Optimizer by DERRTY")]
[assembly: AssemblyCopyright("Copyright (c) DERRTY")]
[assembly: AssemblyTrademark("")]
[assembly: AssemblyCulture("")]
[assembly: ComVisible(false)]
[assembly: AssemblyVersion("3.0.0.0")]
[assembly: AssemblyFileVersion("3.0.0.0")]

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

    enum HudMenuKind
    {
        StartHub,
        MainList,
        BenchList
    }

    class MenuEntry
    {
        public int Id;
        public string KeyLabel;
        public string Title;
        public string Desc;
        public int RowOffset;

        public MenuEntry(int id, string keyLabel, string title, string desc, int rowOffset)
        {
            Id = id;
            KeyLabel = keyLabel;
            Title = title;
            Desc = desc;
            RowOffset = rowOffset;
        }
    }

    partial class Program
    {
        public const string APP_VERSION = "3.0";

        const char CH_BLOCK = '\u2588';
        const char CH_TRACK = '\u2500';

        static readonly string SystemDir = Environment.SystemDirectory;
        static readonly string SystemDriveRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\";
        static readonly string WindowsTempDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp");
        static readonly string SystemPsModulesDir = Path.Combine(SystemDir, @"WindowsPowerShell\v1.0\Modules");
        internal static readonly string BackupDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "DerrtyOptimizer");
        static readonly string BackupPath = Path.Combine(BackupDir, "derrty_backup.txt");
        static readonly string GamesListPath = Path.Combine(BackupDir, "games.txt");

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
        static volatile bool CriticalWorkRunning = false;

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
        const string REG_NET_CLASS = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}";
        const string REG_TCPIP_INTERFACES = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces";
        const string REG_APPCOMPAT_LAYERS = @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";

        static readonly string[] ManagedNicPowerParams = new string[]
        {
            "*EEE",
            "EEELinkAdvertisement",
            "AdvancedEEE",
            "EnableGreenEthernet",
            "GigaLite",
            "PowerSavingMode"
        };

        const string NIC_PARAM_INT_MOD = "*InterruptModeration";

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
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                try
                {
                    Exception uex = (e != null) ? (e.ExceptionObject as Exception) : null;
                    if (uex != null)
                    {
                        SessionLog.Error("CRASH", "Неперехваченное исключение (AppDomain)", uex);
                    }
                    else if (e != null && e.ExceptionObject != null)
                    {
                        SessionLog.Error("CRASH", "Неперехваченное исключение (AppDomain): " + e.ExceptionObject.ToString());
                    }
                    else
                    {
                        SessionLog.Error("CRASH", "Неперехваченное исключение (AppDomain)");
                    }
                    if (e == null || e.IsTerminating)
                    {
                        SessionLog.Close();
                    }
                }
                catch { }

                UiCore.ResetForExit();
                try
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.Error.WriteLine();
                    Console.Error.WriteLine("  [КРИТИЧЕСКАЯ ОШИБКА] Неперехваченное исключение:");
                    Console.ResetColor();
                    if (e != null && e.ExceptionObject != null)
                    {
                        Console.Error.WriteLine("  " + e.ExceptionObject.ToString());
                    }
                }
                catch { }
            };

            UiCore.EnableTrueColor();
            try { Console.Title = "Optimizer by DERRTY " + APP_VERSION; } catch { }

            Console.CancelKeyPress += delegate(object sender, ConsoleCancelEventArgs e)
            {
                if (BenchRunning)
                {
                    BenchCancelled = true;
                    e.Cancel = true;
                }
                else if (CriticalWorkRunning)
                {
                    e.Cancel = true;
                }
                else
                {
                    try
                    {
                        SessionLog.Warn("APP", "Сессия прервана пользователем (Ctrl+C)");
                        SessionLog.Close();
                    }
                    catch { }
                    UiCore.ResetForExit();
                }
            };

            if (Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess)
            {
                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  [!] Запущена 32-битная сборка на 64-битной Windows (WOW64).", UiCore.SEM_ERR, true);
                UiCore.WriteLine("      Собери Optimizer.exe с флагом /platform:x64 (через build.bat).", UiCore.TEXT_SECONDARY, false);
                if (!Console.IsInputRedirected)
                {
                    ReadKeyFiltered();
                }
                UiCore.ResetForExit();
                return;
            }

            if (!IsAdmin())
            {
                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  Для работы оптимизатора нужны права Администратора.", UiCore.SEM_ERR, true);
                UiCore.WriteLine("  Запусти Optimizer.exe от имени Администратора.", UiCore.TEXT_SECONDARY, false);
                if (!Console.IsInputRedirected)
                {
                    ReadKeyFiltered();
                }
                UiCore.ResetForExit();
                return;
            }

            bool mutexOwned = false;
            Mutex instanceMutex = null;
            try
            {
                bool createdNew;
                MutexSecurity msec = new MutexSecurity();
                SecurityIdentifier admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
                SecurityIdentifier system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
                msec.AddAccessRule(new MutexAccessRule(admins, MutexRights.FullControl, AccessControlType.Allow));
                msec.AddAccessRule(new MutexAccessRule(system, MutexRights.FullControl, AccessControlType.Allow));

                instanceMutex = new Mutex(true, @"Global\DerrtyOptimizer_SingleInstance_v3", out createdNew, msec);
                if (createdNew)
                {
                    mutexOwned = true;
                }
                else
                {
                    try
                    {
                        mutexOwned = instanceMutex.WaitOne(0, false);
                    }
                    catch (AbandonedMutexException)
                    {
                        mutexOwned = true;
                    }
                }
            }
            catch (UnauthorizedAccessException)
            {
                mutexOwned = false;
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                mutexOwned = false;
            }
            catch
            {
                mutexOwned = true;
            }

            if (!mutexOwned)
            {
                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  [!] Другая копия Optimizer by DERRTY уже запущена.", UiCore.SEM_WARN, true);
                UiCore.WriteLine("      Закрой активное окно оптимизатора перед повторным запуском.", UiCore.TEXT_SECONDARY, false);
                if (!Console.IsInputRedirected)
                {
                    ReadKeyFiltered();
                }
                UiCore.ResetForExit();
                if (instanceMutex != null)
                {
                    try { instanceMutex.Close(); } catch { }
                }
                return;
            }

            TrySetupWindowSize();

            bool cleanExit = false;
            try
            {
                LoadQuickHwInfo();
                DetectedLaptop = DetectLaptop();
                HasModernStandby = DetectModernStandby();

                SessionLog.Initialize();
                SessionLog.Info("APP", string.Format(
                    "Старт Optimizer by DERRTY {0} | OS={1} | Устройство={2} | S0ix={3} | TrueColor={4}",
                    APP_VERSION,
                    GetWindowsFullLabel(),
                    DetectedLaptop ? "Laptop" : "Desktop",
                    HasModernStandby ? "Да" : "Нет",
                    UiCore.TrueColorEnabled ? "Да" : "Нет"));

                while (true)
                {
                    int startChoice = SelectDeviceProfile();
                    if (startChoice == 0)
                    {
                        cleanExit = true;
                        SessionLog.Info("APP", "Выход из программы (стартовый экран)");
                        return;
                    }
                    if (startChoice == 3)
                    {
                        SessionLog.Info("APP", "Выбран режим: BENCHMARK HUB");
                        Accent = UiCore.ThemeBenchmark.FallbackAccent;
                        UiCore.SetTheme(UiCore.ThemeBenchmark);
                        Console.Title = "Optimizer by DERRTY " + APP_VERSION + "  //  BENCHMARKS";
                        MenuBenchmarks();
                        SessionLog.Info("APP", "Выход из режима: BENCHMARK HUB");
                        continue;
                    }

                    string activeMode = IsLaptop ? "LAPTOP" : (ForceDesktopOverride ? "DESKTOP (override)" : "DESKTOP");
                    SessionLog.Info("APP", "Выбран режим: " + activeMode);

                    int lastMainFocus = 1;
                    bool inMainMenu = true;
                    while (inMainMenu)
                    {
                        int choice = ReadMainMenuChoice(ref lastMainFocus);

                        switch (choice)
                        {
                            case 1:  MenuOptimizationModes(); break;
                            case 2:  MenuDisksAndSmart(); break;
                            case 3:  MenuSystemInfo(); break;
                            case 4:  MenuDismSfc(); break;
                            case 5:  MenuTempCleaner(); break;
                            case 6:  MenuNetworkCheck(); break;
                            case 7:  MenuStartupAndProcesses(); break;
                            case 8:  MenuMsiMode(); break;
                            case 9:  MenuPowerAndTimer(); break;
                            case 10: MenuBackupAndRollback(); break;
                            case 0:
                                SessionLog.Info("APP", "Возврат на стартовый экран из режима: " + activeMode);
                                inMainMenu = false;
                                break;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                SessionLog.Error("CRASH", "Необработанное исключение в Main", ex);
                UiCore.ResetForExit();
                try
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine();
                    Console.WriteLine("  [КРИТИЧЕСКАЯ ОШИБКА] Программа аварийно остановлена:");
                    Console.ResetColor();
                    Console.WriteLine("  " + ex.GetType().FullName + ": " + ex.Message);
                    if (!string.IsNullOrEmpty(ex.StackTrace))
                    {
                        Console.WriteLine(ex.StackTrace);
                    }
                    Console.WriteLine();
                    Console.WriteLine("  Нажми любую клавишу для закрытия окна...");
                    if (!Console.IsInputRedirected)
                    {
                        Console.ReadKey(true);
                    }
                }
                catch { }
            }
            finally
            {
                if (!cleanExit)
                {
                    SessionLog.Warn("APP", "Завершение сессии (нештатный выход)");
                }
                SessionLog.Close();

                if (cleanExit)
                {
                    UiCore.ShutdownConsole();
                }
                else
                {
                    UiCore.ResetForExit();
                }

                if (instanceMutex != null)
                {
                    try
                    {
                        if (mutexOwned) instanceMutex.ReleaseMutex();
                    }
                    catch { }
                    try { instanceMutex.Close(); } catch { }
                }
            }
        }

        // ==================== СТАРТОВЫЙ ЭКРАН ====================
        static bool IsLaptopProtected()
        {
            return IsLaptop || (DetectedLaptop && !ForceDesktopOverride);
        }

        static readonly MenuEntry[] MainMenuEntries = new MenuEntry[]
        {
            new MenuEntry(1,  "[1] ", "Оптимизация ОС (2 режима)",   "Baseline и Pro Gaming",      11),
            new MenuEntry(2,  "[2] ", "Диски, место и SMART SSD",    "TRIM, износ, температура",   12),
            new MenuEntry(3,  "[3] ", "Система и отчёт (.txt)",      "Железо, драйверы, экспорт",  13),
            new MenuEntry(4,  "[4] ", "Проверка файлов (DISM/SFC)",  "Целостность компонентов ОС", 14),
            new MenuEntry(5,  "[5] ", "Очистка временных файлов",    "Безопасный фильтр >24 ч.",   15),
            new MenuEntry(6,  "[6] ", "Сеть, пинг и тюнинг NIC/TCP", "Пинг, DNS, тюнинг NIC и TCP", 19),
            new MenuEntry(7,  "[7] ", "Автозагрузка и Game Watchdog", "StartupApproved, High/C0, FSO", 20),
            new MenuEntry(8,  "[8] ", "Режим прерываний (MSI Mode)", "PCI: MSI, приоритет, ядра ЦП", 21),
            new MenuEntry(9,  "[9] ", "Питание, буст ЦП и таймер",   "Буст, джиттер, Standby List", 22),
            new MenuEntry(10, "[10]", "Бэкап и откат настроек",      "SHA-256 откат и точка ОС",   23)
        };

        static readonly MenuEntry[] BenchMenuEntries = new MenuEntry[]
        {
            new MenuEntry(1, "[1] ", "Скорость интернета",       "Загрузка (Мбит/с) + пинг и джиттер", 12),
            new MenuEntry(2, "[2] ", "Процессор (CPU)",          "1 ядро + все потоки, масштаб",       13),
            new MenuEntry(3, "[3] ", "Оперативная память (RAM)", "Чтение / Запись / Копия + задержка", 14),
            new MenuEntry(4, "[4] ", "Диск / SSD",               "Скорость записи и чтения (256 МБ)",  15),
            new MenuEntry(5, "[5] ", "Видеокарта (GPU)",         "Живой монитор датчиков и частот",    16)
        };

        static int SelectDeviceProfile()
        {
            bool detectedLaptop = DetectedLaptop;
            ForceDesktopOverride = false;
            Accent = UiCore.ThemeStartHub.FallbackAccent;
            UiCore.SetTheme(UiCore.ThemeStartHub);
            Console.Title = "Optimizer by DERRTY " + APP_VERSION;

            int focus = detectedLaptop ? 2 : 1;

            while (true)
            {
                int input = ReadMenuChoice(
                    HudMenuKind.StartHub,
                    UiCore.ThemeStartHub,
                    0, 3, 1, false,
                    focus, detectedLaptop);

                if (input == 1)
                {
                    if (detectedLaptop)
                    {
                        UiCore.WriteEmptyLine();
                        UiCore.WriteLine("  [!] Система определена как НОУТБУК.", UiCore.SEM_WARN, true);
                        UiCore.WriteLine("      Режим DESKTOP снимает защиту сна USB, PCIe ASPM и Fast Startup.", UiCore.SEM_WARN, false);
                        if (!UiCore.PromptConfirm("Всё равно открыть режим DESKTOP?", false, true))
                        {
                            focus = 2;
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
                if (input == 2)
                {
                    if (!detectedLaptop)
                    {
                        UiCore.WriteEmptyLine();
                        UiCore.WriteLine("  [!] Система определена как настольный ПК.", UiCore.SEM_WARN, true);
                        if (!UiCore.PromptConfirm("Всё равно открыть режим LAPTOP?", false, false))
                        {
                            focus = 1;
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
                if (input == 3)
                {
                    return 3;
                }
                if (input == 0)
                {
                    return 0;
                }
            }
        }

        // ==================== [3 НА СТАРТЕ] ЦЕНТР ТЕСТОВ И БЕНЧМАРКОВ ====================
        static void MenuBenchmarks()
        {
            int lastBenchFocus = 1;
            while (true)
            {
                int ch = ReadBenchmarkMenuChoice(ref lastBenchFocus);

                switch (ch)
                {
                    case 1: BenchInternet(); break;
                    case 2: BenchCpu(); break;
                    case 3: BenchRam(); break;
                    case 4: BenchDisk(); break;
                    case 5: BenchGpuMonitor(); break;
                    case 0: return;
                }
            }
        }

        static int ReadMainMenuChoice(ref int lastFocus)
        {
            UiTheme theme = IsLaptop ? UiCore.ThemeLaptop : UiCore.ThemeDesktop;
            int choice = ReadMenuChoice(
                HudMenuKind.MainList,
                theme,
                0, 10, 2, true,
                lastFocus, DetectedLaptop);
            if (choice >= 1 && choice <= 10)
            {
                lastFocus = choice;
            }
            return choice;
        }

        static int ReadBenchmarkMenuChoice(ref int lastFocus)
        {
            int choice = ReadMenuChoice(
                HudMenuKind.BenchList,
                UiCore.ThemeBenchmark,
                0, 5, 1, true,
                lastFocus, DetectedLaptop);
            if (choice >= 1 && choice <= 5)
            {
                lastFocus = choice;
            }
            return choice;
        }

        // ==================== ЖИВОЙ HUD-РЕНДЕР И НАВИГАЦИЯ СТРЕЛКАМИ/ЦИФРАМИ ====================
        static string[] BuildStartHubHalfRows(UiTheme theme, bool detectedLaptop, int focused)
        {
            return UiCore.BuildHalfCardPairRows(
                theme,
                "1", "DESKTOP", !detectedLaptop ? "РЕКОМ." : "", focused == 1,
                "Настольный ПК \u2022 Игровой профиль",
                "Питание AC, Game Mode, Твики",
                "2", "LAPTOP", detectedLaptop ? "РЕКОМ." : "", focused == 2,
                "Ноутбук \u2022 Защита S0ix и АКБ",
                "Turbo Boost, холодный режим");
        }

        static string[] BuildStartHubWideRows(UiTheme theme, bool active)
        {
            char triCh = UiCore.TrueColorEnabled ? UiCore.CH_TRI : '>';
            string lead = active
                ? (" " + UiCore.Fg(theme.AccentLight) + triCh + " ")
                : "   ";
            string line1 = lead + (active ? UiCore.Bold() : "") + UiCore.Fg(UiCore.TEXT_PRIMARY) +
                "Тесты железа и сети: Интернет, CPU, ОЗУ, SSD и живые датчики GPU" + UiCore.Normal();
            string line2 = lead + UiCore.Fg(active ? UiCore.TEXT_PRIMARY : UiCore.TEXT_SECONDARY) +
                "Замеры до/после оптимизации \u2022 Телеметрия и стабильность системы";

            return new string[]
            {
                UiCore.BuildWideCardTopInner(theme, "3", "BENCHMARK HUB", "", active),
                UiCore.BuildWideCardRowInner(theme, "", active, active),
                UiCore.BuildWideCardRowInner(theme, line1, active, active),
                UiCore.BuildWideCardRowInner(theme, line2, active, active),
                UiCore.BuildWideCardRowInner(theme, "", active, active),
                UiCore.BuildWideCardBottomInner(theme, active),
                UiCore.BuildWideCardShadowInner(theme)
            };
        }

        static string BuildListMenuRowText(UiTheme theme, MenuEntry entry, bool active, int titleWidth, int descMax)
        {
            char triCh = UiCore.TrueColorEnabled ? UiCore.CH_TRI : '>';
            string lead = active
                ? (" " + UiCore.Fg(theme.AccentLight) + triCh + " ")
                : "   ";
            Rgb keyCol = active ? theme.Highlight : theme.AccentLight;
            Rgb dashCol = active ? theme.AccentDeep : theme.BorderMuted;
            Rgb descCol = active ? UiCore.TEXT_PRIMARY : UiCore.TEXT_SECONDARY;

            return
                lead +
                UiCore.Bold() + UiCore.Fg(keyCol) + PadFixed(entry.KeyLabel, 4) + UiCore.Normal() +
                " " + (active ? UiCore.Bold() : "") + UiCore.Fg(UiCore.TEXT_PRIMARY) + PadFixed(entry.Title, titleWidth) + UiCore.Normal() +
                "  " + UiCore.Fg(dashCol) + UiCore.CH_DASH + "  " +
                UiCore.Fg(descCol) + UiCore.TruncatePlain(entry.Desc, descMax);
        }

        static HudLayout RenderMenuFullFrame(
            HudMenuKind kind,
            UiTheme theme,
            int focused,
            bool detectedLaptop,
            double phase,
            int ramPct,
            string timeStr,
            string rangeHint,
            string digitBuf,
            string errorHint)
        {
            StringBuilder sb = new StringBuilder(8192);
            int bodyRows = (kind == HudMenuKind.BenchList) ? 21 : 27;
            HudLayout layout = UiCore.BeginFrameHud(sb, bodyRows, true);

            UiCore.AppendHudTop(sb, theme, theme.HudTitle);
            UiCore.AppendLogoBlock(sb, theme, QuickHwLine, phase, ramPct, timeStr);

            if (kind == HudMenuKind.StartHub)
            {
                string leftTitle = "  " + UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) + "ВЫБЕРИ РЕЖИМ РАБОТЫ" + UiCore.Normal();
                string detectText = detectedLaptop
                    ? "Обнаружено: Ноутбук (рекомендуем 2)"
                    : "Обнаружено: ПК (рекомендуем 1)";
                string rightDetect = UiCore.Fg(theme.AccentLight) + UiCore.CH_SQ + " " + UiCore.Fg(UiCore.TEXT_SECONDARY) + detectText + "  ";
                int gapLen = UiCore.PANEL_INNER - UiCore.VisibleLength(leftTitle) - UiCore.VisibleLength(rightDetect);
                if (gapLen < 1) gapLen = 1;
                UiCore.AppendPanelRow(sb, theme, leftTitle + new string(' ', gapLen) + rightDetect);
                UiCore.AppendPanelEmpty(sb, theme);

                string[] halfRows = BuildStartHubHalfRows(theme, detectedLaptop, focused);
                for (int i = 0; i < halfRows.Length; i++)
                {
                    UiCore.AppendPanelRow(sb, theme, halfRows[i]);
                }

                string[] wideRows = BuildStartHubWideRows(theme, focused == 3);
                for (int i = 0; i < wideRows.Length; i++)
                {
                    UiCore.AppendPanelRow(sb, theme, wideRows[i]);
                }

                string s0Tag = HasModernStandby ? "S0ix: ДА" : "S0ix: НЕТ";
                UiCore.AppendHudBottom(sb, theme, "0", "Выход", s0Tag, focused == 0);
            }
            else if (kind == HudMenuKind.MainList)
            {
                UiCore.AppendWideCardTop(sb, theme, "", "СИСТЕМА И ДИСКИ", "01..05", false);
                for (int i = 0; i < 5; i++)
                {
                    MenuEntry e = MainMenuEntries[i];
                    bool act = (focused == e.Id);
                    UiCore.AppendWideCardRow(sb, theme, BuildListMenuRowText(theme, e, act, 29, 32), false, act);
                }
                UiCore.AppendWideCardBottom(sb, theme, false);
                UiCore.AppendWideCardShadow(sb, theme);

                UiCore.AppendWideCardTop(sb, theme, "", "СЕТЬ, ПИТАНИЕ И ТЮНИНГ", "06..10", false);
                for (int i = 5; i < 10; i++)
                {
                    MenuEntry e = MainMenuEntries[i];
                    bool act = (focused == e.Id);
                    UiCore.AppendWideCardRow(sb, theme, BuildListMenuRowText(theme, e, act, 29, 32), false, act);
                }
                UiCore.AppendWideCardBottom(sb, theme, false);
                UiCore.AppendWideCardShadow(sb, theme);

                string s0Tag = HasModernStandby ? "S0ix: ДА" : "S0ix: НЕТ";
                UiCore.AppendHudBottom(sb, theme, "0", "Назад к выбору устройства", s0Tag, focused == 0);
            }
            else
            {
                UiCore.AppendWideCardTop(sb, theme, "", "ТЕСТЫ ПРОИЗВОДИТЕЛЬНОСТИ И ДАТЧИКИ", "5 МОДУЛЕЙ", false);
                UiCore.AppendWideCardRow(sb, theme, "", false, false);
                for (int i = 0; i < BenchMenuEntries.Length; i++)
                {
                    MenuEntry e = BenchMenuEntries[i];
                    bool act = (focused == e.Id);
                    UiCore.AppendWideCardRow(sb, theme, BuildListMenuRowText(theme, e, act, 27, 35), false, act);
                }
                UiCore.AppendWideCardRow(sb, theme, "", false, false);
                UiCore.AppendWideCardBottom(sb, theme, false);
                UiCore.AppendWideCardShadow(sb, theme);

                UiCore.AppendHudBottom(sb, theme, "0", "Назад к стартовому экрану", "БЕЗ ПРАВОК ОС", focused == 0);
            }

            sb.Append(UiCore.CanvasEol());
            UiCore.AppendInteractivePrompt(sb, theme, rangeHint, digitBuf, errorHint);
            UiCore.FlushFrame(sb);
            return layout;
        }

        static void AppendMenuFocusPatch(
            StringBuilder sb,
            HudMenuKind kind,
            UiTheme theme,
            HudLayout layout,
            bool detectedLaptop,
            int oldFocus,
            int newFocus)
        {
            if (oldFocus == newFocus) return;

            if (kind == HudMenuKind.StartHub)
            {
                if (oldFocus == 1 || oldFocus == 2 || newFocus == 1 || newFocus == 2)
                {
                    string[] halfRows = BuildStartHubHalfRows(theme, detectedLaptop, newFocus);
                    int cardRowCount = halfRows.Length - 1;
                    for (int i = 0; i < cardRowCount; i++)
                    {
                        UiCore.MoveCursor(sb, layout.TopRow + 12 + i, layout.BoxLeftCol);
                        UiCore.AppendPanelRowCore(sb, theme, halfRows[i]);
                    }
                }
                if (oldFocus == 3 || newFocus == 3)
                {
                    string[] wideRows = BuildStartHubWideRows(theme, newFocus == 3);
                    int cardRowCount = wideRows.Length - 1;
                    for (int i = 0; i < cardRowCount; i++)
                    {
                        UiCore.MoveCursor(sb, layout.TopRow + 19 + i, layout.BoxLeftCol);
                        UiCore.AppendPanelRowCore(sb, theme, wideRows[i]);
                    }
                }
                if (oldFocus == 0 || newFocus == 0)
                {
                    string s0Tag = HasModernStandby ? "S0ix: ДА" : "S0ix: НЕТ";
                    UiCore.MoveCursor(sb, layout.BottomRow, layout.BoxLeftCol);
                    UiCore.AppendHudBottomCore(sb, theme, "0", "Выход", s0Tag, newFocus == 0);
                }
                return;
            }

            MenuEntry[] entries = (kind == HudMenuKind.MainList) ? MainMenuEntries : BenchMenuEntries;
            int titleW = (kind == HudMenuKind.MainList) ? 29 : 27;
            int descMax = (kind == HudMenuKind.MainList) ? 32 : 35;

            if (oldFocus >= 1 && oldFocus <= entries.Length)
            {
                MenuEntry eOld = entries[oldFocus - 1];
                string textOld = BuildListMenuRowText(theme, eOld, false, titleW, descMax);
                UiCore.MoveCursor(sb, layout.TopRow + eOld.RowOffset, layout.CardInnerCol);
                sb.Append(UiCore.NORM_SEQ);
                sb.Append(UiCore.Bg(theme.Card));
                sb.Append(UiCore.Fg(UiCore.TEXT_PRIMARY));
                sb.Append(UiCore.PadRightAnsi(textOld, UiCore.CARD_WIDE - 2));
                sb.Append(UiCore.Normal());
            }

            if (newFocus >= 1 && newFocus <= entries.Length)
            {
                MenuEntry eNew = entries[newFocus - 1];
                string textNew = BuildListMenuRowText(theme, eNew, true, titleW, descMax);
                UiCore.MoveCursor(sb, layout.TopRow + eNew.RowOffset, layout.CardInnerCol);
                sb.Append(UiCore.NORM_SEQ);
                sb.Append(UiCore.Bg(theme.CardActive));
                sb.Append(UiCore.Fg(UiCore.TEXT_PRIMARY));
                sb.Append(UiCore.PadRightAnsi(textNew, UiCore.CARD_WIDE - 2));
                sb.Append(UiCore.Normal());
            }

            if (oldFocus == 0 || newFocus == 0)
            {
                UiCore.MoveCursor(sb, layout.BottomRow, layout.BoxLeftCol);
                if (kind == HudMenuKind.MainList)
                {
                    string s0Tag = HasModernStandby ? "S0ix: ДА" : "S0ix: НЕТ";
                    UiCore.AppendHudBottomCore(sb, theme, "0", "Назад к выбору устройства", s0Tag, newFocus == 0);
                }
                else
                {
                    UiCore.AppendHudBottomCore(sb, theme, "0", "Назад к стартовому экрану", "БЕЗ ПРАВОК ОС", newFocus == 0);
                }
            }
        }

        static int ReadMenuChoice(
            HudMenuKind kind,
            UiTheme theme,
            int minChoice,
            int maxChoice,
            int maxDigits,
            bool allowEscBack,
            int initialFocus,
            bool detectedLaptop)
        {
            UiCore.SetTheme(theme);
            Accent = theme.FallbackAccent;

            string rangeHint;
            if (kind == HudMenuKind.StartHub)
            {
                rangeHint = UiCore.CH_UP_A.ToString() + UiCore.CH_DN_A + UiCore.CH_LT_A + UiCore.CH_ARROW + " / 0-3";
            }
            else if (kind == HudMenuKind.MainList)
            {
                rangeHint = UiCore.CH_UP_A.ToString() + UiCore.CH_DN_A + " / 0-10";
            }
            else
            {
                rangeHint = UiCore.CH_UP_A.ToString() + UiCore.CH_DN_A + " / 0-5";
            }

            if (initialFocus < 1 || initialFocus > maxChoice) initialFocus = 1;

            // Режим перенаправленного ввода (скрипты / пайпы)
            if (Console.IsInputRedirected)
            {
                while (true)
                {
                    RenderMenuFullFrame(
                        kind, theme, initialFocus, detectedLaptop,
                        0.0, NativeApi.GetRamUsagePercent(), DateTime.Now.ToString("HH:mm:ss"),
                        rangeHint, "", "");
                    string raw = Console.ReadLine();
                    if (raw == null) return 0;
                    int val;
                    if (int.TryParse(raw.Trim(), out val) && val >= minChoice && val <= maxChoice)
                    {
                        return val;
                    }
                }
            }

            int focused = initialFocus;
            int lastCardFocus = initialFocus;
            int lastTopCard = (kind == HudMenuKind.StartHub && (initialFocus == 1 || initialFocus == 2))
                ? initialFocus
                : (detectedLaptop ? 2 : 1);

            string digitBuf = "";
            string errorHint = "";
            double phase = 0.0;
            int ramPct = NativeApi.GetRamUsagePercent();
            string timeStr = DateTime.Now.ToString("HH:mm:ss");

            Stopwatch sw = Stopwatch.StartNew();
            long lastAnimMs = 0;
            long lastTelemetryMs = 0;
            int lastWinW = -1;
            int lastWinH = -1;
            bool needFullRedraw = true;
            HudLayout layout = new HudLayout();
            StringBuilder tickSb = new StringBuilder(6144);
            bool cursorHidden = false;

            try
            {
                if (UiCore.TrueColorEnabled)
                {
                    UiCore.HideCursor();
                    cursorHidden = true;
                }

                while (true)
                {
                    int curW, curH;
                    UiCore.GetWindowSizeSafe(out curW, out curH);
                    if (needFullRedraw || curW != lastWinW || curH != lastWinH)
                    {
                        lastWinW = curW;
                        lastWinH = curH;
                        ramPct = NativeApi.GetRamUsagePercent();
                        timeStr = DateTime.Now.ToString("HH:mm:ss");
                        lastTelemetryMs = sw.ElapsedMilliseconds;
                        layout = RenderMenuFullFrame(
                            kind, theme, focused, detectedLaptop,
                            phase, ramPct, timeStr,
                            rangeHint, digitBuf, errorHint);
                        needFullRedraw = false;
                        lastAnimMs = sw.ElapsedMilliseconds;
                    }

                    while (Console.KeyAvailable)
                    {
                        ConsoleKeyInfo ki = Console.ReadKey(true);
                        if (IsIgnoredSystemKey(ki.Key)) continue;

                        int prevFocus = focused;
                        string prevBuf = digitBuf;
                        string prevErr = errorHint;
                        bool hasCtrlOrAlt = (ki.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) != 0;

                        if (ki.Key == ConsoleKey.Escape)
                        {
                            if (allowEscBack)
                            {
                                return 0;
                            }
                            continue;
                        }

                        if (ki.Key == ConsoleKey.Enter)
                        {
                            if (digitBuf.Length > 0)
                            {
                                int typed;
                                if (int.TryParse(digitBuf, out typed) && typed >= minChoice && typed <= maxChoice)
                                {
                                    return typed;
                                }
                                errorHint = string.Format("Нет пункта {0} (доступно {1}-{2})", digitBuf, minChoice, maxChoice);
                                digitBuf = "";
                                focused = lastCardFocus;
                            }
                            else
                            {
                                return focused;
                            }
                        }
                        else if (ki.Key == ConsoleKey.UpArrow || ki.Key == ConsoleKey.DownArrow ||
                                 ki.Key == ConsoleKey.LeftArrow || ki.Key == ConsoleKey.RightArrow)
                        {
                            digitBuf = "";
                            errorHint = "";

                            if (kind == HudMenuKind.StartHub)
                            {
                                if (focused == 0)
                                {
                                    focused = lastCardFocus;
                                }
                                else if (ki.Key == ConsoleKey.LeftArrow)
                                {
                                    if (focused == 1) focused = 2;
                                    else if (focused == 2) focused = 1;
                                    else focused = 1;
                                }
                                else if (ki.Key == ConsoleKey.RightArrow)
                                {
                                    if (focused == 1) focused = 2;
                                    else if (focused == 2) focused = 1;
                                    else focused = 2;
                                }
                                else if (ki.Key == ConsoleKey.DownArrow || ki.Key == ConsoleKey.UpArrow)
                                {
                                    if (focused == 1 || focused == 2)
                                    {
                                        lastTopCard = focused;
                                        focused = 3;
                                    }
                                    else
                                    {
                                        focused = lastTopCard;
                                    }
                                }

                                lastCardFocus = focused;
                                if (focused == 1 || focused == 2) lastTopCard = focused;
                            }
                            else
                            {
                                if (ki.Key == ConsoleKey.UpArrow)
                                {
                                    if (focused == 0) focused = lastCardFocus;
                                    else focused = (focused <= 1) ? maxChoice : (focused - 1);
                                    lastCardFocus = focused;
                                }
                                else if (ki.Key == ConsoleKey.DownArrow)
                                {
                                    if (focused == 0) focused = lastCardFocus;
                                    else focused = (focused >= maxChoice) ? 1 : (focused + 1);
                                    lastCardFocus = focused;
                                }
                            }
                        }
                        else if (ki.Key == ConsoleKey.Backspace)
                        {
                            errorHint = "";
                            if (digitBuf.Length > 0)
                            {
                                digitBuf = digitBuf.Substring(0, digitBuf.Length - 1);
                                if (digitBuf.Length == 0)
                                {
                                    focused = lastCardFocus;
                                }
                                else
                                {
                                    int parsed;
                                    if (int.TryParse(digitBuf, out parsed) && parsed >= minChoice && parsed <= maxChoice)
                                    {
                                        focused = parsed;
                                        if (parsed >= 1)
                                        {
                                            lastCardFocus = parsed;
                                            if (kind == HudMenuKind.StartHub && (parsed == 1 || parsed == 2))
                                            {
                                                lastTopCard = parsed;
                                            }
                                        }
                                    }
                                }
                            }
                        }
                        else if (!hasCtrlOrAlt && ki.KeyChar >= '0' && ki.KeyChar <= '9')
                        {
                            errorHint = "";
                            if (digitBuf.Length < maxDigits)
                            {
                                digitBuf = digitBuf + ki.KeyChar;
                                int parsed;
                                if (int.TryParse(digitBuf, out parsed) && parsed >= minChoice && parsed <= maxChoice)
                                {
                                    focused = parsed;
                                    if (parsed >= 1)
                                    {
                                        lastCardFocus = parsed;
                                        if (kind == HudMenuKind.StartHub && (parsed == 1 || parsed == 2))
                                        {
                                            lastTopCard = parsed;
                                        }
                                    }
                                }
                            }
                        }

                        if (focused != prevFocus || digitBuf != prevBuf || errorHint != prevErr)
                        {
                            if (layout.CanAnimate)
                            {
                                StringBuilder patch = new StringBuilder(2048);
                                AppendMenuFocusPatch(patch, kind, theme, layout, detectedLaptop, prevFocus, focused);
                                UiCore.MoveCursor(patch, layout.PromptRow, 1);
                                UiCore.AppendInteractivePrompt(patch, theme, rangeHint, digitBuf, errorHint);
                                Console.Write(patch.ToString());
                            }
                            else
                            {
                                needFullRedraw = true;
                                break;
                            }
                        }
                    }

                    if (needFullRedraw) continue;

                    long nowMs = sw.ElapsedMilliseconds;
                    if (layout.CanAnimate && (nowMs - lastAnimMs >= 80))
                    {
                        lastAnimMs = nowMs;
                        phase += 0.17;

                        bool telemetryUpdated = false;
                        if (nowMs - lastTelemetryMs >= 1000)
                        {
                            lastTelemetryMs = nowMs;
                            int newRam = NativeApi.GetRamUsagePercent();
                            string newTime = DateTime.Now.ToString("HH:mm:ss");
                            if (newRam != ramPct || newTime != timeStr)
                            {
                                ramPct = newRam;
                                timeStr = newTime;
                                telemetryUpdated = true;
                            }
                        }

                        tickSb.Length = 0;
                        UiCore.Render3DLogo(tickSb, theme, layout, phase);
                        if (telemetryUpdated)
                        {
                            UiCore.AppendSysLivePatch(tickSb, theme, layout, ramPct, timeStr, phase);
                        }
                        else
                        {
                            UiCore.AppendSysDotPatch(tickSb, theme, layout, phase);
                        }
                        if (!UiCore.ConsoleExiting)
                        {
                            Console.Write(tickSb.ToString());
                        }
                    }

                    // Сон с быстрым откликом на клавиши при ~12 FPS обновлении кадров (шаг 80 мс)
                    for (int slice = 0; slice < 4 && !Console.KeyAvailable; slice++)
                    {
                        Thread.Sleep(20);
                    }
                }
            }
            finally
            {
                if (!UiCore.ConsoleExiting)
                {
                    if (UiCore.TrueColorEnabled)
                    {
                        StringBuilder exitSb = new StringBuilder(256);
                        if (layout.CanAnimate && layout.PromptRow > 0)
                        {
                            UiCore.MoveCursor(exitSb, layout.PromptRow, 1);
                            UiCore.AppendInteractivePrompt(exitSb, theme, rangeHint, digitBuf, "");
                        }
                        exitSb.Append(UiCore.CanvasEol());
                        if (cursorHidden)
                        {
                            exitSb.Append(UiCore.CURSOR_SHOW);
                        }
                        exitSb.Append(UiCore.CanvasBase());
                        Console.Write(exitSb.ToString());
                    }
                    else
                    {
                        Console.WriteLine();
                    }
                }
            }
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
            return UiCore.IsIgnoredSystemKey(key);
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
            return ReadLineOrEsc(96, out escaped);
        }

        static string ReadLineOrEsc(int maxLen, out bool escaped)
        {
            escaped = false;
            if (maxLen < 1) maxLen = 96;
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
                if (ki.KeyChar >= 32 && buf.Length < maxLen)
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

                object bufLock = new object();
                StringBuilder outBuf = new StringBuilder();
                StringBuilder errBuf = new StringBuilder();
                using (ManualResetEvent outEof = new ManualResetEvent(false))
                using (ManualResetEvent errEof = new ManualResetEvent(false))
                using (Process p = Process.Start(psi))
                {
                    if (p == null) return "";
                    p.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    {
                        if (e.Data == null)
                        {
                            try { outEof.Set(); } catch { }
                        }
                        else
                        {
                            lock (bufLock)
                            {
                                outBuf.AppendLine(e.Data);
                            }
                        }
                    };
                    p.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    {
                        if (e.Data == null)
                        {
                            try { errEof.Set(); } catch { }
                        }
                        else
                        {
                            lock (bufLock)
                            {
                                errBuf.AppendLine(e.Data);
                            }
                        }
                    };
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();

                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { p.Kill(); } catch { }
                        try { p.WaitForExit(2000); } catch { }
                        try { p.CancelOutputRead(); } catch { }
                        try { p.CancelErrorRead(); } catch { }
                        lock (bufLock)
                        {
                            stdErr = errBuf.ToString();
                            return outBuf.ToString();
                        }
                    }

                    exitCode = p.ExitCode;
                    Stopwatch eofSw = Stopwatch.StartNew();
                    bool gotOutEof = outEof.WaitOne(1500);
                    int remMs = 1500 - (int)eofSw.ElapsedMilliseconds;
                    if (remMs < 0) remMs = 0;
                    bool gotErrEof = errEof.WaitOne(remMs);
                    if (!gotOutEof)
                    {
                        try { p.CancelOutputRead(); } catch { }
                    }
                    if (!gotErrEof)
                    {
                        try { p.CancelErrorRead(); } catch { }
                    }
                    lock (bufLock)
                    {
                        stdErr = errBuf.ToString();
                        return outBuf.ToString();
                    }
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

        static int RunLive(string exePath, string args)
        {
            int exitCode = -1;
            bool prevCritical = CriticalWorkRunning;
            CriticalWorkRunning = true;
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
                    if (p != null)
                    {
                        p.WaitForExit();
                        exitCode = p.ExitCode;
                    }
                }
                UiCore.RestoreCanvasState();
                return exitCode;
            }
            catch (Exception ex)
            {
                UiCore.RestoreCanvasState();
                SessionLog.Error("PROC", "Ошибка запуска " + Path.GetFileName(exePath), ex);
                UiCore.WriteLine("  Ошибка запуска " + Path.GetFileName(exePath) + ": " + ex.Message, UiCore.SEM_ERR, true);
                return -1;
            }
            finally
            {
                CriticalWorkRunning = prevCritical;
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
                        int dv = (v is int) ? (int)v : ((v is uint) ? unchecked((int)(uint)v) : Convert.ToInt32(v, CultureInfo.InvariantCulture));
                        kindStr = "DWord";
                        valStr = dv.ToString(CultureInfo.InvariantCulture);
                        return RegReadStatus.Found;
                    }
                    if (kind == RegistryValueKind.QWord)
                    {
                        long qv = (v is long) ? (long)v : ((v is ulong) ? unchecked((long)(ulong)v) : Convert.ToInt64(v, CultureInfo.InvariantCulture));
                        kindStr = "QWord";
                        valStr = qv.ToString(CultureInfo.InvariantCulture);
                        return RegReadStatus.Found;
                    }
                    if (kind == RegistryValueKind.String || kind == RegistryValueKind.ExpandString)
                    {
                        kindStr = (kind == RegistryValueKind.ExpandString) ? "ExpandStringB64" : "StringB64";
                        valStr = Convert.ToBase64String(Encoding.UTF8.GetBytes(v.ToString() ?? ""));
                        return RegReadStatus.Found;
                    }
                    if (kind == RegistryValueKind.Binary)
                    {
                        byte[] bytes = v as byte[];
                        if (bytes == null) return RegReadStatus.Error;
                        kindStr = "BinaryB64";
                        valStr = Convert.ToBase64String(bytes);
                        return RegReadStatus.Found;
                    }
                    return RegReadStatus.Unsupported;
                }
            }
            catch { return RegReadStatus.Error; }
        }

        static RegReadStatus TryReadRegDWord(RegistryHive hive, string sub, string name, out bool keyExists, out int value)
        {
            keyExists = false;
            value = 0;
            try
            {
                using (RegistryKey root = OpenBase(hive))
                using (RegistryKey k = root.OpenSubKey(sub, false))
                {
                    if (k == null) return RegReadStatus.NotFound;
                    keyExists = true;

                    object v = k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if (v == null) return RegReadStatus.NotFound;

                    RegistryValueKind kind = k.GetValueKind(name);
                    if (kind != RegistryValueKind.DWord) return RegReadStatus.Unsupported;

                    if (v is int)
                    {
                        value = (int)v;
                        return RegReadStatus.Found;
                    }
                    if (v is uint)
                    {
                        value = unchecked((int)(uint)v);
                        return RegReadStatus.Found;
                    }
                    return RegReadStatus.Unsupported;
                }
            }
            catch (SecurityException)
            {
                return RegReadStatus.Error;
            }
            catch (UnauthorizedAccessException)
            {
                return RegReadStatus.Error;
            }
            catch (IOException)
            {
                return RegReadStatus.Error;
            }
            catch (ObjectDisposedException)
            {
                return RegReadStatus.Error;
            }
            catch
            {
                return RegReadStatus.Error;
            }
        }

        static RegReadStatus TryReadRegBinaryMask(RegistryHive hive, string sub, string name, out bool keyExists, out ulong mask)
        {
            keyExists = false;
            mask = 0UL;
            try
            {
                using (RegistryKey root = OpenBase(hive))
                using (RegistryKey k = root.OpenSubKey(sub, false))
                {
                    if (k == null) return RegReadStatus.NotFound;
                    keyExists = true;

                    object v = k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if (v == null) return RegReadStatus.NotFound;

                    RegistryValueKind kind = k.GetValueKind(name);
                    if (kind != RegistryValueKind.Binary) return RegReadStatus.Unsupported;

                    byte[] raw = v as byte[];
                    if (raw == null || raw.Length < 1 || raw.Length > 8) return RegReadStatus.Unsupported;

                    ulong m = 0UL;
                    for (int i = 0; i < raw.Length; i++)
                    {
                        m |= ((ulong)raw[i]) << (i * 8);
                    }
                    mask = m;
                    return RegReadStatus.Found;
                }
            }
            catch (SecurityException)
            {
                return RegReadStatus.Error;
            }
            catch (UnauthorizedAccessException)
            {
                return RegReadStatus.Error;
            }
            catch (IOException)
            {
                return RegReadStatus.Error;
            }
            catch (ObjectDisposedException)
            {
                return RegReadStatus.Error;
            }
            catch
            {
                return RegReadStatus.Error;
            }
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
                    if (v is int) return (int)v;
                    if (v is uint) return unchecked((int)(uint)v);
                    return Convert.ToInt32(v, CultureInfo.InvariantCulture);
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
