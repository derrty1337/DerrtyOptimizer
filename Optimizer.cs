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

    struct Rgb
    {
        public byte R;
        public byte G;
        public byte B;

        public Rgb(byte r, byte g, byte b)
        {
            R = r;
            G = g;
            B = b;
        }
    }

    class UiTheme
    {
        public string Name;
        public string HudTitle;
        public Rgb Accent;
        public Rgb[] LogoGradient;
        public Rgb BgActiveCard;
        public ConsoleColor FallbackAccent;

        public UiTheme(
            string name,
            string hudTitle,
            Rgb accent,
            Rgb[] logoGradient,
            Rgb bgActiveCard,
            ConsoleColor fallbackAccent)
        {
            Name = name;
            HudTitle = hudTitle;
            Accent = accent;
            LogoGradient = logoGradient;
            BgActiveCard = bgActiveCard;
            FallbackAccent = fallbackAccent;
        }
    }

    class StartupItem
    {
        public int Index;
        public string Name;
        public string Command;
        public string SourceTag;
        public RegistryHive ApprovedHive;
        public string ApprovedSubKey;
        public string ApprovedValueName;
        public bool IsEnabled;
        public bool IsSystem;
    }

    static class UiCore
    {
        private const int STD_OUTPUT_HANDLE = -11;
        private const uint ENABLE_VIRTUAL_TERMINAL_PROCESSING = 0x0004u;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GetStdHandle(int nStdHandle);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetConsoleMode(IntPtr hConsoleHandle, out uint lpMode);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetConsoleMode(IntPtr hConsoleHandle, uint dwMode);

        private static readonly Regex AnsiRegex = new Regex("\u001b\\[[0-9;]*[A-Za-z]", RegexOptions.Compiled);

        public const string RESET_ALL = "\u001b[0m";
        public const string BOLD_SEQ  = "\u001b[1m";
        public const string NORM_SEQ  = "\u001b[22m";
        public const string CLEAR_EOL = "\u001b[K";

        // Геометрия сетки: 84 символа окно (+ 2 пробела гладкой тени справа при достаточной ширине)
        public const int OUTER_WIDTH = 84;
        public const int PANEL_INNER = 82;
        public const int CARD_WIDE   = 78;
        public const int CARD_HALF   = 37;

        // Двойная внешняя рамка с разделителем (одинаковый вид в Windows Terminal и conhost)
        public const char BOX_TL = '\u2554'; // ╔
        public const char BOX_H  = '\u2550'; // ═
        public const char BOX_TR = '\u2557'; // ╗
        public const char BOX_V  = '\u2551'; // ║
        public const char BOX_BL = '\u255A'; // ╚
        public const char BOX_BR = '\u255D'; // ╝
        public const char BOX_SL = '\u255F'; // ╟
        public const char BOX_SR = '\u2562'; // ╢

        // Тонкие внутренние рамки карточек
        public const char TH_TL = '\u250C'; // ┌
        public const char TH_H  = '\u2500'; // ─
        public const char TH_TR = '\u2510'; // ┐
        public const char TH_V  = '\u2502'; // │
        public const char TH_BL = '\u2514'; // └
        public const char TH_BR = '\u2518'; // ┘

        // Безопасные моноширинные глифы (Unicode-escape, без ▓▒░)
        public const char CH_FULL  = '\u2588'; // █
        public const char CH_UP    = '\u2580'; // ▀
        public const char CH_LOW   = '\u2584'; // ▄
        public const char CH_LEFT  = '\u258C'; // ▌
        public const char CH_RIGHT = '\u2590'; // ▐
        public const char CH_SQ    = '\u25A0'; // ■
        public const char CH_ARROW = '\u2192'; // →
        public const char CH_DASH  = '\u2014'; // —
        public const char CH_BUL   = '\u2022'; // •
        public const char CH_DAQ   = '\u00BB'; // »

        // Палитра поверхностей (гладкие тени BG_SHADOW без ▓▒░)
        public static readonly Rgb BG_CANVAS      = new Rgb(14, 18, 27);   // #0E121B
        public static readonly Rgb BG_SHADOW      = new Rgb(6, 8, 13);     // #06080D
        public static readonly Rgb BG_PANEL       = new Rgb(19, 25, 38);   // #131926
        public static readonly Rgb BG_CARD        = new Rgb(26, 34, 51);   // #1A2233
        public static readonly Rgb BORDER_MUTED   = new Rgb(42, 52, 71);   // #2A3447
        public static readonly Rgb TEXT_PRIMARY   = new Rgb(230, 237, 243);// #E6EDF3
        public static readonly Rgb TEXT_SECONDARY = new Rgb(124, 136, 158);// #7C889E

        // Семантические цвета статусов
        public static readonly Rgb SEM_OK   = new Rgb(16, 185, 129);
        public static readonly Rgb SEM_WARN = new Rgb(245, 158, 11);
        public static readonly Rgb SEM_ERR  = new Rgb(244, 63, 94);
        public static readonly Rgb SEM_INFO = new Rgb(56, 189, 248);

        // 4 адаптивные темы с плавным 5-ступенчатым градиентом логотипа
        public static readonly UiTheme ThemeStartHub = new UiTheme(
            "START HUB",
            "OPTIMIZER // START HUB",
            new Rgb(56, 189, 248),
            new Rgb[]
            {
                new Rgb(165, 243, 252),
                new Rgb(103, 232, 249),
                new Rgb(56, 189, 248),
                new Rgb(14, 165, 233),
                new Rgb(2, 132, 199)
            },
            new Rgb(20, 41, 59),
            ConsoleColor.Cyan);

        public static readonly UiTheme ThemeDesktop = new UiTheme(
            "DESKTOP",
            "OPTIMIZER // DESKTOP",
            new Rgb(217, 70, 239),
            new Rgb[]
            {
                new Rgb(245, 208, 254),
                new Rgb(232, 121, 249),
                new Rgb(217, 70, 239),
                new Rgb(192, 38, 211),
                new Rgb(147, 51, 234)
            },
            new Rgb(40, 24, 54),
            ConsoleColor.Magenta);

        public static readonly UiTheme ThemeLaptop = new UiTheme(
            "LAPTOP",
            "OPTIMIZER // LAPTOP",
            new Rgb(245, 158, 11),
            new Rgb[]
            {
                new Rgb(254, 240, 138),
                new Rgb(251, 191, 36),
                new Rgb(245, 158, 11),
                new Rgb(217, 119, 6),
                new Rgb(180, 83, 9)
            },
            new Rgb(44, 34, 20),
            ConsoleColor.Yellow);

        public static readonly UiTheme ThemeBenchmark = new UiTheme(
            "BENCHMARK HUB",
            "OPTIMIZER // BENCHMARK HUB",
            new Rgb(16, 185, 129),
            new Rgb[]
            {
                new Rgb(167, 243, 208),
                new Rgb(52, 211, 153),
                new Rgb(16, 185, 129),
                new Rgb(5, 150, 105),
                new Rgb(4, 120, 87)
            },
            new Rgb(18, 43, 37),
            ConsoleColor.Green);

        // Эталонный 5-строчный логотип OPTIMIZER (ровно 62 символа в каждой строке, Unicode-escape)
        private static readonly string[] LOGO_LINES = new string[]
        {
            " \u2584\u2588\u2588\u2588\u2588\u2584  \u2588\u2588\u2588\u2588\u2588\u2588\u2584 \u2588\u2588\u2588\u2588\u2588\u2588 \u2588\u2588 \u2588\u2588\u2588   \u2588\u2588\u2588 \u2588\u2588 \u2588\u2588\u2588\u2588\u2588\u2588\u2588 \u2588\u2588\u2588\u2588\u2588\u2588 \u2588\u2588\u2588\u2588\u2588\u2588\u2584",
            "\u2588\u2588\u2580  \u2580\u2588\u2588 \u2588\u2588   \u2588\u2588   \u2588\u2588   \u2588\u2588 \u2588\u2588\u2588\u2588 \u2588\u2588\u2588\u2588 \u2588\u2588    \u2584\u2588\u2588\u2580 \u2588\u2588     \u2588\u2588   \u2588\u2588",
            "\u2588\u2588    \u2588\u2588 \u2588\u2588\u2588\u2588\u2588\u2588\u2580   \u2588\u2588   \u2588\u2588 \u2588\u2588 \u2588\u2588\u2588 \u2588\u2588 \u2588\u2588   \u2584\u2588\u2588\u2580  \u2588\u2588\u2588\u2588\u2588  \u2588\u2588\u2588\u2588\u2588\u2588\u2580",
            "\u2588\u2588\u2584  \u2584\u2588\u2588 \u2588\u2588        \u2588\u2588   \u2588\u2588 \u2588\u2588  \u2588  \u2588\u2588 \u2588\u2588  \u2584\u2588\u2588\u2580   \u2588\u2588     \u2588\u2588  \u2580\u2588\u2588",
            " \u2580\u2588\u2588\u2588\u2588\u2580  \u2588\u2588        \u2588\u2588   \u2588\u2588 \u2588\u2588     \u2588\u2588 \u2588\u2588 \u2588\u2588\u2588\u2588\u2588\u2588\u2588 \u2588\u2588\u2588\u2588\u2588\u2588 \u2588\u2588   \u2588\u2588"
        };

        public static bool TrueColorEnabled = false;
        public static UiTheme CurrentTheme = ThemeStartHub;

        public static int CurrentPadLeft = 0;
        public static bool CurrentDrawShadow = false;

        public static string VersionTag
        {
            get
            {
                string raw = Program.APP_VERSION;
                if (raw.EndsWith("v", StringComparison.OrdinalIgnoreCase))
                    return "v" + raw.Substring(0, raw.Length - 1);
                return "v" + raw;
            }
        }

        public static bool EnableTrueColor()
        {
            Console.OutputEncoding = Encoding.UTF8;
            // ВАЖНО: Console.InputEncoding НЕ трогать (оставить системный OEM для кириллицы в .NET 4.8)

            try
            {
                IntPtr handle = GetStdHandle(STD_OUTPUT_HANDLE);
                if (handle == IntPtr.Zero || handle == new IntPtr(-1))
                {
                    TrueColorEnabled = false;
                    return false;
                }

                uint mode;
                if (!GetConsoleMode(handle, out mode))
                {
                    TrueColorEnabled = false;
                    return false;
                }

                mode |= ENABLE_VIRTUAL_TERMINAL_PROCESSING;
                TrueColorEnabled = SetConsoleMode(handle, mode);
                return TrueColorEnabled;
            }
            catch
            {
                TrueColorEnabled = false;
                return false;
            }
        }

        public static void SetTheme(UiTheme theme)
        {
            CurrentTheme = theme ?? ThemeStartHub;
        }

        public static void ResetForExit()
        {
            try
            {
                if (TrueColorEnabled) Console.Write(RESET_ALL);
                Console.ResetColor();
            }
            catch { }
        }

        public static void ShutdownConsole()
        {
            try
            {
                if (TrueColorEnabled)
                {
                    Console.Write(RESET_ALL + "\u001b[2J\u001b[3J\u001b[H");
                }
                Console.ResetColor();
                if (!TrueColorEnabled)
                {
                    Console.Clear();
                }
            }
            catch { }
        }

        public static string Fg(int r, int g, int b)
        {
            if (!TrueColorEnabled) return "";
            return string.Format("\u001b[38;2;{0};{1};{2}m", r, g, b);
        }

        public static string Fg(Rgb c)
        {
            return Fg(c.R, c.G, c.B);
        }

        public static string Bg(int r, int g, int b)
        {
            if (!TrueColorEnabled) return "";
            return string.Format("\u001b[48;2;{0};{1};{2}m", r, g, b);
        }

        public static string Bg(Rgb c)
        {
            return Bg(c.R, c.G, c.B);
        }

        public static string Bold()
        {
            return TrueColorEnabled ? BOLD_SEQ : "";
        }

        public static string Normal()
        {
            return TrueColorEnabled ? NORM_SEQ : "";
        }

        public static string CanvasBase()
        {
            if (!TrueColorEnabled) return "";
            return NORM_SEQ + Bg(BG_CANVAS) + Fg(TEXT_PRIMARY);
        }

        public static string CanvasEol()
        {
            if (!TrueColorEnabled) return Environment.NewLine;
            return NORM_SEQ + Bg(BG_CANVAS) + Fg(TEXT_PRIMARY) + CLEAR_EOL + "\r\n";
        }

        public static string StripAnsi(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return AnsiRegex.Replace(text, "");
        }

        public static int VisibleLength(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            return AnsiRegex.Replace(text, "").Length;
        }

        public static string PadRightAnsi(string text, int totalWidth)
        {
            if (text == null) text = "";
            int len = VisibleLength(text);
            if (len >= totalWidth) return text;
            return text + new string(' ', totalWidth - len);
        }

        public static string PadCenterAnsi(string text, int totalWidth)
        {
            if (text == null) text = "";
            int len = VisibleLength(text);
            if (len >= totalWidth) return text;
            int left = (totalWidth - len) / 2;
            int right = totalWidth - len - left;
            return new string(' ', left) + text + new string(' ', right);
        }

        public static string TruncatePlain(string text, int maxLen)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (maxLen <= 0) return "";
            if (text.Length <= maxLen) return text;
            if (maxLen <= 3) return text.Substring(0, maxLen);
            return text.Substring(0, maxLen - 3) + "...";
        }

        public static void ComputeLayout(int frameBodyRows, bool centerVertically, out int padLeft, out int padTop, out bool drawShadow)
        {
            int winW = 94;
            int winH = 34;
            try
            {
                winW = Console.WindowWidth;
                winH = Console.WindowHeight;
            }
            catch { }

            drawShadow = TrueColorEnabled && (winW >= OUTER_WIDTH + 2);
            int totalWidth = OUTER_WIDTH + (drawShadow ? 2 : 0);
            padLeft = Math.Max(0, (winW - totalWidth) / 2);

            if (centerVertically)
            {
                int totalFrameHeight = frameBodyRows + (drawShadow ? 1 : 0) + 2;
                padTop = Math.Max(0, (winH - totalFrameHeight) / 2);
            }
            else
            {
                padTop = 1;
            }

            CurrentPadLeft = padLeft;
            CurrentDrawShadow = drawShadow;
        }

        public static string LeftMargin()
        {
            return (CurrentPadLeft > 0) ? new string(' ', CurrentPadLeft) : "";
        }

        public static void BeginFrame(StringBuilder sb, int frameBodyRows, bool centerVertically)
        {
            int padLeft, padTop;
            bool drawShadow;
            ComputeLayout(frameBodyRows, centerVertically, out padLeft, out padTop, out drawShadow);

            if (TrueColorEnabled)
            {
                sb.Append(NORM_SEQ);
                sb.Append(Bg(BG_CANVAS));
                sb.Append(Fg(TEXT_PRIMARY));
                sb.Append("\u001b[2J\u001b[3J\u001b[H");
            }
            else
            {
                Console.Clear();
            }

            for (int i = 0; i < padTop; i++)
            {
                sb.Append(CanvasEol());
            }
        }

        public static void FlushFrame(StringBuilder sb)
        {
            string payload = sb.ToString();
            if (TrueColorEnabled)
            {
                Console.Write(payload);
            }
            else
            {
                Console.Write(StripAnsi(payload));
            }
        }

        public static void RestoreCanvasState()
        {
            if (TrueColorEnabled)
            {
                Console.Write(CanvasBase());
            }
            else
            {
                Console.ResetColor();
            }
        }

        public static Rgb ResolveSemanticColor(ConsoleColor cc, ConsoleColor currentFallbackAccent)
        {
            if (cc == currentFallbackAccent) return CurrentTheme.Accent;
            switch (cc)
            {
                case ConsoleColor.Green:       return SEM_OK;
                case ConsoleColor.Yellow:      return SEM_WARN;
                case ConsoleColor.Red:         return SEM_ERR;
                case ConsoleColor.Cyan:        return SEM_INFO;
                case ConsoleColor.Magenta:     return ThemeDesktop.Accent;
                case ConsoleColor.White:       return TEXT_PRIMARY;
                case ConsoleColor.Gray:        return TEXT_PRIMARY;
                case ConsoleColor.DarkGray:    return TEXT_SECONDARY;
                default:                       return CurrentTheme.Accent;
            }
        }

        private static ConsoleColor NearestFallbackColor(Rgb c)
        {
            if (c.R == TEXT_PRIMARY.R && c.G == TEXT_PRIMARY.G && c.B == TEXT_PRIMARY.B) return ConsoleColor.White;
            if (c.R == TEXT_SECONDARY.R && c.G == TEXT_SECONDARY.G && c.B == TEXT_SECONDARY.B) return ConsoleColor.DarkGray;
            if (c.R == SEM_OK.R && c.G == SEM_OK.G && c.B == SEM_OK.B) return ConsoleColor.Green;
            if (c.R == SEM_WARN.R && c.G == SEM_WARN.G && c.B == SEM_WARN.B) return ConsoleColor.Yellow;
            if (c.R == SEM_ERR.R && c.G == SEM_ERR.G && c.B == SEM_ERR.B) return ConsoleColor.Red;
            if (c.R == SEM_INFO.R && c.G == SEM_INFO.G && c.B == SEM_INFO.B) return ConsoleColor.Cyan;
            return CurrentTheme.FallbackAccent;
        }

        public static void WriteLine(string text, Rgb fg, bool bold)
        {
            string raw = text ?? "";
            string prefix = LeftMargin();
            string outText;
            if (raw.StartsWith("\r"))
            {
                outText = "\r" + prefix + raw.Substring(1);
            }
            else
            {
                outText = prefix + raw;
            }

            if (TrueColorEnabled)
            {
                Console.Write(
                    (bold ? BOLD_SEQ : NORM_SEQ) +
                    Bg(BG_CANVAS) +
                    Fg(fg) +
                    outText +
                    CanvasEol());
            }
            else
            {
                Console.ForegroundColor = NearestFallbackColor(fg);
                Console.WriteLine(StripAnsi(outText));
                Console.ResetColor();
            }
        }

        public static void WriteLine(string text)
        {
            WriteLine(text, TEXT_PRIMARY, false);
        }

        public static void WriteEmptyLine()
        {
            if (TrueColorEnabled)
            {
                Console.Write(CanvasEol());
            }
            else
            {
                Console.WriteLine();
            }
        }

        public static void Write(string text, Rgb fg, bool bold)
        {
            string raw = text ?? "";
            string prefix = LeftMargin();
            string outText = raw.StartsWith("\r") ? ("\r" + prefix + raw.Substring(1)) : (prefix + raw);

            if (TrueColorEnabled)
            {
                Console.Write(
                    (bold ? BOLD_SEQ : NORM_SEQ) +
                    Bg(BG_CANVAS) +
                    Fg(fg) +
                    outText +
                    NORM_SEQ +
                    Bg(BG_CANVAS) +
                    Fg(TEXT_PRIMARY));
            }
            else
            {
                Console.ForegroundColor = NearestFallbackColor(fg);
                Console.Write(StripAnsi(outText));
                Console.ResetColor();
            }
        }

        public static void WritePrompt(string promptText)
        {
            string pad = LeftMargin();
            if (TrueColorEnabled)
            {
                Console.Write(
                    CanvasEol() +
                    Bg(BG_CANVAS) +
                    pad +
                    BOLD_SEQ + Fg(CurrentTheme.Accent) + CH_DAQ + " " +
                    NORM_SEQ + Fg(TEXT_PRIMARY) + promptText +
                    Fg(CurrentTheme.Accent) + " > " +
                    Fg(TEXT_PRIMARY));
            }
            else
            {
                Console.WriteLine();
                Console.ForegroundColor = CurrentTheme.FallbackAccent;
                Console.Write(pad + CH_DAQ + " " + promptText + " > ");
                Console.ResetColor();
            }
        }

        public static void WriteInlinePrompt(string promptText)
        {
            string pad = LeftMargin();
            if (TrueColorEnabled)
            {
                Console.Write(
                    Bg(BG_CANVAS) +
                    pad +
                    BOLD_SEQ + Fg(CurrentTheme.Accent) + CH_DAQ + " " +
                    NORM_SEQ + Fg(TEXT_PRIMARY) + promptText);
            }
            else
            {
                Console.ForegroundColor = CurrentTheme.FallbackAccent;
                Console.Write(pad + CH_DAQ + " " + promptText);
                Console.ResetColor();
            }
        }

        private static void AppendRightShadow(StringBuilder sb)
        {
            if (CurrentDrawShadow)
            {
                sb.Append(Bg(BG_SHADOW));
                sb.Append("  ");
            }
        }

        public static void AppendBottomShadow(StringBuilder sb)
        {
            if (!CurrentDrawShadow) return;
            sb.Append(Bg(BG_CANVAS));
            sb.Append(' ', CurrentPadLeft + 2);
            sb.Append(Bg(BG_SHADOW));
            sb.Append(' ', OUTER_WIDTH);
            sb.Append(CanvasEol());
        }

        public static void AppendHudTop(StringBuilder sb, UiTheme theme, string leftTitle)
        {
            string ver = VersionTag;
            string rightTag =
                Fg(theme.Accent) + "[" +
                Fg(TEXT_PRIMARY) + Bold() + " DERRTY " +
                Normal() + Fg(theme.Accent) + CH_BUL +
                Fg(TEXT_PRIMARY) + Bold() + " " + ver + " " +
                Normal() + Fg(theme.Accent) + "]" +
                new string(BOX_H, 3) + BOX_TR;

            int rightVis = VisibleLength(rightTag);
            int maxLeftText = OUTER_WIDTH - rightVis - 8;
            if (maxLeftText < 8) maxLeftText = 8;
            string safeTitle = TruncatePlain(leftTitle ?? "", maxLeftText);

            string leftTag =
                Fg(theme.Accent) + BOX_TL + BOX_H + BOX_H + "[" +
                Fg(TEXT_PRIMARY) + Bold() + " " + safeTitle + " " + Normal() +
                Fg(theme.Accent) + "]";

            int fill = OUTER_WIDTH - VisibleLength(leftTag) - rightVis;
            if (fill < 1) fill = 1;

            sb.Append(Bg(BG_CANVAS));
            sb.Append(LeftMargin());
            sb.Append(Bg(BG_PANEL));
            sb.Append(leftTag);
            sb.Append(Fg(theme.Accent));
            sb.Append(BOX_H, fill);
            sb.Append(rightTag);
            sb.Append(CanvasEol());
        }

        public static void AppendHudBottom(StringBuilder sb, UiTheme theme, string leftNavKey, string leftNavLabel, string rightTagText)
        {
            string leftPart;
            if (!string.IsNullOrEmpty(leftNavKey))
            {
                leftPart =
                    Fg(theme.Accent) + BOX_BL + BOX_H + BOX_H +
                    "[ " + Bold() + Fg(TEXT_PRIMARY) + leftNavKey + Normal() + Fg(theme.Accent) + " ] " +
                    Fg(TEXT_SECONDARY) + leftNavLabel + " ";
            }
            else if (!string.IsNullOrEmpty(leftNavLabel))
            {
                leftPart =
                    Fg(theme.Accent) + BOX_BL + BOX_H + BOX_H + "[ " +
                    Fg(TEXT_SECONDARY) + leftNavLabel +
                    Fg(theme.Accent) + " ]";
            }
            else
            {
                leftPart = Fg(theme.Accent) + BOX_BL.ToString();
            }

            string rightPart;
            if (!string.IsNullOrEmpty(rightTagText))
            {
                rightPart =
                    Fg(theme.Accent) + "[ " +
                    Fg(TEXT_SECONDARY) + rightTagText +
                    Fg(theme.Accent) + " ]" +
                    new string(BOX_H, 4) + BOX_BR;
            }
            else
            {
                rightPart = Fg(theme.Accent) + BOX_BR.ToString();
            }

            int fill = OUTER_WIDTH - VisibleLength(leftPart) - VisibleLength(rightPart);
            if (fill < 1) fill = 1;

            sb.Append(Bg(BG_CANVAS));
            sb.Append(LeftMargin());
            sb.Append(Bg(BG_PANEL));
            sb.Append(leftPart);
            sb.Append(Fg(theme.Accent));
            sb.Append(BOX_H, fill);
            sb.Append(rightPart);
            AppendRightShadow(sb);
            sb.Append(CanvasEol());
            AppendBottomShadow(sb);
        }

        public static void AppendPanelRow(StringBuilder sb, UiTheme theme, string innerContent)
        {
            sb.Append(Bg(BG_CANVAS));
            sb.Append(LeftMargin());
            sb.Append(Bg(BG_PANEL));
            sb.Append(Fg(theme.Accent));
            sb.Append(BOX_V);
            sb.Append(Bg(BG_PANEL));
            sb.Append(Fg(TEXT_PRIMARY));
            sb.Append(PadRightAnsi(innerContent, PANEL_INNER));
            sb.Append(Normal());
            sb.Append(Bg(BG_PANEL));
            sb.Append(Fg(theme.Accent));
            sb.Append(BOX_V);
            AppendRightShadow(sb);
            sb.Append(CanvasEol());
        }

        public static void AppendPanelEmpty(StringBuilder sb, UiTheme theme)
        {
            AppendPanelRow(sb, theme, "");
        }

        public static void AppendLogoBlock(StringBuilder sb, UiTheme theme, string hwLine)
        {
            // Ровно 1 пустая строка над логотипом
            AppendPanelEmpty(sb, theme);

            // 5 строк логотипа (62 символа + по 10 пробелов слева и справа = 82)
            string sidePad = new string(' ', 10);
            for (int i = 0; i < LOGO_LINES.Length; i++)
            {
                Rgb rowColor = (theme.LogoGradient != null && i < theme.LogoGradient.Length)
                    ? theme.LogoGradient[i]
                    : theme.Accent;
                string inner = sidePad + Fg(rowColor) + Bg(BG_PANEL) + LOGO_LINES[i] + sidePad;
                AppendPanelRow(sb, theme, inner);
            }

            // Ровно 1 пустая строка под логотипом
            AppendPanelEmpty(sb, theme);

            // Полноценная линия разделителя железа: ╟──[ SYS ]── <hw> ───...───╢ (ровно 84 символа)
            AppendSysDivider(sb, theme, hwLine);

            // Ровно 1 пустая строка воздуха под разделителем до карточек
            AppendPanelEmpty(sb, theme);
        }

        public static void AppendSysDivider(StringBuilder sb, UiTheme theme, string hwLine)
        {
            string hw = string.IsNullOrEmpty(hwLine) ? "Система Windows" : hwLine;
            // ╟(1) + ──(2) + [ SYS ](7) + ── (3) + hw + " "(1) + ─(min 2) + ╢(1) = 17 + hw.Length <= 84 => max 67
            const int maxHw = OUTER_WIDTH - 17;
            hw = TruncatePlain(hw, maxHw);

            string leftPart =
                Fg(theme.Accent) + BOX_SL +
                Fg(BORDER_MUTED) + TH_H + TH_H +
                Fg(theme.Accent) + "[" + Bold() + Fg(TEXT_PRIMARY) + " SYS " + Normal() + Fg(theme.Accent) + "]" +
                Fg(BORDER_MUTED) + TH_H + TH_H + " " +
                Fg(TEXT_SECONDARY) + hw + " ";

            int fill = OUTER_WIDTH - VisibleLength(leftPart) - 1;
            if (fill < 1) fill = 1;

            sb.Append(Bg(BG_CANVAS));
            sb.Append(LeftMargin());
            sb.Append(Bg(BG_PANEL));
            sb.Append(leftPart);
            sb.Append(Fg(BORDER_MUTED));
            sb.Append(TH_H, fill);
            sb.Append(Fg(theme.Accent));
            sb.Append(BOX_SR);
            AppendRightShadow(sb);
            sb.Append(CanvasEol());
        }

        public static void AppendWideCardTop(StringBuilder sb, UiTheme theme, string titlePrefix, string titleText)
        {
            string head;
            if (!string.IsNullOrEmpty(titlePrefix))
            {
                head =
                    Fg(BORDER_MUTED) + TH_TL + TH_H + TH_H +
                    Fg(theme.Accent) + "[ " + Bold() + titlePrefix + Normal() + Fg(theme.Accent) + " ] " +
                    Bold() + Fg(TEXT_PRIMARY) + titleText + Normal() + " ";
            }
            else
            {
                head =
                    Fg(BORDER_MUTED) + TH_TL + TH_H + TH_H +
                    Fg(BORDER_MUTED) + "[" + Bold() + Fg(TEXT_PRIMARY) + " " + titleText + " " + Normal() + Fg(BORDER_MUTED) + "]";
            }

            int fill = CARD_WIDE - VisibleLength(head) - 1;
            if (fill < 1) fill = 1;

            string inner =
                "  " +
                Bg(BG_CARD) + head +
                Fg(BORDER_MUTED) + new string(TH_H, fill) + TH_TR +
                Bg(BG_PANEL) + "  ";
            AppendPanelRow(sb, theme, inner);
        }

        public static void AppendWideCardRow(StringBuilder sb, UiTheme theme, string content)
        {
            string inner =
                "  " +
                Bg(BG_CARD) + Fg(BORDER_MUTED) + TH_V +
                Bg(BG_CARD) + Fg(TEXT_PRIMARY) + PadRightAnsi(content, CARD_WIDE - 2) +
                Normal() + Bg(BG_CARD) + Fg(BORDER_MUTED) + TH_V +
                Bg(BG_PANEL) + "  ";
            AppendPanelRow(sb, theme, inner);
        }

        public static void AppendWideCardBottom(StringBuilder sb, UiTheme theme)
        {
            string inner =
                "  " +
                Bg(BG_CARD) + Fg(BORDER_MUTED) + TH_BL + new string(TH_H, CARD_WIDE - 2) + TH_BR +
                Bg(BG_PANEL) + "  ";
            AppendPanelRow(sb, theme, inner);
        }

        private static string BuildHalfCardTop(UiTheme theme, string numKey, string label, bool active, string badge)
        {
            if (active)
            {
                string leftPart =
                    Fg(theme.Accent) + BOX_TL + BOX_H + BOX_H +
                    "[ " + Bold() + Fg(TEXT_PRIMARY) + numKey + Normal() + Fg(theme.Accent) + " ] " +
                    Bold() + Fg(TEXT_PRIMARY) + label + Normal() + " ";

                string rightPart;
                if (!string.IsNullOrEmpty(badge))
                {
                    rightPart =
                        Fg(theme.Accent) + "[ " + Bold() + badge + Normal() + Fg(theme.Accent) + " ]" +
                        BOX_H + BOX_H + BOX_TR;
                }
                else
                {
                    rightPart = Fg(theme.Accent) + BOX_TR.ToString();
                }

                int fill = CARD_HALF - VisibleLength(leftPart) - VisibleLength(rightPart);
                if (fill < 1) fill = 1;

                return Bg(theme.BgActiveCard) + leftPart + Fg(theme.Accent) + new string(BOX_H, fill) + rightPart;
            }
            else
            {
                string leftPart =
                    Fg(BORDER_MUTED) + TH_TL + TH_H + TH_H +
                    Fg(theme.Accent) + "[ " + Bold() + numKey + Normal() + Fg(theme.Accent) + " ] " +
                    Bold() + Fg(TEXT_PRIMARY) + label + Normal() + " ";

                int fill = CARD_HALF - VisibleLength(leftPart) - 1;
                if (fill < 1) fill = 1;

                return Bg(BG_CARD) + leftPart + Fg(BORDER_MUTED) + new string(TH_H, fill) + TH_TR;
            }
        }

        private static string BuildHalfCardRow(UiTheme theme, string text, Rgb textColor, bool bold, bool active)
        {
            Rgb bgCol = active ? theme.BgActiveCard : BG_CARD;
            string leftBar = active ? (Fg(theme.Accent) + CH_LEFT) : (Fg(BORDER_MUTED) + TH_V);
            string rightBar = active ? (Fg(theme.Accent) + BOX_V) : (Fg(BORDER_MUTED) + TH_V);

            string body = "  " + (bold ? Bold() : Normal()) + Fg(textColor) + PadRightAnsi(text ?? "", CARD_HALF - 4);
            return Bg(bgCol) + leftBar + Bg(bgCol) + body + Normal() + Bg(bgCol) + rightBar;
        }

        private static string BuildHalfCardBottom(UiTheme theme, bool active)
        {
            if (active)
            {
                return Bg(theme.BgActiveCard) + Fg(theme.Accent) + BOX_BL + new string(BOX_H, CARD_HALF - 2) + BOX_BR;
            }
            return Bg(BG_CARD) + Fg(BORDER_MUTED) + TH_BL + new string(TH_H, CARD_HALF - 2) + TH_BR;
        }

        public static void AppendHalfCardPair(
            StringBuilder sb, UiTheme theme,
            string leftKey, string leftLabel, string leftBadge, bool leftActive, string leftLine1, string leftLine2,
            string rightKey, string rightLabel, string rightBadge, bool rightActive, string rightLine1, string rightLine2)
        {
            // Геометрия: 2 + 37 + 4 + 37 + 2 = 82
            string gap = Bg(BG_PANEL) + "    ";

            AppendPanelRow(sb, theme,
                "  " + BuildHalfCardTop(theme, leftKey, leftLabel, leftActive, leftBadge) +
                gap + BuildHalfCardTop(theme, rightKey, rightLabel, rightActive, rightBadge) +
                Bg(BG_PANEL) + "  ");

            // 1 пустая строка сверху внутри карточек
            AppendPanelRow(sb, theme,
                "  " + BuildHalfCardRow(theme, "", TEXT_PRIMARY, false, leftActive) +
                gap + BuildHalfCardRow(theme, "", TEXT_PRIMARY, false, rightActive) +
                Bg(BG_PANEL) + "  ");

            AppendPanelRow(sb, theme,
                "  " + BuildHalfCardRow(theme, leftLine1, TEXT_PRIMARY, leftActive, leftActive) +
                gap + BuildHalfCardRow(theme, rightLine1, TEXT_PRIMARY, rightActive, rightActive) +
                Bg(BG_PANEL) + "  ");

            AppendPanelRow(sb, theme,
                "  " + BuildHalfCardRow(theme, leftLine2, TEXT_SECONDARY, false, leftActive) +
                gap + BuildHalfCardRow(theme, rightLine2, TEXT_SECONDARY, false, rightActive) +
                Bg(BG_PANEL) + "  ");

            // 1 пустая строка снизу внутри карточек
            AppendPanelRow(sb, theme,
                "  " + BuildHalfCardRow(theme, "", TEXT_PRIMARY, false, leftActive) +
                gap + BuildHalfCardRow(theme, "", TEXT_PRIMARY, false, rightActive) +
                Bg(BG_PANEL) + "  ");

            AppendPanelRow(sb, theme,
                "  " + BuildHalfCardBottom(theme, leftActive) +
                gap + BuildHalfCardBottom(theme, rightActive) +
                Bg(BG_PANEL) + "  ");
        }

        public static void BeginScreen(string screenTitle)
        {
            StringBuilder sb = new StringBuilder(1024);
            BeginFrame(sb, 3, false);
            AppendHudTop(sb, CurrentTheme, CurrentTheme.HudTitle);
            string inner = "  " + Fg(CurrentTheme.Accent) + CH_SQ + " " +
                Bold() + Fg(TEXT_PRIMARY) + TruncatePlain(screenTitle ?? "", PANEL_INNER - 5) + Normal();
            AppendPanelRow(sb, CurrentTheme, inner);
            AppendHudBottom(sb, CurrentTheme, "", "", CurrentTheme.Name);
            sb.Append(CanvasEol());
            FlushFrame(sb);
        }

        public static void DrawResultBox(string title, string[] lines, Rgb borderRgb)
        {
            if (lines == null || lines.Length == 0) return;
            StringBuilder sb = new StringBuilder(1024);
            sb.Append(CanvasEol());

            string topLeft = Fg(borderRgb) + BOX_TL + BOX_H + BOX_H + "[" +
                Fg(TEXT_PRIMARY) + Bold() + " " + CH_SQ + " " + title + " " + Normal() +
                Fg(borderRgb) + "]";
            int fill = OUTER_WIDTH - VisibleLength(topLeft) - 1;
            if (fill < 1) fill = 1;

            sb.Append(Bg(BG_CANVAS) + LeftMargin() + Bg(BG_CARD));
            sb.Append(topLeft);
            sb.Append(Fg(borderRgb));
            sb.Append(BOX_H, fill);
            sb.Append(BOX_TR);
            sb.Append(CanvasEol());

            for (int i = 0; i < lines.Length; i++)
            {
                sb.Append(Bg(BG_CANVAS) + LeftMargin() + Bg(BG_CARD));
                sb.Append(Fg(borderRgb) + BOX_V);
                sb.Append(Bg(BG_CARD) + Fg(TEXT_PRIMARY));
                sb.Append(PadCenterAnsi(lines[i] ?? "", PANEL_INNER));
                sb.Append(Normal() + Bg(BG_CARD) + Fg(borderRgb) + BOX_V);
                AppendRightShadow(sb);
                sb.Append(CanvasEol());
            }

            sb.Append(Bg(BG_CANVAS) + LeftMargin() + Bg(BG_CARD));
            sb.Append(Fg(borderRgb) + BOX_BL + new string(BOX_H, PANEL_INNER) + BOX_BR);
            AppendRightShadow(sb);
            sb.Append(CanvasEol());
            AppendBottomShadow(sb);
            FlushFrame(sb);
        }

        public static void DrawStandaloneCard(StringBuilder sb, string title, List<string> rows, Rgb accentRgb)
        {
            string topLeft = Fg(BORDER_MUTED) + TH_TL + TH_H + TH_H + "[" +
                Fg(accentRgb) + Bold() + " " + CH_SQ + " " + title + " " + Normal() +
                Fg(BORDER_MUTED) + "]";
            int fill = OUTER_WIDTH - VisibleLength(topLeft) - 1;
            if (fill < 1) fill = 1;

            sb.Append(Bg(BG_CANVAS) + LeftMargin() + Bg(BG_CARD));
            sb.Append(topLeft);
            sb.Append(Fg(BORDER_MUTED));
            sb.Append(TH_H, fill);
            sb.Append(TH_TR);
            sb.Append(CanvasEol());

            int count = (rows != null) ? rows.Count : 0;
            for (int i = 0; i < count; i++)
            {
                sb.Append(Bg(BG_CANVAS) + LeftMargin() + Bg(BG_CARD));
                sb.Append(Fg(BORDER_MUTED) + TH_V);
                sb.Append(Bg(BG_CARD) + Fg(TEXT_PRIMARY));
                sb.Append(PadRightAnsi(rows[i] ?? "", PANEL_INNER));
                sb.Append(Normal() + Bg(BG_CARD) + Fg(BORDER_MUTED) + TH_V);
                AppendRightShadow(sb);
                sb.Append(CanvasEol());
            }

            sb.Append(Bg(BG_CANVAS) + LeftMargin() + Bg(BG_CARD));
            sb.Append(Fg(BORDER_MUTED) + TH_BL + new string(TH_H, PANEL_INNER) + TH_BR);
            AppendRightShadow(sb);
            sb.Append(CanvasEol());
            AppendBottomShadow(sb);
        }
    }

    class Program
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

        static void TrySetupWindowSize()
        {
            try
            {
                int targetW = Math.Min(94, Console.LargestWindowWidth);
                int targetH = Math.Min(34, Console.LargestWindowHeight);
                if (targetW < 40 || targetH < 15) return;

                // BufferHeight не сжимаем (минимум 300), чтобы длинные подэкраны и логи не обрезались
                int targetBufH = Math.Max(Console.BufferHeight, Math.Max(targetH, 300));

                // При расширении сначала увеличиваем буфер, затем окно
                if (Console.BufferWidth < targetW) Console.BufferWidth = targetW;
                if (Console.BufferHeight < targetBufH) Console.BufferHeight = targetBufH;

                Console.SetWindowSize(targetW, targetH);

                // Приравниваем ширину буфера к ширине окна (убираем горизонтальный скролл), сохраняя BufferHeight >= 300
                if (Console.BufferWidth != targetW) Console.BufferWidth = targetW;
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
            QuickHwLine = string.Join("  \u2022  ", parts.ToArray());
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

        // --- БЕНЧМАРК 1: СКОРОСТЬ ИНТЕРНЕТА ---
        static void BenchInternet()
        {
            UiCore.BeginScreen("ТЕСТ СКОРОСТИ ИНТЕРНЕТА (DOWNLOAD + ПИНГ)");

            BenchCancelled = false;
            BenchRunning = true;
            try
            {
                UiCore.WriteLine("  Этап 1/2: Проверка пинга и стабильности (1.1.1.1)...", UiCore.TEXT_PRIMARY, false);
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
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Тест прерван пользователем.", UiCore.SEM_WARN, false);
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
                    UiCore.WriteLine(string.Format("  Пинг:  Avg = {0:F1} мс  |  Min = {1} мс  |  Разброс = {2} мс  |  Потерь = {3}/6", pAvg, pMin, pMax - pMin, lost), UiCore.SEM_OK, false);
                    UiCore.WriteEmptyLine();
                }
                else
                {
                    UiCore.WriteLine("  Пинг:  Нет ответа от 1.1.1.1", UiCore.SEM_ERR, false);
                    UiCore.WriteEmptyLine();
                }

                UiCore.WriteLine("  Этап 2/2: Замер скорости загрузки (4 потока, 8 сек, 1-я сек разгона не учитывается)...", UiCore.TEXT_PRIMARY, false);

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
                    UiCore.WriteLine("  Подключение к " + names[u] + "...", UiCore.TEXT_PRIMARY, false);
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
                        UiCore.WriteLine("    Сервер недоступен, пробую следующий...", UiCore.TEXT_SECONDARY, false);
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
                        UiCore.WriteEmptyLine();
                        break;
                    }
                    else if (!BenchCancelled)
                    {
                        if (drewBar) UiCore.WriteEmptyLine();
                        UiCore.WriteLine("    Сервер недоступен или прерван, пробую следующий...", UiCore.TEXT_SECONDARY, false);
                    }
                }

                if (BenchCancelled)
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Тест скорости интернета прерван пользователем.", UiCore.SEM_WARN, false);
                    return;
                }

                List<AdviceItem> tips = new List<AdviceItem>();
                if (ok)
                {
                    UiCore.DrawResultBox("ИТОГ ТЕСТА СЕТИ", new string[]
                    {
                        UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) + string.Format("СКОРОСТЬ ЗАГРУЗКИ:  {0:F1} Мбит/с  ({1:F1} МБ/с)", mbps, mbs) + UiCore.Normal(),
                        UiCore.Fg(UiCore.TEXT_SECONDARY) + "Сервер: " + usedServer
                    }, UiCore.SEM_OK);

                    if (mbps >= 90)
                        tips.Add(MakeTip("СКОРОСТЬ", ConsoleColor.Green, "Отличный канал — 100+ Мбит/с с запасом хватает для игр, стримов и быстрых скачиваний."));
                    else if (mbps >= 30)
                        tips.Add(MakeTip("СКОРОСТЬ", ConsoleColor.Yellow, "Нормальная скорость для игр и видео. Если тариф выше — проверь, не сидит ли ПК на Wi-Fi 2.4 ГГц или на кабеле 100 Мбит."));
                    else
                        tips.Add(MakeTip("СКОРОСТЬ", ConsoleColor.Red, "Низкая скорость загрузки. Проверь фоновые скачивания/торренты, переключись на кабель или перезагрузи роутер."));
                }
                else
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Не удалось подключиться ни к одному тестовому серверу.", UiCore.SEM_ERR, true);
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
            UiCore.BeginScreen("ТЕСТ ПРОЦЕССОРА (SINGLE-CORE И MULTI-CORE)");

            int threads = Environment.ProcessorCount;
            UiCore.WriteLine(string.Format("  Обнаружено логических потоков: {0}", threads), UiCore.TEXT_PRIMARY, false);
            UiCore.WriteEmptyLine();

            BenchCancelled = false;
            BenchRunning = true;
            try
            {
                UiCore.WriteLine("  Прогрев JIT и частот процессора (400 мс)...", UiCore.TEXT_SECONDARY, false);
                RunCpuLoad(1, 400);
                if (BenchCancelled)
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Тест процессора прерван пользователем.", UiCore.SEM_WARN, false);
                    return;
                }

                UiCore.WriteLine("  [1/2] Тест одного ядра (Single-Core, 2 сек)...", UiCore.TEXT_PRIMARY, false);
                long singleOps = RunCpuLoad(1, 2000);
                if (BenchCancelled)
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Тест процессора прерван пользователем.", UiCore.SEM_WARN, false);
                    return;
                }
                int singleScore = (int)(singleOps / 10);
                UiCore.WriteLine(string.Format("        Single-Core:  {0} баллов", singleScore), UiCore.SEM_OK, true);

                UiCore.WriteEmptyLine();
                UiCore.WriteLine(string.Format("  [2/2] Тест всех потоков (Multi-Core, {0} потоков, 2 сек)...", threads), UiCore.TEXT_PRIMARY, false);
                long multiOps = RunCpuLoad(threads, 2000);
                if (BenchCancelled)
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Тест процессора прерван пользователем.", UiCore.SEM_WARN, false);
                    return;
                }
                int multiScore = (int)(multiOps / 10);
                double ratio = singleScore > 0 ? ((double)multiScore / singleScore) : 0;
                UiCore.WriteLine(string.Format("        Multi-Core:   {0} баллов  (масштабирование x{1:F2})", multiScore, ratio), UiCore.SEM_OK, true);

                UiCore.DrawResultBox("ИТОГ ТЕСТА CPU", new string[]
                {
                    UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) + string.Format("SINGLE-CORE: {0}   |   MULTI-CORE: {1}   |   x{2:F2}", singleScore, multiScore, ratio) + UiCore.Normal()
                }, UiCore.SEM_OK);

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
            UiCore.BeginScreen("ТЕСТ ОПЕРАТИВНОЙ ПАМЯТИ (СКОРОСТЬ И ЗАДЕРЖКА)");

            double freeRamMb = GetFreeRamMb();
            if (freeRamMb > 0 && freeRamMb < 768.0)
            {
                UiCore.WriteLine(string.Format("  Недостаточно свободной ОЗУ ({0:F0} МБ, нужно минимум 768 МБ).", freeRamMb), UiCore.SEM_ERR, true);
                Pause();
                return;
            }

            UiCore.WriteLine("  Выделяю буфер 128 МБ (больше кэша L3) для замера реальной скорости ОЗУ...", UiCore.TEXT_SECONDARY, false);
            UiCore.WriteEmptyLine();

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
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Тест ОЗУ прерван пользователем.", UiCore.SEM_WARN, false);
                    return;
                }
                double writeGbs = ((double)elemCount * 8.0 * passes) / (1073741824.0 * secWrite);
                UiCore.WriteLine(string.Format("  [1/4] Запись (Write):        {0,6:F2} ГБ/с", writeGbs), UiCore.TEXT_PRIMARY, false);

                long[] sums = new long[threads * 8];
                double secRead;
                err = RunTimedParallel(threads, elemCount, delegate(int tid, int start, int end)
                {
                    sums[tid * 8] = RamReadKernel(localSrc, start, end, passes);
                }, out secRead);
                if (err != null) throw err;
                if (BenchCancelled)
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Тест ОЗУ прерван пользователем.", UiCore.SEM_WARN, false);
                    return;
                }
                if (sums[0] == long.MinValue) Console.Write("");
                double readGbs = ((double)elemCount * 8.0 * passes) / (1073741824.0 * secRead);
                UiCore.WriteLine(string.Format("  [2/4] Чтение (Read):         {0,6:F2} ГБ/с", readGbs), UiCore.TEXT_PRIMARY, false);

                int totalBytes = elemCount * 8;
                double secCopy;
                err = RunTimedParallel(threads, totalBytes, delegate(int tid, int startB, int endB)
                {
                    RamCopyKernel(localSrc, localDst, startB, endB, passes);
                }, out secCopy);
                if (err != null) throw err;
                if (BenchCancelled)
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Тест ОЗУ прерван пользователем.", UiCore.SEM_WARN, false);
                    return;
                }
                // Методика STREAM: Copy = чтение из src + запись в dst (2x трафика шины)
                double copyGbs = (2.0 * totalBytes * passes) / (1073741824.0 * secCopy);
                UiCore.WriteLine(string.Format("  [3/4] Копирование (STREAM):  {0,6:F2} ГБ/с", copyGbs), UiCore.TEXT_PRIMARY, false);

                localSrc = null;
                localDst = null;
                src = null;
                dst = null;
                CompactLoh();

                UiCore.Write("  [4/4] Задержка (Latency):    измеряю...", UiCore.TEXT_SECONDARY, false);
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
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Тест ОЗУ прерван пользователем.", UiCore.SEM_WARN, false);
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
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Тест ОЗУ прерван пользователем.", UiCore.SEM_WARN, false);
                    return;
                }
                if (idx == -1) Console.Write("");
                double latencyNs = (Math.Max(0.001, sw.Elapsed.TotalMilliseconds) * 1000000.0) / totalHops;
                UiCore.WriteLine(string.Format("\r  [4/4] Задержка (Latency):    {0,6:F1} нс          ", latencyNs), UiCore.TEXT_PRIMARY, false);

                UiCore.DrawResultBox("ИТОГ ТЕСТА ОЗУ", new string[]
                {
                    UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) + string.Format("READ: {0:F1} ГБ/с  |  WRITE: {1:F1} ГБ/с  |  COPY: {2:F1} ГБ/с", readGbs, writeGbs, copyGbs) + UiCore.Normal(),
                    UiCore.Fg(UiCore.SEM_INFO) + string.Format("Оценка задержки доступа (.NET):  ~{0:F1} нс", latencyNs)
                }, UiCore.SEM_OK);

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
                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  Недостаточно свободной ОЗУ для выделения буфера. Закрой браузер и повтори.", UiCore.SEM_ERR, true);
            }
            catch (Exception ex)
            {
                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  Ошибка теста ОЗУ: " + ex.Message, UiCore.SEM_ERR, true);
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
            UiCore.BeginScreen("ТЕСТ СКОРОСТИ СИСТЕМНОГО ДИСКА (256 МБ)");

            string tempDir = GetSafeUserTempDir();
            if (string.IsNullOrEmpty(tempDir))
            {
                UiCore.WriteLine("  Не удалось безопасно определить пользовательскую папку Temp.", UiCore.SEM_ERR, true);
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
                        UiCore.WriteLine("  На диске меньше 1 ГБ свободного места — тест отменён для безопасности системы.", UiCore.SEM_ERR, true);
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

            UiCore.WriteLine("  Временный файл: " + Path.GetFileName(tempFile), UiCore.TEXT_SECONDARY, false);
            UiCore.WriteLine("  Запись: WriteThrough | Чтение: прямой обход кэша ОС (NoBuffering).", UiCore.TEXT_SECONDARY, false);
            UiCore.WriteEmptyLine();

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
                        UiCore.WriteEmptyLine();
                        UiCore.WriteLine("  Тест прерван пользователем, временный файл удалён.", UiCore.SEM_WARN, false);
                        return;
                    }

                    sw.Start();
                    fs.Flush(true);
                    sw.Stop();
                    double writeMbs = (writtenBytes / 1048576.0) / Math.Max(0.01, sw.Elapsed.TotalSeconds);
                    UiCore.WriteEmptyLine();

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
                        UiCore.WriteEmptyLine();
                        UiCore.WriteLine("  Тест прерван пользователем, временный файл удалён.", UiCore.SEM_WARN, false);
                        return;
                    }

                    double readMbs = (totalReadBytes / 1048576.0) / Math.Max(0.01, sw.Elapsed.TotalSeconds);
                    UiCore.WriteEmptyLine();

                    string diskSummary = usedNoBuffering
                        ? string.Format("ЗАПИСЬ (WriteThrough): {0:F0} МБ/с  |  ЧТЕНИЕ (NoBuffering): {1:F0} МБ/с", writeMbs, readMbs)
                        : string.Format("ЗАПИСЬ (WriteThrough): {0:F0} МБ/с  |  ЧТЕНИЕ (с кэшем ОС): {1:F0} МБ/с", writeMbs, readMbs);
                    UiCore.DrawResultBox("ИТОГ ТЕСТА ДИСКА", new string[]
                    {
                        UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) + diskSummary + UiCore.Normal()
                    }, UiCore.SEM_OK);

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
                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  Ошибка теста диска: " + ex.Message, UiCore.SEM_ERR, true);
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
            UiCore.BeginScreen("ВИДЕОКАРТА: ХАРАКТЕРИСТИКИ И ЖИВЫЕ ДАТЧИКИ GPU");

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
                UiCore.WriteLine("  Адаптер:      " + g.Name, UiCore.TEXT_PRIMARY, true);
                UiCore.WriteLine(string.Format("  Драйвер:      {0}  |  Экран: {1}", g.DriverVersion, screenTxt), UiCore.TEXT_SECONDARY, false);
            }

            string nvSmi = FindNvidiaSmi();
            List<AdviceItem> tips = new List<AdviceItem>();

            BenchCancelled = false;
            BenchRunning = true;
            try
            {
                if (nvSmi != null)
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Живые датчики NVIDIA (5 замеров с шагом 1 сек):", UiCore.SEM_OK, true);
                    UiCore.WriteLine("  #   | Темп. | Нагр. |    VRAM (МБ)    | Ядро МГц | Память МГц | Ватт | Кулер", UiCore.TEXT_SECONDARY, false);
                    UiCore.WriteLine("  ----+-------+-------+-----------------+----------+------------+------+------", UiCore.BORDER_MUTED, false);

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

                            Rgb rowCol = (hasTemp && tVal >= 80 ? UiCore.SEM_ERR : (hasTemp && tVal >= 65 ? UiCore.SEM_WARN : UiCore.TEXT_PRIMARY));
                            UiCore.WriteLine(string.Format("  {0,-3} | {1,5} | {2,5} | {3,6} / {4,-6} | {5,8} | {6,10} | {7,4} | {8,4}",
                                idxLabel, tempStr, utilStr, vUsed, vTot, coreStr, memStr, pwrStr, fanStr), rowCol, false);
                        }

                        if (i < 5)
                        {
                            for (int s = 0; s < 10 && !BenchCancelled; s++) Thread.Sleep(100);
                        }
                    }

                    if (BenchCancelled)
                    {
                        UiCore.WriteEmptyLine();
                        UiCore.WriteLine("  Мониторинг GPU прерван пользователем.", UiCore.SEM_WARN, false);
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
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Утилита nvidia-smi не найдена (карта AMD / Intel или драйвер без NVSMI).", UiCore.SEM_WARN, false);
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

        // ==================== [1] ВЫБОР РЕЖИМА ОПТИМИЗАЦИИ ====================
        static void MenuOptimizationModes()
        {
            string devTag = IsLaptop ? "LAPTOP" : "DESKTOP";
            UiTheme theme = UiCore.CurrentTheme;

            while (true)
            {
                StringBuilder sb = new StringBuilder(4096);
                UiCore.BeginFrame(sb, 12, false);

                UiCore.AppendHudTop(sb, theme, "РЕЖИМЫ ОПТИМИЗАЦИИ // " + devTag);
                UiCore.AppendPanelEmpty(sb, theme);
                UiCore.AppendPanelRow(sb, theme,
                    "  " + UiCore.Fg(theme.Accent) + UiCore.CH_SQ + " " + UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) +
                    "ВЫБЕРИТЕ ПРОФИЛЬ АУДИТА И ОПТИМИЗАЦИИ WINDOWS" + UiCore.Normal());
                UiCore.AppendPanelEmpty(sb, theme);

                UiCore.AppendHalfCardPair(
                    sb, theme,
                    "1", "BASELINE", "", false,
                    "Базовая очистка ОС",
                    "Реклама, GameDVR, эффекты",
                    "2", "PRO GAMING", "РЕКОМ.", true,
                    "100% проверенный стек",
                    IsLaptop ? "Game Mode + меню Turbo Boost" : "AC питание, Game Mode, твики");

                UiCore.AppendPanelEmpty(sb, theme);
                UiCore.AppendHudBottom(sb, theme, "0", "Назад в главное меню", devTag);
                UiCore.FlushFrame(sb);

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

                UiCore.WritePrompt("Выберите режим [0-2]");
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
                    UiCore.WriteLine("  Введи 1, 2 или 0.", UiCore.SEM_ERR, false);
                    Thread.Sleep(700);
                }
            }
        }

        static void RunOptimizationProfile(bool isProGaming)
        {
            string profileName = isProGaming ? "PRO GAMING" : "BASELINE";
            string devTag = IsLaptop ? "LAPTOP" : "DESKTOP";

            UiCore.BeginScreen("АУДИТ: " + profileName + "  //  " + devTag);
            UiCore.WriteLine("  Сканирую параметры системы...", UiCore.TEXT_SECONDARY, false);
            UiCore.WriteEmptyLine();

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

            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  Будут применены следующие безопасные правки:", UiCore.CurrentTheme.Accent, true);
            for (int i = 0; i < checks.Count; i++)
            {
                if (!checks[i].Passed && checks[i].ApplyFix != null)
                {
                    UiCore.WriteLine("    \u2022 " + checks[i].FixDescription, UiCore.TEXT_PRIMARY, false);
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

            UiCore.WriteEmptyLine();
            UiCore.WriteInlinePrompt("Применить режим " + profileName + "? [Y/N]: ");
            if (!IsYesInput(Console.ReadLine()))
            {
                UiCore.WriteLine("  Отменено. Ничего не изменено.", UiCore.TEXT_SECONDARY, false);
                Pause();
                return;
            }

            string bErr;
            if (!EnsureBackupWithAclPrompt(out bErr))
            {
                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  Остановка: не удалось создать или проверить защищённый бэкап (" + bErr + ").", UiCore.SEM_ERR, true);
                Pause();
                return;
            }
            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  Резервная копия проверена: " + BackupPath, UiCore.TEXT_SECONDARY, false);

            bool needsReboot = false;
            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  Применяю настройки...", UiCore.TEXT_PRIMARY, false);
            for (int i = 0; i < checks.Count; i++)
            {
                if (!checks[i].Passed && checks[i].ApplyFix != null)
                {
                    try
                    {
                        checks[i].ApplyFix();
                        if (checks[i].NeedsReboot) needsReboot = true;
                        UiCore.WriteLine("    [OK] " + checks[i].Name, UiCore.SEM_OK, false);
                    }
                    catch (Exception ex)
                    {
                        UiCore.WriteLine("    [ERR] " + checks[i].Name + ": " + ex.Message, UiCore.SEM_ERR, false);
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

            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  Повторная проверка системы...", UiCore.TEXT_SECONDARY, false);
            Thread.Sleep(500);
            UiCore.BeginScreen("ИТОГ РЕЖИМА " + profileName + "  //  " + devTag);

            List<CheckItem> afterChecks = isProGaming ? RunProGamingChecks() : RunBaselineChecks();
            int newScore = PrintAuditResults(afterChecks);

            UiCore.DrawResultBox("ИТОГ ОПТИМИЗАЦИИ", new string[]
            {
                UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) + string.Format("РЕЗУЛЬТАТ ({0}):  {1} / {2}", profileName, newScore, afterChecks.Count) + UiCore.Normal(),
                UiCore.Fg(UiCore.SEM_OK) + (isProGaming ? "Система настроена под игры — приятной игры!" : "Базовая оптимизация завершена!")
            }, UiCore.SEM_OK);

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
            UiCore.WriteEmptyLine();
            UiCore.WriteInlinePrompt("Заодно очистить старые временные файлы (>24 ч. в Temp)? [Y/N]: ");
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
                UiCore.WriteLine(string.Format("  Очищено файлов: {0}, освобождено: {1:F1} МБ.", deletedFiles, freedBytes / 1048576.0), UiCore.SEM_OK, false);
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
            Rgb scoreRgb = (ratio >= 0.8 ? UiCore.SEM_OK : (ratio >= 0.5 ? UiCore.SEM_WARN : UiCore.SEM_ERR));

            int barLen = 20;
            int filled = (int)Math.Round(ratio * barLen);

            StringBuilder sb = new StringBuilder(1024);
            string pad = UiCore.LeftMargin();
            sb.Append(UiCore.Bg(UiCore.BG_CANVAS));
            sb.Append(pad + "  " + UiCore.Fg(UiCore.TEXT_PRIMARY) + "ОЦЕНКА:  [" +
                UiCore.Fg(scoreRgb) + new string(CH_BLOCK, filled) +
                UiCore.Fg(UiCore.BORDER_MUTED) + new string(CH_TRACK, barLen - filled) +
                UiCore.Fg(UiCore.TEXT_PRIMARY) + "]  " +
                UiCore.Bold() + UiCore.Fg(scoreRgb) + string.Format("{0} / {1}", score, checks.Count));
            sb.Append(UiCore.CanvasEol());
            sb.Append(UiCore.CanvasEol());

            for (int i = 0; i < checks.Count; i++)
            {
                CheckItem c = checks[i];
                Rgb stCol = c.Passed ? UiCore.SEM_OK : UiCore.SEM_WARN;
                sb.Append(UiCore.Bg(UiCore.BG_CANVAS));
                sb.Append(pad + UiCore.Bold() + UiCore.Fg(stCol) + (c.Passed ? "  [OK] " : "  [!]  ") + UiCore.Normal());
                sb.Append(UiCore.Fg(UiCore.TEXT_PRIMARY) + PadFixed(c.Name, 40) + " " +
                    UiCore.Fg(UiCore.BORDER_MUTED) + UiCore.CH_ARROW + " " +
                    UiCore.Fg(c.Passed ? UiCore.TEXT_SECONDARY : UiCore.SEM_WARN) + c.CurrentState);
                sb.Append(UiCore.CanvasEol());
            }
            UiCore.FlushFrame(sb);
            return score;
        }

        static void CheckExtraWarnings()
        {
            string bcd = RunCmd(ExeBcdEdit, "/enum {current}");
            if (Regex.IsMatch(bcd, @"(?mi)^\s*(useplatformclock|disabledynamictick|useplatformtick)\s+(yes|true|1|да)\b") ||
                Regex.IsMatch(bcd, @"(?mi)^\s*tscsyncpolicy\s+(legacy|enhanced)\b"))
            {
                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  [ВНИМАНИЕ] В загрузчике bcdedit найдены сторонние флаги таймеров (useplatformclock/disabledynamictick/useplatformtick/tscsyncpolicy)!", UiCore.SEM_ERR, true);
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
                                UiCore.WriteEmptyLine();
                                UiCore.WriteLine("  [ИНФО] Включена изоляция ядра (VBS/HVCI) — при желании отключается вручную в Безопасности Windows.", UiCore.SEM_WARN, false);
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
            UiCore.BeginScreen("ДИСКИ, СВОБОДНОЕ МЕСТО И SMART SSD");

            UiCore.WriteLine("  Логические диски:", UiCore.CurrentTheme.Accent, true);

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
                        Rgb col = (pct < 15.0 ? UiCore.SEM_ERR : UiCore.SEM_OK);
                        UiCore.WriteLine(string.Format("    {0,-4} Свободно: {1,6:F1} ГБ / {2,6:F1} ГБ ({3:F1}%)", d.Name, freeGb, totalGb, pct), col, false);
                    }
                }
                catch { }
            }

            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  Статус TRIM:", UiCore.CurrentTheme.Accent, true);
            int trimDisabled = GetRegInt(RegistryHive.LocalMachine, REG_FS, "NtfsDisableDeleteNotify", 0);
            bool trimOn = (trimDisabled == 0);
            UiCore.WriteLine("    NTFS TRIM: " + (trimOn ? "Включён (норма)" : "Отключён (код " + trimDisabled + ")"), trimOn ? UiCore.SEM_OK : UiCore.SEM_ERR, false);

            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  Здоровье и датчики SMART:", UiCore.CurrentTheme.Accent, true);
            string smartOut = TrimLinesRight(RunCmd(ExePowerShell, "-NoProfile -Command \"Get-PhysicalDisk | Select-Object DeviceId,FriendlyName,MediaType,HealthStatus | Format-Table -AutoSize | Out-String -Width 220; Get-PhysicalDisk | Get-StorageReliabilityCounter | Select-Object DeviceId,Temperature,Wear,PowerOnHours,ReadErrorsUncorrected,WriteErrorsUncorrected | Format-Table -AutoSize | Out-String -Width 220\""));
            string[] smartLines = smartOut.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.None);
            for (int i = 0; i < smartLines.Length; i++)
            {
                UiCore.WriteLine("  " + smartLines[i], UiCore.TEXT_PRIMARY, false);
            }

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
                UiCore.BeginScreen("ИНФОРМАЦИЯ О СИСТЕМЕ И ЭКСПОРТ ОТЧЁТА");

                int maxHz = 0;
                double uptimeDays = 0;

                UiCore.WriteLine("  Система:      " + GetWindowsFullLabel(), UiCore.TEXT_PRIMARY, false);

                try
                {
                    using (ManagementObjectSearcher cpuS = new ManagementObjectSearcher("SELECT Name, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed FROM Win32_Processor"))
                    using (ManagementObjectCollection col = cpuS.Get())
                    {
                        foreach (ManagementObject mo in col)
                        {
                            using (mo)
                            {
                                UiCore.WriteLine(string.Format("  Процессор:    {0} ({1}C/{2}T, база {3} MHz)", (mo["Name"] ?? "").ToString().Trim(), mo["NumberOfCores"], mo["NumberOfLogicalProcessors"], mo["MaxClockSpeed"]), UiCore.TEXT_PRIMARY, false);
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
                            using (mo) { UiCore.WriteLine(string.Format("  Плата:        {0} {1}", mo["Manufacturer"], mo["Product"]), UiCore.TEXT_PRIMARY, false); }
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
                                UiCore.WriteLine(string.Format("  Видеокарта:   {0}", mo["Name"]), UiCore.TEXT_PRIMARY, false);
                                UiCore.WriteLine(string.Format("  Драйвер GPU:  {0} | Режим: {1}", mo["DriverVersion"], modeTxt), UiCore.TEXT_SECONDARY, false);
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
                                UiCore.WriteLine(string.Format("  ОЗУ:          Свободно {0:F1} ГБ из {1:F1} ГБ", fre, tot), UiCore.TEXT_PRIMARY, false);
                                DateTime boot;
                                if (TryParseDmtf(mo["LastBootUpTime"], out boot))
                                {
                                    TimeSpan up = DateTime.Now - boot;
                                    uptimeDays = up.TotalDays;
                                    UiCore.WriteLine(string.Format("  Аптайм ОС:    {0} дн. {1} ч. {2} мин.", up.Days, up.Hours, up.Minutes), UiCore.TEXT_PRIMARY, false);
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

                        UiCore.WriteLine(string.Format("  Батарея:      Заряд {0} ({1})", pctStr, stText), UiCore.CurrentTheme.Accent, false);
                    }
                }
                catch { }

                int hagsVal = GetRegInt(RegistryHive.LocalMachine, REG_HAGS, "HwSchMode", -1);
                string hagsTxt = (hagsVal == 2) ? "Включено" : (hagsVal == 1 ? "Отключено" : "Авто (Windows)");
                UiCore.WriteLine("  HAGS (GPU):   " + hagsTxt + "  |  Modern Standby (S0ix): " + (HasModernStandby ? "Да" : "Нет"), UiCore.TEXT_SECONDARY, false);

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

                UiCore.WriteEmptyLine();
                UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(UiCore.CurrentTheme.Accent) + "[1]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + "  Сохранить полный отчёт ПК в .txt (на Рабочий стол)", UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("    [0]  Назад в меню", UiCore.TEXT_SECONDARY, false);

                UiCore.WritePrompt("Выбор [0-1]");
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
            UiCore.BeginScreen("ЭКСПОРТ ПОЛНОГО ОТЧЁТА СИСТЕМЫ (.TXT)");
            UiCore.WriteLine("  Собираю полную конфигурацию железа, Windows, сети, SMART и реестра...", UiCore.TEXT_SECONDARY, false);
            UiCore.WriteEmptyLine();

            StringBuilder sb = new StringBuilder();
            bool detLap = DetectedLaptop;
            int totalSteps = 10;

            DrawProgressBar(1, totalSteps, "Сбор данных об ОС и аптайме...");
            sb.AppendLine("========================================================================");
            sb.AppendLine("   OPTIMIZER by DERRTY " + APP_VERSION + "  —  ПОЛНЫЙ ДИАГНОСТИЧЕСКИЙ ОТЧЁТ ПК");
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

                UiCore.WriteEmptyLine();
                UiCore.DrawResultBox("ОТЧЁТ УСПЕШНО СОХРАНЁН", new string[]
                {
                    UiCore.Bold() + UiCore.Fg(UiCore.SEM_OK) + "Файл: " + fileName + UiCore.Normal(),
                    UiCore.Fg(UiCore.TEXT_SECONDARY) + "Папка: " + UiCore.TruncatePlain(targetDir, 60),
                    UiCore.Fg(UiCore.TEXT_SECONDARY) + string.Format("Размер: {0:F1} КБ", fi.Length / 1024.0)
                }, UiCore.SEM_OK);

                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  Файл сохранён на Рабочий стол — открой его обычным двойным кликом.", UiCore.TEXT_SECONDARY, false);
            }
            catch (Exception ex)
            {
                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  Ошибка сохранения файла: " + ex.Message, UiCore.SEM_ERR, true);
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
            string pad = UiCore.LeftMargin();

            if (UiCore.TrueColorEnabled)
            {
                string line =
                    "\r" +
                    UiCore.Bg(UiCore.BG_CANVAS) +
                    pad +
                    UiCore.Fg(UiCore.TEXT_PRIMARY) + "  [" +
                    UiCore.Fg(UiCore.CurrentTheme.Accent) + new string(CH_BLOCK, filled) +
                    UiCore.Fg(UiCore.BORDER_MUTED) + new string(CH_TRACK, barWidth - filled) +
                    UiCore.Fg(UiCore.TEXT_PRIMARY) + string.Format("] {0,3}%  ", pct) +
                    UiCore.Fg(UiCore.TEXT_SECONDARY) + PadFixed(label, 42) +
                    UiCore.Normal() + UiCore.Bg(UiCore.BG_CANVAS) + UiCore.Fg(UiCore.TEXT_PRIMARY) + UiCore.CLEAR_EOL;
                Console.Write(line);
            }
            else
            {
                Console.Write("\r" + pad + "  [");
                Console.ForegroundColor = Accent;
                Console.Write(new string(CH_BLOCK, filled));
                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.Write(new string(CH_TRACK, barWidth - filled));
                Console.ResetColor();
                Console.Write(string.Format("] {0,3}%  {1}", pct, PadFixed(label, 42)));
            }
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
            UiCore.BeginScreen("ПРОВЕРКА ЦЕЛОСТНОСТИ WINDOWS (DISM + SFC)");
            UiCore.WriteLine("  Этап 1: DISM /RestoreHealth — чинит хранилище компонентов Windows.", UiCore.TEXT_PRIMARY, false);
            UiCore.WriteLine("  Этап 2: SFC /scannow        — проверяет и восстанавливает системные файлы.", UiCore.TEXT_PRIMARY, false);

            List<AdviceItem> tips = new List<AdviceItem>();
            tips.Add(MakeTip("КОГДА ЗАПУСКАТЬ", Accent, "Жми Y, если Windows подтормаживает, вылетают ошибки, синие экраны или не ставятся обновления."));
            tips.Add(MakeTip("ВРЕМЯ", ConsoleColor.Yellow, "Проверка займёт 5-10 минут и требует интернет. Пауза полоски на 62.3% — это норма, просто подожди."));
            tips.Add(MakeTip("ЕСЛИ ВСЁ ОК", ConsoleColor.Green, "Если система работает стабильно — просто так гонять проверку не нужно, нажми N."));
            DrawAdviceBox("СОВЕТ", tips);

            UiCore.WriteEmptyLine();
            UiCore.WriteInlinePrompt("Запустить DISM + SFC сейчас? [Y/N]: ");
            if (!IsYesInput(Console.ReadLine()))
            {
                Pause();
                return;
            }

            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  --- Этап 1/2: DISM /RestoreHealth ---", UiCore.CurrentTheme.Accent, true);
            RunLive(ExeDism, "/Online /Cleanup-Image /RestoreHealth");

            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  --- Этап 2/2: SFC /scannow ---", UiCore.CurrentTheme.Accent, true);
            RunLive(ExeSfc, "/scannow");

            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  Проверка целостности завершена.", UiCore.SEM_OK, true);
            Pause();
        }

        // ==================== [5] ОЧИСТКА TEMP ====================
        static void MenuTempCleaner()
        {
            UiCore.BeginScreen("БЕЗОПАСНАЯ ОЧИСТКА ВРЕМЕННЫХ ФАЙЛОВ");
            string userTemp = GetSafeUserTempDir();
            UiCore.WriteLine("  Папки: " + (string.IsNullOrEmpty(userTemp) ? "(недоступна)" : userTemp), UiCore.TEXT_PRIMARY, false);
            UiCore.WriteLine("         " + WindowsTempDir, UiCore.TEXT_PRIMARY, false);
            UiCore.WriteLine("  Фильтр: только файлы старше 24 ч. (создание и изменение), без Junction.", UiCore.TEXT_SECONDARY, false);

            List<AdviceItem> tips = new List<AdviceItem>();
            tips.Add(MakeTip("ЧТО УДАЛИТСЯ", ConsoleColor.Green, "Только старый временный мусор Windows. Игры, кэш шейдеров, свежие установщики и личные файлы не пострадают."));
            tips.Add(MakeTip("КОГДА ЧИСТИТЬ", Accent, "Запускай раз в 2-4 недели. Перед нажатием Y лучше закрыть браузер и игры, чтобы очистилось больше файлов."));
            DrawAdviceBox("СОВЕТ", tips);

            UiCore.WriteEmptyLine();
            UiCore.WriteInlinePrompt("Начать очистку? [Y/N]: ");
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

            UiCore.WriteEmptyLine();
            UiCore.WriteLine(string.Format("  Готово! Удалено файлов: {0}, освобождено: {1:F1} МБ.", deletedFiles, freedBytes / 1048576.0), UiCore.SEM_OK, true);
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
            UiCore.BeginScreen("ДИАГНОСТИКА СЕТИ И ПИНГА (1.1.1.1)");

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
                            UiCore.WriteLine(string.Format("    Пакет #{0}: {1} мс", i, rep.RoundtripTime), UiCore.TEXT_PRIMARY, false);
                        }
                        else
                        {
                            lost++;
                            UiCore.WriteLine(string.Format("    Пакет #{0}: ПОТЕРЯ ({1})", i, rep.Status), UiCore.SEM_ERR, true);
                        }
                    }
                    catch
                    {
                        lost++;
                        UiCore.WriteLine(string.Format("    Пакет #{0}: Ошибка сети", i), UiCore.SEM_ERR, false);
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
                UiCore.WriteEmptyLine();
                UiCore.WriteLine(string.Format("  Итог: Min={0} мс | Avg={1:F1} мс | Max={2} мс | Потерь={3}/8", min, avg, max, lost), UiCore.CurrentTheme.Accent, true);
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

            UiCore.WriteEmptyLine();
            UiCore.WriteInlinePrompt("Сбросить кэш DNS (ipconfig /flushdns)? [Y/N]: ");
            if (IsYesInput(Console.ReadLine()))
            {
                string flushOut = TrimLinesRight(RunCmd(ExeIpConfig, "/flushdns"));
                string[] fLines = flushOut.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < fLines.Length; i++)
                {
                    UiCore.WriteLine("  " + fLines[i], UiCore.SEM_OK, false);
                }
            }

            Pause();
        }

        // ==================== [7] МЕНЕДЖЕР АВТОЗАГРУЗКИ И ПРОЦЕССЫ ====================
        const string REG_STARTUP_APPROVED_RUN    = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        const string REG_STARTUP_APPROVED_RUN_LM = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        const string REG_STARTUP_APPROVED_RUN32  = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run32";
        const string REG_STARTUP_APPROVED_FLD_CU = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";
        const string REG_STARTUP_APPROVED_FLD_LM = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";

        static readonly string[] SystemStartupMarkers = new string[]
        {
            "securityhealth", "windowsdefender", "msascui", "msmpeng", "wdag",
            "avp.exe", "kaspersky", "eset", "egui", "avast", "avgui", "bitdefender", "bdagent",
            "drweb", "malwarebytes", "mcafee", "norton", "sophos", "crowdstrike", "sentinel",
            "rtkauduservice", "rtkngui", "rtkhdaud", "ravbg64", "rthdvcpl", "realtek",
            "nahimic", "dolby", "waves", "maxxaudio", "conexant", "cxutilsvc", "soundblaster", "ctxfispi",
            "igfx", "igcc", "intelgraphics", "nvbackend", "nvcontainer", "nvtray", "nvdisplay", "nvidia",
            "radeonsoftware", "amdrsserv", "amdnoisesuppression", "atikmdag", "displaylink", "iastor",
            "syntpenh", "syntphelper", "etdctrl", "elan", "apoint", "alps",
            "ctfmon", "textinputhost", "hpquicklaunch", "hpsystemevent", "delltouchpad",
            "lenovovantage", "asusosd", "vboxtray", "vmtoolsd"
        };

        static bool IsSystemStartupEntry(string name, string command)
        {
            string combined = ((name ?? "") + " " + (command ?? "")).ToLowerInvariant();
            for (int i = 0; i < SystemStartupMarkers.Length; i++)
            {
                if (combined.IndexOf(SystemStartupMarkers[i], StringComparison.Ordinal) >= 0)
                    return true;
            }
            return false;
        }

        static bool IsStartupApprovedEnabled(RegistryHive hive, string approvedSubKey, string valueName)
        {
            try
            {
                using (RegistryKey root = OpenBase(hive))
                using (RegistryKey k = root.OpenSubKey(approvedSubKey))
                {
                    if (k == null) return true;
                    byte[] raw = k.GetValue(valueName) as byte[];
                    if (raw == null || raw.Length == 0) return true;
                    return (raw[0] & 1) == 0;
                }
            }
            catch
            {
                return true;
            }
        }

        static void SetStartupApprovedState(StartupItem item, bool enable)
        {
            byte[] data = new byte[12];
            if (enable)
            {
                data[0] = 0x02;
            }
            else
            {
                data[0] = 0x03;
                data[1] = 0x00;
                data[2] = 0x00;
                data[3] = 0x00;
                byte[] ft = BitConverter.GetBytes(DateTime.UtcNow.ToFileTime());
                Array.Copy(ft, 0, data, 4, 8);
            }

            using (RegistryKey root = OpenBase(item.ApprovedHive))
            using (RegistryKey k = root.CreateSubKey(item.ApprovedSubKey))
            {
                if (k == null)
                    throw new InvalidOperationException("Не удалось открыть ветку StartupApproved.");
                k.SetValue(item.ApprovedValueName, data, RegistryValueKind.Binary);
            }
        }

        static void CollectStartupRunKey(
            List<StartupItem> items,
            RegistryHive runHive,
            string runSubKey,
            string sourceTag,
            RegistryHive approvedHive,
            string approvedSubKey)
        {
            try
            {
                using (RegistryKey root = OpenBase(runHive))
                using (RegistryKey k = root.OpenSubKey(runSubKey))
                {
                    if (k == null) return;
                    string[] names = k.GetValueNames();
                    Array.Sort(names, StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < names.Length; i++)
                    {
                        string valName = names[i];
                        if (string.IsNullOrEmpty(valName)) continue;
                        object valObj = k.GetValue(valName, "", RegistryValueOptions.DoNotExpandEnvironmentNames);
                        string cmd = (valObj != null) ? valObj.ToString() : "";

                        StartupItem si = new StartupItem();
                        si.Name = valName;
                        si.Command = cmd;
                        si.SourceTag = sourceTag;
                        si.ApprovedHive = approvedHive;
                        si.ApprovedSubKey = approvedSubKey;
                        si.ApprovedValueName = valName;
                        si.IsEnabled = IsStartupApprovedEnabled(approvedHive, approvedSubKey, valName);
                        si.IsSystem = IsSystemStartupEntry(valName, cmd);
                        items.Add(si);
                    }
                }
            }
            catch { }
        }

        static void CollectStartupFolder(
            List<StartupItem> items,
            Environment.SpecialFolder folder,
            RegistryHive approvedHive,
            string approvedSubKey)
        {
            try
            {
                string dir = Environment.GetFolderPath(folder);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
                string[] files = Directory.GetFiles(dir);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < files.Length; i++)
                {
                    string fileName = Path.GetFileName(files[i]);
                    if (string.IsNullOrEmpty(fileName)) continue;
                    if (fileName.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;

                    StartupItem si = new StartupItem();
                    si.Name = fileName;
                    si.Command = files[i];
                    si.SourceTag = "Папка";
                    si.ApprovedHive = approvedHive;
                    si.ApprovedSubKey = approvedSubKey;
                    si.ApprovedValueName = fileName;
                    si.IsEnabled = IsStartupApprovedEnabled(approvedHive, approvedSubKey, fileName);
                    si.IsSystem = IsSystemStartupEntry(fileName, files[i]);
                    items.Add(si);
                }
            }
            catch { }
        }

        static List<StartupItem> LoadStartupItems()
        {
            List<StartupItem> items = new List<StartupItem>();

            CollectStartupRunKey(items,
                RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run",
                "HKCU", RegistryHive.CurrentUser, REG_STARTUP_APPROVED_RUN);

            CollectStartupRunKey(items,
                RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run",
                "HKLM", RegistryHive.LocalMachine, REG_STARTUP_APPROVED_RUN_LM);

            CollectStartupRunKey(items,
                RegistryHive.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run",
                "HKLM32", RegistryHive.LocalMachine, REG_STARTUP_APPROVED_RUN32);

            CollectStartupFolder(items,
                Environment.SpecialFolder.Startup,
                RegistryHive.CurrentUser, REG_STARTUP_APPROVED_FLD_CU);

            CollectStartupFolder(items,
                Environment.SpecialFolder.CommonStartup,
                RegistryHive.LocalMachine, REG_STARTUP_APPROVED_FLD_LM);

            for (int i = 0; i < items.Count; i++)
            {
                items[i].Index = i + 1;
            }
            return items;
        }

        static void MenuStartupAndProcesses()
        {
            string statusBanner = "";
            Rgb statusColor = UiCore.SEM_OK;

            while (true)
            {
                List<ProcMemInfo> snap = CaptureProcessMemorySnapshot();
                List<StartupItem> startupItems = LoadStartupItems();

                UiTheme theme = UiCore.CurrentTheme;
                StringBuilder sb = new StringBuilder(6144);
                UiCore.BeginFrame(sb, 3, false);

                UiCore.AppendHudTop(sb, theme, theme.HudTitle);
                string hdrInner = "  " + UiCore.Fg(theme.Accent) + UiCore.CH_SQ + " " +
                    UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) + "АВТОЗАГРУЗКА И ТОП-10 ПРОЦЕССОВ ПО ОЗУ" + UiCore.Normal();
                UiCore.AppendPanelRow(sb, theme, hdrInner);
                UiCore.AppendHudBottom(sb, theme, "0 / Esc", "Назад в меню", theme.Name);
                sb.Append(UiCore.CanvasEol());

                // Компактный блок Топ-10 процессов по ОЗУ (2 колонки по 5 строк, внутренняя ширина 82)
                List<string> procRows = new List<string>();
                int limit = Math.Min(10, snap.Count);
                for (int r = 0; r < 5; r++)
                {
                    string leftCol = "";
                    if (r < limit)
                    {
                        double mb = snap[r].Bytes / 1048576.0;
                        leftCol =
                            "  " + UiCore.Fg(theme.Accent) + string.Format("{0,2}. ", r + 1) +
                            UiCore.Fg(UiCore.TEXT_PRIMARY) + PadFixed(UiCore.TruncatePlain(snap[r].Name, 21), 21) +
                            UiCore.Fg(UiCore.TEXT_SECONDARY) + string.Format("{0,7:F1} МБ", mb);
                    }
                    else
                    {
                        leftCol = new string(' ', 37);
                    }

                    string rightCol = "";
                    int r2 = r + 5;
                    if (r2 < limit)
                    {
                        double mb2 = snap[r2].Bytes / 1048576.0;
                        rightCol =
                            UiCore.Fg(theme.Accent) + string.Format("{0,2}. ", r2 + 1) +
                            UiCore.Fg(UiCore.TEXT_PRIMARY) + PadFixed(UiCore.TruncatePlain(snap[r2].Name, 21), 21) +
                            UiCore.Fg(UiCore.TEXT_SECONDARY) + string.Format("{0,7:F1} МБ", mb2);
                    }

                    procRows.Add(
                        UiCore.PadRightAnsi(leftCol, 38) +
                        "  " + UiCore.Fg(UiCore.BORDER_MUTED) + UiCore.TH_V + "  " +
                        rightCol);
                }
                UiCore.DrawStandaloneCard(sb, "ТОП-10 ПРОЦЕССОВ ПО ПАМЯТИ", procRows, theme.Accent);
                sb.Append(UiCore.CanvasEol());

                // Интерактивная таблица автозагрузки (внутренняя ширина 82)
                List<string> stRows = new List<string>();
                if (startupItems.Count == 0)
                {
                    stRows.Add("  " + UiCore.Fg(UiCore.TEXT_SECONDARY) + "Записей автозагрузки в Run и папках автозагрузки не найдено.");
                }
                else
                {
                    stRows.Add(
                        "  " + UiCore.Fg(UiCore.TEXT_SECONDARY) +
                        "#    Статус  Источник  Программа");

                    for (int i = 0; i < startupItems.Count; i++)
                    {
                        StartupItem it = startupItems[i];
                        string idxStr = string.Format("[{0,2}]", it.Index);
                        string stStr = it.IsEnabled ? "[ВКЛ ]" : "[ВЫКЛ]";
                        Rgb stRgb = it.IsEnabled ? UiCore.SEM_OK : UiCore.SEM_ERR;
                        Rgb nameRgb = it.IsEnabled ? UiCore.TEXT_PRIMARY : UiCore.TEXT_SECONDARY;

                        string sysTag = it.IsSystem
                            ? ("  " + UiCore.Bold() + UiCore.Fg(UiCore.SEM_WARN) + "[СИСТЕМА]" + UiCore.Normal())
                            : "";
                        int maxNameLen = it.IsSystem ? 46 : 57;
                        string dispName = UiCore.TruncatePlain(it.Name, maxNameLen);

                        string row =
                            " " + UiCore.Bold() + UiCore.Fg(theme.Accent) + idxStr + UiCore.Normal() +
                            " " + UiCore.Bold() + UiCore.Fg(stRgb) + stStr + UiCore.Normal() +
                            "  " + UiCore.Fg(UiCore.TEXT_SECONDARY) + PadFixed(it.SourceTag, 7) +
                            " " + UiCore.Fg(nameRgb) + dispName + sysTag;
                        stRows.Add(row);
                    }
                }
                UiCore.DrawStandaloneCard(sb, "АВТОЗАГРУЗКА WINDOWS (StartupApproved)", stRows, theme.Accent);

                if (statusBanner.Length > 0)
                {
                    sb.Append(UiCore.CanvasEol());
                    sb.Append(UiCore.Bg(UiCore.BG_CANVAS));
                    sb.Append(UiCore.LeftMargin() + "  " + UiCore.Bold() + UiCore.Fg(statusColor) + UiCore.CH_SQ + " " + statusBanner + UiCore.Normal());
                    sb.Append(UiCore.CanvasEol());
                }

                UiCore.FlushFrame(sb);

                List<AdviceItem> tips = new List<AdviceItem>();
                tips.Add(MakeTip("УПРАВЛЕНИЕ", Accent, "Введи номер (3) или несколько через запятую/пробел (2, 5, 6) для переключения. 0 или Esc — возврат в меню."));
                tips.Add(MakeTip("БЕЗОПАСНОСТЬ", ConsoleColor.Green, "Ключи реестра и ярлыки не удаляются — используется штатный StartupApproved (полная синхронизация с Диспетчером задач)."));
                tips.Add(MakeTip("СИСТЕМА", ConsoleColor.Yellow, "Элементы [СИСТЕМА] (защита, аудио, GPU, тачпад) защищены дополнительным подтверждением Y/Д перед отключением."));
                DrawAdviceBox("СОВЕТ", tips);

                UiCore.WritePrompt("Номера для переключения (пример: 2, 5) | 0 или Esc — назад");
                bool escaped;
                string rawInput = ReadLineOrEsc(out escaped);
                if (escaped || rawInput == null)
                {
                    return;
                }

                string trimmed = rawInput.Trim();
                if (trimmed == "0")
                {
                    return;
                }
                if (trimmed.Length == 0)
                {
                    statusBanner = "";
                    continue;
                }

                string[] tokens = trimmed.Split(new char[] { ',', ';', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                List<int> selectedIndices = new List<int>();
                HashSet<int> seen = new HashSet<int>();
                List<string> invalidTokens = new List<string>();
                bool exitRequested = false;

                for (int i = 0; i < tokens.Length; i++)
                {
                    int num;
                    if (int.TryParse(tokens[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out num))
                    {
                        if (num == 0 && tokens.Length == 1)
                        {
                            exitRequested = true;
                            break;
                        }
                        if (num >= 1 && num <= startupItems.Count)
                        {
                            if (seen.Add(num)) selectedIndices.Add(num);
                        }
                        else
                        {
                            invalidTokens.Add(tokens[i]);
                        }
                    }
                    else
                    {
                        invalidTokens.Add(tokens[i]);
                    }
                }

                if (exitRequested) return;

                if (selectedIndices.Count == 0)
                {
                    statusBanner = "Неверный ввод. Введи номера от 1 до " + startupItems.Count + " (или 0 / Esc для выхода).";
                    statusColor = UiCore.SEM_ERR;
                    continue;
                }

                List<string> changedList = new List<string>();
                List<string> skippedList = new List<string>();
                List<string> errorList = new List<string>();

                for (int i = 0; i < selectedIndices.Count; i++)
                {
                    StartupItem target = startupItems[selectedIndices[i] - 1];
                    bool targetEnable = !target.IsEnabled;

                    if (!targetEnable && target.IsSystem)
                    {
                        UiCore.WriteEmptyLine();
                        UiCore.WriteLine("  [!] «" + target.Name + "» помечен как [СИСТЕМА] (защита или драйвер).", UiCore.SEM_WARN, true);
                        UiCore.WriteInlinePrompt("Отключить этот системный элемент? [Y/Д — да, любая другая — отмена]: ");
                        bool confEsc;
                        string confRaw = ReadLineOrEsc(out confEsc);
                        if (confEsc || !IsYesInput(confRaw))
                        {
                            skippedList.Add(target.Name);
                            continue;
                        }
                    }

                    try
                    {
                        SetStartupApprovedState(target, targetEnable);
                        changedList.Add(target.Name + " " + UiCore.CH_ARROW + " " + (targetEnable ? "[ВКЛ]" : "[ВЫКЛ]"));
                    }
                    catch (Exception ex)
                    {
                        errorList.Add(target.Name + " (" + ex.Message + ")");
                    }
                }

                List<string> summaryParts = new List<string>();
                if (changedList.Count > 0) summaryParts.Add("Изменено: " + string.Join(", ", changedList.ToArray()));
                if (skippedList.Count > 0) summaryParts.Add("Отменено: " + string.Join(", ", skippedList.ToArray()));
                if (invalidTokens.Count > 0) summaryParts.Add("Не найдено: " + string.Join(", ", invalidTokens.ToArray()));
                if (errorList.Count > 0) summaryParts.Add("Ошибки: " + string.Join("; ", errorList.ToArray()));

                statusBanner = UiCore.TruncatePlain(string.Join(" | ", summaryParts.ToArray()), 70);
                statusColor = (errorList.Count > 0) ? UiCore.SEM_ERR : ((changedList.Count > 0) ? UiCore.SEM_OK : UiCore.SEM_WARN);
            }
        }

        // ==================== [8] MSI MODE ====================
        static void MenuMsiMode()
        {
            UiCore.BeginScreen("ПРОВЕРКА РЕЖИМА ПРЕРЫВАНИЙ (MSI MODE)");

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

                            Rgb badgeRgb = (msi == 1 ? UiCore.SEM_OK : UiCore.SEM_WARN);
                            string badge = (msi == 1 ? "[MSI ON ] " : "[LEGACY ] ");
                            string line =
                                "  " + UiCore.Bold() + UiCore.Fg(badgeRgb) + badge + UiCore.Normal() +
                                UiCore.Fg(UiCore.TEXT_SECONDARY) + string.Format("[{0,-11}] ", cls) +
                                UiCore.Fg(UiCore.TEXT_PRIMARY) + name;
                            UiCore.WriteLine(line, UiCore.TEXT_PRIMARY, false);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                UiCore.WriteLine("  Ошибка чтения устройств: " + ex.Message, UiCore.SEM_ERR, true);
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
                UiCore.BeginScreen("ПИТАНИЕ, РЕЖИМ БУСТА ЦП И ТЕСТ ТАЙМЕРА");

                UiCore.WriteLine("  Схема питания:      " + GetActivePowerSchemeName(), UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("  От сети (AC):       " + FormatAcPowerStatus(), UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("  Буст процессора:    " + FormatBoostStatus(true), UiCore.TEXT_PRIMARY, false);

                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  Тест отклика планировщика Windows (30 тактов по 1 мс)...", UiCore.TEXT_SECONDARY, false);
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

                UiCore.WriteLine(string.Format("  Результат:          Среднее = {0:F2} мс  |  Максимум = {1:F2} мс", avg, max), UiCore.CurrentTheme.Accent, true);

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

                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  Выбрать режим Turbo Boost процессора (только от сети):", UiCore.TEXT_PRIMARY, true);
                UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(UiCore.CurrentTheme.Accent) + "[1]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Агрессивный  — максимальная частота в играх (стандарт Windows)", UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(UiCore.CurrentTheme.Accent) + "[2]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Умеренный    — более плавный разгон (Enabled)", UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(UiCore.CurrentTheme.Accent) + "[3]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Отключён     — без Turbo Boost (реально снижает перегрев 90+ C)", UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("    [0] Назад в меню", UiCore.TEXT_SECONDARY, false);

                UiCore.WritePrompt("Выбор [0-3]");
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
                        UiCore.WriteEmptyLine();
                        UiCore.WriteLine("  Применено: " + BoostCodeToName(target) + "!", UiCore.SEM_OK, true);
                    }
                    catch (Exception ex)
                    {
                        UiCore.WriteEmptyLine();
                        UiCore.WriteLine("  Ошибка применения буста: " + ex.Message, UiCore.SEM_ERR, true);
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
            UiCore.BeginScreen("БЭКАП, ОТКАТ И ТОЧКА ВОССТАНОВЛЕНИЯ");

            string secErr;
            bool secOk = ValidateExistingBackupSecurity(out secErr);
            bool canRepairAcl = !secOk && CanRepairBackupAcl();
            string valErr = "";
            bool hasValid = secOk && HasValidBackup(out valErr);

            UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(UiCore.CurrentTheme.Accent) + "[1]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Откатить настройки оптимизатора (вернуть как было)", UiCore.TEXT_PRIMARY, false);
            UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(UiCore.CurrentTheme.Accent) + "[2]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Создать точку восстановления Windows", UiCore.TEXT_PRIMARY, false);
            if (canRepairAcl)
            {
                UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(UiCore.SEM_WARN) + "[3]" + UiCore.Normal() + UiCore.Fg(UiCore.SEM_WARN) + " Починить права доступа (ACL) папки бэкапа", UiCore.SEM_WARN, false);
            }
            UiCore.WriteLine("    [0] Назад в меню", UiCore.TEXT_SECONDARY, false);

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

            UiCore.WritePrompt("Выбор");
            string rawCh = Console.ReadLine();
            if (rawCh == null) return;
            string ch = rawCh.Trim();

            if (ch == "1")
            {
                if (!secOk)
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Откат заблокирован проверкой безопасности: " + secErr, UiCore.SEM_ERR, true);
                }
                else if (!hasValid)
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Файл резервной копии не найден или повреждён" + (valErr.Length > 0 ? (" (" + valErr + ").") : "."), UiCore.SEM_WARN, false);
                }
                else
                {
                    int restored, errors;
                    RestoreBackup(out restored, out errors);
                    UiCore.WriteEmptyLine();
                    if (restored > 0 && errors == 0)
                    {
                        UiCore.WriteLine(string.Format("  Успешно восстановлено параметров: {0}. Перезагрузи систему для полного применения.", restored), UiCore.SEM_OK, true);
                    }
                    else if (restored > 0)
                    {
                        UiCore.WriteLine(string.Format("  Восстановлено: {0}, ошибок: {1}. Перезагрузи систему.", restored, errors), UiCore.SEM_WARN, true);
                    }
                    else
                    {
                        UiCore.WriteLine("  Не удалось восстановить параметры (ошибок: " + errors + ").", UiCore.SEM_ERR, true);
                    }
                }
            }
            else if (ch == "2")
            {
                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  Включаю Защиту системы (если выключена) и создаю точку восстановления для " + SystemDriveRoot + "...", UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("  Это может занять 10-30 секунд...", UiCore.TEXT_SECONDARY, false);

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
                    UiCore.WriteLine("  Точка восстановления Windows успешно создана!", UiCore.SEM_OK, true);
                }
                else if (rpCode == 2)
                {
                    string warnText = rpOut;
                    int wi = warnText.IndexOf("WARN:", StringComparison.Ordinal);
                    if (wi >= 0) warnText = warnText.Substring(wi + 5).Trim();
                    UiCore.WriteLine("  Точка восстановления не создана (ограничение Windows: не чаще 1 раза в 24 ч.):", UiCore.SEM_WARN, true);
                    if (warnText.Length > 0) UiCore.WriteLine("  " + warnText, UiCore.SEM_WARN, false);
                }
                else
                {
                    string detail = !string.IsNullOrEmpty(rpErr.Trim()) ? rpErr.Trim() : rpOut;
                    UiCore.WriteLine("  Не удалось создать точку восстановления (код " + rpCode + ").", UiCore.SEM_ERR, true);
                    if (detail.Length > 0) UiCore.WriteLine("  " + detail, UiCore.SEM_ERR, false);
                }
            }
            else if (ch == "3" && canRepairAcl)
            {
                string repErr;
                UiCore.WriteEmptyLine();
                if (TryRepairBackupAcl(out repErr))
                {
                    UiCore.WriteLine("  Права доступа (ACL) папки и файла бэкапа успешно исправлены!", UiCore.SEM_OK, true);
                }
                else
                {
                    UiCore.WriteLine("  Не удалось починить права доступа: " + repErr, UiCore.SEM_ERR, true);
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
                else if (metaVersion.Equals("VERSION=" + APP_VERSION, StringComparison.OrdinalIgnoreCase) ||
                         metaVersion.Equals("VERSION=0.7v", StringComparison.OrdinalIgnoreCase))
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
                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  [!] " + secErr + ".", UiCore.SEM_WARN, true);
                UiCore.WriteLine("      Владелец — Администратор/SYSTEM, права ACL можно безопасно исправить.", UiCore.SEM_WARN, false);
                UiCore.WriteInlinePrompt("Починить права доступа (ACL) папки бэкапа сейчас? [Y/N]: ");
                if (IsYesInput(Console.ReadLine()))
                {
                    string repErr;
                    if (TryRepairBackupAcl(out repErr))
                    {
                        UiCore.WriteLine("  Права доступа (ACL) исправлены.", UiCore.SEM_OK, true);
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
                outLines.Add("META|VERSION=" + APP_VERSION);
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

        // ==================== ВИЗУАЛЬНЫЕ ХЕЛПЕРЫ (TACTICAL BRUTALIST TUI) ====================
        static AdviceItem MakeTip(string tag, ConsoleColor color, string text)
        {
            return new AdviceItem { Tag = tag, TagColor = color, Text = text };
        }

        static void DrawAdviceBox(string title, List<AdviceItem> items)
        {
            if (items == null || items.Count == 0) return;

            UiTheme theme = UiCore.CurrentTheme;
            List<string> rows = new List<string>();

            for (int i = 0; i < items.Count; i++)
            {
                AdviceItem item = items[i];
                string tag = item.Tag ?? "";
                Rgb tagRgb = UiCore.ResolveSemanticColor(item.TagColor, Accent);

                int prefixLen = 4 + tag.Length + 2; // "  » TAG: "
                int firstMax = UiCore.PANEL_INNER - prefixLen - 2;
                int nextMax = UiCore.PANEL_INNER - 4 - 2;

                List<string> lines = WrapTextTwoWidths(item.Text, firstMax, nextMax);
                for (int w = 0; w < lines.Count; w++)
                {
                    if (w == 0)
                    {
                        string row =
                            "  " +
                            UiCore.Bold() + UiCore.Fg(tagRgb) + UiCore.CH_DAQ + " " + tag + ":" + UiCore.Normal() +
                            " " + UiCore.Fg(UiCore.TEXT_PRIMARY) + lines[w];
                        rows.Add(row);
                    }
                    else
                    {
                        string row = "    " + UiCore.Fg(UiCore.TEXT_SECONDARY) + lines[w];
                        rows.Add(row);
                    }
                }
            }

            StringBuilder sb = new StringBuilder(2048);
            sb.Append(UiCore.CanvasEol());
            UiCore.DrawStandaloneCard(sb, title, rows, theme.Accent);
            UiCore.FlushFrame(sb);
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