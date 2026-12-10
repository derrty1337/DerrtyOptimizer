using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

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

    class AdviceItem
    {
        public string Tag;
        public ConsoleColor TagColor;
        public string Text;
    }

    class ProcMemInfo
    {
        public string Name;
        public long Bytes;
    }

    class DirEntry
    {
        public string Path;
        public int Depth;
        public bool ChildrenQueued;

        public DirEntry(string path, int depth)
        {
            Path = path;
            Depth = depth;
            ChildrenQueued = false;
        }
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

    class GpuAdapterInfo
    {
        public string Name;
        public string DriverVersion;
        public int Width;
        public int Height;
        public int RefreshRate;
        public bool IsPci;
    }

    class Program
    {
        const string VERSION = "0.7v";
        const int BOX_INNER = 74;
        const int COL_LEFT = 36;
        const int COL_RIGHT = 37;

        const char CH_BLOCK = '\u2588';
        const char CH_SHADE = '\u2591';
        const char CH_DBLH  = '\u2550';
        const char CH_LINEH = '\u2500';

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
        static ConsoleColor SubAccent = ConsoleColor.DarkCyan;
        static string QuickHwLine = "";

        static volatile bool BenchRunning = false;
        static volatile bool BenchCancelled = false;

        static readonly string[] LogoLines = new string[]
        {
            " ██████╗ ██████╗ ████████╗██╗███╗   ███╗██╗███████╗███████╗██████╗ ",
            "██╔═══██╗██╔══██╗╚══██╔══╝██║████╗ ████║██║╚══███╔╝██╔════╝██╔══██╗",
            "██║   ██║██████╔╝   ██║   ██║██╔████╔██║██║  ███╔╝ █████╗  ██████╔╝",
            "██║   ██║██╔═══╝    ██║   ██║██║╚██╔╝██║██║ ███╔╝  ██╔══╝  ██╔══██╗",
            "╚██████╔╝██║        ██║   ██║██║ ╚═╝ ██║██║███████╗███████╗██║  ██║",
            " ╚═════╝ ╚═╝        ╚═╝   ╚═╝╚═╝     ╚═╝╚═╝╚══════╝╚══════╝╚═╝  ╚═╝"
        };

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

        const uint POWER_ATTRIBUTE_HIDE      = 0x00000001u;
        const uint GENERIC_READ              = 0x80000000u;
        const uint FILE_SHARE_READ           = 0x00000001u;
        const uint FILE_SHARE_WRITE          = 0x00000002u;
        const uint FILE_SHARE_DELETE         = 0x00000004u;
        const uint OPEN_EXISTING             = 3u;
        const uint FILE_FLAG_NO_BUFFERING    = 0x20000000u;
        const uint FILE_FLAG_SEQUENTIAL_SCAN = 0x08000000u;
        const uint MEM_COMMIT                = 0x00001000u;
        const uint MEM_RESERVE               = 0x00002000u;
        const uint MEM_RELEASE               = 0x00008000u;
        const uint PAGE_READWRITE            = 0x04u;

        [StructLayout(LayoutKind.Sequential)]
        struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct SYSTEM_POWER_STATUS
        {
            public byte ACLineStatus;
            public byte BatteryFlag;
            public byte BatteryLifePercent;
            public byte SystemStatusFlag;
            public uint BatteryLifeTime;
            public uint BatteryFullLifeTime;
        }

        [DllImport("kernel32.dll")]
        static extern uint GetOEMCP();

        [DllImport("kernel32.dll")]
        static extern IntPtr LocalFree(IntPtr hMem);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern SafeFileHandle CreateFile(
            string lpFileName,
            uint dwDesiredAccess,
            uint dwShareMode,
            IntPtr lpSecurityAttributes,
            uint dwCreationDisposition,
            uint dwFlagsAndAttributes,
            IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool ReadFile(
            SafeFileHandle hFile,
            IntPtr lpBuffer,
            uint nNumberOfBytesToRead,
            out uint lpNumberOfBytesRead,
            IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr VirtualAlloc(IntPtr lpAddress, UIntPtr dwSize, uint flAllocationType, uint flProtect);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool VirtualFree(IntPtr lpAddress, UIntPtr dwSize, uint dwFreeType);

        [DllImport("powrprof.dll")]
        static extern uint PowerGetActiveScheme(IntPtr UserRootPowerKey, out IntPtr ActivePolicyGuid);

        [DllImport("powrprof.dll")]
        static extern uint PowerSetActiveScheme(IntPtr UserRootPowerKey, ref Guid SchemeGuid);

        [DllImport("powrprof.dll")]
        static extern uint PowerReadACValueIndex(IntPtr RootPowerKey, ref Guid SchemeGuid, ref Guid SubGroupOfPowerSettingsGuid, ref Guid PowerSettingGuid, out uint AcValueIndex);

        [DllImport("powrprof.dll")]
        static extern uint PowerReadDCValueIndex(IntPtr RootPowerKey, ref Guid SchemeGuid, ref Guid SubGroupOfPowerSettingsGuid, ref Guid PowerSettingGuid, out uint DcValueIndex);

        [DllImport("powrprof.dll")]
        static extern uint PowerWriteACValueIndex(IntPtr RootPowerKey, ref Guid SchemeGuid, ref Guid SubGroupOfPowerSettingsGuid, ref Guid PowerSettingGuid, uint AcValueIndex);

        [DllImport("powrprof.dll")]
        static extern uint PowerReadSettingAttributes(ref Guid SubGroupGuid, ref Guid PowerSettingGuid);

        [DllImport("powrprof.dll")]
        static extern uint PowerWriteSettingAttributes(ref Guid SubGroupGuid, ref Guid PowerSettingGuid, uint Attributes);

        [DllImport("powrprof.dll", CharSet = CharSet.Unicode)]
        static extern uint PowerReadFriendlyName(IntPtr RootPowerKey, ref Guid SchemeGuid, IntPtr SubGroupOfPowerSettingsGuid, IntPtr PowerSettingGuid, byte[] Buffer, ref uint BufferSize);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, UIntPtr wParam, string lParam, uint fuFlags, uint uTimeout, out UIntPtr lpdwResult);

        static void Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.Title = "Optimizer by DERRTY " + VERSION;

            Console.CancelKeyPress += delegate(object sender, ConsoleCancelEventArgs e)
            {
                if (BenchRunning)
                {
                    BenchCancelled = true;
                    e.Cancel = true;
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
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("  Для работы оптимизатора нужны права Администратора.");
                    Console.ResetColor();
                    Console.ReadKey(true);
                }
                return;
            }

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
                    Accent = ConsoleColor.Green;
                    SubAccent = ConsoleColor.DarkGreen;
                    Console.Title = "Optimizer by DERRTY " + VERSION + "  //  BENCHMARKS";
                    MenuBenchmarks();
                    continue;
                }

                bool inMainMenu = true;
                while (inMainMenu)
                {
                    DrawMainMenu();
                    Console.ForegroundColor = Accent;
                    Console.Write("\n  Выберите пункт > ");
                    Console.ResetColor();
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
                            Console.ForegroundColor = ConsoleColor.Red;
                            Console.WriteLine("  Неверный пункт. Введи число от 0 до 10.");
                            Console.ResetColor();
                            Thread.Sleep(750);
                            break;
                    }
                }
            }
        }

        static void TrySetupWindowSize()
        {
            try
            {
                int targetW = Math.Min(86, Console.LargestWindowWidth);
                int targetH = Math.Min(38, Console.LargestWindowHeight);
                if (Console.BufferWidth < targetW) Console.BufferWidth = targetW;
                if (Console.BufferHeight < targetH) Console.BufferHeight = targetH;
                if (Console.WindowWidth < targetW) Console.WindowWidth = targetW;
                if (Console.WindowHeight < targetH) Console.WindowHeight = targetH;
            }
            catch { }
        }

        static string GetWindowsShortLabel()
        {
            string ver = GetRegStr(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "DisplayVersion", "");
            string bldStr = GetRegStr(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuild", "0");
            int bld = 0;
            int.TryParse(bldStr, out bld);
            string baseName = (bld >= 22000) ? "Win 11" : "Win 10";
            return ver.Length > 0 ? (baseName + " " + ver) : baseName;
        }

        static string GetWindowsFullLabel()
        {
            string ver = GetRegStr(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "DisplayVersion", "?");
            string bldStr = GetRegStr(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuild", "?");
            string ubr = GetRegStr(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "UBR", "0");
            int bld = 0;
            int.TryParse(bldStr, out bld);
            string baseName = (bld >= 22000) ? "Windows 11" : "Windows 10";
            return string.Format("{0} {1} (Build {2}.{3})", baseName, ver, bldStr, ubr);
        }

        static void LoadQuickHwInfo()
        {
            string cpu = "CPU";
            string ram = "";
            string win = GetWindowsShortLabel();

            try
            {
                using (ManagementObjectSearcher cpuS = new ManagementObjectSearcher("SELECT Name FROM Win32_Processor"))
                using (ManagementObjectCollection col = cpuS.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            string raw = (mo["Name"] ?? "").ToString().Trim();
                            raw = raw.Replace("(R)", "").Replace("(TM)", "").Replace("CPU", "").Replace("Processor", "");
                            raw = Regex.Replace(raw, @"\d+-Core.*", "", RegexOptions.IgnoreCase);
                            raw = Regex.Replace(raw, @"\s+", " ").Trim();
                            if (raw.Length > 28) raw = raw.Substring(0, 28).Trim();
                            if (raw.Length > 0) cpu = raw;
                            break;
                        }
                    }
                }
            }
            catch { }

            try
            {
                MEMORYSTATUSEX ms = new MEMORYSTATUSEX();
                ms.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
                if (GlobalMemoryStatusEx(ref ms) && ms.ullTotalPhys > 0)
                {
                    double gb = Math.Round(ms.ullTotalPhys / 1073741824.0);
                    ram = gb.ToString("F0") + " ГБ ОЗУ";
                }
            }
            catch { }

            if (ram.Length == 0)
            {
                try
                {
                    using (ManagementObjectSearcher osS = new ManagementObjectSearcher("SELECT TotalVisibleMemorySize FROM Win32_OperatingSystem"))
                    using (ManagementObjectCollection col = osS.Get())
                    {
                        foreach (ManagementObject mo in col)
                        {
                            using (mo)
                            {
                                double gb = Math.Round(Convert.ToDouble(mo["TotalVisibleMemorySize"]) / 1048576.0);
                                ram = gb.ToString("F0") + " ГБ ОЗУ";
                                break;
                            }
                        }
                    }
                }
                catch { }
            }

            List<string> parts = new List<string>();
            if (cpu.Length > 0) parts.Add(cpu);
            if (ram.Length > 0) parts.Add(ram);
            if (win.Length > 0) parts.Add(win);
            QuickHwLine = string.Join("  •  ", parts.ToArray());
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
            Console.Title = "Optimizer by DERRTY " + VERSION;

            while (true)
            {
                Console.Clear();
                Console.WriteLine();

                ConsoleColor frameColor = ConsoleColor.Cyan;

                WriteBoxTop(frameColor);
                WriteBoxEmpty(frameColor);
                DrawLogoInsideBox(frameColor, ConsoleColor.Green, ConsoleColor.DarkGreen, ConsoleColor.DarkCyan);
                WriteBoxCenter("by DERRTY   •   " + VERSION, frameColor, ConsoleColor.DarkGray);
                WriteBoxSep(frameColor);
                WriteBoxEmpty(frameColor);

                string detectBadge = detectedLaptop ? "[ Обнаружено: Ноутбук — рекомендуем нажать 2 ]" : "[ Обнаружено: ПК — рекомендуем нажать 1 ]";
                WriteBoxCenter("ВЫБЕРИТЕ РЕЖИМ РАБОТЫ", frameColor, ConsoleColor.White);
                WriteBoxCenter(detectBadge, frameColor, ConsoleColor.DarkGray);
                WriteBoxEmpty(frameColor);

                DrawTwoCardsRow(frameColor,
                    "┌────────────────────────────┐ ", ConsoleColor.Magenta,
                    "┌────────────────────────────┐ ", ConsoleColor.Yellow);

                DrawTwoCardsContent(frameColor,
                    "│", ConsoleColor.Magenta, PadCenter(" ", 28), ConsoleColor.White, "│", "░",
                    "│", ConsoleColor.Yellow,  PadCenter(" ", 28), ConsoleColor.White, "│", "░");

                DrawTwoCardsContent(frameColor,
                    "│", ConsoleColor.Magenta, PadCenter("[1]  DESKTOP  //  ПК", 28), ConsoleColor.White, "│", "░",
                    "│", ConsoleColor.Yellow,  PadCenter("[2]  LAPTOP // НОУТБУК", 28), ConsoleColor.White, "│", "░");

                DrawTwoCardsContent(frameColor,
                    "│", ConsoleColor.Magenta, PadCenter(" ", 28), ConsoleColor.White, "│", "░",
                    "│", ConsoleColor.Yellow,  PadCenter(" ", 28), ConsoleColor.White, "│", "░");

                DrawTwoCardsBottom(frameColor,
                    "└────────────────────────────┘", ConsoleColor.Magenta,
                    "└────────────────────────────┘", ConsoleColor.Yellow);

                DrawTwoCardsShadow(frameColor);
                WriteBoxEmpty(frameColor);

                DrawWideCardTop(frameColor, ConsoleColor.Green);
                DrawWideCardMid(frameColor, ConsoleColor.Green, "[3]  BENCHMARK  //  ТЕСТЫ ИНТЕРНЕТА, CPU, ОЗУ, SSD И GPU", ConsoleColor.White);
                DrawWideCardBot(frameColor, ConsoleColor.Green);
                DrawWideCardShadow(frameColor);

                WriteBoxEmpty(frameColor);
                WriteBoxSep(frameColor);
                WriteBoxCenter("[0]  Выход из программы", frameColor, ConsoleColor.DarkGray);
                WriteBoxBottom(frameColor);

                Console.ForegroundColor = ConsoleColor.Green;
                Console.Write("\n  Выберите режим > ");
                Console.ResetColor();

                string rawInput = Console.ReadLine();
                if (rawInput == null) return 0;
                string input = rawInput.Trim();

                if (input == "1")
                {
                    if (detectedLaptop)
                    {
                        Console.ForegroundColor = ConsoleColor.Yellow;
                        Console.WriteLine("\n  [!] Система определена как НОУТБУК.");
                        Console.WriteLine("      Режим DESKTOP снимает защиту сна USB, PCIe ASPM и Fast Startup.");
                        Console.ResetColor();
                        Console.Write("  Всё равно открыть режим DESKTOP? [Y/N]: ");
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
                    Accent = ConsoleColor.Magenta;
                    SubAccent = ConsoleColor.DarkMagenta;
                    Console.Title = "Optimizer by DERRTY " + VERSION + "  //  DESKTOP";
                    return 1;
                }
                if (input == "2")
                {
                    if (!detectedLaptop)
                    {
                        Console.ForegroundColor = ConsoleColor.Yellow;
                        Console.WriteLine("\n  [!] Система определена как настольный ПК.");
                        Console.ResetColor();
                        Console.Write("  Всё равно открыть режим LAPTOP? [Y/N]: ");
                        if (!IsYesInput(Console.ReadLine()))
                        {
                            continue;
                        }
                    }
                    ForceDesktopOverride = false;
                    IsLaptop = true;
                    Accent = ConsoleColor.Yellow;
                    SubAccent = ConsoleColor.DarkYellow;
                    Console.Title = "Optimizer by DERRTY " + VERSION + "  //  LAPTOP";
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

                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("  Введи 1, 2, 3 или 0.");
                Console.ResetColor();
                Thread.Sleep(700);
            }
        }

        // ==================== [3 НА СТАРТЕ] ЦЕНТР ТЕСТОВ И БЕНЧМАРКОВ ====================
        static void MenuBenchmarks()
        {
            while (true)
            {
                Console.Clear();
                Console.WriteLine();

                WriteBoxTop(ConsoleColor.Green);
                WriteBoxEmpty(ConsoleColor.Green);
                DrawLogoInsideBox(ConsoleColor.Green, ConsoleColor.Green, ConsoleColor.DarkGreen, ConsoleColor.DarkCyan);
                WriteBoxCenter("BENCHMARK HUB   •   ТЕСТЫ ЖЕЛЕЗА И ИНТЕРНЕТА", ConsoleColor.Green, ConsoleColor.White);
                if (QuickHwLine.Length > 0)
                {
                    WriteBoxCenter(QuickHwLine, ConsoleColor.Green, ConsoleColor.DarkGray);
                }
                WriteBoxSep(ConsoleColor.Green);
                WriteBoxEmpty(ConsoleColor.Green);

                WriteBenchRow("[1]", "Скорость интернета",    "Загрузка (Мбит/с) + пинг и джиттер");
                WriteBenchRow("[2]", "Процессор (CPU)",       "Тест 1 ядра и всех потоков + масштаб");
                WriteBenchRow("[3]", "Оперативная память",    "Чтение / Запись / Копия + задержка");
                WriteBenchRow("[4]", "Диск / SSD",            "Скорость записи и чтения (256 МБ)");
                WriteBenchRow("[5]", "Видеокарта (GPU)",      "Живой монитор датчиков и частот");

                WriteBoxEmpty(ConsoleColor.Green);
                WriteBoxSep(ConsoleColor.Green);
                WriteBoxCenter("[0]  Назад к стартовому экрану", ConsoleColor.Green, ConsoleColor.DarkGray);
                WriteBoxBottom(ConsoleColor.Green);

                Console.ForegroundColor = ConsoleColor.Green;
                Console.Write("\n  Выберите тест > ");
                Console.ResetColor();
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
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine("  Введи число от 0 до 5.");
                        Console.ResetColor();
                        Thread.Sleep(700);
                        break;
                }
            }
        }

        static void WriteBenchRow(string key, string title, string desc)
        {
            Console.Write("  ");
            Console.ForegroundColor = ConsoleColor.Green;
            Console.Write("║   ");
            Console.ForegroundColor = ConsoleColor.Green;
            Console.Write(PadFixed(key, 4));
            Console.ForegroundColor = ConsoleColor.White;
            Console.Write(" " + PadFixed(title, 22));
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.Write("—  " + PadFixed(desc, BOX_INNER - 33));
            Console.ForegroundColor = ConsoleColor.Green;
            Console.Write("║");
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine("░");
            Console.ResetColor();
        }

        // --- БЕНЧМАРК 1: СКОРОСТЬ ИНТЕРНЕТА ---
        static void BenchInternet()
        {
            Console.Clear();
            PrintHeader("ТЕСТ СКОРОСТИ ИНТЕРНЕТА (DOWNLOAD + ПИНГ)");

            BenchCancelled = false;
            BenchRunning = true;
            try
            {
                Console.WriteLine("  Этап 1/2: Проверка пинга и стабильности (1.1.1.1)...");
                List<long> pings = new List<long>();
                int lost = 0;
                using (Ping pinger = new Ping())
                {
                    for (int i = 0; i < 6 && !BenchCancelled; i++)
                    {
                        try
                        {
                            PingReply rep = pinger.Send("1.1.1.1", 1500);
                            if (rep.Status == IPStatus.Success) pings.Add(rep.RoundtripTime);
                            else lost++;
                        }
                        catch { lost++; }
                        if (!BenchCancelled) Thread.Sleep(100);
                    }
                }

                if (BenchCancelled)
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("\n  Тест прерван пользователем.");
                    Console.ResetColor();
                    return;
                }

                long pMin = 0, pMax = 0;
                double pAvg = 0;
                if (pings.Count > 0)
                {
                    pMin = pings[0]; pMax = pings[0]; long pSum = 0;
                    for (int i = 0; i < pings.Count; i++)
                    {
                        if (pings[i] < pMin) pMin = pings[i];
                        if (pings[i] > pMax) pMax = pings[i];
                        pSum += pings[i];
                    }
                    pAvg = (double)pSum / pings.Count;
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine(string.Format("  Пинг:  Avg = {0:F1} мс  |  Min = {1} мс  |  Разброс = {2} мс  |  Потерь = {3}/6\n", pAvg, pMin, pMax - pMin, lost));
                    Console.ResetColor();
                }
                else
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("  Пинг:  Нет ответа от 1.1.1.1\n");
                    Console.ResetColor();
                }

                Console.WriteLine("  Этап 2/2: Замер скорости загрузки (4 потока, 8 сек, 1-я сек разгона не учитывается)...");

                if (ServicePointManager.DefaultConnectionLimit < 8)
                {
                    ServicePointManager.DefaultConnectionLimit = 8;
                }

                string[] names = new string[] { "Selectel (RU)", "Cloudflare CDN", "OVH Europe" };
                string[] urls = new string[]
                {
                    "https://speedtest.selectel.ru/100MB",
                    "https://speed.cloudflare.com/__down?bytes=104857600",
                    "https://proof.ovh.net/files/100Mb.dat"
                };

                const int streamCount = 4;
                const long maxTotalBytes = 400L * 1024 * 1024;
                const int warmupMs = 1000;
                const int totalMs = 8000;

                double mbps = 0;
                double mbs = 0;
                string usedServer = "";
                bool ok = false;

                for (int u = 0; u < urls.Length && !ok && !BenchCancelled; u++)
                {
                    Console.WriteLine("  Подключение к " + names[u] + "...");
                    bool drewBar = false;
                    object reqLock = new object();
                    HttpWebRequest[] activeReqs = new HttpWebRequest[streamCount];
                    bool stopFlag = false;
                    long totalBytes = 0;
                    long firstByteTick = 0;
                    long lastByteTick = 0;
                    int activeWorkers = streamCount;

                    HttpWebResponse resp0 = null;
                    Uri resolvedUri = null;
                    try
                    {
                        resp0 = OpenHttpsResponseFollowRedirects(urls[u], 3, delegate(HttpWebRequest r)
                        {
                            lock (reqLock)
                            {
                                activeReqs[0] = r;
                                if (BenchCancelled) { try { r.Abort(); } catch { } }
                            }
                        }, out resolvedUri);
                    }
                    catch (WebException we)
                    {
                        if (we.Response != null) { try { we.Response.Close(); } catch { } }
                    }
                    catch { }

                    if (BenchCancelled)
                    {
                        if (resp0 != null) { try { resp0.Close(); } catch { } }
                        break;
                    }

                    if (resp0 == null || resolvedUri == null)
                    {
                        if (resp0 != null) { try { resp0.Close(); } catch { } }
                        Console.ForegroundColor = ConsoleColor.DarkGray;
                        Console.WriteLine("    Сервер недоступен, пробую следующий...");
                        Console.ResetColor();
                        continue;
                    }

                    string workerUrl = resolvedUri.AbsoluteUri;
                    Thread[] workers = new Thread[streamCount];
                    int started = 0;

                    using (System.Threading.Timer watchdog = new System.Threading.Timer(delegate(object state)
                    {
                        lock (reqLock)
                        {
                            stopFlag = true;
                            for (int k = 0; k < activeReqs.Length; k++)
                            {
                                if (activeReqs[k] != null) { try { activeReqs[k].Abort(); } catch { } }
                            }
                        }
                    }, null, totalMs + 4000, Timeout.Infinite))
                    {
                        for (int w = 0; w < streamCount; w++)
                        {
                            int wid = w;
                            HttpWebResponse initialResp = (w == 0) ? resp0 : null;
                            workers[w] = new Thread(delegate()
                            {
                                HttpWebResponse myResp = initialResp;
                                byte[] wBuf = new byte[65536];
                                try
                                {
                                    if (myResp == null)
                                    {
                                        bool shouldStop;
                                        lock (reqLock) { shouldStop = stopFlag || BenchCancelled; }
                                        if (shouldStop) return;

                                        Uri dummyUri;
                                        myResp = OpenHttpsResponseFollowRedirects(workerUrl, 2, delegate(HttpWebRequest r)
                                        {
                                            lock (reqLock)
                                            {
                                                activeReqs[wid] = r;
                                                if (stopFlag || BenchCancelled) { try { r.Abort(); } catch { } }
                                            }
                                        }, out dummyUri);
                                    }

                                    if (myResp == null) return;
                                    using (myResp)
                                    using (Stream st = myResp.GetResponseStream())
                                    {
                                        while (!BenchCancelled)
                                        {
                                            bool shouldStop;
                                            lock (reqLock) { shouldStop = stopFlag; }
                                            if (shouldStop) break;

                                            int read = st.Read(wBuf, 0, wBuf.Length);
                                            if (read <= 0) break;

                                            long nowTick = Stopwatch.GetTimestamp();
                                            Interlocked.CompareExchange(ref firstByteTick, nowTick, 0);
                                            Interlocked.Exchange(ref lastByteTick, nowTick);
                                            long curTot = Interlocked.Add(ref totalBytes, read);
                                            if (curTot >= maxTotalBytes)
                                            {
                                                lock (reqLock) { stopFlag = true; }
                                                break;
                                            }
                                        }
                                    }
                                }
                                catch (WebException we)
                                {
                                    if (we.Response != null) { try { we.Response.Close(); } catch { } }
                                }
                                catch { }
                                finally
                                {
                                    lock (reqLock) { activeReqs[wid] = null; }
                                    Interlocked.Decrement(ref activeWorkers);
                                }
                            });
                            workers[w].IsBackground = true;
                            try
                            {
                                workers[w].Start();
                                if (w == 0) resp0 = null;
                                started++;
                            }
                            catch
                            {
                                if (w == 0 && resp0 != null) { try { resp0.Close(); } catch { } resp0 = null; }
                                Interlocked.Decrement(ref activeWorkers);
                            }
                        }

                        bool warmupDone = false;
                        long warmupBytes = 0;
                        double warmupSec = 0;
                        long endBytes = 0;
                        double endSec = 0;
                        bool capturedEnd = false;
                        Stopwatch waitSw = Stopwatch.StartNew();

                        while (Interlocked.CompareExchange(ref activeWorkers, 0, 0) > 0)
                        {
                            if (BenchCancelled)
                            {
                                lock (reqLock)
                                {
                                    stopFlag = true;
                                    for (int k = 0; k < activeReqs.Length; k++)
                                    {
                                        if (activeReqs[k] != null) { try { activeReqs[k].Abort(); } catch { } }
                                    }
                                }
                                break;
                            }

                            long fTick = Interlocked.Read(ref firstByteTick);
                            if (fTick > 0)
                            {
                                double elapsedSec = (Stopwatch.GetTimestamp() - fTick) / (double)Stopwatch.Frequency;
                                long curBytes = Interlocked.Read(ref totalBytes);

                                if (!warmupDone && elapsedSec >= (warmupMs / 1000.0))
                                {
                                    warmupDone = true;
                                    warmupBytes = curBytes;
                                    warmupSec = elapsedSec;
                                }

                                int pct = (int)Math.Min(100, Math.Max((curBytes * 100L) / maxTotalBytes, (long)((elapsedSec * 100000.0) / totalMs)));
                                if (!warmupDone)
                                {
                                    DrawProgressBar(pct, 100, string.Format("Разгон TCP... ({0:F1} МБ)", curBytes / 1048576.0));
                                }
                                else
                                {
                                    double sSec = Math.Max(0.1, elapsedSec - warmupSec);
                                    double sMbps = ((curBytes - warmupBytes) * 8.0) / (sSec * 1000000.0);
                                    DrawProgressBar(pct, 100, string.Format("{0:F1} Мбит/с ({1:F1} МБ)", sMbps, curBytes / 1048576.0));
                                }
                                drewBar = true;

                                if (elapsedSec >= (totalMs / 1000.0) || curBytes >= maxTotalBytes)
                                {
                                    endBytes = curBytes;
                                    endSec = elapsedSec;
                                    capturedEnd = true;
                                    lock (reqLock)
                                    {
                                        stopFlag = true;
                                        for (int k = 0; k < activeReqs.Length; k++)
                                        {
                                            if (activeReqs[k] != null) { try { activeReqs[k].Abort(); } catch { } }
                                        }
                                    }
                                    break;
                                }
                            }
                            else if (waitSw.ElapsedMilliseconds >= totalMs)
                            {
                                lock (reqLock)
                                {
                                    stopFlag = true;
                                    for (int k = 0; k < activeReqs.Length; k++)
                                    {
                                        if (activeReqs[k] != null) { try { activeReqs[k].Abort(); } catch { } }
                                    }
                                }
                                break;
                            }

                            Thread.Sleep(100);
                        }

                        for (int w = 0; w < started; w++)
                        {
                            try { workers[w].Join(3000); } catch { }
                        }

                        if (BenchCancelled) break;

                        if (!capturedEnd)
                        {
                            endBytes = Interlocked.Read(ref totalBytes);
                            long fTick = Interlocked.Read(ref firstByteTick);
                            long lTick = Interlocked.Read(ref lastByteTick);
                            endSec = (fTick > 0 && lTick > fTick) ? ((lTick - fTick) / (double)Stopwatch.Frequency) : 0;
                        }

                        long steadyBytes = warmupDone ? (endBytes - warmupBytes) : 0;
                        double steadySec = warmupDone ? (endSec - warmupSec) : 0;

                        if (warmupDone && steadySec >= 0.5 && steadyBytes > 262144)
                        {
                            mbs = (steadyBytes / 1048576.0) / steadySec;
                            mbps = (steadyBytes * 8.0) / (steadySec * 1000000.0);
                            usedServer = names[u];
                            ok = true;
                        }
                        else if (endBytes > 262144 && endSec > 0.05)
                        {
                            mbs = (endBytes / 1048576.0) / endSec;
                            mbps = (endBytes * 8.0) / (endSec * 1000000.0);
                            usedServer = names[u];
                            ok = true;
                        }
                    }

                    if (ok)
                    {
                        DrawProgressBar(100, 100, "Замер завершён");
                        Console.WriteLine();
                        break;
                    }
                    else if (!BenchCancelled)
                    {
                        if (drewBar) Console.WriteLine();
                        Console.ForegroundColor = ConsoleColor.DarkGray;
                        Console.WriteLine("    Сервер недоступен или прерван, пробую следующий...");
                        Console.ResetColor();
                    }
                }

                if (BenchCancelled)
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("\n\n  Тест скорости интернета прерван пользователем.");
                    Console.ResetColor();
                    return;
                }

                Console.WriteLine();
                List<AdviceItem> tips = new List<AdviceItem>();
                if (ok)
                {
                    WriteBoxTop(ConsoleColor.Green);
                    WriteBoxCenter(string.Format("СКОРОСТЬ ЗАГРУЗКИ:  {0:F1} Мбит/с  ({1:F1} МБ/с)", mbps, mbs), ConsoleColor.Green, ConsoleColor.White);
                    WriteBoxCenter("Сервер: " + usedServer, ConsoleColor.Green, ConsoleColor.DarkGray);
                    WriteBoxBottom(ConsoleColor.Green);

                    if (mbps >= 90)
                        tips.Add(MakeTip("СКОРОСТЬ", ConsoleColor.Green, "Отличный канал — 100+ Мбит/с с запасом хватает для игр, стримов и быстрых скачиваний."));
                    else if (mbps >= 30)
                        tips.Add(MakeTip("СКОРОСТЬ", ConsoleColor.Yellow, "Нормальная скорость для игр и видео. Если тариф выше — проверь, не сидит ли ПК на Wi-Fi 2.4 ГГц или на кабеле 100 Мбит."));
                    else
                        tips.Add(MakeTip("СКОРОСТЬ", ConsoleColor.Red, "Низкая скорость загрузки. Проверь фоновые скачивания/торренты, переключись на кабель или перезагрузи роутер."));
                }
                else
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("  Не удалось подключиться ни к одному тестовому серверу.");
                    Console.ResetColor();
                    tips.Add(MakeTip("СЕТЬ", ConsoleColor.Red, "Проверь интернет-соединение, VPN или настройки брандмауэра."));
                }

                if (lost > 0)
                    tips.Add(MakeTip("ПИНГ", ConsoleColor.Red, "Обнаружена потеря пакетов — в онлайн-шутерах будут лаги. Подключи Ethernet-кабель вместо Wi-Fi."));
                else if (pings.Count > 0 && (pMax - pMin) <= 10)
                    tips.Add(MakeTip("ПИНГ", ConsoleColor.Green, "Пинг стабильный и без потерь — сеть готова к онлайн-играм."));

                DrawAdviceBox("СОВЕТ", tips);
            }
            finally
            {
                BenchRunning = false;
                Pause();
            }
        }

        static HttpWebResponse OpenHttpsResponseFollowRedirects(string startUrl, int maxRedirects, Action<HttpWebRequest> onRequestCreated, out Uri finalUri)
        {
            finalUri = null;
            Uri currentUri = new Uri(startUrl);
            for (int hop = 0; hop <= maxRedirects; hop++)
            {
                if (BenchCancelled) return null;
                if (!currentUri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                    return null;

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(currentUri);
                req.Timeout = 5000;
                req.ReadWriteTimeout = 5000;
                req.KeepAlive = true;
                req.AllowAutoRedirect = false;
                req.UserAgent = "Mozilla/5.0";
                req.Proxy = WebRequest.DefaultWebProxy;
                if (onRequestCreated != null) onRequestCreated(req);

                HttpWebResponse resp = (HttpWebResponse)req.GetResponse();
                int code = (int)resp.StatusCode;
                if (code == 200)
                {
                    finalUri = currentUri;
                    return resp;
                }
                if (code == 301 || code == 302 || code == 303 || code == 307 || code == 308)
                {
                    string loc = resp.Headers["Location"];
                    resp.Close();
                    if (string.IsNullOrEmpty(loc)) return null;
                    currentUri = new Uri(currentUri, loc);
                    continue;
                }
                resp.Close();
                return null;
            }
            return null;
        }

        // --- БЕНЧМАРК 2: ПРОЦЕССОР (SINGLE-CORE & MULTI-CORE) ---
        static void BenchCpu()
        {
            Console.Clear();
            PrintHeader("ТЕСТ ПРОЦЕССОРА (SINGLE-CORE И MULTI-CORE)");

            int threads = Environment.ProcessorCount;
            Console.WriteLine(string.Format("  Обнаружено логических потоков: {0}\n", threads));

            BenchCancelled = false;
            BenchRunning = true;
            try
            {
                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.WriteLine("  Прогрев JIT и частот процессора (400 мс)...");
                Console.ResetColor();
                RunCpuLoad(1, 400);
                if (BenchCancelled)
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("\n  Тест процессора прерван пользователем.");
                    Console.ResetColor();
                    return;
                }

                Console.WriteLine("  [1/2] Тест одного ядра (Single-Core, 2 сек)...");
                long singleOps = RunCpuLoad(1, 2000);
                if (BenchCancelled)
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("\n  Тест процессора прерван пользователем.");
                    Console.ResetColor();
                    return;
                }
                int singleScore = (int)(singleOps / 10);
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine(string.Format("        Single-Core:  {0} баллов", singleScore));
                Console.ResetColor();

                Console.WriteLine(string.Format("\n  [2/2] Тест всех потоков (Multi-Core, {0} потоков, 2 сек)...", threads));
                long multiOps = RunCpuLoad(threads, 2000);
                if (BenchCancelled)
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("\n  Тест процессора прерван пользователем.");
                    Console.ResetColor();
                    return;
                }
                int multiScore = (int)(multiOps / 10);
                double ratio = singleScore > 0 ? ((double)multiScore / singleScore) : 0;
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine(string.Format("        Multi-Core:   {0} баллов  (масштабирование x{1:F2})", multiScore, ratio));
                Console.ResetColor();

                Console.WriteLine();
                WriteBoxTop(ConsoleColor.Green);
                WriteBoxCenter(string.Format("SINGLE-CORE: {0}   |   MULTI-CORE: {1}   |   x{2:F2}", singleScore, multiScore, ratio), ConsoleColor.Green, ConsoleColor.White);
                WriteBoxBottom(ConsoleColor.Green);

                List<AdviceItem> tips = new List<AdviceItem>();
                tips.Add(MakeTip("ОРИЕНТИР", Accent, "Single-Core отвечает за отзывчивость Windows и FPS в играх (CS2, Dota 2, Valorant); Multi-Core — за рендер, архивы и тяжёлые сцены."));
                if (threads >= 4 && ratio < (threads * 0.40))
                {
                    tips.Add(MakeTip("ВНИМАНИЕ", ConsoleColor.Yellow, "Масштабирование по ядрам ниже нормы — возможно, процессор упёрся в перегрев (троттлинг), лимит мощности или фоновые программы."));
                }
                else
                {
                    tips.Add(MakeTip("СТАТУС", ConsoleColor.Green, "Ядра масштабируются ровно — процессор стабильно держит нагрузку без явного сброса частот."));
                }
                tips.Add(MakeTip("СРАВНЕНИЕ", ConsoleColor.Cyan, "Баллы внутренние (DERRTY Bench): удобно прогонять до и после смены режима буста ЦП в пункте [9], чтобы увидеть реальную разницу."));
                DrawAdviceBox("СОВЕТ", tips);
            }
            finally
            {
                BenchRunning = false;
                Pause();
            }
        }

        static long RunCpuLoad(int threadCount, int durationMs)
        {
            long[] counts = new long[threadCount * 8];
            double[] sinks = new double[threadCount * 8];
            Thread[] workers = new Thread[threadCount];
            int started = 0;

            using (CountdownEvent ready = new CountdownEvent(threadCount))
            using (ManualResetEvent startEvent = new ManualResetEvent(false))
            {
                for (int t = 0; t < threadCount; t++)
                {
                    int slot = t * 8;
                    workers[t] = new Thread(delegate()
                    {
                        ready.Signal();
                        startEvent.WaitOne();
                        try
                        {
                            Stopwatch sw = Stopwatch.StartNew();
                            ulong x = (ulong)(0x9E3779B97F4A7C15UL ^ (ulong)(slot + 1));
                            double acc = 1.0001;
                            long chunks = 0;

                            while (sw.ElapsedMilliseconds < durationMs && !BenchCancelled)
                            {
                                for (int i = 0; i < 2500; i++)
                                {
                                    x ^= x << 13;
                                    x ^= x >> 7;
                                    x ^= x << 17;
                                    acc += Math.Sqrt((double)(x & 0xFFFF) + 1.0);
                                    if (acc > 1e9) acc *= 0.0001;
                                }
                                chunks++;
                            }
                            counts[slot] = chunks;
                            sinks[slot] = acc;
                        }
                        catch { }
                    });
                    workers[t].IsBackground = true;
                    try { workers[t].Priority = ThreadPriority.AboveNormal; } catch { }
                    try
                    {
                        workers[t].Start();
                        started++;
                    }
                    catch
                    {
                        ready.Signal();
                    }
                }

                ready.Wait();
                startEvent.Set();
                for (int t = 0; t < started; t++)
                {
                    try { workers[t].Join(); } catch { }
                }
            }

            long total = 0;
            for (int t = 0; t < threadCount; t++) total += counts[t * 8];
            if (sinks[0] < -1.0) Console.Write("");
            return total;
        }

        // --- БЕНЧМАРК 3: ОПЕРАТИВНАЯ ПАМЯТЬ (ОЗУ) ---
        static void BenchRam()
        {
            Console.Clear();
            PrintHeader("ТЕСТ ОПЕРАТИВНОЙ ПАМЯТИ (СКОРОСТЬ И ЗАДЕРЖКА)");

            double freeRamMb = GetFreeRamMb();
            if (freeRamMb > 0 && freeRamMb < 768.0)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine(string.Format("  Недостаточно свободной ОЗУ ({0:F0} МБ, нужно минимум 768 МБ).", freeRamMb));
                Console.ResetColor();
                Pause();
                return;
            }

            Console.WriteLine("  Выделяю буфер 128 МБ (больше кэша L3) для замера реальной скорости ОЗУ...\n");

            int elemCount = 16777216;
            int threads = Math.Min(Environment.ProcessorCount, 8);
            if (threads < 1) threads = 1;

            long[] src = null;
            long[] dst = null;
            int[] chain = null;
            int[] order = null;

            BenchCancelled = false;
            BenchRunning = true;
            try
            {
                src = new long[elemCount];
                dst = new long[elemCount];

                for (int i = 0; i < elemCount; i += 512)
                {
                    src[i] = i;
                    dst[i] = i;
                }

                int passes = 4;
                long[] localSrc = src;
                long[] localDst = dst;

                double secWrite;
                Exception err = RunTimedParallel(threads, elemCount, delegate(int tid, int start, int end)
                {
                    RamWriteKernel(localSrc, start, end, passes);
                }, out secWrite);
                if (err != null) throw err;
                if (BenchCancelled)
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("\n  Тест ОЗУ прерван пользователем.");
                    Console.ResetColor();
                    return;
                }
                double writeGbs = ((double)elemCount * 8.0 * passes) / (1073741824.0 * secWrite);
                Console.WriteLine(string.Format("  [1/4] Запись (Write):        {0,6:F2} ГБ/с", writeGbs));

                long[] sums = new long[threads * 8];
                double secRead;
                err = RunTimedParallel(threads, elemCount, delegate(int tid, int start, int end)
                {
                    sums[tid * 8] = RamReadKernel(localSrc, start, end, passes);
                }, out secRead);
                if (err != null) throw err;
                if (BenchCancelled)
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("\n  Тест ОЗУ прерван пользователем.");
                    Console.ResetColor();
                    return;
                }
                if (sums[0] == long.MinValue) Console.Write("");
                double readGbs = ((double)elemCount * 8.0 * passes) / (1073741824.0 * secRead);
                Console.WriteLine(string.Format("  [2/4] Чтение (Read):         {0,6:F2} ГБ/с", readGbs));

                int totalBytes = elemCount * 8;
                double secCopy;
                err = RunTimedParallel(threads, totalBytes, delegate(int tid, int startB, int endB)
                {
                    RamCopyKernel(localSrc, localDst, startB, endB, passes);
                }, out secCopy);
                if (err != null) throw err;
                if (BenchCancelled)
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("\n  Тест ОЗУ прерван пользователем.");
                    Console.ResetColor();
                    return;
                }
                // Методика STREAM: Copy = чтение из src + запись в dst (2x трафика шины)
                double copyGbs = (2.0 * totalBytes * passes) / (1073741824.0 * secCopy);
                Console.WriteLine(string.Format("  [3/4] Копирование (STREAM):  {0,6:F2} ГБ/с", copyGbs));

                localSrc = null;
                localDst = null;
                src = null;
                dst = null;
                CompactLoh();

                Console.Write("  [4/4] Задержка (Latency):    измеряю...");
                int cacheLines = 1048576;
                chain = new int[cacheLines * 16];
                order = new int[cacheLines];
                for (int i = 0; i < cacheLines; i++) order[i] = i;

                Random rnd = new Random(1337);
                for (int i = cacheLines - 1; i > 0; i--)
                {
                    int j = rnd.Next(i + 1);
                    int tmp = order[i];
                    order[i] = order[j];
                    order[j] = tmp;
                }
                for (int i = 0; i < cacheLines; i++)
                {
                    chain[order[i] * 16] = order[(i + 1) % cacheLines] * 16;
                }
                order = null;

                if (BenchCancelled)
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("\n  Тест ОЗУ прерван пользователем.");
                    Console.ResetColor();
                    return;
                }

                int idx = 0;
                for (int i = 0; i < 50000; i++) idx = chain[idx];

                const int hopBlocks = 80;
                const int hopsPerBlock = 62500;
                int totalHops = hopBlocks * hopsPerBlock;
                Stopwatch sw = Stopwatch.StartNew();
                for (int b = 0; b < hopBlocks; b++)
                {
                    if (BenchCancelled) break;
                    for (int i = 0; i < hopsPerBlock; i++)
                    {
                        idx = chain[idx];
                    }
                }
                sw.Stop();
                if (BenchCancelled)
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("\n  Тест ОЗУ прерван пользователем.");
                    Console.ResetColor();
                    return;
                }
                if (idx == -1) Console.Write("");
                double latencyNs = (Math.Max(0.001, sw.Elapsed.TotalMilliseconds) * 1000000.0) / totalHops;
                Console.WriteLine(string.Format("\r  [4/4] Задержка (Latency):    {0,6:F1} нс          ", latencyNs));

                Console.WriteLine();
                WriteBoxTop(ConsoleColor.Green);
                WriteBoxCenter(string.Format("READ: {0:F1} ГБ/с  |  WRITE: {1:F1} ГБ/с  |  COPY: {2:F1} ГБ/с", readGbs, writeGbs, copyGbs), ConsoleColor.Green, ConsoleColor.White);
                WriteBoxCenter(string.Format("Оценка задержки доступа (.NET):  ~{0:F1} нс", latencyNs), ConsoleColor.Green, ConsoleColor.Cyan);
                WriteBoxBottom(ConsoleColor.Green);

                int dimmCount, dimmMhz;
                bool allEqualSize;
                GetRamModuleInfo(out dimmCount, out dimmMhz, out allEqualSize);
                string speedNote = (dimmMhz > 0) ? (dimmMhz + " МГц") : "частота Н/Д";

                List<AdviceItem> tips = new List<AdviceItem>();
                if (dimmCount == 1)
                {
                    tips.Add(MakeTip("КАНАЛЫ ОЗУ", ConsoleColor.Yellow, "Обнаружена 1 планка ОЗУ (" + speedNote + ") — память работает в одноканальном режиме. Вторая планка заметно повысит пропускную способность и 1% Low FPS."));
                }
                else if (dimmCount >= 2)
                {
                    if (readGbs < 18.0)
                    {
                        tips.Add(MakeTip("КАНАЛЫ ОЗУ", ConsoleColor.Yellow, "Установлено планок: " + dimmCount + " (" + speedNote + "), но скорость чтения ниже 18 ГБ/с — проверь парные слоты (A2/B2) и профиль XMP/EXPO в BIOS."));
                    }
                    else if (!allEqualSize)
                    {
                        tips.Add(MakeTip("КАНАЛЫ ОЗУ", ConsoleColor.Cyan, "Установлено планок: " + dimmCount + " разного объёма (" + speedNote + ") — работает режим Flex, скорость чтения в норме."));
                    }
                    else
                    {
                        tips.Add(MakeTip("КАНАЛЫ ОЗУ", ConsoleColor.Green, "Установлено планок: " + dimmCount + " (" + speedNote + ") — многоканальный режим работает отлично."));
                    }
                }
                else
                {
                    tips.Add(MakeTip("КАНАЛЫ ОЗУ", ConsoleColor.Cyan, string.Format("Список планок через WMI недоступен (часто бывает на распаянной ОЗУ). Текущая скорость чтения: {0:F1} ГБ/с.", readGbs)));
                }
                tips.Add(MakeTip("ТОЧНОСТЬ", Accent, "Задержка в .NET заметно выше, чем в AIDA64, из-за промахов TLB на 64 МБ буфере и проверок границ массива — значение удобно для сравнения «до/после», а для точных таймингов используй AIDA64 и ZenTimings."));
                DrawAdviceBox("СОВЕТ", tips);
            }
            catch (OutOfMemoryException)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("\n  Недостаточно свободной ОЗУ для выделения буфера. Закрой браузер и повтори.");
                Console.ResetColor();
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("\n  Ошибка теста ОЗУ: " + ex.Message);
                Console.ResetColor();
            }
            finally
            {
                BenchRunning = false;
                src = null;
                dst = null;
                chain = null;
                order = null;
                CompactLoh();
                Pause();
            }
        }

        static void RamWriteKernel(long[] buf, int start, int end, int passes)
        {
            if (buf == null || start < 0 || end > buf.Length) return;
            for (int p = 0; p < passes; p++)
            {
                if (BenchCancelled) return;
                long val = 0x123456789ABCDEF0L + p;
                for (int i = start; i < end; i += 4)
                {
                    buf[i] = val;
                    buf[i + 1] = val;
                    buf[i + 2] = val;
                    buf[i + 3] = val;
                }
            }
        }

        static long RamReadKernel(long[] buf, int start, int end, int passes)
        {
            if (buf == null || start < 0 || end > buf.Length) return 0;
            long s0 = 0, s1 = 0, s2 = 0, s3 = 0;
            for (int p = 0; p < passes; p++)
            {
                if (BenchCancelled) return s0 + s1 + s2 + s3;
                for (int i = start; i < end; i += 4)
                {
                    s0 += buf[i];
                    s1 += buf[i + 1];
                    s2 += buf[i + 2];
                    s3 += buf[i + 3];
                }
            }
            return s0 + s1 + s2 + s3;
        }

        static void RamCopyKernel(long[] srcBuf, long[] dstBuf, int startByte, int endByte, int passes)
        {
            int lenB = endByte - startByte;
            for (int p = 0; p < passes; p++)
            {
                if (BenchCancelled) return;
                Buffer.BlockCopy(srcBuf, startByte, dstBuf, startByte, lenB);
            }
        }

        static void GetRamModuleInfo(out int dimmCount, out int speedMhz, out bool allEqualSize)
        {
            dimmCount = 0;
            speedMhz = 0;
            allEqualSize = true;
            long firstCap = -1;
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT Capacity, ConfiguredClockSpeed, Speed FROM Win32_PhysicalMemory"))
                using (ManagementObjectCollection col = s.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            if (mo["Capacity"] == null) continue;
                            long cap = Convert.ToInt64(mo["Capacity"]);
                            if (cap <= 0) continue;
                            dimmCount++;
                            if (firstCap < 0) firstCap = cap;
                            else if (cap != firstCap) allEqualSize = false;

                            int clk = 0;
                            if (mo["ConfiguredClockSpeed"] != null) clk = Convert.ToInt32(mo["ConfiguredClockSpeed"]);
                            if (clk <= 0 && mo["Speed"] != null) clk = Convert.ToInt32(mo["Speed"]);
                            if (clk > speedMhz) speedMhz = clk;
                        }
                    }
                }
            }
            catch { }
        }

        static double GetFreeRamMb()
        {
            try
            {
                MEMORYSTATUSEX ms = new MEMORYSTATUSEX();
                ms.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
                if (GlobalMemoryStatusEx(ref ms))
                {
                    return ms.ullAvailPhys / 1048576.0;
                }
            }
            catch { }
            return -1;
        }

        static void CompactLoh()
        {
            try
            {
                GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
            catch { }
        }

        static Exception RunTimedParallel(int threads, int totalCount, Action<int, int, int> body, out double elapsedSec)
        {
            elapsedSec = 0.001;
            int chunk = (totalCount / threads) & ~3;
            Thread[] workers = new Thread[threads];
            Exception workerErr = null;
            int started = 0;

            using (CountdownEvent ready = new CountdownEvent(threads))
            using (ManualResetEvent startEvent = new ManualResetEvent(false))
            using (CountdownEvent done = new CountdownEvent(threads))
            {
                for (int t = 0; t < threads; t++)
                {
                    int tid = t;
                    int s = t * chunk;
                    int e = (t == threads - 1) ? totalCount : (s + chunk);
                    workers[t] = new Thread(delegate()
                    {
                        ready.Signal();
                        startEvent.WaitOne();
                        try { body(tid, s, e); }
                        catch (Exception ex) { Interlocked.CompareExchange(ref workerErr, ex, null); }
                        finally { done.Signal(); }
                    });
                    workers[t].IsBackground = true;
                    try
                    {
                        workers[t].Start();
                        started++;
                    }
                    catch (Exception ex)
                    {
                        Interlocked.CompareExchange(ref workerErr, ex, null);
                        ready.Signal();
                        done.Signal();
                    }
                }

                ready.Wait();
                Stopwatch sw = Stopwatch.StartNew();
                startEvent.Set();
                done.Wait();
                sw.Stop();
                elapsedSec = Math.Max(0.0001, sw.Elapsed.TotalSeconds);

                for (int t = 0; t < started; t++)
                {
                    try { workers[t].Join(); } catch { }
                }
            }
            return workerErr;
        }

        // --- БЕНЧМАРК 4: ДИСК / SSD ---
        static void BenchDisk()
        {
            Console.Clear();
            PrintHeader("ТЕСТ СКОРОСТИ СИСТЕМНОГО ДИСКА (256 МБ)");

            string tempDir = GetSafeUserTempDir();
            if (string.IsNullOrEmpty(tempDir))
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("  Не удалось безопасно определить пользовательскую папку Temp.");
                Console.ResetColor();
                Pause();
                return;
            }

            try
            {
                string driveRoot = Path.GetPathRoot(tempDir);
                if (!string.IsNullOrEmpty(driveRoot))
                {
                    DriveInfo di = new DriveInfo(driveRoot);
                    if (di.IsReady && di.AvailableFreeSpace < 1024L * 1024L * 1024L)
                    {
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine("  На диске меньше 1 ГБ свободного места — тест отменён для безопасности системы.");
                        Console.ResetColor();
                        Pause();
                        return;
                    }
                }
            }
            catch { }

            string tempFile = Path.Combine(tempDir, "derrty_bench_" + Path.GetRandomFileName() + ".tmp");
            const int totalMb = 256;
            const int blockSize = 1024 * 1024; // 1 МБ (кратно 4 КБ / 64 КБ для FILE_FLAG_NO_BUFFERING)
            byte[] block = new byte[blockSize];
            new Random(42).NextBytes(block);

            Console.WriteLine("  Временный файл: " + Path.GetFileName(tempFile));
            Console.WriteLine("  Запись: WriteThrough | Чтение: прямой обход кэша ОС (NoBuffering).\n");

            BenchCancelled = false;
            BenchRunning = true;
            try
            {
                using (FileStream fs = new FileStream(
                    tempFile,
                    FileMode.CreateNew,
                    FileAccess.ReadWrite,
                    FileShare.ReadWrite | FileShare.Delete,
                    blockSize,
                    FileOptions.WriteThrough | FileOptions.DeleteOnClose))
                {
                    Stopwatch sw = new Stopwatch();
                    long writtenBytes = 0;

                    for (int i = 1; i <= totalMb; i++)
                    {
                        if (BenchCancelled) break;
                        sw.Start();
                        fs.Write(block, 0, blockSize);
                        sw.Stop();
                        writtenBytes += blockSize;

                        if (i % 16 == 0 || i == totalMb)
                        {
                            DrawProgressBar(i, totalMb, "Запись (WriteThrough)...");
                        }
                    }

                    if (BenchCancelled)
                    {
                        Console.ForegroundColor = ConsoleColor.Yellow;
                        Console.WriteLine("\n\n  Тест прерван пользователем, временный файл удалён.");
                        Console.ResetColor();
                        return;
                    }

                    sw.Start();
                    fs.Flush(true);
                    sw.Stop();
                    double writeMbs = (writtenBytes / 1048576.0) / Math.Max(0.01, sw.Elapsed.TotalSeconds);
                    Console.WriteLine();

                    sw.Reset();
                    long totalReadBytes = 0;
                    int lastReportedMb = 0;
                    bool usedNoBuffering = false;

                    IntPtr alignedBuf = IntPtr.Zero;
                    try
                    {
                        alignedBuf = VirtualAlloc(IntPtr.Zero, (UIntPtr)blockSize, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
                        if (alignedBuf != IntPtr.Zero)
                        {
                            using (SafeFileHandle hRead = CreateFile(
                                tempFile,
                                GENERIC_READ,
                                FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE,
                                IntPtr.Zero,
                                OPEN_EXISTING,
                                FILE_FLAG_NO_BUFFERING | FILE_FLAG_SEQUENTIAL_SCAN,
                                IntPtr.Zero))
                            {
                                if (!hRead.IsInvalid)
                                {
                                    usedNoBuffering = true;
                                    while (!BenchCancelled && totalReadBytes < writtenBytes)
                                    {
                                        uint bytesRead = 0;
                                        sw.Start();
                                        bool okRead = ReadFile(hRead, alignedBuf, (uint)blockSize, out bytesRead, IntPtr.Zero);
                                        sw.Stop();
                                        if (!okRead)
                                        {
                                            usedNoBuffering = false;
                                            break;
                                        }
                                        if (bytesRead == 0) break;

                                        totalReadBytes += bytesRead;
                                        int readMb = (int)(totalReadBytes / blockSize);
                                        if (readMb >= lastReportedMb + 16 || totalReadBytes >= writtenBytes)
                                        {
                                            lastReportedMb = readMb;
                                            DrawProgressBar(Math.Min(readMb, totalMb), totalMb, "Чтение (NoBuffering)...");
                                        }
                                    }
                                }
                            }
                        }
                    }
                    finally
                    {
                        if (alignedBuf != IntPtr.Zero)
                        {
                            VirtualFree(alignedBuf, UIntPtr.Zero, MEM_RELEASE);
                        }
                    }

                    if (!BenchCancelled && !usedNoBuffering)
                    {
                        fs.Seek(0, SeekOrigin.Begin);
                        sw.Reset();
                        totalReadBytes = 0;
                        lastReportedMb = 0;

                        while (!BenchCancelled)
                        {
                            sw.Start();
                            int r = fs.Read(block, 0, blockSize);
                            sw.Stop();
                            if (r <= 0) break;

                            totalReadBytes += r;
                            int readMb = (int)(totalReadBytes / blockSize);
                            if (readMb >= lastReportedMb + 16 || totalReadBytes >= writtenBytes)
                            {
                                lastReportedMb = readMb;
                                DrawProgressBar(Math.Min(readMb, totalMb), totalMb, "Чтение (Sequential)...");
                            }
                        }
                    }

                    if (BenchCancelled)
                    {
                        Console.ForegroundColor = ConsoleColor.Yellow;
                        Console.WriteLine("\n\n  Тест прерван пользователем, временный файл удалён.");
                        Console.ResetColor();
                        return;
                    }

                    double readMbs = (totalReadBytes / 1048576.0) / Math.Max(0.01, sw.Elapsed.TotalSeconds);
                    Console.WriteLine("\n");

                    WriteBoxTop(ConsoleColor.Green);
                    if (usedNoBuffering)
                        WriteBoxCenter(string.Format("ЗАПИСЬ (WriteThrough): {0:F0} МБ/с  |  ЧТЕНИЕ (NoBuffering): {1:F0} МБ/с", writeMbs, readMbs), ConsoleColor.Green, ConsoleColor.White);
                    else
                        WriteBoxCenter(string.Format("ЗАПИСЬ (WriteThrough): {0:F0} МБ/с  |  ЧТЕНИЕ (с кэшем ОС): {1:F0} МБ/с", writeMbs, readMbs), ConsoleColor.Green, ConsoleColor.White);
                    WriteBoxBottom(ConsoleColor.Green);

                    List<AdviceItem> tips = new List<AdviceItem>();
                    if (writeMbs >= 1000)
                        tips.Add(MakeTip("ЗАПИСЬ", ConsoleColor.Green, "Скорость уровня NVMe SSD — система и игры загружаются максимально быстро."));
                    else if (writeMbs >= 250)
                        tips.Add(MakeTip("ЗАПИСЬ", ConsoleColor.Green, "Хорошая скорость уровня SATA SSD — для Windows и современных игр этого полностью хватает."));
                    else if (writeMbs >= 100)
                        tips.Add(MakeTip("ЗАПИСЬ", ConsoleColor.Yellow, "Скорость уровня HDD или заполненного бюджетного SSD. Проверь свободное место в пункте [2]."));
                    else
                        tips.Add(MakeTip("ЗАПИСЬ", ConsoleColor.Red, "Очень низкая скорость записи (<100 МБ/с). Проверь состояние SMART и свободное место на системном диске."));

                    if (usedNoBuffering)
                        tips.Add(MakeTip("ЧТЕНИЕ", ConsoleColor.Cyan, "Чтение выполнено напрямую с накопителя в обход файлового кэша Windows (FILE_FLAG_NO_BUFFERING). Для теста 4K и очередей используй CrystalDiskMark."));
                    else
                        tips.Add(MakeTip("ЧТЕНИЕ", ConsoleColor.Cyan, "Чтение выполнено через кэш ОС Windows (NoBuffering недоступен на этом диске). Для эталонного замера используй CrystalDiskMark."));
                    DrawAdviceBox("СОВЕТ", tips);
                }
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("\n  Ошибка теста диска: " + ex.Message);
                Console.ResetColor();
            }
            finally
            {
                BenchRunning = false;
                try { if (File.Exists(tempFile)) File.Delete(tempFile); } catch { }
                Pause();
            }
        }

        // --- БЕНЧМАРК 5: ВИДЕОКАРТА (ТЕЛЕМЕТРИЯ GPU) ---
        static bool IsNvMissing(string val)
        {
            if (string.IsNullOrEmpty(val)) return true;
            string s = val.Trim();
            if (s.Length == 0 || s.StartsWith("[")) return true;
            if (s.IndexOf("N/A", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (s.IndexOf("Not Supported", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        static void BenchGpuMonitor()
        {
            Console.Clear();
            PrintHeader("ВИДЕОКАРТА: ХАРАКТЕРИСТИКИ И ЖИВЫЕ ДАТЧИКИ GPU");

            List<GpuAdapterInfo> adapters = new List<GpuAdapterInfo>();
            bool hasPciAdapter = false;
            try
            {
                using (ManagementObjectSearcher gpuS = new ManagementObjectSearcher("SELECT Name, DriverVersion, CurrentHorizontalResolution, CurrentVerticalResolution, CurrentRefreshRate, PNPDeviceID FROM Win32_VideoController"))
                using (ManagementObjectCollection col = gpuS.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            string pnpId = mo["PNPDeviceID"] as string ?? "";
                            bool isPci = pnpId.StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase);
                            if (isPci) hasPciAdapter = true;

                            GpuAdapterInfo info = new GpuAdapterInfo();
                            info.Name = (mo["Name"] ?? "?").ToString().Trim();
                            info.DriverVersion = (mo["DriverVersion"] ?? "?").ToString().Trim();
                            info.Width = mo["CurrentHorizontalResolution"] != null ? Convert.ToInt32(mo["CurrentHorizontalResolution"]) : 0;
                            info.Height = mo["CurrentVerticalResolution"] != null ? Convert.ToInt32(mo["CurrentVerticalResolution"]) : 0;
                            info.RefreshRate = mo["CurrentRefreshRate"] != null ? Convert.ToInt32(mo["CurrentRefreshRate"]) : 0;
                            info.IsPci = isPci;
                            adapters.Add(info);
                        }
                    }
                }
            }
            catch { }

            for (int a = 0; a < adapters.Count; a++)
            {
                GpuAdapterInfo g = adapters[a];
                if (hasPciAdapter && !g.IsPci) continue;
                string screenTxt = (g.Width > 0 && g.Height > 0 && g.RefreshRate > 0)
                    ? string.Format("{0}x{1} @ {2} Гц", g.Width, g.Height, g.RefreshRate)
                    : "Экран не подключён";
                Console.WriteLine("  Адаптер:      " + g.Name);
                Console.WriteLine(string.Format("  Драйвер:      {0}  |  Экран: {1}", g.DriverVersion, screenTxt));
            }

            string nvSmi = FindNvidiaSmi();
            List<AdviceItem> tips = new List<AdviceItem>();

            BenchCancelled = false;
            BenchRunning = true;
            try
            {
                if (nvSmi != null)
                {
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine("\n  Живые датчики NVIDIA (5 замеров с шагом 1 сек):");
                    Console.ResetColor();
                    Console.ForegroundColor = ConsoleColor.DarkGray;
                    Console.WriteLine("  #   | Темп. | Нагр. |    VRAM (МБ)    | Ядро МГц | Память МГц | Ватт | Кулер");
                    Console.WriteLine("  ----+-------+-------+-----------------+----------+------------+------+------");
                    Console.ResetColor();

                    int maxTemp = 0;
                    for (int i = 1; i <= 5 && !BenchCancelled; i++)
                    {
                        string raw = RunCmd(nvSmi, "--query-gpu=index,temperature.gpu,utilization.gpu,memory.used,memory.total,clocks.gr,clocks.mem,power.draw,fan.speed --format=csv,noheader,nounits").Trim();
                        string[] lines = raw.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                        bool multiGpu = (lines.Length > 1);

                        for (int g = 0; g < lines.Length; g++)
                        {
                            string[] p = lines[g].Split(',');
                            if (p.Length < 9) continue;

                            string idxLabel = multiGpu ? string.Format("{0}.{1}", i, p[0].Trim()) : i.ToString(CultureInfo.InvariantCulture);

                            int tVal = 0;
                            bool hasTemp = !IsNvMissing(p[1]) && int.TryParse(p[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out tVal);
                            if (hasTemp && tVal > maxTemp) maxTemp = tVal;

                            string tempStr = hasTemp ? string.Format("{0,3} C", tVal) : "  Н/Д";
                            string utilStr = IsNvMissing(p[2]) ? "  Н/Д" : string.Format("{0,3}% ", p[2].Trim());
                            string vUsed = IsNvMissing(p[3]) ? "Н/Д" : p[3].Trim();
                            string vTot = IsNvMissing(p[4]) ? "Н/Д" : p[4].Trim();
                            string coreStr = IsNvMissing(p[5]) ? "Н/Д" : p[5].Trim();
                            string memStr = IsNvMissing(p[6]) ? "Н/Д" : p[6].Trim();

                            string pwrStr = " Н/Д";
                            if (!IsNvMissing(p[7]))
                            {
                                double wVal;
                                if (double.TryParse(p[7].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out wVal))
                                    pwrStr = string.Format("{0,4:F0}", wVal);
                                else
                                    pwrStr = PadFixed(p[7].Trim(), 4);
                            }

                            string fanStr = IsNvMissing(p[8]) ? " Н/Д" : string.Format("{0,3}%", p[8].Trim());

                            Console.ForegroundColor = (hasTemp && tVal >= 80 ? ConsoleColor.Red : (hasTemp && tVal >= 65 ? ConsoleColor.Yellow : ConsoleColor.White));
                            Console.WriteLine(string.Format("  {0,-3} | {1,5} | {2,5} | {3,6} / {4,-6} | {5,8} | {6,10} | {7,4} | {8,4}",
                                idxLabel, tempStr, utilStr, vUsed, vTot, coreStr, memStr, pwrStr, fanStr));
                            Console.ResetColor();
                        }

                        if (i < 5)
                        {
                            for (int s = 0; s < 10 && !BenchCancelled; s++) Thread.Sleep(100);
                        }
                    }

                    if (BenchCancelled)
                    {
                        Console.ForegroundColor = ConsoleColor.Yellow;
                        Console.WriteLine("\n  Мониторинг GPU прерван пользователем.");
                        Console.ResetColor();
                        return;
                    }

                    if (maxTemp > 0 && maxTemp <= 55)
                        tips.Add(MakeTip("ТЕМПЕРАТУРА", ConsoleColor.Green, "В простое температура отличная (" + maxTemp + " C). Под игровой нагрузкой нормой считается до 75-80 C."));
                    else if (maxTemp > 55 && maxTemp < 80)
                        tips.Add(MakeTip("ТЕМПЕРАТУРА", ConsoleColor.Yellow, "Текущая температура " + maxTemp + " C — нормально под нагрузкой или в режиме Fan Stop (вентиляторы стоят до 55-60 C)."));
                    else if (maxTemp >= 80)
                        tips.Add(MakeTip("ПЕРЕГРЕВ", ConsoleColor.Red, "Высокая температура GPU (" + maxTemp + " C)! Проверь продув корпуса, кривую кулеров и состояние термопасты."));
                }
                else
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("\n  Утилита nvidia-smi не найдена (карта AMD / Intel или драйвер без NVSMI).");
                    Console.ResetColor();
                    tips.Add(MakeTip("ДАТЧИКИ", ConsoleColor.Yellow, "Для просмотра температур и частот AMD/Intel используй HWiNFO64 или MSI Afterburner."));
                }

                tips.Add(MakeTip("3D-НАГРУЗКА", Accent, "Консольная утилита без DirectX не нагружает 3D-шейдеры видеокарты. Для честного стресс-теста GPU запускай Unigine Superposition или FurMark."));
                DrawAdviceBox("СОВЕТ", tips);
            }
            finally
            {
                BenchRunning = false;
                Pause();
            }
        }

        static string FindNvidiaSmi()
        {
            string[] paths = new string[]
            {
                Path.Combine(SystemDir, "nvidia-smi.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"NVIDIA Corporation\NVSMI\nvidia-smi.exe")
            };
            for (int i = 0; i < paths.Length; i++)
            {
                if (File.Exists(paths[i])) return paths[i];
            }
            return null;
        }

        // ==================== ГЛАВНОЕ МЕНЮ ====================
        static void DrawMainMenu()
        {
            Console.Clear();
            Console.WriteLine();

            string modeLabel = IsLaptop ? "LAPTOP" : "DESKTOP";

            WriteBoxTop(Accent);
            WriteBoxEmpty(Accent);
            DrawLogoInsideBox(Accent, ConsoleColor.Green, ConsoleColor.DarkGreen, SubAccent);

            Console.Write("  ");
            Console.ForegroundColor = Accent;
            Console.Write("║");
            string leftPart = "by DERRTY   •   " + VERSION + "   •   ";
            int totalLen = leftPart.Length + modeLabel.Length;
            int padL = (BOX_INNER - totalLen) / 2;
            int padR = BOX_INNER - totalLen - padL;
            Console.Write(new string(' ', padL));
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.Write(leftPart);
            Console.ForegroundColor = Accent;
            Console.Write(modeLabel);
            Console.Write(new string(' ', padR));
            Console.Write("║");
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine("░");
            Console.ResetColor();

            if (QuickHwLine.Length > 0)
            {
                WriteBoxCenter(QuickHwLine, Accent, ConsoleColor.DarkGray);
            }

            Console.Write("  ");
            Console.ForegroundColor = Accent;
            Console.Write("╠" + new string(CH_DBLH, COL_LEFT) + "╦" + new string(CH_DBLH, COL_RIGHT) + "╣");
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine("░");
            Console.ResetColor();

            WriteSplitEmpty(Accent);
            WriteSplitRow(Accent, "[1] ", "Оптимизация ОС (2 режима)",  "[6] ", "Сеть, пинг и сброс DNS");
            WriteSplitRow(Accent, "[2] ", "Диски, место и SMART SSD",   "[7] ", "Автозагрузка и процессы");
            WriteSplitRow(Accent, "[3] ", "Система и отчёт (.txt)",     "[8] ", "Режим прерываний (MSI Mode)");
            WriteSplitRow(Accent, "[4] ", "Проверка файлов (DISM/SFC)", "[9] ", "Питание, буст ЦП и таймер");
            WriteSplitRow(Accent, "[5] ", "Очистка временных файлов",   "[10]", "Бэкап и откат настроек");
            WriteSplitEmpty(Accent);

            Console.Write("  ");
            Console.ForegroundColor = Accent;
            Console.Write("╠" + new string(CH_DBLH, COL_LEFT) + "╩" + new string(CH_DBLH, COL_RIGHT) + "╣");
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine("░");
            Console.ResetColor();

            WriteBoxCenter("[0]  Назад к выбору устройства", Accent, ConsoleColor.DarkGray);
            WriteBoxBottom(Accent);
        }

        // ==================== [1] ВЫБОР РЕЖИМА ОПТИМИЗАЦИИ ====================
        static void MenuOptimizationModes()
        {
            string devTag = IsLaptop ? "LAPTOP" : "DESKTOP";

            while (true)
            {
                Console.Clear();
                Console.WriteLine();

                WriteBoxTop(Accent);
                WriteBoxCenter("РЕЖИМЫ ОПТИМИЗАЦИИ ОС   //   " + devTag, Accent, ConsoleColor.White);
                WriteBoxSep(Accent);
                WriteBoxEmpty(Accent);

                DrawTwoCardsRow(Accent,
                    "┌────────────────────────────┐ ", ConsoleColor.Cyan,
                    "┌────────────────────────────┐ ", Accent);

                DrawTwoCardsContent(Accent,
                    "│", ConsoleColor.Cyan, PadCenter("[1]  BASELINE", 28), ConsoleColor.White, "│", "░",
                    "│", Accent,            PadCenter("[2]  PRO GAMING", 28), ConsoleColor.White, "│", "░");

                DrawTwoCardsContent(Accent,
                    "│", ConsoleColor.Cyan, PadCenter("Базовая очистка ОС", 28), ConsoleColor.Cyan, "│", "░",
                    "│", Accent,            PadCenter("100% проверенный стек", 28), Accent, "│", "░");

                DrawTwoCardsBottom(Accent,
                    "└────────────────────────────┘", ConsoleColor.Cyan,
                    "└────────────────────────────┘", Accent);

                DrawTwoCardsShadow(Accent);
                WriteBoxEmpty(Accent);
                WriteBoxSep(Accent);
                WriteBoxCenter("[0]  Назад в главное меню", Accent, ConsoleColor.DarkGray);
                WriteBoxBottom(Accent);

                List<AdviceItem> tips = new List<AdviceItem>();
                if (!IsLaptop)
                {
                    tips.Add(MakeTip("ДЛЯ ИГР", Accent, "Выбирай [2] PRO GAMING — только 100% проверенные настройки Windows (питание AC, Game Mode, GameDVR, отключение рекламы и Fast Startup)."));
                    tips.Add(MakeTip("ДЛЯ УЧЁБЫ / РАБОТЫ", ConsoleColor.Cyan, "Если почти не играешь — хватит [1] BASELINE. Уберёт рекламу Windows, фоновую запись, прозрачность и лишний мусор."));
                    if (HasModernStandby)
                    {
                        tips.Add(MakeTip("MODERN STANDBY", ConsoleColor.Yellow, "На системе обнаружен Modern Standby (S0ix) — сон USB и PCIe ASPM автоматически защищены и меняться не будут."));
                    }
                    else
                    {
                        tips.Add(MakeTip("БЕЗОПАСНОСТЬ", ConsoleColor.Green, "Без плацебо-правок, HAGS не форсируется, службы не вырезаются. Перед правками создаётся защищённый бэкап (откат в [10])."));
                    }
                }
                else
                {
                    tips.Add(MakeTip("ДЛЯ ИГР ОТ СЕТИ", Accent, "Выбирай [2] PRO GAMING — настраивает Game Mode, GameDVR, убирает рекламу/прозрачность и открывает меню Turbo Boost в [9]."));
                    tips.Add(MakeTip("ЗАЩИТА НОУТБУКА", ConsoleColor.Green, "Сон USB, PCIe ASPM (Modern Standby S0ix) и режим от батареи (DC) не трогаются — NVMe и батарея под защитой."));
                    tips.Add(MakeTip("ДЛЯ РАБОТЫ", ConsoleColor.Cyan, "Для тихой повседневной работы без игр выбери [1] BASELINE."));
                }
                DrawAdviceBox("ЧТО ВЫБРАТЬ", tips);

                Console.ForegroundColor = Accent;
                Console.Write("\n  Выберите режим > ");
                Console.ResetColor();
                string rawCh = Console.ReadLine();
                if (rawCh == null) return;
                string ch = rawCh.Trim();

                if (ch == "1")
                {
                    RunOptimizationProfile(false);
                }
                else if (ch == "2")
                {
                    RunOptimizationProfile(true);
                }
                else if (ch == "0" || ch == "")
                {
                    return;
                }
                else
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("  Введи 1, 2 или 0.");
                    Console.ResetColor();
                    Thread.Sleep(700);
                }
            }
        }

        static void RunOptimizationProfile(bool isProGaming)
        {
            string profileName = isProGaming ? "PRO GAMING" : "BASELINE";
            string devTag = IsLaptop ? "LAPTOP" : "DESKTOP";

            Console.Clear();
            PrintHeader("АУДИТ: " + profileName + "  //  " + devTag);
            Console.WriteLine("  Сканирую параметры системы...\n");

            List<CheckItem> checks = isProGaming ? RunProGamingChecks() : RunBaselineChecks();
            int score = PrintAuditResults(checks);

            if (isProGaming) CheckExtraWarnings();

            if (score == checks.Count)
            {
                List<AdviceItem> doneTips = new List<AdviceItem>();
                doneTips.Add(MakeTip("СТАТУС", ConsoleColor.Green, "В режиме " + profileName + " все проверенные параметры уже в идеале — менять ничего не нужно."));
                if (isProGaming && IsLaptop)
                {
                    doneTips.Add(MakeTip("НАГРЕВ", Accent, "Если ноутбук греется до 90-95 C в играх, зайди в пункт [9] и попробуй снизить режим Turbo Boost."));
                }
                DrawAdviceBox("СОВЕТ", doneTips);

                if (!isProGaming)
                {
                    OfferQuickTempClean();
                }

                Pause();
                return;
            }

            Console.ForegroundColor = Accent;
            Console.WriteLine("\n  Будут применены следующие безопасные правки:");
            Console.ResetColor();
            for (int i = 0; i < checks.Count; i++)
            {
                if (!checks[i].Passed && checks[i].ApplyFix != null)
                {
                    Console.WriteLine("    • " + checks[i].FixDescription);
                }
            }

            List<AdviceItem> applyTips = new List<AdviceItem>();
            applyTips.Add(MakeTip("ЧТО НАЖАТЬ", ConsoleColor.Green, "Жми Y для применения. Программа сама сохранит исходное состояние в защищённый бэкап (откат в пункте [10])."));
            if (IsLaptopProtected() || HasModernStandby)
            {
                applyTips.Add(MakeTip("ЗАЩИТА СНА", ConsoleColor.Yellow, "Modern Standby (PCIe ASPM / USB) и параметры от батареи (DC) не затрагиваются."));
            }
            if (isProGaming && DetectedLaptop && ForceDesktopOverride)
            {
                applyTips.Add(MakeTip("ВНИМАНИЕ", ConsoleColor.Yellow, "Обнаружен ноутбук, но вы подтвердили режим DESKTOP — настройки ПК применяются по вашему выбору."));
            }
            DrawAdviceBox("СОВЕТ", applyTips);

            Console.Write("\n  Применить режим " + profileName + "? [Y/N]: ");
            if (!IsYesInput(Console.ReadLine()))
            {
                Console.WriteLine("  Отменено. Ничего не изменено.");
                Pause();
                return;
            }

            string bErr;
            if (!EnsureBackupWithAclPrompt(out bErr))
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("\n  Остановка: не удалось создать или проверить защищённый бэкап (" + bErr + ").");
                Console.ResetColor();
                Pause();
                return;
            }
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine("\n  Резервная копия проверена: " + BackupPath);
            Console.ResetColor();

            bool needsReboot = false;
            Console.WriteLine("\n  Применяю настройки...");
            for (int i = 0; i < checks.Count; i++)
            {
                if (!checks[i].Passed && checks[i].ApplyFix != null)
                {
                    try
                    {
                        checks[i].ApplyFix();
                        if (checks[i].NeedsReboot) needsReboot = true;
                        Console.ForegroundColor = ConsoleColor.Green;
                        Console.WriteLine("    [OK] " + checks[i].Name);
                        Console.ResetColor();
                    }
                    catch (Exception ex)
                    {
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine("    [ERR] " + checks[i].Name + ": " + ex.Message);
                        Console.ResetColor();
                    }
                }
            }

            Guid curScheme;
            if (TryGetActiveSchemeGuid(out curScheme))
            {
                TryApplyActiveScheme(curScheme);
            }

            if (!isProGaming)
            {
                OfferQuickTempClean();
            }

            Console.WriteLine("\n  Повторная проверка системы...");
            Thread.Sleep(500);
            Console.Clear();
            PrintHeader("ИТОГ РЕЖИМА " + profileName + "  //  " + devTag);

            List<CheckItem> afterChecks = isProGaming ? RunProGamingChecks() : RunBaselineChecks();
            int newScore = PrintAuditResults(afterChecks);

            Console.WriteLine();
            WriteBoxTop(ConsoleColor.Green);
            WriteBoxCenter(string.Format("РЕЗУЛЬТАТ ({0}):  {1} / {2}", profileName, newScore, afterChecks.Count), ConsoleColor.Green, ConsoleColor.White);
            WriteBoxCenter(isProGaming ? "Система настроена под игры — приятной игры!" : "Базовая оптимизация завершена!", ConsoleColor.Green, ConsoleColor.Green);
            WriteBoxBottom(ConsoleColor.Green);

            List<AdviceItem> postTips = new List<AdviceItem>();
            if (needsReboot)
            {
                postTips.Add(MakeTip("ПЕРЕЗАГРУЗКА", ConsoleColor.Yellow, "Перезагрузи компьютер один раз, чтобы все новые настройки вступили в силу."));
            }
            if (isProGaming && IsLaptop)
            {
                postTips.Add(MakeTip("НАГРЕВ", Accent, "Если процессор греется выше 90 C в играх, зайди в пункт [9] для управления Turbo Boost."));
            }
            if (postTips.Count > 0)
            {
                DrawAdviceBox("ЧТО СДЕЛАТЬ ДАЛЬШЕ", postTips);
            }

            Pause();
        }

        static void OfferQuickTempClean()
        {
            Console.Write("\n  Заодно очистить старые временные файлы (>24 ч. в Temp)? [Y/N]: ");
            if (IsYesInput(Console.ReadLine()))
            {
                long freedBytes = 0;
                int deletedFiles = 0;
                DateTime cutoff = DateTime.UtcNow.AddHours(-24);
                string userTemp = GetSafeUserTempDir();
                if (!string.IsNullOrEmpty(userTemp))
                {
                    CleanFolderSafe(userTemp, cutoff, ref freedBytes, ref deletedFiles);
                }
                CleanFolderSafe(WindowsTempDir, cutoff, ref freedBytes, ref deletedFiles);
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine(string.Format("  Очищено файлов: {0}, освобождено: {1:F1} МБ.", deletedFiles, freedBytes / 1048576.0));
                Console.ResetColor();
            }
        }

        // --- РЕЖИМ 1: BASELINE (5 проверенных пунктов) ---
        static List<CheckItem> RunBaselineChecks()
        {
            List<CheckItem> list = new List<CheckItem>();
            Guid scheme;
            bool hasScheme = TryGetActiveSchemeGuid(out scheme);

            uint hddVal = 0;
            bool hddOk = hasScheme && TryReadPowerIndex(scheme, GUID_SUB_HDD, GUID_SET_HDD, true, out hddVal);
            list.Add(new CheckItem
            {
                Name = "Отключение дисков (от сети)",
                Passed = (!hddOk || hddVal == 0),
                CurrentState = (!hddOk ? "Недоступно (пропуск)" : (hddVal == 0 ? "Никогда" : (hddVal + " сек."))),
                FixDescription = "Выставить отключение дисков на «Никогда» при работе от сети",
                ApplyFix = hddOk ? (Action)delegate { WritePowerAcOrThrow(scheme, GUID_SUB_HDD, GUID_SET_HDD, 0); } : null
            });

            int gdvr1 = GetRegInt(RegistryHive.CurrentUser, REG_GDVR1, "GameDVR_Enabled", 1);
            int gdvr2 = GetRegInt(RegistryHive.CurrentUser, REG_GDVR2, "AppCaptureEnabled", 0);
            list.Add(new CheckItem
            {
                Name = "Фоновая запись Xbox GameDVR",
                Passed = (gdvr1 == 0 && gdvr2 == 0),
                CurrentState = (gdvr1 == 0 && gdvr2 == 0 ? "Отключена" : "Активна"),
                FixDescription = "Отключить фоновую запись экрана Xbox GameDVR",
                ApplyFix = delegate
                {
                    SetRegInt(RegistryHive.CurrentUser, REG_GDVR1, "GameDVR_Enabled", 0);
                    SetRegInt(RegistryHive.CurrentUser, REG_GDVR2, "AppCaptureEnabled", 0);
                }
            });

            int transp = GetRegInt(RegistryHive.CurrentUser, REG_PERS, "EnableTransparency", 1);
            list.Add(new CheckItem
            {
                Name = "Эффекты прозрачности интерфейса",
                Passed = (transp == 0),
                CurrentState = (transp == 0 ? "Отключены" : "Включены"),
                FixDescription = "Отключить прозрачность окон Windows (применяется сразу)",
                ApplyFix = delegate
                {
                    SetRegInt(RegistryHive.CurrentUser, REG_PERS, "EnableTransparency", 0);
                    NotifyThemeChanged();
                }
            });

            bool cdmClean = AreCdmSuggestionsDisabled();
            list.Add(new CheckItem
            {
                Name = "Рекомендации и реклама в Windows",
                Passed = cdmClean,
                CurrentState = (cdmClean ? "Отключены" : "Включены"),
                FixDescription = "Убрать рекламные предложения и всплывающие советы в меню Пуск и Параметрах",
                ApplyFix = delegate { DisableCdmSuggestions(); }
            });

            int adId = GetRegInt(RegistryHive.CurrentUser, REG_ADINFO, "Enabled", 1);
            int tailored = GetRegInt(RegistryHive.CurrentUser, REG_PRIVACY, "TailoredExperiencesWithDiagnosticDataEnabled", 1);
            list.Add(new CheckItem
            {
                Name = "Рекламный ID и персонализация",
                Passed = (adId == 0 && tailored == 0),
                CurrentState = (adId == 0 && tailored == 0 ? "Отключены" : "Активны"),
                FixDescription = "Отключить рекламный идентификатор и персонализацию на основе диагностики",
                ApplyFix = delegate
                {
                    SetRegInt(RegistryHive.CurrentUser, REG_ADINFO, "Enabled", 0);
                    SetRegInt(RegistryHive.CurrentUser, REG_PRIVACY, "TailoredExperiencesWithDiagnosticDataEnabled", 0);
                }
            });

            return list;
        }

        // --- РЕЖИМ 2: PRO GAMING (только 100% проверенные твики, без HAGS/MMCSS) ---
        static List<CheckItem> RunProGamingChecks()
        {
            List<CheckItem> list = new List<CheckItem>();
            Guid scheme;
            bool hasScheme = TryGetActiveSchemeGuid(out scheme);

            // USB и PCIe ASPM трогаем только на настольном ПК без Modern Standby (S0ix)
            if (!IsLaptopProtected() && !HasModernStandby)
            {
                uint usbVal = 0;
                bool usbOk = hasScheme && TryReadPowerIndex(scheme, GUID_SUB_USB, GUID_SET_USB, true, out usbVal);
                list.Add(new CheckItem
                {
                    Name = "Сон USB-портов (ПК от сети)",
                    Passed = (!usbOk || usbVal == 0),
                    CurrentState = (!usbOk ? "Недоступно (пропуск)" : (usbVal == 0 ? "Отключён" : "Включён")),
                    FixDescription = "Отключить временное отключение USB-портов (убирает задержку пробуждения периферии)",
                    ApplyFix = usbOk ? (Action)delegate { WritePowerAcOrThrow(scheme, GUID_SUB_USB, GUID_SET_USB, 0); } : null
                });

                uint pcieVal = 0;
                bool pcieOk = hasScheme && TryReadPowerIndex(scheme, GUID_SUB_PCIE, GUID_SET_PCIE, true, out pcieVal);
                list.Add(new CheckItem
                {
                    Name = "Энергосбережение PCIe (ПК от сети)",
                    Passed = (!pcieOk || pcieVal == 0),
                    CurrentState = (!pcieOk ? "Недоступно (пропуск)" : (pcieVal == 0 ? "Отключено" : "Включено")),
                    FixDescription = "Отключить энергосбережение шины PCIe ASPM на настольном ПК",
                    ApplyFix = pcieOk ? (Action)delegate { WritePowerAcOrThrow(scheme, GUID_SUB_PCIE, GUID_SET_PCIE, 0); } : null
                });
            }

            uint hddVal = 0;
            bool hddOk = hasScheme && TryReadPowerIndex(scheme, GUID_SUB_HDD, GUID_SET_HDD, true, out hddVal);
            list.Add(new CheckItem
            {
                Name = "Отключение дисков (от сети)",
                Passed = (!hddOk || hddVal == 0),
                CurrentState = (!hddOk ? "Недоступно (пропуск)" : (hddVal == 0 ? "Никогда" : (hddVal + " сек."))),
                FixDescription = "Выставить отключение дисков на «Никогда» при работе от сети",
                ApplyFix = hddOk ? (Action)delegate { WritePowerAcOrThrow(scheme, GUID_SUB_HDD, GUID_SET_HDD, 0); } : null
            });

            int gmode = GetRegInt(RegistryHive.CurrentUser, REG_GAMEBAR, "AutoGameModeEnabled", 1);
            list.Add(new CheckItem
            {
                Name = "Игровой режим Windows (Game Mode)",
                Passed = (gmode == 1),
                CurrentState = (gmode == 1 ? "Включён" : "Отключён"),
                FixDescription = "Включить штатный Игровой режим Windows",
                ApplyFix = delegate { SetRegInt(RegistryHive.CurrentUser, REG_GAMEBAR, "AutoGameModeEnabled", 1); }
            });

            int gdvr1 = GetRegInt(RegistryHive.CurrentUser, REG_GDVR1, "GameDVR_Enabled", 1);
            int gdvr2 = GetRegInt(RegistryHive.CurrentUser, REG_GDVR2, "AppCaptureEnabled", 0);
            list.Add(new CheckItem
            {
                Name = "Фоновая запись Xbox GameDVR",
                Passed = (gdvr1 == 0 && gdvr2 == 0),
                CurrentState = (gdvr1 == 0 && gdvr2 == 0 ? "Отключена" : "Активна"),
                FixDescription = "Отключить фоновую запись игр Xbox GameDVR",
                ApplyFix = delegate
                {
                    SetRegInt(RegistryHive.CurrentUser, REG_GDVR1, "GameDVR_Enabled", 0);
                    SetRegInt(RegistryHive.CurrentUser, REG_GDVR2, "AppCaptureEnabled", 0);
                }
            });

            int transp = GetRegInt(RegistryHive.CurrentUser, REG_PERS, "EnableTransparency", 1);
            bool cdmClean = AreCdmSuggestionsDisabled();
            int adId = GetRegInt(RegistryHive.CurrentUser, REG_ADINFO, "Enabled", 1);
            int tailored = GetRegInt(RegistryHive.CurrentUser, REG_PRIVACY, "TailoredExperiencesWithDiagnosticDataEnabled", 1);
            bool uiClean = (transp == 0 && cdmClean && adId == 0 && tailored == 0);
            list.Add(new CheckItem
            {
                Name = "Прозрачность и реклама Windows",
                Passed = uiClean,
                CurrentState = (uiClean ? "Отключены" : "Частично активны"),
                FixDescription = "Отключить прозрачность окон, рекламные советы и рекламный ID Windows",
                ApplyFix = delegate
                {
                    SetRegInt(RegistryHive.CurrentUser, REG_PERS, "EnableTransparency", 0);
                    DisableCdmSuggestions();
                    SetRegInt(RegistryHive.CurrentUser, REG_ADINFO, "Enabled", 0);
                    SetRegInt(RegistryHive.CurrentUser, REG_PRIVACY, "TailoredExperiencesWithDiagnosticDataEnabled", 0);
                    NotifyThemeChanged();
                }
            });

            if (!IsLaptopProtected())
            {
                int fboot = GetRegInt(RegistryHive.LocalMachine, REG_FBOOT, "HiberbootEnabled", 0);
                list.Add(new CheckItem
                {
                    Name = "Быстрый запуск (Fast Startup)",
                    Passed = (fboot == 0),
                    CurrentState = (fboot == 0 ? "Отключён" : "Включён"),
                    FixDescription = "Отключить «Быстрый запуск» для чистой перезагрузки ядра и драйверов",
                    NeedsReboot = true,
                    ApplyFix = delegate { SetRegInt(RegistryHive.LocalMachine, REG_FBOOT, "HiberbootEnabled", 0); }
                });
            }
            else
            {
                bool unhidden = IsBoostSettingUnhidden();
                list.Add(new CheckItem
                {
                    Name = "Меню режима буста ЦП (ноутбук)",
                    Passed = unhidden,
                    CurrentState = (unhidden ? "Открыто" : "Скрыто Windows"),
                    FixDescription = "Официально открыть скрытую настройку Turbo Boost (Win32 API, управление в [9])",
                    ApplyFix = delegate { UnhideBoostSettingOrThrow(); }
                });
            }

            return list;
        }

        static void UnhideBoostSettingOrThrow()
        {
            Guid sub = GUID_SUB_CPU;
            Guid set = GUID_SET_BOOST;
            uint curAttrs = PowerReadSettingAttributes(ref sub, ref set);
            uint newAttrs = curAttrs & ~POWER_ATTRIBUTE_HIDE;
            uint err = PowerWriteSettingAttributes(ref sub, ref set, newAttrs);
            if (err != 0)
            {
                throw new InvalidOperationException("PowerWriteSettingAttributes вернул код ошибки " + err);
            }
        }

        static void NotifyThemeChanged()
        {
            try
            {
                UIntPtr res;
                SendMessageTimeout(new IntPtr(0xffff), 0x001A, UIntPtr.Zero, "ImmersiveColorSet", 0x0002, 1000, out res);
            }
            catch { }
        }

        static bool AreCdmSuggestionsDisabled()
        {
            for (int i = 0; i < CdmKeys.Length; i++)
            {
                if (GetRegInt(RegistryHive.CurrentUser, REG_CDM, CdmKeys[i], 1) != 0)
                    return false;
            }
            return true;
        }

        static void DisableCdmSuggestions()
        {
            for (int i = 0; i < CdmKeys.Length; i++)
            {
                SetRegInt(RegistryHive.CurrentUser, REG_CDM, CdmKeys[i], 0);
            }
        }

        static int PrintAuditResults(List<CheckItem> checks)
        {
            int score = 0;
            for (int i = 0; i < checks.Count; i++) if (checks[i].Passed) score++;

            double ratio = checks.Count > 0 ? ((double)score / checks.Count) : 0;
            ConsoleColor scoreCol = (ratio >= 0.8 ? ConsoleColor.Green : (ratio >= 0.5 ? ConsoleColor.Yellow : ConsoleColor.Red));

            int barLen = 20;
            int filled = (int)Math.Round(ratio * barLen);

            Console.Write("  ОЦЕНКА:  [");
            Console.ForegroundColor = scoreCol;
            Console.Write(new string(CH_BLOCK, filled));
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.Write(new string(CH_SHADE, barLen - filled));
            Console.ResetColor();
            Console.Write("]  ");
            Console.ForegroundColor = scoreCol;
            Console.WriteLine(string.Format("{0} / {1}\n", score, checks.Count));
            Console.ResetColor();

            for (int i = 0; i < checks.Count; i++)
            {
                CheckItem c = checks[i];
                Console.ForegroundColor = c.Passed ? ConsoleColor.Green : ConsoleColor.Yellow;
                Console.Write(c.Passed ? "  [OK] " : "  [!]  ");
                Console.ResetColor();
                Console.WriteLine(string.Format("{0,-38} -> {1}", c.Name, c.CurrentState));
            }
            return score;
        }

        static void CheckExtraWarnings()
        {
            string bcd = RunCmd(ExeBcdEdit, "/enum {current}");
            if (Regex.IsMatch(bcd, @"(?mi)^\s*(useplatformclock|disabledynamictick|useplatformtick)\s+(yes|true|1|да)\b") ||
                Regex.IsMatch(bcd, @"(?mi)^\s*tscsyncpolicy\s+(legacy|enhanced)\b"))
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("\n  [ВНИМАНИЕ] В загрузчике bcdedit найдены сторонние флаги таймеров (useplatformclock/disabledynamictick/useplatformtick/tscsyncpolicy)!");
                Console.ResetColor();
            }

            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(@"root\Microsoft\Windows\DeviceGuard", "SELECT VirtualizationBasedSecurityStatus FROM Win32_DeviceGuard"))
                using (ManagementObjectCollection col = s.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            if (mo["VirtualizationBasedSecurityStatus"] != null && Convert.ToInt32(mo["VirtualizationBasedSecurityStatus"]) == 2)
                            {
                                Console.ForegroundColor = ConsoleColor.Yellow;
                                Console.WriteLine("\n  [ИНФО] Включена изоляция ядра (VBS/HVCI) — при желании отключается вручную в Безопасности Windows.");
                                Console.ResetColor();
                            }
                        }
                    }
                }
            }
            catch { }
        }

        // ==================== [2] ДИСКИ И SMART SSD ====================
        static void MenuDisksAndSmart()
        {
            Console.Clear();
            PrintHeader("ДИСКИ, СВОБОДНОЕ МЕСТО И SMART SSD");

            Console.ForegroundColor = Accent;
            Console.WriteLine("  Логические диски:");
            Console.ResetColor();

            bool lowSpace = false;
            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                try
                {
                    if (d.IsReady && d.DriveType == DriveType.Fixed)
                    {
                        double totalGb = d.TotalSize / 1073741824.0;
                        double freeGb = d.AvailableFreeSpace / 1073741824.0;
                        double pct = (freeGb / totalGb) * 100.0;
                        if (pct < 15.0) lowSpace = true;
                        Console.ForegroundColor = (pct < 15.0 ? ConsoleColor.Red : ConsoleColor.Green);
                        Console.WriteLine(string.Format("    {0,-4} Свободно: {1,6:F1} ГБ / {2,6:F1} ГБ ({3:F1}%)", d.Name, freeGb, totalGb, pct));
                        Console.ResetColor();
                    }
                }
                catch { }
            }

            Console.ForegroundColor = Accent;
            Console.WriteLine("\n  Статус TRIM:");
            Console.ResetColor();
            int trimDisabled = GetRegInt(RegistryHive.LocalMachine, REG_FS, "NtfsDisableDeleteNotify", 0);
            bool trimOn = (trimDisabled == 0);
            Console.ForegroundColor = trimOn ? ConsoleColor.Green : ConsoleColor.Red;
            Console.WriteLine("    NTFS TRIM: " + (trimOn ? "Включён (норма)" : "Отключён (код " + trimDisabled + ")"));
            Console.ResetColor();

            Console.ForegroundColor = Accent;
            Console.WriteLine("\n  Здоровье и датчики SMART:");
            Console.ResetColor();
            string smartOut = RunCmd(ExePowerShell, "-NoProfile -Command \"Get-PhysicalDisk | Select-Object DeviceId,FriendlyName,MediaType,HealthStatus | Format-Table -AutoSize | Out-String -Width 220; Get-PhysicalDisk | Get-StorageReliabilityCounter | Select-Object DeviceId,Temperature,Wear,PowerOnHours,ReadErrorsUncorrected,WriteErrorsUncorrected | Format-Table -AutoSize | Out-String -Width 220\"");
            Console.WriteLine(TrimLinesRight(smartOut));

            List<AdviceItem> tips = new List<AdviceItem>();
            if (lowSpace)
            {
                tips.Add(MakeTip("МЕСТО НА ДИСКЕ", ConsoleColor.Red, "На одном из дисков осталось меньше 15% места. Освободи хотя бы 15-20%, иначе SSD начнёт терять скорость."));
            }
            else
            {
                tips.Add(MakeTip("МЕСТО НА ДИСКЕ", ConsoleColor.Green, "Свободного места достаточно. Старайся не забивать системный SSD больше чем на 80-85%."));
            }
            if (trimOn)
            {
                tips.Add(MakeTip("TRIM ДЛЯ SSD", ConsoleColor.Green, "Всё отлично: TRIM на NTFS активен, менять ничего не нужно."));
            }
            else
            {
                tips.Add(MakeTip("TRIM ДЛЯ SSD", ConsoleColor.Red, "TRIM отключён! Включи его командой в cmd (от администратора): fsutil behavior set DisableDeleteNotify 0"));
            }
            tips.Add(MakeTip("НА ЧТО СМОТРЕТЬ", Accent, "Норма для здорового диска: HealthStatus = Healthy, ошибки чтения/записи = 0, температура в простое ниже 50-55 C."));
            DrawAdviceBox("СОВЕТ", tips);

            Pause();
        }

        // ==================== [3] СИСТЕМА И ПОЛНЫЙ ОТЧЁТ (.TXT) ====================
        static void MenuSystemInfo()
        {
            while (true)
            {
                Console.Clear();
                PrintHeader("ИНФОРМАЦИЯ О СИСТЕМЕ И ЭКСПОРТ ОТЧЁТА");

                int maxHz = 0;
                double uptimeDays = 0;

                Console.WriteLine("  Система:      " + GetWindowsFullLabel());

                try
                {
                    using (ManagementObjectSearcher cpuS = new ManagementObjectSearcher("SELECT Name, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed FROM Win32_Processor"))
                    using (ManagementObjectCollection col = cpuS.Get())
                    {
                        foreach (ManagementObject mo in col)
                        {
                            using (mo)
                            {
                                Console.WriteLine(string.Format("  Процессор:    {0} ({1}C/{2}T, база {3} MHz)", (mo["Name"] ?? "").ToString().Trim(), mo["NumberOfCores"], mo["NumberOfLogicalProcessors"], mo["MaxClockSpeed"]));
                            }
                        }
                    }
                }
                catch { }

                try
                {
                    using (ManagementObjectSearcher mbS = new ManagementObjectSearcher("SELECT Manufacturer, Product FROM Win32_BaseBoard"))
                    using (ManagementObjectCollection col = mbS.Get())
                    {
                        foreach (ManagementObject mo in col)
                        {
                            using (mo) { Console.WriteLine(string.Format("  Плата:        {0} {1}", mo["Manufacturer"], mo["Product"])); }
                        }
                    }
                }
                catch { }

                try
                {
                    using (ManagementObjectSearcher gpuS = new ManagementObjectSearcher("SELECT Name, DriverVersion, CurrentRefreshRate, CurrentHorizontalResolution, CurrentVerticalResolution FROM Win32_VideoController"))
                    using (ManagementObjectCollection col = gpuS.Get())
                    {
                        foreach (ManagementObject mo in col)
                        {
                            using (mo)
                            {
                                int w = mo["CurrentHorizontalResolution"] != null ? Convert.ToInt32(mo["CurrentHorizontalResolution"]) : 0;
                                int h = mo["CurrentVerticalResolution"] != null ? Convert.ToInt32(mo["CurrentVerticalResolution"]) : 0;
                                int hz = mo["CurrentRefreshRate"] != null ? Convert.ToInt32(mo["CurrentRefreshRate"]) : 0;
                                if (hz > maxHz) maxHz = hz;
                                string modeTxt = (w > 0 && h > 0 && hz > 0) ? string.Format("{0}x{1} @ {2} Hz", w, h, hz) : "Экран не подключён";
                                Console.WriteLine(string.Format("  Видеокарта:   {0}", mo["Name"]));
                                Console.WriteLine(string.Format("  Драйвер GPU:  {0} | Режим: {1}", mo["DriverVersion"], modeTxt));
                            }
                        }
                    }
                }
                catch { }

                try
                {
                    using (ManagementObjectSearcher osS = new ManagementObjectSearcher("SELECT TotalVisibleMemorySize, FreePhysicalMemory, LastBootUpTime FROM Win32_OperatingSystem"))
                    using (ManagementObjectCollection col = osS.Get())
                    {
                        foreach (ManagementObject mo in col)
                        {
                            using (mo)
                            {
                                double tot = Convert.ToDouble(mo["TotalVisibleMemorySize"]) / 1048576.0;
                                double fre = Convert.ToDouble(mo["FreePhysicalMemory"]) / 1048576.0;
                                Console.WriteLine(string.Format("  ОЗУ:          Свободно {0:F1} ГБ из {1:F1} ГБ", fre, tot));
                                DateTime boot;
                                if (TryParseDmtf(mo["LastBootUpTime"], out boot))
                                {
                                    TimeSpan up = DateTime.Now - boot;
                                    uptimeDays = up.TotalDays;
                                    Console.WriteLine(string.Format("  Аптайм ОС:    {0} дн. {1} ч. {2} мин.", up.Days, up.Hours, up.Minutes));
                                }
                            }
                        }
                    }
                }
                catch { }

                try
                {
                    SYSTEM_POWER_STATUS sps;
                    if (GetSystemPowerStatus(out sps) && (sps.BatteryFlag & 128) == 0 && sps.BatteryFlag != 255)
                    {
                        string pctStr = (sps.BatteryLifePercent <= 100) ? (sps.BatteryLifePercent + "%") : "?";
                        string stText;
                        if (sps.ACLineStatus == 1)
                            stText = ((sps.BatteryFlag & 8) != 0) ? "От сети / Заряжается" : "От сети";
                        else if (sps.ACLineStatus == 0)
                            stText = "От батареи";
                        else
                            stText = "Неизвестно";

                        Console.ForegroundColor = Accent;
                        Console.WriteLine(string.Format("  Батарея:      Заряд {0} ({1})", pctStr, stText));
                        Console.ResetColor();
                    }
                }
                catch { }

                int hagsVal = GetRegInt(RegistryHive.LocalMachine, REG_HAGS, "HwSchMode", -1);
                string hagsTxt = (hagsVal == 2) ? "Включено" : (hagsVal == 1 ? "Отключено" : "Авто (Windows)");
                Console.WriteLine("  HAGS (GPU):   " + hagsTxt + "  |  Modern Standby (S0ix): " + (HasModernStandby ? "Да" : "Нет"));

                List<AdviceItem> tips = new List<AdviceItem>();
                if (maxHz > 0 && maxHz <= 60)
                {
                    tips.Add(MakeTip("ЭКРАН", ConsoleColor.Yellow, "Сейчас стоит 60 Гц. Если твой монитор поддерживает 120/144/165+ Гц — включи их в Параметрах дисплея Windows."));
                }
                else if (maxHz > 60)
                {
                    tips.Add(MakeTip("ЭКРАН", ConsoleColor.Green, "Высокая герцовка экрана (" + maxHz + " Гц) уже активна — тут всё настроено правильно."));
                }
                if (uptimeDays >= 3.0)
                {
                    tips.Add(MakeTip("АПТАЙМ", ConsoleColor.Yellow, "Система не перезагружалась больше 3 дней — сделай обычную «Перезагрузку», чтобы обновить кэш и драйверы."));
                }
                tips.Add(MakeTip("ОТЧЁТ В ФАЙЛ", ConsoleColor.Cyan, "Нажми [1], чтобы сохранить все данные ПК (BIOS, ОЗУ, диски, реестр) в .txt на Рабочий стол для диагностики."));
                DrawAdviceBox("СОВЕТ", tips);

                Console.WriteLine();
                Console.Write("    ");
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.Write("[1]");
                Console.ResetColor();
                Console.WriteLine("  Сохранить полный отчёт ПК в .txt (на Рабочий стол)");
                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.WriteLine("    [0]  Назад в меню");
                Console.ResetColor();

                Console.ForegroundColor = Accent;
                Console.Write("\n  Выбор > ");
                Console.ResetColor();
                string rawCh = Console.ReadLine();
                if (rawCh == null) return;
                string ch = rawCh.Trim();

                if (ch == "1")
                {
                    ExportFullReport();
                }
                else
                {
                    return;
                }
            }
        }

        static void ExportFullReport()
        {
            Console.Clear();
            PrintHeader("ЭКСПОРТ ПОЛНОГО ОТЧЁТА СИСТЕМЫ (.TXT)");
            Console.WriteLine("  Собираю полную конфигурацию железа, Windows, сети, SMART и реестра...\n");

            StringBuilder sb = new StringBuilder();
            bool detLap = DetectedLaptop;
            int totalSteps = 10;

            DrawProgressBar(1, totalSteps, "Сбор данных об ОС и аптайме...");
            sb.AppendLine("========================================================================");
            sb.AppendLine("   OPTIMIZER by DERRTY " + VERSION + "  —  ПОЛНЫЙ ДИАГНОСТИЧЕСКИЙ ОТЧЁТ ПК");
            sb.AppendLine("========================================================================");
            sb.AppendLine("Дата создания:    " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("Имя ПК:           " + Environment.MachineName);
            sb.AppendLine("Пользователь:     " + Environment.UserName);
            sb.AppendLine("Тип устройства:   " + (detLap ? "Ноутбук" : "ПК") + " | Modern Standby (S0ix): " + (HasModernStandby ? "Да" : "Нет"));
            sb.AppendLine();

            sb.AppendLine("=== [1] ОПЕРАЦИОННАЯ СИСТЕМА ===");
            bool rb1 = RegKeyExists(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending");
            bool rb2 = RegKeyExists(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired");

            List<ProcMemInfo> procSnap = CaptureProcessMemorySnapshot();
            sb.AppendLine("Система:          " + GetWindowsFullLabel());
            sb.AppendLine("Архитектура:      " + (Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit"));
            sb.AppendLine(string.Format("Процессов:        {0} | Ожидание перезагрузки: CBS={1}, WU={2}", procSnap.Count, rb1, rb2));
            try
            {
                using (ManagementObjectSearcher osS = new ManagementObjectSearcher("SELECT Caption, TotalVisibleMemorySize, FreePhysicalMemory, LastBootUpTime, InstallDate FROM Win32_OperatingSystem"))
                using (ManagementObjectCollection col = osS.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            double tot = Convert.ToDouble(mo["TotalVisibleMemorySize"]) / 1048576.0;
                            double fre = Convert.ToDouble(mo["FreePhysicalMemory"]) / 1048576.0;
                            sb.AppendLine("Издание WMI:      " + mo["Caption"]);
                            sb.AppendLine(string.Format("ОЗУ (своб/всего): {0:F2} ГБ / {1:F2} ГБ", fre, tot));
                            DateTime boot;
                            if (TryParseDmtf(mo["LastBootUpTime"], out boot))
                            {
                                TimeSpan up = DateTime.Now - boot;
                                sb.AppendLine(string.Format("Последняя загр.:  {0:yyyy-MM-dd HH:mm:ss} (Аптайм: {1} дн. {2} ч. {3} мин.)", boot, up.Days, up.Hours, up.Minutes));
                            }
                            DateTime inst;
                            if (TryParseDmtf(mo["InstallDate"], out inst))
                            {
                                sb.AppendLine(string.Format("Дата установки:   {0:yyyy-MM-dd HH:mm:ss}", inst));
                            }
                        }
                    }
                }
            }
            catch (Exception ex) { sb.AppendLine("Ошибка WMI OS: " + ex.Message); }
            sb.AppendLine();

            DrawProgressBar(2, totalSteps, "Сбор данных о CPU, плате, BIOS, ОЗУ и GPU...");
            sb.AppendLine("=== [2] ЖЕЛЕЗО (CPU / ПЛАТА / BIOS / ОЗУ / GPU) ===");
            try
            {
                using (ManagementObjectSearcher cpuS = new ManagementObjectSearcher("SELECT Name, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed, SocketDesignation, L2CacheSize, L3CacheSize FROM Win32_Processor"))
                using (ManagementObjectCollection col = cpuS.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            sb.AppendLine(string.Format("CPU:              {0}", (mo["Name"] ?? "").ToString().Trim()));
                            sb.AppendLine(string.Format("  Ядра/потоки:    {0}C / {1}T | База: {2} MHz | Сокет: {3}", mo["NumberOfCores"], mo["NumberOfLogicalProcessors"], mo["MaxClockSpeed"], mo["SocketDesignation"]));
                            sb.AppendLine(string.Format("  Кэш L2 / L3:    {0} КБ / {1} КБ", mo["L2CacheSize"], mo["L3CacheSize"]));
                        }
                    }
                }
            }
            catch { }

            try
            {
                using (ManagementObjectSearcher mbS = new ManagementObjectSearcher("SELECT Manufacturer, Product, Version FROM Win32_BaseBoard"))
                using (ManagementObjectCollection col = mbS.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            sb.AppendLine(string.Format("Материнская пл.:  {0} {1} (Rev: {2})", mo["Manufacturer"], mo["Product"], mo["Version"]));
                        }
                    }
                }
            }
            catch { }

            try
            {
                using (ManagementObjectSearcher biosS = new ManagementObjectSearcher("SELECT Manufacturer, SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS"))
                using (ManagementObjectCollection col = biosS.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            DateTime bd;
                            string bDate = TryParseDmtf(mo["ReleaseDate"], out bd) ? bd.ToString("yyyy-MM-dd") : "?";
                            sb.AppendLine(string.Format("BIOS:             {0} | Версия: {1} | Дата: {2}", mo["Manufacturer"], mo["SMBIOSBIOSVersion"], bDate));
                        }
                    }
                }
            }
            catch { }

            sb.AppendLine("Планки ОЗУ:");
            try
            {
                using (ManagementObjectSearcher ramS = new ManagementObjectSearcher("SELECT DeviceLocator, Capacity, Speed, ConfiguredClockSpeed, Manufacturer, PartNumber, ConfiguredVoltage FROM Win32_PhysicalMemory"))
                using (ManagementObjectCollection col = ramS.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            double gb = Convert.ToDouble(mo["Capacity"]) / 1073741824.0;
                            object clk = mo["ConfiguredClockSpeed"] ?? mo["Speed"];
                            string mfg = (mo["Manufacturer"] ?? "?").ToString().Trim();
                            string pn  = (mo["PartNumber"] ?? "?").ToString().Trim();
                            sb.AppendLine(string.Format("  [{0}] {1:F0} ГБ | {2} MHz | {3} | PN: {4} | Volt(mV): {5}", mo["DeviceLocator"], gb, clk, mfg, pn, mo["ConfiguredVoltage"]));
                        }
                    }
                }
            }
            catch { }

            sb.AppendLine("Видеоадаптеры:");
            try
            {
                using (ManagementObjectSearcher gpuS = new ManagementObjectSearcher("SELECT Name, DriverVersion, DriverDate, CurrentHorizontalResolution, CurrentVerticalResolution, CurrentRefreshRate FROM Win32_VideoController"))
                using (ManagementObjectCollection col = gpuS.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            DateTime dd;
                            string dDate = TryParseDmtf(mo["DriverDate"], out dd) ? dd.ToString("yyyy-MM-dd") : "?";
                            sb.AppendLine(string.Format("  {0}", mo["Name"]));
                            sb.AppendLine(string.Format("    Драйвер: {0} (от {1}) | Режим: {2}x{3} @ {4} Hz", mo["DriverVersion"], dDate, mo["CurrentHorizontalResolution"], mo["CurrentVerticalResolution"], mo["CurrentRefreshRate"]));
                        }
                    }
                }
            }
            catch { }

            try
            {
                SYSTEM_POWER_STATUS sps;
                if (GetSystemPowerStatus(out sps) && (sps.BatteryFlag & 128) == 0 && sps.BatteryFlag != 255)
                {
                    string pctStr = (sps.BatteryLifePercent <= 100) ? (sps.BatteryLifePercent + "%") : "?";
                    string stText = (sps.ACLineStatus == 1)
                        ? (((sps.BatteryFlag & 8) != 0) ? "От сети / Заряжается" : "От сети")
                        : (sps.ACLineStatus == 0 ? "От батареи" : "Неизвестно");
                    sb.AppendLine(string.Format("Питание/Батарея:  Заряд {0} ({1})", pctStr, stText));
                }
            }
            catch { }
            sb.AppendLine();

            DrawProgressBar(3, totalSteps, "Сбор данных о дисках, SMART, TRIM и подкачке...");
            sb.AppendLine("=== [3] НАКОПИТЕЛИ, SMART, TRIM И ФАЙЛ ПОДКАЧКИ ===");
            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                try
                {
                    if (d.IsReady && d.DriveType == DriveType.Fixed)
                    {
                        double tot = d.TotalSize / 1073741824.0;
                        double fre = d.AvailableFreeSpace / 1073741824.0;
                        double pct = (fre / tot) * 100.0;
                        sb.AppendLine(string.Format("  {0,-4} [{1}] Свободно: {2:F1} ГБ / {3:F1} ГБ ({4:F1}%)", d.Name, d.DriveFormat, fre, tot, pct));
                    }
                }
                catch { }
            }
            sb.AppendLine("NTFS NtfsDisableDeleteNotify: " + GetRegRaw(RegistryHive.LocalMachine, REG_FS, "NtfsDisableDeleteNotify"));
            sb.AppendLine("Физические диски и SMART:");
            sb.AppendLine(TrimLinesRight(RunCmd(ExePowerShell, "-NoProfile -Command \"Get-PhysicalDisk | Select-Object DeviceId,FriendlyName,MediaType,BusType,HealthStatus,OperationalStatus | Format-Table -AutoSize | Out-String -Width 220; Get-PhysicalDisk | Get-StorageReliabilityCounter | Select-Object DeviceId,Temperature,Wear,PowerOnHours,ReadErrorsUncorrected,WriteErrorsUncorrected | Format-Table -AutoSize | Out-String -Width 220\"")));
            try
            {
                using (ManagementObjectSearcher csS = new ManagementObjectSearcher("SELECT AutomaticManagedPagefile FROM Win32_ComputerSystem"))
                using (ManagementObjectCollection col = csS.Get())
                {
                    foreach (ManagementObject mo in col) { using (mo) { sb.AppendLine("PageFile Auto:    " + mo["AutomaticManagedPagefile"]); } }
                }
                using (ManagementObjectSearcher pfS = new ManagementObjectSearcher("SELECT Name, AllocatedBaseSize, CurrentUsage, PeakUsage FROM Win32_PageFileUsage"))
                using (ManagementObjectCollection col = pfS.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo) { sb.AppendLine(string.Format("  {0} -> Выделено: {1} МБ | Текущ: {2} МБ | Пик: {3} МБ", mo["Name"], mo["AllocatedBaseSize"], mo["CurrentUsage"], mo["PeakUsage"])); }
                    }
                }
            }
            catch { }
            sb.AppendLine();

            DrawProgressBar(4, totalSteps, "Проверка аудита (Baseline и Pro Gaming)...");
            sb.AppendLine("=== [4] АУДИТ ОПТИМИЗАЦИИ WINDOWS ===");
            List<CheckItem> baseChecks = RunBaselineChecks();
            int baseScore = 0;
            for (int i = 0; i < baseChecks.Count; i++) if (baseChecks[i].Passed) baseScore++;
            sb.AppendLine(string.Format("Оценка BASELINE:   {0}/{1}", baseScore, baseChecks.Count));

            List<CheckItem> proChecks = RunProGamingChecks();
            int proScore = 0;
            for (int i = 0; i < proChecks.Count; i++) if (proChecks[i].Passed) proScore++;
            sb.AppendLine(string.Format("Оценка PRO GAMING: {0}/{1}", proScore, proChecks.Count));
            for (int i = 0; i < proChecks.Count; i++)
            {
                sb.AppendLine(string.Format("  [{0}] {1,-38} -> {2}", proChecks[i].Passed ? "OK" : "!!", proChecks[i].Name, proChecks[i].CurrentState));
            }
            sb.AppendLine();

            DrawProgressBar(5, totalSteps, "Чтение параметров загрузчика (bcdedit)...");
            sb.AppendLine("=== [5] ЗАГРУЗЧИК WINDOWS (BCDEDIT) ===");
            sb.AppendLine(RunCmd(ExeBcdEdit, "/enum {current}").Trim());
            sb.AppendLine();

            DrawProgressBar(6, totalSteps, "Сбор параметров реестра (графика, память, мышь)...");
            sb.AppendLine("=== [6] ГРАФИКА, ПАМЯТЬ И МЫШЬ ===");
            sb.AppendLine(string.Format("HAGS={0} | MPO_OverlayTestMode={1} | GameMode={2} | Transparency={3}",
                GetRegRaw(RegistryHive.LocalMachine, REG_HAGS, "HwSchMode"),
                GetRegRaw(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode"),
                GetRegRaw(RegistryHive.CurrentUser, REG_GAMEBAR, "AutoGameModeEnabled"),
                GetRegRaw(RegistryHive.CurrentUser, REG_PERS, "EnableTransparency")));
            sb.AppendLine(string.Format("GameDVR={0} | AppCapture={1} | PolicyDVR={2} | FastStartup={3}",
                GetRegRaw(RegistryHive.CurrentUser, REG_GDVR1, "GameDVR_Enabled"),
                GetRegRaw(RegistryHive.CurrentUser, REG_GDVR2, "AppCaptureEnabled"),
                GetRegRaw(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR"),
                GetRegRaw(RegistryHive.LocalMachine, REG_FBOOT, "HiberbootEnabled")));
            sb.AppendLine("WindowedOpt=" + GetRegRaw(RegistryHive.CurrentUser, @"Software\Microsoft\DirectX\UserGpuPreferences", "DirectXUserGlobalSettings"));
            sb.AppendLine(string.Format("Mouse: Speed(Accel)={0} | T1={1} | T2={2} | Sens={3}",
                GetRegRaw(RegistryHive.CurrentUser, @"Control Panel\Mouse", "MouseSpeed"),
                GetRegRaw(RegistryHive.CurrentUser, @"Control Panel\Mouse", "MouseThreshold1"),
                GetRegRaw(RegistryHive.CurrentUser, @"Control Panel\Mouse", "MouseThreshold2"),
                GetRegRaw(RegistryHive.CurrentUser, @"Control Panel\Mouse", "MouseSensitivity")));
            sb.AppendLine();

            DrawProgressBar(7, totalSteps, "Сбор параметров питания и буста ЦП...");
            sb.AppendLine("=== [7] ПИТАНИЕ И РЕЖИМ БУСТА ЦП ===");
            Guid actScheme;
            string sGuidStr = TryGetActiveSchemeGuid(out actScheme) ? actScheme.ToString() : "?";
            sb.AppendLine("Активная схема:   " + GetActivePowerSchemeName() + " (" + sGuidStr + ")");
            sb.AppendLine("AC (от сети):     " + FormatAcPowerStatus() + " | Boost=" + FormatBoostStatus(true));
            sb.AppendLine("DC (от батареи):  Boost=" + FormatBoostStatus(false));
            sb.AppendLine(string.Format("Меню буста Attributes: {0} (API=0x{1:X})", GetRegRaw(RegistryHive.LocalMachine, REG_BOOST, "Attributes"), ReadBoostAttributes()));
            sb.AppendLine();

            DrawProgressBar(8, totalSteps, "Проверка прерываний PCI (MSI Mode)...");
            sb.AppendLine("=== [8] РЕЖИМ ПРЕРЫВАНИЙ (MSI MODE) ===");
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT Name, PNPClass, PNPDeviceID FROM Win32_PnPEntity WHERE Status='OK'"))
                using (ManagementObjectCollection col = s.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            string id = mo["PNPDeviceID"] as string ?? "";
                            string cls = mo["PNPClass"] as string ?? "";
                            string name = mo["Name"] as string ?? "";
                            if (!id.StartsWith("PCI\\VEN_", StringComparison.OrdinalIgnoreCase)) continue;
                            if (cls != "Display" && cls != "Net" && cls != "HDC" && cls != "SCSIAdapter" && cls != "USB" && cls != "MEDIA") continue;
                            string baseP = @"SYSTEM\CurrentControlSet\Enum\" + id + @"\Device Parameters\Interrupt Management";
                            string msi = GetRegRaw(RegistryHive.LocalMachine, baseP + @"\MessageSignaledInterruptProperties", "MSISupported");
                            string pri = GetRegRaw(RegistryHive.LocalMachine, baseP + @"\Affinity Policy", "DevicePriority");
                            sb.AppendLine(string.Format("  [{0,-11}] {1} -> MSI={2} | Prio={3}", cls, name, msi, pri));
                        }
                    }
                }
            }
            catch { }
            sb.AppendLine();

            DrawProgressBar(9, totalSteps, "Сбор данных о сети, безопасности и службах...");
            sb.AppendLine("=== [9] СЕТЬ, БЕЗОПАСНОСТЬ И СЛУЖБЫ ===");
            try
            {
                foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus == OperationalStatus.Up && nic.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                    {
                        sb.AppendLine(string.Format("  Адаптер: {0} ({1}) | Скорость: {2} Мбит/с", nic.Name, nic.Description, nic.Speed / 1000000));
                    }
                }
            }
            catch { }
            sb.AppendLine("TCP Global:");
            sb.AppendLine(RunCmd(ExeNetsh, "int tcp show global").Trim());
            sb.AppendLine("VBS / Defender / Службы:");
            sb.AppendLine(TrimLinesRight(RunCmd(ExePowerShell, "-NoProfile -Command \"Get-CimInstance -ClassName Win32_DeviceGuard -Namespace 'root\\Microsoft\\Windows\\DeviceGuard' -EA 0 | Select-Object VirtualizationBasedSecurityStatus,SecurityServicesRunning | Format-List | Out-String -Width 220; Get-MpComputerStatus -EA 0 | Select-Object RealTimeProtectionEnabled,IsTamperProtected | Format-List | Out-String -Width 220; Get-Service SysMain,DiagTrack,WSearch,dmwappushservice,MapsBroker,Spooler,XboxGipSvc,XblGameSave,XboxNetApiSvc,W32Time -EA 0 | Select-Object Name,Status,StartType | Format-Table -AutoSize | Out-String -Width 220\"")));
            sb.AppendLine();

            DrawProgressBar(10, totalSteps, "Сбор автозагрузки и топ-15 процессов...");
            sb.AppendLine("=== [10] АВТОЗАГРУЗКА И ТОП-15 ПРОЦЕССОВ ПО ОЗУ ===");
            AppendStartupKey(sb, RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run", "HKCU");
            AppendStartupKey(sb, RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "HKLM");
            sb.AppendLine("Топ-15 процессов:");
            int lim = Math.Min(15, procSnap.Count);
            for (int i = 0; i < lim; i++)
            {
                double mb = procSnap[i].Bytes / 1048576.0;
                sb.AppendLine(string.Format("  {0,2}. {1,-30} {2,8:F1} МБ", i + 1, procSnap[i].Name, mb));
            }

            string fileName = "DERRTY_PC_Report_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".txt";
            string desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string targetDir = Directory.Exists(desktopDir) ? desktopDir : AppDomain.CurrentDomain.BaseDirectory;
            string fullPath = Path.Combine(targetDir, fileName);

            try
            {
                File.WriteAllText(fullPath, sb.ToString(), new UTF8Encoding(true));
                FileInfo fi = new FileInfo(fullPath);

                Console.WriteLine("\n");
                WriteBoxTop(ConsoleColor.Green);
                WriteBoxLeft("  ОТЧЁТ УСПЕШНО СОХРАНЁН!", ConsoleColor.Green, ConsoleColor.White);
                WriteBoxLeft("  Файл:   " + fileName, ConsoleColor.Green, ConsoleColor.Green);
                WriteBoxLeft("  Папка:  " + targetDir, ConsoleColor.Green, ConsoleColor.Gray);
                WriteBoxLeft(string.Format("  Размер: {0:F1} КБ", fi.Length / 1024.0), ConsoleColor.Green, ConsoleColor.Gray);
                WriteBoxBottom(ConsoleColor.Green);

                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.WriteLine("\n  Файл сохранён на Рабочий стол — открой его обычным двойным кликом.");
                Console.ResetColor();
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("\n  Ошибка сохранения файла: " + ex.Message);
                Console.ResetColor();
            }

            Pause();
        }

        static List<ProcMemInfo> CaptureProcessMemorySnapshot()
        {
            List<ProcMemInfo> list = new List<ProcMemInfo>();
            Process[] raw;
            try { raw = Process.GetProcesses(); }
            catch { return list; }

            for (int i = 0; i < raw.Length; i++)
            {
                using (Process p = raw[i])
                {
                    try
                    {
                        list.Add(new ProcMemInfo
                        {
                            Name = p.ProcessName,
                            Bytes = p.WorkingSet64
                        });
                    }
                    catch { }
                }
            }
            list.Sort(delegate(ProcMemInfo a, ProcMemInfo b) { return b.Bytes.CompareTo(a.Bytes); });
            return list;
        }

        static bool TryParseDmtf(object val, out DateTime dt)
        {
            dt = DateTime.MinValue;
            if (val == null) return false;
            try
            {
                dt = ManagementDateTimeConverter.ToDateTime(val.ToString());
                return true;
            }
            catch { return false; }
        }

        static void DrawProgressBar(int current, int total, string label)
        {
            int barWidth = 30;
            int filled = (int)Math.Round(((double)current / total) * barWidth);
            if (filled < 0) filled = 0;
            if (filled > barWidth) filled = barWidth;
            int pct = (int)Math.Round(((double)current / total) * 100.0);
            Console.Write("\r  [");
            Console.ForegroundColor = Accent;
            Console.Write(new string(CH_BLOCK, filled));
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.Write(new string(CH_SHADE, barWidth - filled));
            Console.ResetColor();
            Console.Write(string.Format("] {0,3}%  {1}", pct, PadFixed(label, 42)));
        }

        static void AppendStartupKey(StringBuilder sb, RegistryHive hive, string sub, string tag)
        {
            try
            {
                using (RegistryKey root = OpenBase(hive))
                using (RegistryKey k = root.OpenSubKey(sub))
                {
                    if (k == null) return;
                    foreach (string name in k.GetValueNames())
                    {
                        sb.AppendLine(string.Format("  [{0}] {1} = {2}", tag, name, k.GetValue(name)));
                    }
                }
            }
            catch { }
        }

        // ==================== [4] DISM И SFC ====================
        static void MenuDismSfc()
        {
            Console.Clear();
            PrintHeader("ПРОВЕРКА ЦЕЛОСТНОСТИ WINDOWS (DISM + SFC)");
            Console.WriteLine("  Этап 1: DISM /RestoreHealth — чинит хранилище компонентов Windows.");
            Console.WriteLine("  Этап 2: SFC /scannow        — проверяет и восстанавливает системные файлы.");

            List<AdviceItem> tips = new List<AdviceItem>();
            tips.Add(MakeTip("КОГДА ЗАПУСКАТЬ", Accent, "Жми Y, если Windows подтормаживает, вылетают ошибки, синие экраны или не ставятся обновления."));
            tips.Add(MakeTip("ВРЕМЯ", ConsoleColor.Yellow, "Проверка займёт 5-10 минут и требует интернет. Пауза полоски на 62.3% — это норма, просто подожди."));
            tips.Add(MakeTip("ЕСЛИ ВСЁ ОК", ConsoleColor.Green, "Если система работает стабильно — просто так гонять проверку не нужно, нажми N."));
            DrawAdviceBox("СОВЕТ", tips);

            Console.Write("\n  Запустить DISM + SFC сейчас? [Y/N]: ");
            if (!IsYesInput(Console.ReadLine()))
            {
                Pause();
                return;
            }

            Console.WriteLine("\n  --- Этап 1/2: DISM /RestoreHealth ---");
            RunLive(ExeDism, "/Online /Cleanup-Image /RestoreHealth");

            Console.WriteLine("\n  --- Этап 2/2: SFC /scannow ---");
            RunLive(ExeSfc, "/scannow");

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("\n  Проверка целостности завершена.");
            Console.ResetColor();
            Pause();
        }

        // ==================== [5] ОЧИСТКА TEMP ====================
        static void MenuTempCleaner()
        {
            Console.Clear();
            PrintHeader("БЕЗОПАСНАЯ ОЧИСТКА ВРЕМЕННЫХ ФАЙЛОВ");
            string userTemp = GetSafeUserTempDir();
            Console.WriteLine("  Папки: " + (string.IsNullOrEmpty(userTemp) ? "(недоступна)" : userTemp));
            Console.WriteLine("         " + WindowsTempDir);
            Console.WriteLine("  Фильтр: только файлы старше 24 ч. (создание и изменение), без Junction.");

            List<AdviceItem> tips = new List<AdviceItem>();
            tips.Add(MakeTip("ЧТО УДАЛИТСЯ", ConsoleColor.Green, "Только старый временный мусор Windows. Игры, кэш шейдеров, свежие установщики и личные файлы не пострадают."));
            tips.Add(MakeTip("КОГДА ЧИСТИТЬ", Accent, "Запускай раз в 2-4 недели. Перед нажатием Y лучше закрыть браузер и игры, чтобы очистилось больше файлов."));
            DrawAdviceBox("СОВЕТ", tips);

            Console.Write("\n  Начать очистку? [Y/N]: ");
            if (!IsYesInput(Console.ReadLine()))
            {
                Pause();
                return;
            }

            long freedBytes = 0;
            int deletedFiles = 0;
            DateTime cutoff = DateTime.UtcNow.AddHours(-24);

            if (!string.IsNullOrEmpty(userTemp))
            {
                CleanFolderSafe(userTemp, cutoff, ref freedBytes, ref deletedFiles);
            }
            CleanFolderSafe(WindowsTempDir, cutoff, ref freedBytes, ref deletedFiles);

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine(string.Format("\n  Готово! Удалено файлов: {0}, освобождено: {1:F1} МБ.", deletedFiles, freedBytes / 1048576.0));
            Console.ResetColor();
            Pause();
        }

        static string GetSafeUserTempDir()
        {
            try
            {
                string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (string.IsNullOrEmpty(localApp)) return null;
                string tempDir = Path.Combine(localApp, "Temp");
                if (!Directory.Exists(tempDir)) return null;
                if (HasReparsePointInPath(tempDir)) return null;
                return tempDir;
            }
            catch { return null; }
        }

        static bool HasReparsePointInPath(string fullPath)
        {
            try
            {
                string cur = Path.GetFullPath(fullPath);
                string root = Path.GetPathRoot(cur);
                while (!string.IsNullOrEmpty(cur) && !cur.Equals(root, StringComparison.OrdinalIgnoreCase))
                {
                    if (Directory.Exists(cur) || File.Exists(cur))
                    {
                        if ((File.GetAttributes(cur) & FileAttributes.ReparsePoint) != 0)
                            return true;
                    }
                    cur = Path.GetDirectoryName(cur);
                }
                return false;
            }
            catch { return true; }
        }

        static void CleanFolderSafe(string rootPath, DateTime cutoffUtc, ref long freed, ref int count)
        {
            if (string.IsNullOrEmpty(rootPath) || !Directory.Exists(rootPath)) return;
            if (HasReparsePointInPath(rootPath)) return;

            const int MAX_DEPTH = 64;
            Stack<DirEntry> stack = new Stack<DirEntry>();
            stack.Push(new DirEntry(rootPath, 0));

            while (stack.Count > 0)
            {
                DirEntry entry = stack.Pop();
                string curPath = entry.Path;

                if (!entry.ChildrenQueued)
                {
                    try
                    {
                        if ((File.GetAttributes(curPath) & FileAttributes.ReparsePoint) != 0)
                            continue;
                    }
                    catch { continue; }

                    string[] files;
                    try { files = Directory.GetFiles(curPath); }
                    catch { files = new string[0]; }

                    for (int i = 0; i < files.Length; i++)
                    {
                        try
                        {
                            FileInfo fi = new FileInfo(files[i]);
                            if ((fi.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                            if (fi.LastWriteTimeUtc >= cutoffUtc || fi.CreationTimeUtc >= cutoffUtc) continue;
                            if ((fi.Attributes & FileAttributes.ReadOnly) != 0)
                            {
                                fi.Attributes = fi.Attributes & ~FileAttributes.ReadOnly;
                            }
                            long len = fi.Length;
                            fi.Delete();
                            freed += len;
                            count++;
                        }
                        catch { }
                    }

                    if (entry.Depth > 0)
                    {
                        entry.ChildrenQueued = true;
                        stack.Push(entry);
                    }

                    if (entry.Depth < MAX_DEPTH)
                    {
                        string[] dirs;
                        try { dirs = Directory.GetDirectories(curPath); }
                        catch { dirs = new string[0]; }

                        for (int i = 0; i < dirs.Length; i++)
                        {
                            try
                            {
                                if ((File.GetAttributes(dirs[i]) & FileAttributes.ReparsePoint) != 0) continue;
                                stack.Push(new DirEntry(dirs[i], entry.Depth + 1));
                            }
                            catch { }
                        }
                    }
                }
                else
                {
                    try
                    {
                        if ((File.GetAttributes(curPath) & FileAttributes.ReparsePoint) != 0) continue;
                        if (Directory.GetFiles(curPath).Length == 0 && Directory.GetDirectories(curPath).Length == 0)
                        {
                            DirectoryInfo di = new DirectoryInfo(curPath);
                            if (di.LastWriteTimeUtc < cutoffUtc && di.CreationTimeUtc < cutoffUtc)
                            {
                                Directory.Delete(curPath, false);
                            }
                        }
                    }
                    catch { }
                }
            }
        }

        // ==================== [6] СЕТЬ И ПИНГ ====================
        static void MenuNetworkCheck()
        {
            Console.Clear();
            PrintHeader("ДИАГНОСТИКА СЕТИ И ПИНГА (1.1.1.1)");

            List<long> times = new List<long>();
            int lost = 0;
            using (Ping pinger = new Ping())
            {
                for (int i = 1; i <= 8; i++)
                {
                    try
                    {
                        PingReply rep = pinger.Send("1.1.1.1", 1500);
                        if (rep.Status == IPStatus.Success)
                        {
                            times.Add(rep.RoundtripTime);
                            Console.WriteLine(string.Format("    Пакет #{0}: {1} мс", i, rep.RoundtripTime));
                        }
                        else
                        {
                            lost++;
                            Console.ForegroundColor = ConsoleColor.Red;
                            Console.WriteLine(string.Format("    Пакет #{0}: ПОТЕРЯ ({1})", i, rep.Status));
                            Console.ResetColor();
                        }
                    }
                    catch
                    {
                        lost++;
                        Console.WriteLine(string.Format("    Пакет #{0}: Ошибка сети", i));
                    }
                    Thread.Sleep(150);
                }
            }

            long min = 0, max = 0;
            double avg = 0;
            if (times.Count > 0)
            {
                min = times[0]; max = times[0]; long sum = 0;
                for (int i = 0; i < times.Count; i++)
                {
                    if (times[i] < min) min = times[i];
                    if (times[i] > max) max = times[i];
                    sum += times[i];
                }
                avg = (double)sum / times.Count;
                Console.ForegroundColor = Accent;
                Console.WriteLine(string.Format("\n  Итог: Min={0} мс | Avg={1:F1} мс | Max={2} мс | Потерь={3}/8", min, avg, max, lost));
                Console.ResetColor();
            }

            List<AdviceItem> tips = new List<AdviceItem>();
            if (lost > 0)
            {
                tips.Add(MakeTip("ПОТЕРИ ПАКЕТОВ", ConsoleColor.Red, "Есть потери! В онлайн-играх будут лаги. Перейди с Wi-Fi на кабель, проверь провод и перезагрузи роутер."));
            }
            else if (times.Count > 0 && (max - min) > 15)
            {
                tips.Add(MakeTip("СТАБИЛЬНОСТЬ", ConsoleColor.Yellow, "Пинг прыгает (разброс " + (max - min) + " мс). Закрой торренты и загрузки в фоне, по возможности подключи кабель."));
            }
            else if (times.Count > 0)
            {
                tips.Add(MakeTip("СТАБИЛЬНОСТЬ", ConsoleColor.Green, "Отличная связь: 0 потерь и ровный пинг — с интернетом всё в порядке."));
            }
            else
            {
                tips.Add(MakeTip("СЕТЬ", ConsoleColor.Red, "Сервер 1.1.1.1 не отвечает — проверь подключение к интернету или брандмауэр."));
            }
            tips.Add(MakeTip("СБРОС DNS", Accent, "Нажми Y, если сайты открываются долго или игра не пускает на сервер. Это безопасно и занимает секунду."));
            DrawAdviceBox("СОВЕТ", tips);

            Console.Write("\n  Сбросить кэш DNS (ipconfig /flushdns)? [Y/N]: ");
            if (IsYesInput(Console.ReadLine()))
            {
                Console.WriteLine("  " + RunCmd(ExeIpConfig, "/flushdns").Trim());
            }

            Pause();
        }

        // ==================== [7] АВТОЗАГРУЗКА И ПРОЦЕССЫ ====================
        static void MenuStartupAndProcesses()
        {
            Console.Clear();
            PrintHeader("АВТОЗАГРУЗКА И ТОП-10 ПРОЦЕССОВ ПО ОЗУ");

            Console.ForegroundColor = Accent;
            Console.WriteLine("  Топ-10 процессов по памяти:");
            Console.ResetColor();

            List<ProcMemInfo> snap = CaptureProcessMemorySnapshot();
            int limit = Math.Min(10, snap.Count);
            for (int i = 0; i < limit; i++)
            {
                double mb = snap[i].Bytes / 1048576.0;
                Console.WriteLine(string.Format("    {0,2}. {1,-28} {2,7:F1} МБ", i + 1, snap[i].Name, mb));
            }

            Console.ForegroundColor = Accent;
            Console.WriteLine("\n  Автозагрузка (Реестр Run):");
            Console.ResetColor();
            PrintStartupKey(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run", "HKCU");
            PrintStartupKey(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "HKLM");

            List<AdviceItem> tips = new List<AdviceItem>();
            tips.Add(MakeTip("ЧТО ОТКЛЮЧИТЬ", Accent, "Убери из автозапуска всё лишнее: Steam, Epic Games, Discord, торренты и программы для подсветки."));
            tips.Add(MakeTip("ЧТО ОСТАВИТЬ", ConsoleColor.Green, "Не трогай антивирус, драйверы звука и программы для мыши/клавиатуры."));
            tips.Add(MakeTip("КАК УБРАТЬ", ConsoleColor.Yellow, "Нажми Ctrl+Shift+Esc -> вкладка «Автозагрузка приложений» -> правый клик по программе -> Отключить."));
            DrawAdviceBox("СОВЕТ", tips);

            Pause();
        }

        static void PrintStartupKey(RegistryHive hive, string sub, string tag)
        {
            try
            {
                using (RegistryKey root = OpenBase(hive))
                using (RegistryKey k = root.OpenSubKey(sub))
                {
                    if (k == null) return;
                    foreach (string name in k.GetValueNames())
                    {
                        Console.WriteLine(string.Format("    [{0}] {1}", tag, name));
                    }
                }
            }
            catch { }
        }

        // ==================== [8] MSI MODE ====================
        static void MenuMsiMode()
        {
            Console.Clear();
            PrintHeader("ПРОВЕРКА РЕЖИМА ПРЕРЫВАНИЙ (MSI MODE)");

            bool legacyCritical = false;
            int totalFound = 0;

            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT Name, PNPClass, PNPDeviceID FROM Win32_PnPEntity WHERE Status='OK'"))
                using (ManagementObjectCollection col = s.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            string id = mo["PNPDeviceID"] as string ?? "";
                            string cls = mo["PNPClass"] as string ?? "";
                            string name = mo["Name"] as string ?? "";

                            if (!id.StartsWith("PCI\\VEN_", StringComparison.OrdinalIgnoreCase)) continue;
                            if (cls != "Display" && cls != "Net" && cls != "HDC" && cls != "SCSIAdapter" && cls != "USB" && cls != "MEDIA") continue;

                            totalFound++;
                            string regPath = @"SYSTEM\CurrentControlSet\Enum\" + id + @"\Device Parameters\Interrupt Management\MessageSignaledInterruptProperties";
                            int msi = GetRegInt(RegistryHive.LocalMachine, regPath, "MSISupported", -1);

                            if (msi != 1 && (cls == "Display" || cls == "Net" || cls == "USB"))
                            {
                                legacyCritical = true;
                            }

                            Console.ForegroundColor = (msi == 1 ? ConsoleColor.Green : ConsoleColor.Yellow);
                            Console.Write(msi == 1 ? "  [MSI ON ] " : "  [LEGACY ] ");
                            Console.ResetColor();
                            Console.WriteLine(string.Format("[{0}] {1}", cls, name));
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("  Ошибка чтения устройств: " + ex.Message);
            }

            List<AdviceItem> tips = new List<AdviceItem>();
            if (totalFound > 0 && !legacyCritical)
            {
                tips.Add(MakeTip("СТАТУС", ConsoleColor.Green, "Видеокарта, сеть и USB уже работают в быстром режиме [MSI ON] — всё идеально, менять ничего не нужно."));
            }
            else
            {
                tips.Add(MakeTip("ЧТО УЛУЧШИТЬ", ConsoleColor.Yellow, "Есть важные устройства (GPU/Сеть/USB) в старом режиме [LEGACY]. Их можно перевести в MSI через MSI Utility v3."));
            }
            tips.Add(MakeTip("ВАЖНО", Accent, "Звуковые карты (MEDIA) и старые SATA-контроллеры в режиме [LEGACY] без явных проблем лучше не трогать."));
            DrawAdviceBox("СОВЕТ", tips);

            Pause();
        }

        // ==================== [9] ПИТАНИЕ, БУСТ ЦП И ТАЙМЕР ====================
        static void MenuPowerAndTimer()
        {
            while (true)
            {
                Console.Clear();
                PrintHeader("ПИТАНИЕ, РЕЖИМ БУСТА ЦП И ТЕСТ ТАЙМЕРА");

                Console.WriteLine("  Схема питания:      " + GetActivePowerSchemeName());
                Console.WriteLine("  От сети (AC):       " + FormatAcPowerStatus());
                Console.WriteLine("  Буст процессора:    " + FormatBoostStatus(true));

                Console.WriteLine("\n  Тест отклика планировщика Windows (30 тактов по 1 мс)...");
                Stopwatch sw = new Stopwatch();
                double sum = 0, max = 0;
                for (int i = 0; i < 30; i++)
                {
                    sw.Restart();
                    Thread.Sleep(1);
                    sw.Stop();
                    double ms = sw.Elapsed.TotalMilliseconds;
                    sum += ms;
                    if (ms > max) max = ms;
                }
                double avg = sum / 30.0;

                Console.ForegroundColor = Accent;
                Console.WriteLine(string.Format("  Результат:          Среднее = {0:F2} мс  |  Максимум = {1:F2} мс", avg, max));
                Console.ResetColor();

                List<AdviceItem> tips = new List<AdviceItem>();
                if (!IsLaptop)
                {
                    tips.Add(MakeTip("ЧТО ВЫБРАТЬ", ConsoleColor.Green, "Для ПК ничего менять не нужно — стандартный режим [1] Агрессивный уже даёт полную частоту в играх. Жми [0] для выхода."));
                    tips.Add(MakeTip("СХЕМА ПИТАНИЯ", Accent, "«Сбалансированная» — правильный выбор для современных ПК: в простое процессор отдыхает, а в играх сразу разгоняется на максимум."));
                }
                else
                {
                    tips.Add(MakeTip("ЧТО ВЫБРАТЬ", ConsoleColor.Yellow, "Если ноутбук не перегревается — оставь [1] Агрессивный. Если CPU греется до 90-95 C, пробуй [2] Умеренный или [3] Отключить буст (сильно снизит нагрев ценой пиковых частот)."));
                    tips.Add(MakeTip("БАТАРЕЯ", Accent, "Выбор ниже влияет только на работу от розетки. Перед изменением автоматически создаётся бэкап (откат в [10])."));
                }
                if (avg <= 2.5)
                {
                    tips.Add(MakeTip("ТАЙМЕР ОС", ConsoleColor.Green, "Отклик планировщика отличный (1-2 мс) — система работает ровно, дополнительные правки не нужны."));
                }
                else
                {
                    tips.Add(MakeTip("ТАЙМЕР ОС", ConsoleColor.Cyan, "В простое Windows экономит ресурсы (до 15 мс) — это норма. Как только запустишь игру, отклик сам ускорится до 1 мс."));
                }
                DrawAdviceBox("СОВЕТ", tips);

                Console.WriteLine("\n  Выбрать режим Turbo Boost процессора (только от сети):");
                Console.WriteLine("    [1] Агрессивный  — максимальная частота в играх (стандарт Windows)");
                Console.WriteLine("    [2] Умеренный    — более плавный разгон (Enabled)");
                Console.WriteLine("    [3] Отключён     — без Turbo Boost (реально снижает перегрев 90+ C)");
                Console.WriteLine("    [0] Назад в меню");
                Console.ForegroundColor = Accent;
                Console.Write("\n  Выбор > ");
                Console.ResetColor();
                string rawCh = Console.ReadLine();
                if (rawCh == null) return;
                string ch = rawCh.Trim();

                if (ch == "0" || ch == "") return;

                if (ch == "1" || ch == "2" || ch == "3")
                {
                    try
                    {
                        string bErr;
                        if (!EnsureBackupWithAclPrompt(out bErr))
                        {
                            throw new InvalidOperationException("Бэкап не создан: " + bErr);
                        }
                        Guid scheme;
                        if (!TryGetActiveSchemeGuid(out scheme))
                        {
                            throw new InvalidOperationException("Не удалось получить активную схему питания.");
                        }
                        uint target = (ch == "1") ? 2u : (ch == "2" ? 1u : 0u);
                        UnhideBoostSettingOrThrow();
                        WritePowerAcOrThrow(scheme, GUID_SUB_CPU, GUID_SET_BOOST, target);
                        if (!TryApplyActiveScheme(scheme))
                        {
                            throw new InvalidOperationException("Не удалось применить активную схему питания.");
                        }
                        Console.ForegroundColor = ConsoleColor.Green;
                        Console.WriteLine("\n  Применено: " + BoostCodeToName(target) + "!");
                        Console.ResetColor();
                    }
                    catch (Exception ex)
                    {
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine("\n  Ошибка применения буста: " + ex.Message);
                        Console.ResetColor();
                    }
                    Thread.Sleep(900);
                }
            }
        }

        // ==================== НАТИВНЫЙ WIN32 POWER API (POWRPROF.DLL) ====================
        static bool TryGetActiveSchemeGuid(out Guid schemeGuid)
        {
            schemeGuid = Guid.Empty;
            IntPtr ptr = IntPtr.Zero;
            try
            {
                if (PowerGetActiveScheme(IntPtr.Zero, out ptr) != 0 || ptr == IntPtr.Zero)
                    return false;
                schemeGuid = (Guid)Marshal.PtrToStructure(ptr, typeof(Guid));
                return true;
            }
            catch { return false; }
            finally
            {
                if (ptr != IntPtr.Zero) LocalFree(ptr);
            }
        }

        static bool TryApplyActiveScheme(Guid schemeGuid)
        {
            try
            {
                return PowerSetActiveScheme(IntPtr.Zero, ref schemeGuid) == 0;
            }
            catch { return false; }
        }

        static bool TryReadPowerIndex(Guid schemeGuid, Guid subGuid, Guid setGuid, bool isAc, out uint val)
        {
            val = 0;
            try
            {
                uint err = isAc
                    ? PowerReadACValueIndex(IntPtr.Zero, ref schemeGuid, ref subGuid, ref setGuid, out val)
                    : PowerReadDCValueIndex(IntPtr.Zero, ref schemeGuid, ref subGuid, ref setGuid, out val);
                return err == 0;
            }
            catch { return false; }
        }

        static void WritePowerAcOrThrow(Guid schemeGuid, Guid subGuid, Guid setGuid, uint val)
        {
            uint err = PowerWriteACValueIndex(IntPtr.Zero, ref schemeGuid, ref subGuid, ref setGuid, val);
            if (err != 0)
            {
                throw new InvalidOperationException("PowerWriteACValueIndex вернул код ошибки " + err);
            }
        }

        static bool IsBoostSettingUnhidden()
        {
            try
            {
                Guid sub = GUID_SUB_CPU;
                Guid set = GUID_SET_BOOST;
                uint attrs = PowerReadSettingAttributes(ref sub, ref set);
                return (attrs & POWER_ATTRIBUTE_HIDE) == 0;
            }
            catch
            {
                return false;
            }
        }

        static uint ReadBoostAttributes()
        {
            try
            {
                Guid sub = GUID_SUB_CPU;
                Guid set = GUID_SET_BOOST;
                return PowerReadSettingAttributes(ref sub, ref set);
            }
            catch
            {
                return 0;
            }
        }

        static bool PowerSchemeExists(Guid schemeGuid)
        {
            try
            {
                uint size = 0;
                uint err = PowerReadFriendlyName(IntPtr.Zero, ref schemeGuid, IntPtr.Zero, IntPtr.Zero, null, ref size);
                return (err == 0 || err == 234) && size > 0;
            }
            catch { return false; }
        }

        static string GetActivePowerSchemeName()
        {
            Guid scheme;
            if (!TryGetActiveSchemeGuid(out scheme)) return "Не определена";
            try
            {
                uint size = 0;
                uint err = PowerReadFriendlyName(IntPtr.Zero, ref scheme, IntPtr.Zero, IntPtr.Zero, null, ref size);
                if ((err == 0 || err == 234) && size > 0 && size < 4096)
                {
                    byte[] buf = new byte[size];
                    if (PowerReadFriendlyName(IntPtr.Zero, ref scheme, IntPtr.Zero, IntPtr.Zero, buf, ref size) == 0)
                    {
                        string name = Encoding.Unicode.GetString(buf, 0, (int)size).TrimEnd('\0').Trim();
                        if (name.Length > 0) return name;
                    }
                }
            }
            catch { }
            return scheme.ToString();
        }

        static string FormatAcPowerStatus()
        {
            Guid scheme;
            if (!TryGetActiveSchemeGuid(out scheme)) return "Н/Д";

            uint usb, pcie, hdd;
            bool okU = TryReadPowerIndex(scheme, GUID_SUB_USB, GUID_SET_USB, true, out usb);
            bool okP = TryReadPowerIndex(scheme, GUID_SUB_PCIE, GUID_SET_PCIE, true, out pcie);
            bool okH = TryReadPowerIndex(scheme, GUID_SUB_HDD, GUID_SET_HDD, true, out hdd);

            string sUsb  = !okU ? "Н/Д" : (usb == 0 ? "Выкл" : "Вкл");
            string sPcie = !okP ? "Н/Д" : (pcie == 0 ? "Выкл" : "Вкл");
            string sHdd  = !okH ? "Н/Д" : (hdd == 0 ? "Никогда" : (hdd + " сек."));

            return string.Format("Сон USB: {0} | Сон PCIe: {1} | Диски: {2}", sUsb, sPcie, sHdd);
        }

        static string FormatBoostStatus(bool isAc)
        {
            Guid scheme;
            uint code;
            if (!TryGetActiveSchemeGuid(out scheme) || !TryReadPowerIndex(scheme, GUID_SUB_CPU, GUID_SET_BOOST, isAc, out code))
            {
                return "Недоступно";
            }
            return BoostCodeToName(code);
        }

        static string BoostCodeToName(uint code)
        {
            switch (code)
            {
                case 0: return "Отключён (Disabled)";
                case 1: return "Умеренный (Enabled)";
                case 2: return "Агрессивный (Aggressive)";
                case 3: return "Эффективный (Efficient Enabled)";
                case 4: return "Эффективный агрессивный";
                case 5: return "Агрессивный с гарантией";
                case 6: return "Эффективный агрессивный с гарантией";
                default: return "Код " + code;
            }
        }

        // ==================== [10] БЭКАП И ОТКАТ ====================
        static void MenuBackupAndRollback()
        {
            Console.Clear();
            PrintHeader("БЭКАП, ОТКАТ И ТОЧКА ВОССТАНОВЛЕНИЯ");

            string secErr;
            bool secOk = ValidateExistingBackupSecurity(out secErr);
            bool canRepairAcl = !secOk && CanRepairBackupAcl();
            string valErr = "";
            bool hasValid = secOk && HasValidBackup(out valErr);

            Console.WriteLine("    [1] Откатить настройки оптимизатора (вернуть как было)");
            Console.WriteLine("    [2] Создать точку восстановления Windows");
            if (canRepairAcl)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("    [3] Починить права доступа (ACL) папки бэкапа");
                Console.ResetColor();
            }
            Console.WriteLine("    [0] Назад в меню");

            List<AdviceItem> tips = new List<AdviceItem>();
            if (!secOk)
            {
                string aclMsg = "Папка или файл бэкапа не прошли проверку безопасности: " + secErr + ".";
                if (canRepairAcl) aclMsg += " Владелец — Администратор/SYSTEM, нажми [3] для безопасной починки прав ACL.";
                tips.Add(MakeTip("ОШИБКА ДОСТУПА", ConsoleColor.Red, aclMsg));
            }
            else if (hasValid)
            {
                tips.Add(MakeTip("ОТКАТ", ConsoleColor.Green, "Защищённая резервная копия найдена (" + BackupPath + "). Нажми [1], чтобы вернуть всё как было."));
            }
            else if (File.Exists(BackupPath))
            {
                tips.Add(MakeTip("ПОВРЕЖДЕНИЕ", ConsoleColor.Red, "Файл бэкапа повреждён (" + valErr + "). Откат заблокирован для защиты системы."));
            }
            else
            {
                tips.Add(MakeTip("ОТКАТ", ConsoleColor.Yellow, "Резервная копия ещё не создана — она появится автоматически при первом применении настроек в [1] или [9]."));
            }
            tips.Add(MakeTip("ТОЧКА WINDOWS", Accent, "Нажми [2] перед установкой новых драйверов или крупных обновлений — это полная страховка всей системы."));
            DrawAdviceBox("СОВЕТ", tips);

            Console.ForegroundColor = Accent;
            Console.Write("\n  Выбор > ");
            Console.ResetColor();
            string rawCh = Console.ReadLine();
            if (rawCh == null) return;
            string ch = rawCh.Trim();

            if (ch == "1")
            {
                if (!secOk)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("\n  Откат заблокирован проверкой безопасности: " + secErr);
                    Console.ResetColor();
                }
                else if (!hasValid)
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("\n  Файл резервной копии не найден или повреждён" + (valErr.Length > 0 ? (" (" + valErr + ").") : "."));
                    Console.ResetColor();
                }
                else
                {
                    int restored, errors;
                    RestoreBackup(out restored, out errors);
                    if (restored > 0 && errors == 0)
                    {
                        Console.ForegroundColor = ConsoleColor.Green;
                        Console.WriteLine(string.Format("\n  Успешно восстановлено параметров: {0}. Перезагрузи систему для полного применения.", restored));
                    }
                    else if (restored > 0)
                    {
                        Console.ForegroundColor = ConsoleColor.Yellow;
                        Console.WriteLine(string.Format("\n  Восстановлено: {0}, ошибок: {1}. Перезагрузи систему.", restored, errors));
                    }
                    else
                    {
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine("\n  Не удалось восстановить параметры (ошибок: " + errors + ").");
                    }
                    Console.ResetColor();
                }
            }
            else if (ch == "2")
            {
                Console.WriteLine("\n  Включаю Защиту системы (если выключена) и создаю точку восстановления для " + SystemDriveRoot + "...");
                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.WriteLine("  Это может занять 10-30 секунд...");
                Console.ResetColor();

                string safeDrive = SystemDriveRoot.Replace("'", "");
                string psArgs = "-NoProfile -Command \"$ErrorActionPreference='Stop'; $w=$null; " +
                    "Enable-ComputerRestore -Drive '" + safeDrive + "'; " +
                    "Checkpoint-Computer -Description 'DERRTY Optimizer Backup' -RestorePointType 'MODIFY_SETTINGS' -WarningVariable w; " +
                    "if ($w -and $w.Count -gt 0) { Write-Output ('WARN:' + ($w -join ' ')); exit 2 }; " +
                    "Write-Output 'RP_OK'\"";

                int rpCode;
                string rpErr;
                string rpOut = RunCmdFull(ExePowerShell, psArgs, 120000, out rpCode, out rpErr).Trim();

                if (rpCode == 0 && rpOut.IndexOf("RP_OK", StringComparison.Ordinal) >= 0)
                {
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine("  Точка восстановления Windows успешно создана!");
                    Console.ResetColor();
                }
                else if (rpCode == 2)
                {
                    string warnText = rpOut;
                    int wi = warnText.IndexOf("WARN:", StringComparison.Ordinal);
                    if (wi >= 0) warnText = warnText.Substring(wi + 5).Trim();
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("  Точка восстановления не создана (ограничение Windows: не чаще 1 раза в 24 ч.):");
                    if (warnText.Length > 0) Console.WriteLine("  " + warnText);
                    Console.ResetColor();
                }
                else
                {
                    string detail = !string.IsNullOrEmpty(rpErr.Trim()) ? rpErr.Trim() : rpOut;
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("  Не удалось создать точку восстановления (код " + rpCode + ").");
                    if (detail.Length > 0) Console.WriteLine("  " + detail);
                    Console.ResetColor();
                }
            }
            else if (ch == "3" && canRepairAcl)
            {
                string repErr;
                if (TryRepairBackupAcl(out repErr))
                {
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine("\n  Права доступа (ACL) папки и файла бэкапа успешно исправлены!");
                    Console.ResetColor();
                }
                else
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("\n  Не удалось починить права доступа: " + repErr);
                    Console.ResetColor();
                }
            }

            Pause();
        }

        static bool IsPrivilegedSid(IdentityReference idRef)
        {
            SecurityIdentifier sid = idRef as SecurityIdentifier;
            if (sid == null) return false;
            return sid.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid) ||
                   sid.IsWellKnown(WellKnownSidType.LocalSystemSid);
        }

        static bool HasNonAdminWriteRules(FileSystemSecurity fsSec)
        {
            const uint DANGEROUS_RIGHTS =
                (uint)(FileSystemRights.WriteData |
                       FileSystemRights.AppendData |
                       FileSystemRights.WriteExtendedAttributes |
                       FileSystemRights.DeleteSubdirectoriesAndFiles |
                       FileSystemRights.WriteAttributes |
                       FileSystemRights.Delete |
                       FileSystemRights.ChangePermissions |
                       FileSystemRights.TakeOwnership) |
                0x10000000u | // GENERIC_ALL
                0x40000000u;  // GENERIC_WRITE

            AuthorizationRuleCollection rules = fsSec.GetAccessRules(true, true, typeof(SecurityIdentifier));
            foreach (AuthorizationRule r in rules)
            {
                FileSystemAccessRule far = r as FileSystemAccessRule;
                if (far == null) continue;
                if (far.AccessControlType != AccessControlType.Allow) continue;
                if ((far.PropagationFlags & PropagationFlags.InheritOnly) != 0) continue;
                if (IsPrivilegedSid(far.IdentityReference)) continue;
                if ((((uint)far.FileSystemRights) & DANGEROUS_RIGHTS) != 0)
                    return true;
            }
            return false;
        }

        static bool ValidateExistingBackupSecurity(out string error)
        {
            error = "";
            try
            {
                if (Directory.Exists(BackupDir))
                {
                    if (HasReparsePointInPath(BackupDir))
                    {
                        error = "обнаружен ReparsePoint в пути бэкапа";
                        return false;
                    }
                    DirectorySecurity ds = Directory.GetAccessControl(BackupDir);
                    if (!IsPrivilegedSid(ds.GetOwner(typeof(SecurityIdentifier))))
                    {
                        error = "владелец папки бэкапа не Administrators/SYSTEM";
                        return false;
                    }
                    if (HasNonAdminWriteRules(ds))
                    {
                        error = "папка бэкапа доступна на запись обычным пользователям";
                        return false;
                    }
                }

                if (File.Exists(BackupPath))
                {
                    if ((File.GetAttributes(BackupPath) & FileAttributes.ReparsePoint) != 0)
                    {
                        error = "файл бэкапа является ссылкой (ReparsePoint)";
                        return false;
                    }
                    FileSecurity fs = File.GetAccessControl(BackupPath);
                    if (!IsPrivilegedSid(fs.GetOwner(typeof(SecurityIdentifier))))
                    {
                        error = "владелец файла бэкапа не Administrators/SYSTEM";
                        return false;
                    }
                    if (HasNonAdminWriteRules(fs))
                    {
                        error = "файл бэкапа доступен на запись обычным пользователям";
                        return false;
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        static bool CanRepairBackupAcl()
        {
            try
            {
                if (!Directory.Exists(BackupDir)) return false;
                if (HasReparsePointInPath(BackupDir)) return false;
                DirectorySecurity ds = Directory.GetAccessControl(BackupDir);
                if (!IsPrivilegedSid(ds.GetOwner(typeof(SecurityIdentifier)))) return false;

                if (File.Exists(BackupPath))
                {
                    if ((File.GetAttributes(BackupPath) & FileAttributes.ReparsePoint) != 0) return false;
                    FileSecurity fs = File.GetAccessControl(BackupPath);
                    if (!IsPrivilegedSid(fs.GetOwner(typeof(SecurityIdentifier)))) return false;
                }
                return true;
            }
            catch { return false; }
        }

        static bool TryRepairBackupAcl(out string error)
        {
            error = "";
            try
            {
                if (!CanRepairBackupAcl())
                {
                    error = "починка возможна только при владельце Administrators/SYSTEM и без ReparsePoint";
                    return false;
                }

                SecurityIdentifier admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
                SecurityIdentifier system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);

                DirectorySecurity ds = new DirectorySecurity();
                ds.SetOwner(admins);
                ds.SetAccessRuleProtection(true, false);
                ds.AddAccessRule(new FileSystemAccessRule(admins, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
                ds.AddAccessRule(new FileSystemAccessRule(system, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
                Directory.SetAccessControl(BackupDir, ds);

                if (File.Exists(BackupPath))
                {
                    FileSecurity fs = new FileSecurity();
                    fs.SetOwner(admins);
                    fs.SetAccessRuleProtection(true, false);
                    fs.AddAccessRule(new FileSystemAccessRule(admins, FileSystemRights.FullControl, AccessControlType.Allow));
                    fs.AddAccessRule(new FileSystemAccessRule(system, FileSystemRights.FullControl, AccessControlType.Allow));
                    File.SetAccessControl(BackupPath, fs);
                }

                return ValidateExistingBackupSecurity(out error);
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        static bool EnsureBackupDirReady(out string error)
        {
            error = "";
            try
            {
                if (!Directory.Exists(BackupDir))
                {
                    if (HasReparsePointInPath(Path.GetDirectoryName(BackupDir)))
                    {
                        error = "обнаружен ReparsePoint в ProgramData";
                        return false;
                    }
                    SecurityIdentifier admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
                    SecurityIdentifier system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
                    DirectorySecurity ds = new DirectorySecurity();
                    ds.SetOwner(admins);
                    ds.SetAccessRuleProtection(true, false);
                    ds.AddAccessRule(new FileSystemAccessRule(admins, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
                    ds.AddAccessRule(new FileSystemAccessRule(system, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
                    Directory.CreateDirectory(BackupDir, ds);
                }
                return ValidateExistingBackupSecurity(out error);
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        static string ComputeBackupSha256(List<string> dataLines)
        {
            StringBuilder payload = new StringBuilder();
            for (int i = 0; i < dataLines.Count; i++)
            {
                payload.Append(dataLines[i]);
                payload.Append('\n');
            }
            byte[] bytes = Encoding.UTF8.GetBytes(payload.ToString());
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(bytes);
                StringBuilder hex = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    hex.Append(hash[i].ToString("X2", CultureInfo.InvariantCulture));
                }
                return hex.ToString();
            }
        }

        static bool ValidateBackupFile(out string[] lines, out bool hasSha256, out string error)
        {
            lines = null;
            hasSha256 = false;
            error = "";
            try
            {
                if (!File.Exists(BackupPath))
                {
                    error = "файл бэкапа не найден";
                    return false;
                }

                lines = File.ReadAllLines(BackupPath, Encoding.UTF8);
                int entries = 0;
                int expectedCount = -1;
                bool hasMeta = false;
                string metaVersion = "";
                string expectedSha = "";
                List<string> hashLines = new List<string>();

                for (int i = 0; i < lines.Length; i++)
                {
                    string l = lines[i].Trim();
                    if (l.Length == 0) continue;

                    if (l.StartsWith("META|"))
                    {
                        hasMeta = true;
                        metaVersion = l.Substring(5).Trim();
                    }
                    else if (l.StartsWith("SCHEME|"))
                    {
                        hashLines.Add(l);
                    }
                    else if (l.StartsWith("REG|") || l.StartsWith("PWR|"))
                    {
                        entries++;
                        hashLines.Add(l);
                    }
                    else if (l.StartsWith("END|"))
                    {
                        string[] endParts = l.Split('|');
                        for (int k = 1; k < endParts.Length; k++)
                        {
                            if (endParts[k].StartsWith("COUNT="))
                            {
                                int.TryParse(endParts[k].Substring(6), NumberStyles.Integer, CultureInfo.InvariantCulture, out expectedCount);
                            }
                            else if (endParts[k].StartsWith("SHA256="))
                            {
                                expectedSha = endParts[k].Substring(7).Trim();
                                hasSha256 = true;
                            }
                        }
                    }
                    else
                    {
                        error = "неизвестная строка в файле бэкапа";
                        return false;
                    }
                }

                if (!hasMeta || expectedCount <= 0 || entries != expectedCount)
                {
                    error = "нарушена структура или счётчик записей";
                    return false;
                }

                if (hasSha256)
                {
                    string actualSha = ComputeBackupSha256(hashLines);
                    if (!actualSha.Equals(expectedSha, StringComparison.OrdinalIgnoreCase))
                    {
                        error = "контрольная сумма SHA-256 не совпадает";
                        return false;
                    }
                }
                else if (metaVersion.Equals("VERSION=" + VERSION, StringComparison.OrdinalIgnoreCase))
                {
                    error = "отсутствует контрольная сумма SHA-256";
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        static bool HasValidBackup(out string error)
        {
            string[] lines;
            bool hasSha;
            return ValidateBackupFile(out lines, out hasSha, out error);
        }

        static bool EnsureBackupWithAclPrompt(out string error)
        {
            if (EnsureBackupExists(out error)) return true;

            string secErr;
            if (!ValidateExistingBackupSecurity(out secErr) && CanRepairBackupAcl())
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("\n  [!] " + secErr + ".");
                Console.WriteLine("      Владелец — Администратор/SYSTEM, права ACL можно безопасно исправить.");
                Console.ResetColor();
                Console.Write("  Починить права доступа (ACL) папки бэкапа сейчас? [Y/N]: ");
                if (IsYesInput(Console.ReadLine()))
                {
                    string repErr;
                    if (TryRepairBackupAcl(out repErr))
                    {
                        Console.ForegroundColor = ConsoleColor.Green;
                        Console.WriteLine("  Права доступа (ACL) исправлены.");
                        Console.ResetColor();
                        return EnsureBackupExists(out error);
                    }
                    error = repErr;
                }
            }
            return false;
        }

        static bool EnsureBackupExists(out string error)
        {
            if (!EnsureBackupDirReady(out error)) return false;

            if (File.Exists(BackupPath))
            {
                string[] existingLines;
                bool hasSha256;
                if (!ValidateBackupFile(out existingLines, out hasSha256, out error))
                {
                    return false;
                }
                return SaveOrMergeBackup(existingLines, hasSha256, out error);
            }

            return SaveOrMergeBackup(null, false, out error);
        }

        static bool SaveOrMergeBackup(string[] existingLines, bool hadSha256, out string error)
        {
            error = "";
            string tmpPath = null;
            try
            {
                if (!EnsureBackupDirReady(out error)) return false;

                List<string> dataLines = new List<string>();
                HashSet<string> existingPwrKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                HashSet<string> existingRegKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                bool modified = (existingLines == null) || !hadSha256;
                int entryCount = 0;

                Guid legacyScheme = Guid.Empty;
                bool hasLegacyScheme = false;

                if (existingLines != null)
                {
                    for (int i = 0; i < existingLines.Length; i++)
                    {
                        string l = existingLines[i].Trim();
                        if (l.StartsWith("SCHEME|"))
                        {
                            Guid g;
                            if (Guid.TryParse(l.Substring(7).Trim(), out g))
                            {
                                legacyScheme = g;
                                hasLegacyScheme = true;
                            }
                            break;
                        }
                    }

                    for (int i = 0; i < existingLines.Length; i++)
                    {
                        string l = existingLines[i].Trim();
                        if (l.Length == 0 || l.StartsWith("META|") || l.StartsWith("SCHEME|") || l.StartsWith("END|"))
                            continue;

                        string[] parts = l.Split('|');
                        if (parts[0] == "PWR" && parts.Length == 5)
                        {
                            Guid schG, subG, setG;
                            if (Guid.TryParse(parts[1], out schG) && Guid.TryParse(parts[2], out subG) && Guid.TryParse(parts[3], out setG))
                            {
                                string key = schG.ToString("D") + "|" + subG.ToString("D") + "|" + setG.ToString("D");
                                if (existingPwrKeys.Add(key))
                                {
                                    dataLines.Add(l);
                                    entryCount++;
                                }
                            }
                        }
                        else if (parts[0] == "PWR" && parts.Length == 4)
                        {
                            Guid subG, setG;
                            if (Guid.TryParse(parts[1], out subG) && Guid.TryParse(parts[2], out setG))
                            {
                                if (hasLegacyScheme)
                                {
                                    string key = legacyScheme.ToString("D") + "|" + subG.ToString("D") + "|" + setG.ToString("D");
                                    if (existingPwrKeys.Add(key))
                                    {
                                        dataLines.Add(string.Format("PWR|{0}|{1}|{2}|{3}",
                                            legacyScheme.ToString("D"), subG.ToString("D"), setG.ToString("D"), parts[3]));
                                        entryCount++;
                                        modified = true;
                                    }
                                }
                                else
                                {
                                    dataLines.Add(l);
                                    entryCount++;
                                }
                            }
                        }
                        else if (parts[0] == "REG" && parts.Length == 6)
                        {
                            string key = parts[1] + "|" + parts[2] + "|" + parts[3];
                            if (existingRegKeys.Add(key))
                            {
                                dataLines.Add(l);
                                entryCount++;
                            }
                        }
                    }
                }

                Guid curScheme;
                bool hasCurScheme = TryGetActiveSchemeGuid(out curScheme);
                if (hasCurScheme)
                {
                    string schStr = curScheme.ToString("D");
                    for (int i = 0; i < ManagedPowerSpecs.Length; i++)
                    {
                        PowerSpec ps = ManagedPowerSpecs[i];
                        string subStr = ps.SubGuid.ToString("D");
                        string setStr = ps.SetGuid.ToString("D");
                        string key = schStr + "|" + subStr + "|" + setStr;
                        if (existingPwrKeys.Contains(key)) continue;

                        uint val;
                        if (TryReadPowerIndex(curScheme, ps.SubGuid, ps.SetGuid, true, out val))
                        {
                            dataLines.Add(string.Format("PWR|{0}|{1}|{2}|{3:X8}", schStr, subStr, setStr, val));
                        }
                        else
                        {
                            dataLines.Add(string.Format("PWR|{0}|{1}|{2}|SKIP", schStr, subStr, setStr));
                        }
                        existingPwrKeys.Add(key);
                        entryCount++;
                        modified = true;
                    }
                }

                for (int i = 0; i < ManagedRegSpecs.Length; i++)
                {
                    RegSpec rs = ManagedRegSpecs[i];
                    string hiveTag = (rs.Hive == RegistryHive.LocalMachine) ? "HKLM" : "HKCU";
                    string key = hiveTag + "|" + rs.SubKey + "|" + rs.ValueName;
                    if (existingRegKeys.Contains(key)) continue;

                    string kindStr, valStr;
                    RegReadStatus st = TryReadRegTyped(rs.Hive, rs.SubKey, rs.ValueName, out kindStr, out valStr);
                    if (st == RegReadStatus.Found)
                    {
                        dataLines.Add(string.Format("REG|{0}|{1}|{2}|{3}|{4}", hiveTag, rs.SubKey, rs.ValueName, kindStr, valStr));
                    }
                    else if (st == RegReadStatus.NotFound)
                    {
                        dataLines.Add(string.Format("REG|{0}|{1}|{2}|ABSENT|", hiveTag, rs.SubKey, rs.ValueName));
                    }
                    else
                    {
                        dataLines.Add(string.Format("REG|{0}|{1}|{2}|SKIP|", hiveTag, rs.SubKey, rs.ValueName));
                    }
                    existingRegKeys.Add(key);
                    entryCount++;
                    modified = true;
                }

                if (!modified)
                {
                    return true;
                }

                string shaHex = ComputeBackupSha256(dataLines);
                List<string> outLines = new List<string>(dataLines.Count + 2);
                outLines.Add("META|VERSION=" + VERSION);
                for (int i = 0; i < dataLines.Count; i++) outLines.Add(dataLines[i]);
                outLines.Add("END|COUNT=" + entryCount.ToString(CultureInfo.InvariantCulture) + "|SHA256=" + shaHex);

                tmpPath = Path.Combine(BackupDir, "tmp_" + Path.GetRandomFileName() + ".bak");
                using (FileStream fs = new FileStream(tmpPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (StreamWriter sw = new StreamWriter(fs, new UTF8Encoding(false)))
                {
                    for (int i = 0; i < outLines.Count; i++) sw.WriteLine(outLines[i]);
                    sw.Flush();
                    fs.Flush(true);
                }

                if (File.Exists(BackupPath))
                {
                    File.Replace(tmpPath, BackupPath, null, true);
                }
                else
                {
                    File.Move(tmpPath, BackupPath);
                }
                tmpPath = null;
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
            finally
            {
                if (!string.IsNullOrEmpty(tmpPath))
                {
                    try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
                }
            }
        }

        static void RestoreBackup(out int restored, out int errors)
        {
            restored = 0;
            errors = 0;
            Guid legacyScheme = Guid.Empty;
            bool hasLegacyScheme = false;
            bool anyPowerRestored = false;
            string[] lines;
            bool hasSha;
            string vErr;

            if (!ValidateBackupFile(out lines, out hasSha, out vErr))
            {
                errors = 1;
                return;
            }

            for (int i = 0; i < lines.Length; i++)
            {
                string l = lines[i].Trim();
                if (l.StartsWith("SCHEME|"))
                {
                    Guid g;
                    if (Guid.TryParse(l.Substring(7).Trim(), out g))
                    {
                        legacyScheme = g;
                        hasLegacyScheme = true;
                    }
                    else
                    {
                        errors++;
                    }
                    break;
                }
            }

            if (!hasLegacyScheme)
            {
                hasLegacyScheme = TryGetActiveSchemeGuid(out legacyScheme);
            }

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("META|") || line.StartsWith("SCHEME|") || line.StartsWith("END|")) continue;

                string[] parts = line.Split('|');
                try
                {
                    if (parts[0] == "PWR" && (parts.Length == 5 || parts.Length == 4))
                    {
                        Guid targetScheme;
                        Guid subG, setG;
                        string rawVal;

                        if (parts.Length == 5)
                        {
                            if (!Guid.TryParse(parts[1], out targetScheme) || !Guid.TryParse(parts[2], out subG) || !Guid.TryParse(parts[3], out setG))
                            {
                                errors++;
                                continue;
                            }
                            rawVal = parts[4];
                        }
                        else
                        {
                            if (!hasLegacyScheme || !Guid.TryParse(parts[1], out subG) || !Guid.TryParse(parts[2], out setG))
                            {
                                errors++;
                                continue;
                            }
                            targetScheme = legacyScheme;
                            rawVal = parts[3];
                        }

                        if (!IsAllowedPowerSpec(subG, setG)) { errors++; continue; }
                        if (rawVal == "SKIP" || rawVal == "ABSENT") continue;
                        if (!PowerSchemeExists(targetScheme)) continue;

                        uint pVal;
                        if (uint.TryParse(rawVal, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out pVal))
                        {
                            WritePowerAcOrThrow(targetScheme, subG, setG, pVal);
                            restored++;
                            anyPowerRestored = true;
                        }
                        else
                        {
                            errors++;
                        }
                    }
                    else if (parts[0] == "REG" && parts.Length == 6)
                    {
                        RegistryHive hive;
                        if (parts[1] == "HKLM") hive = RegistryHive.LocalMachine;
                        else if (parts[1] == "HKCU") hive = RegistryHive.CurrentUser;
                        else { errors++; continue; }

                        string subKey = parts[2];
                        string valName = parts[3];
                        string kindStr = parts[4];
                        string valData = parts[5];

                        if (!IsAllowedRegSpec(hive, subKey, valName)) { errors++; continue; }
                        if (kindStr == "SKIP") continue;

                        if (kindStr == "ABSENT")
                        {
                            DeleteRegValue(hive, subKey, valName);
                            restored++;
                        }
                        else if (kindStr == "DWord")
                        {
                            int iv;
                            if (int.TryParse(valData, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv))
                            {
                                SetRegInt(hive, subKey, valName, iv);
                                restored++;
                            }
                            else errors++;
                        }
                        else if (kindStr == "QWord")
                        {
                            long lv;
                            if (long.TryParse(valData, NumberStyles.Integer, CultureInfo.InvariantCulture, out lv))
                            {
                                SetRegQWord(hive, subKey, valName, lv);
                                restored++;
                            }
                            else errors++;
                        }
                        else if (kindStr == "StringB64" || kindStr == "ExpandStringB64")
                        {
                            string decoded = Encoding.UTF8.GetString(Convert.FromBase64String(valData));
                            RegistryValueKind rk = (kindStr == "ExpandStringB64") ? RegistryValueKind.ExpandString : RegistryValueKind.String;
                            SetRegStrKind(hive, subKey, valName, decoded, rk);
                            restored++;
                        }
                        else
                        {
                            errors++;
                        }
                    }
                    else
                    {
                        errors++;
                    }
                }
                catch
                {
                    errors++;
                }
            }

            if (anyPowerRestored)
            {
                Guid curScheme;
                if (TryGetActiveSchemeGuid(out curScheme))
                {
                    if (!TryApplyActiveScheme(curScheme))
                    {
                        errors++;
                    }
                }
            }
            NotifyThemeChanged();
        }

        static bool IsAllowedPowerSpec(Guid sub, Guid set)
        {
            for (int i = 0; i < ManagedPowerSpecs.Length; i++)
            {
                if (ManagedPowerSpecs[i].SubGuid == sub && ManagedPowerSpecs[i].SetGuid == set)
                    return true;
            }
            return false;
        }

        static bool IsAllowedRegSpec(RegistryHive hive, string subKey, string valName)
        {
            for (int i = 0; i < ManagedRegSpecs.Length; i++)
            {
                if (ManagedRegSpecs[i].Hive == hive &&
                    ManagedRegSpecs[i].SubKey.Equals(subKey, StringComparison.OrdinalIgnoreCase) &&
                    ManagedRegSpecs[i].ValueName.Equals(valName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        // ==================== ВИЗУАЛЬНЫЕ ХЕЛПЕРЫ (ОБЪЁМНЫЙ UI) ====================
        static AdviceItem MakeTip(string tag, ConsoleColor color, string text)
        {
            return new AdviceItem { Tag = tag, TagColor = color, Text = text };
        }

        static void DrawAdviceBox(string title, List<AdviceItem> items)
        {
            if (items == null || items.Count == 0) return;

            int dashCount = BOX_INNER - 8 - title.Length;
            if (dashCount < 1) dashCount = 1;

            Console.WriteLine();
            Console.Write("  ");
            Console.ForegroundColor = Accent;
            Console.Write("╔══[ ");
            Console.ForegroundColor = ConsoleColor.White;
            Console.Write("■ " + title);
            Console.ForegroundColor = Accent;
            Console.WriteLine(" ]" + new string(CH_DBLH, dashCount) + "╗");

            for (int i = 0; i < items.Count; i++)
            {
                AdviceItem item = items[i];
                string tag = item.Tag ?? "";
                int prefixLen = 4 + tag.Length + 2;
                int firstMax = BOX_INNER - prefixLen - 2;
                int nextMax = BOX_INNER - 4 - 2;

                List<string> lines = WrapTextTwoWidths(item.Text, firstMax, nextMax);

                for (int w = 0; w < lines.Count; w++)
                {
                    Console.Write("  ");
                    Console.ForegroundColor = Accent;
                    Console.Write("║");

                    if (w == 0)
                    {
                        Console.Write("  ");
                        Console.ForegroundColor = item.TagColor;
                        Console.Write("► " + tag + ":");
                        Console.ForegroundColor = ConsoleColor.Gray;
                        Console.Write(" " + lines[w]);
                        int pad = BOX_INNER - (prefixLen + lines[w].Length);
                        if (pad > 0) Console.Write(new string(' ', pad));
                    }
                    else
                    {
                        Console.ForegroundColor = ConsoleColor.Gray;
                        Console.Write("    " + lines[w]);
                        int pad = BOX_INNER - (4 + lines[w].Length);
                        if (pad > 0) Console.Write(new string(' ', pad));
                    }

                    Console.ForegroundColor = Accent;
                    Console.Write("║");
                    Console.ForegroundColor = ConsoleColor.DarkGray;
                    Console.WriteLine("░");
                }
            }

            Console.Write("  ");
            Console.ForegroundColor = Accent;
            Console.Write("╚" + new string(CH_DBLH, BOX_INNER) + "╝");
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine("░");
            Console.WriteLine("   " + new string(CH_SHADE, BOX_INNER + 2));
            Console.ResetColor();
        }

        static List<string> WrapTextTwoWidths(string text, int firstWidth, int nextWidth)
        {
            List<string> result = new List<string>();
            if (string.IsNullOrEmpty(text))
            {
                result.Add("");
                return result;
            }

            if (firstWidth < 12) firstWidth = 12;
            if (nextWidth < 12) nextWidth = 12;

            string[] words = text.Split(' ');
            StringBuilder line = new StringBuilder();
            int limit = firstWidth;

            for (int i = 0; i < words.Length; i++)
            {
                string word = words[i];
                if (word.Length == 0) continue;

                if (line.Length > 0 && line.Length + 1 + word.Length <= limit)
                {
                    line.Append(" " + word);
                    continue;
                }

                if (line.Length > 0)
                {
                    result.Add(line.ToString());
                    line.Length = 0;
                    limit = nextWidth;
                }

                while (word.Length > limit)
                {
                    result.Add(word.Substring(0, limit));
                    word = word.Substring(limit);
                    limit = nextWidth;
                }

                if (word.Length > 0)
                {
                    line.Append(word);
                }
            }

            if (line.Length > 0)
            {
                result.Add(line.ToString());
            }

            if (result.Count == 0) result.Add("");
            return result;
        }

        static void WriteBoxTop(ConsoleColor border)
        {
            Console.Write("  ");
            Console.ForegroundColor = border;
            Console.WriteLine("╔" + new string(CH_DBLH, BOX_INNER) + "╗");
            Console.ResetColor();
        }

        static void WriteBoxSep(ConsoleColor border)
        {
            Console.Write("  ");
            Console.ForegroundColor = border;
            Console.Write("╠" + new string(CH_DBLH, BOX_INNER) + "╣");
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine("░");
            Console.ResetColor();
        }

        static void WriteBoxBottom(ConsoleColor border)
        {
            Console.Write("  ");
            Console.ForegroundColor = border;
            Console.Write("╚" + new string(CH_DBLH, BOX_INNER) + "╝");
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine("░");
            Console.WriteLine("   " + new string(CH_SHADE, BOX_INNER + 2));
            Console.ResetColor();
        }

        static void WriteBoxEmpty(ConsoleColor border)
        {
            Console.Write("  ");
            Console.ForegroundColor = border;
            Console.Write("║" + new string(' ', BOX_INNER) + "║");
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine("░");
            Console.ResetColor();
        }

        static void WriteBoxCenter(string text, ConsoleColor border, ConsoleColor textColor)
        {
            Console.Write("  ");
            Console.ForegroundColor = border;
            Console.Write("║");
            Console.ForegroundColor = textColor;
            Console.Write(PadCenter(text, BOX_INNER));
            Console.ForegroundColor = border;
            Console.Write("║");
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine("░");
            Console.ResetColor();
        }

        static void WriteBoxLeft(string text, ConsoleColor border, ConsoleColor textColor)
        {
            Console.Write("  ");
            Console.ForegroundColor = border;
            Console.Write("║");
            Console.ForegroundColor = textColor;
            Console.Write(PadFixed(text, BOX_INNER));
            Console.ForegroundColor = border;
            Console.Write("║");
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine("░");
            Console.ResetColor();
        }

        static void DrawLogoInsideBox(ConsoleColor border, ConsoleColor topBlockColor, ConsoleColor botBlockColor, ConsoleColor shadeColor)
        {
            for (int i = 0; i < LogoLines.Length; i++)
            {
                string line = PadCenter(LogoLines[i], BOX_INNER);
                ConsoleColor fillCol = (i < 3) ? topBlockColor : botBlockColor;

                Console.Write("  ");
                Console.ForegroundColor = border;
                Console.Write("║");
                for (int c = 0; c < line.Length; c++)
                {
                    char ch = line[c];
                    Console.ForegroundColor = (ch == CH_BLOCK) ? fillCol : shadeColor;
                    Console.Write(ch);
                }
                Console.ForegroundColor = border;
                Console.Write("║");
                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.WriteLine("░");
            }
            Console.ResetColor();
        }

        static void DrawTwoCardsRow(ConsoleColor outer, string left, ConsoleColor cLeft, string right, ConsoleColor cRight)
        {
            Console.Write("  ");
            Console.ForegroundColor = outer; Console.Write("║    ");
            Console.ForegroundColor = cLeft; Console.Write(left);
            Console.Write("    ");
            Console.ForegroundColor = cRight; Console.Write(right);
            Console.ForegroundColor = outer; Console.Write("    ║");
            Console.ForegroundColor = ConsoleColor.DarkGray; Console.WriteLine("░");
            Console.ResetColor();
        }

        static void DrawTwoCardsContent(ConsoleColor outer,
            string lb, ConsoleColor cLeft, string lt, ConsoleColor cLeftText, string rb, string sh1,
            string lb2, ConsoleColor cRight, string rt, ConsoleColor cRightText, string rb2, string sh2)
        {
            Console.Write("  ");
            Console.ForegroundColor = outer; Console.Write("║    ");
            Console.ForegroundColor = cLeft; Console.Write(lb);
            Console.ForegroundColor = cLeftText; Console.Write(lt);
            Console.ForegroundColor = cLeft; Console.Write(rb);
            Console.ForegroundColor = ConsoleColor.DarkGray; Console.Write(sh1);

            Console.Write("    ");

            Console.ForegroundColor = cRight; Console.Write(lb2);
            Console.ForegroundColor = cRightText; Console.Write(rt);
            Console.ForegroundColor = cRight; Console.Write(rb2);
            Console.ForegroundColor = ConsoleColor.DarkGray; Console.Write(sh2);

            Console.ForegroundColor = outer; Console.Write("    ║");
            Console.ForegroundColor = ConsoleColor.DarkGray; Console.WriteLine("░");
            Console.ResetColor();
        }

        static void DrawTwoCardsBottom(ConsoleColor outer, string left, ConsoleColor cLeft, string right, ConsoleColor cRight)
        {
            Console.Write("  ");
            Console.ForegroundColor = outer; Console.Write("║    ");
            Console.ForegroundColor = cLeft; Console.Write(left);
            Console.ForegroundColor = ConsoleColor.DarkGray; Console.Write("░");
            Console.Write("    ");
            Console.ForegroundColor = cRight; Console.Write(right);
            Console.ForegroundColor = ConsoleColor.DarkGray; Console.Write("░");
            Console.ForegroundColor = outer; Console.Write("    ║");
            Console.ForegroundColor = ConsoleColor.DarkGray; Console.WriteLine("░");
            Console.ResetColor();
        }

        static void DrawTwoCardsShadow(ConsoleColor outer)
        {
            Console.Write("  ");
            Console.ForegroundColor = outer; Console.Write("║    ");
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.Write(" " + new string(CH_SHADE, 30) + "    " + " " + new string(CH_SHADE, 30));
            Console.ForegroundColor = outer; Console.Write("    ║");
            Console.ForegroundColor = ConsoleColor.DarkGray; Console.WriteLine("░");
            Console.ResetColor();
        }

        static void DrawWideCardTop(ConsoleColor outer, ConsoleColor cardCol)
        {
            Console.Write("  ");
            Console.ForegroundColor = outer; Console.Write("║    ");
            Console.ForegroundColor = cardCol; Console.Write("┌" + new string(CH_LINEH, 63) + "┐ ");
            Console.ForegroundColor = outer; Console.Write("    ║");
            Console.ForegroundColor = ConsoleColor.DarkGray; Console.WriteLine("░");
            Console.ResetColor();
        }

        static void DrawWideCardMid(ConsoleColor outer, ConsoleColor cardCol, string text, ConsoleColor textCol)
        {
            Console.Write("  ");
            Console.ForegroundColor = outer; Console.Write("║    ");
            Console.ForegroundColor = cardCol; Console.Write("│");
            Console.ForegroundColor = textCol; Console.Write(PadCenter(text, 63));
            Console.ForegroundColor = cardCol; Console.Write("│");
            Console.ForegroundColor = ConsoleColor.DarkGray; Console.Write("░");
            Console.ForegroundColor = outer; Console.Write("    ║");
            Console.ForegroundColor = ConsoleColor.DarkGray; Console.WriteLine("░");
            Console.ResetColor();
        }

        static void DrawWideCardBot(ConsoleColor outer, ConsoleColor cardCol)
        {
            Console.Write("  ");
            Console.ForegroundColor = outer; Console.Write("║    ");
            Console.ForegroundColor = cardCol; Console.Write("└" + new string(CH_LINEH, 63) + "┘");
            Console.ForegroundColor = ConsoleColor.DarkGray; Console.Write("░");
            Console.ForegroundColor = outer; Console.Write("    ║");
            Console.ForegroundColor = ConsoleColor.DarkGray; Console.WriteLine("░");
            Console.ResetColor();
        }

        static void DrawWideCardShadow(ConsoleColor outer)
        {
            Console.Write("  ");
            Console.ForegroundColor = outer; Console.Write("║    ");
            Console.ForegroundColor = ConsoleColor.DarkGray; Console.Write(" " + new string(CH_SHADE, 65));
            Console.ForegroundColor = outer; Console.Write("    ║");
            Console.ForegroundColor = ConsoleColor.DarkGray; Console.WriteLine("░");
            Console.ResetColor();
        }

        static void WriteSplitEmpty(ConsoleColor border)
        {
            Console.Write("  ");
            Console.ForegroundColor = border; Console.Write("║");
            Console.Write(new string(' ', COL_LEFT));
            Console.ForegroundColor = ConsoleColor.DarkGray; Console.Write("│");
            Console.Write(new string(' ', COL_RIGHT));
            Console.ForegroundColor = border; Console.Write("║");
            Console.ForegroundColor = ConsoleColor.DarkGray; Console.WriteLine("░");
            Console.ResetColor();
        }

        static void WriteSplitRow(ConsoleColor border, string k1, string t1, string k2, string t2)
        {
            Console.Write("  ");
            Console.ForegroundColor = border; Console.Write("║");

            Console.Write("  ");
            Console.ForegroundColor = border; Console.Write(PadFixed(k1, 4));
            Console.ForegroundColor = ConsoleColor.White; Console.Write(" " + PadFixed(t1, COL_LEFT - 7));

            Console.ForegroundColor = ConsoleColor.DarkGray; Console.Write("│");

            Console.Write("  ");
            Console.ForegroundColor = border; Console.Write(PadFixed(k2, 4));
            Console.ForegroundColor = ConsoleColor.White; Console.Write(" " + PadFixed(t2, COL_RIGHT - 7));

            Console.ForegroundColor = border; Console.Write("║");
            Console.ForegroundColor = ConsoleColor.DarkGray; Console.WriteLine("░");
            Console.ResetColor();
        }

        static void PrintHeader(string title)
        {
            Console.WriteLine();
            WriteBoxTop(Accent);
            WriteBoxCenter(title, Accent, ConsoleColor.White);
            WriteBoxBottom(Accent);
            Console.WriteLine();
        }

        static string PadCenter(string text, int width)
        {
            if (text == null) text = "";
            if (text.Length >= width) return text.Substring(0, width);
            int left = (width - text.Length) / 2;
            int right = width - text.Length - left;
            return new string(' ', left) + text + new string(' ', right);
        }

        static string PadFixed(string text, int width)
        {
            if (text == null) text = "";
            if (text.Length > width) return text.Substring(0, width);
            return text.PadRight(width);
        }

        // ==================== СИСТЕМНЫЕ УТИЛИТЫ ====================
        static bool DetectLaptop()
        {
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT ChassisTypes FROM Win32_SystemEnclosure"))
                using (ManagementObjectCollection col = s.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            ushort[] types = mo["ChassisTypes"] as ushort[];
                            if (types != null)
                            {
                                for (int i = 0; i < types.Length; i++)
                                {
                                    ushort ct = types[i];
                                    if (ct == 8 || ct == 9 || ct == 10 || ct == 11 || ct == 14 || ct == 30 || ct == 31 || ct == 32)
                                        return true;
                                    if (ct == 3 || ct == 4 || ct == 6 || ct == 7 || ct == 13 || ct == 15 || ct == 35)
                                        return false;
                                }
                            }
                        }
                    }
                }
            }
            catch { }

            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT PCSystemType FROM Win32_ComputerSystem"))
                using (ManagementObjectCollection col = s.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            if (mo["PCSystemType"] != null)
                            {
                                int pt = Convert.ToInt32(mo["PCSystemType"]);
                                if (pt == 2 || pt == 8) return true;
                                if (pt == 1 || pt == 3 || pt == 4 || pt == 5 || pt == 6 || pt == 7) return false;
                            }
                        }
                    }
                }
            }
            catch { }

            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT Name, Caption, Description FROM Win32_Battery"))
                using (ManagementObjectCollection col = s.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            string info = ((mo["Name"] ?? "") + " " + (mo["Caption"] ?? "") + " " + (mo["Description"] ?? "")).ToUpperInvariant();
                            if (info.IndexOf("UPS", StringComparison.Ordinal) >= 0 || info.IndexOf("ИБП", StringComparison.Ordinal) >= 0)
                                continue;
                            return true;
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        static bool DetectModernStandby()
        {
            int code;
            string raw = RunCmdEx(ExePowerCfg, "/a", 8000, out code);
            if (code != 0 || string.IsNullOrEmpty(raw)) return false;

            string[] lines = raw.Split(new char[] { '\r', '\n' });
            bool inFirstBlock = false;
            for (int i = 0; i < lines.Length; i++)
            {
                string t = lines[i].Trim();
                if (t.Length == 0)
                {
                    if (inFirstBlock) break;
                    continue;
                }
                inFirstBlock = true;
                if (Regex.IsMatch(t, @"\(S0\b", RegexOptions.IgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        static bool IsAdmin()
        {
            using (WindowsIdentity id = WindowsIdentity.GetCurrent())
            {
                WindowsPrincipal pr = new WindowsPrincipal(id);
                return pr.IsInRole(WindowsBuiltInRole.Administrator);
            }
        }

        static void Pause()
        {
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine("\n  Нажми любую клавишу для возврата...");
            Console.ResetColor();
            Console.ReadKey(true);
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
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("  Ошибка запуска " + Path.GetFileName(exePath) + ": " + ex.Message);
                Console.ResetColor();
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