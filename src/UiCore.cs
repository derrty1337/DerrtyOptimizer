using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace DerrtyOptimizer
{
    class AdviceItem
    {
        public string Tag;
        public ConsoleColor TagColor;
        public string Text;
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
        public string ChannelTag;
        public string ScannerLabel;
        public Rgb Canvas;
        public Rgb Panel;
        public Rgb Card;
        public Rgb CardActive;
        public Rgb BorderMuted;
        public Rgb Shadow;
        public Rgb AccentA;
        public Rgb AccentB;
        public Rgb Highlight;
        public Rgb TextPrimary;
        public Rgb TextSecondary;
        public Rgb TextDim;
        public ConsoleColor FallbackAccent;

        public Rgb Accent { get { return AccentA; } }
        public Rgb BgActiveCard { get { return CardActive; } }

        public UiTheme(
            string name,
            string hudTitle,
            string channelTag,
            string scannerLabel,
            Rgb canvas,
            Rgb panel,
            Rgb card,
            Rgb cardActive,
            Rgb borderMuted,
            Rgb shadow,
            Rgb accentA,
            Rgb accentB,
            Rgb highlight,
            Rgb textPrimary,
            Rgb textSecondary,
            Rgb textDim,
            ConsoleColor fallbackAccent)
        {
            Name = name;
            HudTitle = hudTitle;
            ChannelTag = channelTag;
            ScannerLabel = scannerLabel;
            Canvas = canvas;
            Panel = panel;
            Card = card;
            CardActive = cardActive;
            BorderMuted = borderMuted;
            Shadow = shadow;
            AccentA = accentA;
            AccentB = accentB;
            Highlight = highlight;
            TextPrimary = textPrimary;
            TextSecondary = textSecondary;
            TextDim = textDim;
            FallbackAccent = fallbackAccent;
        }
    }

    struct HudLayout
    {
        public int WinW;
        public int WinH;
        public int PadLeft;
        public int PadTop;
        public bool DrawShadow;
        public int BoxWidth;
        public int TotalFrameHeight;
        public bool CanAnimate;
        public int TopRow;
        public int LogoRow;
        public int LogoCol;
        public int EqRow;
        public int EqCol;
        public int SysRow;
        public int SysLiveCol;
        public int BottomRow;
        public int ScannerCol;
        public int PromptRow;
        public int BoxLeftCol;
        public int CardInnerCol;
    }

    static partial class UiCore
    {
        private static readonly Regex AnsiRegex = new Regex("\u001b\\[[0-9;]*[A-Za-z]", RegexOptions.Compiled);

        public const string RESET_ALL   = "\u001b[0m";
        public const string BOLD_SEQ    = "\u001b[1m";
        public const string NORM_SEQ    = "\u001b[22m";
        public const string CLEAR_EOL   = "\u001b[K";
        public const string CURSOR_HIDE = "\u001b[?25l";
        public const string CURSOR_SHOW = "\u001b[?25h";

        // Геометрия сетки: 84 символа окно (+ 2 пробела гладкой тени справа при достаточной ширине)
        public const int OUTER_WIDTH         = 84;
        public const int PANEL_INNER         = 82;
        public const int CARD_WIDE           = 78;
        public const int CARD_HALF           = 37;
        public const int SYS_LIVE_SLOT_WIDTH = 35;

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

        // Безопасные моноширинные глифы (строго Unicode-escape)
        public const char CH_FULL    = '\u2588'; // █
        public const char CH_UP      = '\u2580'; // ▀
        public const char CH_LOW     = '\u2584'; // ▄
        public const char CH_LEFT    = '\u258C'; // ▌
        public const char CH_RIGHT   = '\u2590'; // ▐
        public const char CH_SHADE_L = '\u2591'; // ░
        public const char CH_SHADE_M = '\u2592'; // ▒
        public const char CH_SHADE_D = '\u2593'; // ▓
        public const char CH_CROSS   = '\u253C'; // ┼
        public const char CH_SQ      = '\u25A0'; // ■
        public const char CH_DOT     = '\u25CF'; // ●
        public const char CH_TRI     = '\u25B8'; // ▸
        public const char CH_UP_A    = '\u2191'; // ↑
        public const char CH_DN_A    = '\u2193'; // ↓
        public const char CH_LT_A    = '\u2190'; // ←
        public const char CH_ARROW   = '\u2192'; // →
        public const char CH_DASH    = '\u2014'; // —
        public const char CH_BUL     = '\u2022'; // •
        public const char CH_DAQ     = '\u00BB'; // »

        private static readonly char[] EQ_CHARS = new char[]
        {
            '\u2581', '\u2582', '\u2583', '\u2584',
            '\u2585', '\u2586', '\u2587', '\u2588'
        };

        // Единый холодный корпус Dark Titanium (общий для всех 4 экранов и подэкранов)
        public static readonly Rgb TITAN_CANVAS         = new Rgb(7, 8, 12);
        public static readonly Rgb TITAN_PANEL          = new Rgb(11, 13, 19);
        public static readonly Rgb TITAN_CARD           = new Rgb(17, 21, 30);
        public static readonly Rgb TITAN_SHADOW         = new Rgb(3, 4, 6);
        public static readonly Rgb STEEL_HI             = new Rgb(148, 166, 194);
        public static readonly Rgb STEEL_BEVEL_TOP      = new Rgb(68, 82, 108);
        public static readonly Rgb STEEL_MID            = new Rgb(44, 54, 72);
        public static readonly Rgb STEEL_DIM            = new Rgb(72, 84, 106);
        public static readonly Rgb TITAN_TEXT_PRIMARY   = new Rgb(238, 244, 255);
        public static readonly Rgb TITAN_TEXT_SECONDARY = new Rgb(132, 145, 168);
        public static readonly Rgb TITAN_TEXT_DIM       = new Rgb(96, 110, 134);

        // Константы шейдера Liquid Chrome
        private static readonly Rgb CHROME_TOP   = new Rgb(245, 250, 255);
        private static readonly Rgb CHROME_MID   = new Rgb(168, 188, 216);
        private static readonly Rgb HORIZON_DARK = new Rgb(34, 44, 64);
        private static readonly Rgb PURE_WHITE   = new Rgb(255, 255, 255);

        // Семантические цвета статусов
        public static readonly Rgb SEM_OK      = new Rgb(16, 185, 129);
        public static readonly Rgb SEM_WARN    = new Rgb(245, 158, 11);
        public static readonly Rgb SEM_ERR     = new Rgb(244, 63, 94);
        public static readonly Rgb SEM_INFO    = new Rgb(56, 189, 248);
        public static readonly Rgb RAM_CRIT_HI = new Rgb(255, 60, 90);

        // 4 Y2K LED-темы на едином корпусе Dark Titanium
        public static readonly UiTheme ThemeStartHub = new UiTheme(
            "START HUB",
            "OPTIMIZER // START HUB",
            "CH.00",
            "Y2K.CORE // READY",
            TITAN_CANVAS,
            TITAN_PANEL,
            TITAN_CARD,
            new Rgb(14, 34, 48),
            STEEL_MID,
            TITAN_SHADOW,
            new Rgb(0, 240, 255),
            new Rgb(41, 121, 255),
            new Rgb(245, 250, 255),
            TITAN_TEXT_PRIMARY,
            TITAN_TEXT_SECONDARY,
            TITAN_TEXT_DIM,
            ConsoleColor.Cyan);

        public static readonly UiTheme ThemeDesktop = new UiTheme(
            "DESKTOP",
            "OPTIMIZER // DESKTOP",
            "CH.01",
            "DESKTOP // OVERCLOCK",
            TITAN_CANVAS,
            TITAN_PANEL,
            TITAN_CARD,
            new Rgb(24, 36, 18),
            STEEL_MID,
            TITAN_SHADOW,
            new Rgb(184, 255, 0),
            new Rgb(0, 230, 184),
            new Rgb(245, 255, 220),
            TITAN_TEXT_PRIMARY,
            TITAN_TEXT_SECONDARY,
            TITAN_TEXT_DIM,
            ConsoleColor.Green);

        public static readonly UiTheme ThemeLaptop = new UiTheme(
            "LAPTOP",
            "OPTIMIZER // LAPTOP",
            "CH.02",
            "LAPTOP // ECO.SAFE",
            TITAN_CANVAS,
            TITAN_PANEL,
            TITAN_CARD,
            new Rgb(38, 24, 16),
            STEEL_MID,
            TITAN_SHADOW,
            new Rgb(255, 102, 0),
            new Rgb(255, 196, 0),
            new Rgb(255, 244, 214),
            TITAN_TEXT_PRIMARY,
            TITAN_TEXT_SECONDARY,
            TITAN_TEXT_DIM,
            ConsoleColor.Yellow);

        public static readonly UiTheme ThemeBenchmark = new UiTheme(
            "BENCHMARK HUB",
            "OPTIMIZER // BENCHMARK HUB",
            "CH.03",
            "BENCH // TELEMETRY",
            TITAN_CANVAS,
            TITAN_PANEL,
            TITAN_CARD,
            new Rgb(40, 16, 30),
            STEEL_MID,
            TITAN_SHADOW,
            new Rgb(255, 42, 133),
            new Rgb(0, 240, 255),
            new Rgb(255, 235, 245),
            TITAN_TEXT_PRIMARY,
            TITAN_TEXT_SECONDARY,
            TITAN_TEXT_DIM,
            ConsoleColor.Magenta);

        // Активная палитра поверхностей и текста (автоматически наследуется всеми подэкранами)
        public static Rgb BG_CANVAS      { get { return CurrentTheme.Canvas; } }
        public static Rgb BG_SHADOW      { get { return CurrentTheme.Shadow; } }
        public static Rgb BG_PANEL       { get { return CurrentTheme.Panel; } }
        public static Rgb BG_CARD        { get { return CurrentTheme.Card; } }
        public static Rgb BORDER_MUTED   { get { return CurrentTheme.BorderMuted; } }
        public static Rgb TEXT_PRIMARY   { get { return CurrentTheme.TextPrimary; } }
        public static Rgb TEXT_SECONDARY { get { return CurrentTheme.TextSecondary; } }
        public static Rgb TEXT_DIM       { get { return CurrentTheme.TextDim; } }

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

        public static void HideCursor()
        {
            try
            {
                if (TrueColorEnabled) Console.Write(CURSOR_HIDE);
            }
            catch { }
        }

        public static void ShowCursor()
        {
            try
            {
                if (TrueColorEnabled) Console.Write(CURSOR_SHOW);
            }
            catch { }
        }

        public static void ResetForExit()
        {
            try
            {
                if (TrueColorEnabled) Console.Write(CURSOR_SHOW + RESET_ALL);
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
                    Console.Write(CURSOR_SHOW + RESET_ALL + "\u001b[2J\u001b[3J\u001b[H");
                }
                Console.ResetColor();
                if (!TrueColorEnabled)
                {
                    Console.Clear();
                }
            }
            catch { }
        }

        public static Rgb LerpRgb(Rgb a, Rgb b, double t)
        {
            if (t <= 0.0) return a;
            if (t >= 1.0) return b;
            byte r = (byte)Math.Round(a.R + (b.R - a.R) * t);
            byte g = (byte)Math.Round(a.G + (b.G - a.G) * t);
            byte bl = (byte)Math.Round(a.B + (b.B - a.B) * t);
            return new Rgb(r, g, bl);
        }

        public static Rgb CardBracketColor(UiTheme theme)
        {
            return LerpRgb(STEEL_HI, theme.AccentA, 0.5);
        }

        public static Rgb BorderGradColor(UiTheme theme, int col)
        {
            if (col <= 0) return theme.AccentA;
            if (col >= OUTER_WIDTH - 1) return theme.AccentB;
            double t = (double)col / (OUTER_WIDTH - 1);
            if (t <= 0.5)
            {
                return LerpRgb(theme.AccentA, STEEL_HI, t * 2.0);
            }
            return LerpRgb(STEEL_HI, theme.AccentB, (t - 0.5) * 2.0);
        }

        private static void AppendBorderGrad(StringBuilder sb, UiTheme theme, string text, int startCol)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (!TrueColorEnabled)
            {
                sb.Append(text);
                return;
            }
            bool hasLast = false;
            Rgb last = new Rgb(0, 0, 0);
            for (int i = 0; i < text.Length; i++)
            {
                Rgb c = BorderGradColor(theme, startCol + i);
                if (!hasLast || c.R != last.R || c.G != last.G || c.B != last.B)
                {
                    sb.Append(Fg(c));
                    last = c;
                    hasLast = true;
                }
                sb.Append(text[i]);
            }
        }

        private static void AppendBorderGradRepeat(StringBuilder sb, UiTheme theme, char ch, int count, int startCol)
        {
            if (count <= 0) return;
            if (!TrueColorEnabled)
            {
                sb.Append(ch, count);
                return;
            }
            bool hasLast = false;
            Rgb last = new Rgb(0, 0, 0);
            for (int i = 0; i < count; i++)
            {
                Rgb c = BorderGradColor(theme, startCol + i);
                if (!hasLast || c.R != last.R || c.G != last.G || c.B != last.B)
                {
                    sb.Append(Fg(c));
                    last = c;
                    hasLast = true;
                }
                sb.Append(ch);
            }
        }

        public static void MoveCursor(StringBuilder sb, int row1, int col1)
        {
            sb.AppendFormat("\u001b[{0};{1}H", row1, col1);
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

        public static void GetWindowSizeSafe(out int winW, out int winH)
        {
            winW = 94;
            winH = 34;
            try
            {
                winW = Console.WindowWidth;
                winH = Console.WindowHeight;
            }
            catch { }
        }

        public static HudLayout ComputeHudLayout(int frameBodyRows, bool centerVertically)
        {
            int winW, winH;
            GetWindowSizeSafe(out winW, out winH);

            // Тень рисуем при достаточной ширине (с запасом 1 колонки от правого края conhost.exe)
            bool drawShadow = TrueColorEnabled && (winW >= OUTER_WIDTH + 3);
            int boxWidth = OUTER_WIDTH + (drawShadow ? 2 : 0);
            int padLeft = Math.Max(0, (winW - boxWidth) / 2);

            int totalFrameHeight = frameBodyRows + (drawShadow ? 1 : 0) + 2;
            int padTop;
            if (centerVertically)
            {
                padTop = Math.Max(0, (winH - totalFrameHeight) / 2);
            }
            else
            {
                padTop = 1;
            }

            CurrentPadLeft = padLeft;
            CurrentDrawShadow = drawShadow;

            bool inputRedir = false;
            bool outputRedir = false;
            try
            {
                inputRedir = Console.IsInputRedirected;
                outputRedir = Console.IsOutputRedirected;
            }
            catch { }

            // Защита от срыва координат: точечная ANSI-анимация только если кадр полностью влезает в окно
            bool canAnimate = TrueColorEnabled
                && !inputRedir
                && !outputRedir
                && (winH >= totalFrameHeight)
                && (winW >= boxWidth)
                && (winW > boxWidth);

            HudLayout layout = new HudLayout();
            layout.WinW = winW;
            layout.WinH = winH;
            layout.PadLeft = padLeft;
            layout.PadTop = padTop;
            layout.DrawShadow = drawShadow;
            layout.BoxWidth = boxWidth;
            layout.TotalFrameHeight = totalFrameHeight;
            layout.CanAnimate = canAnimate;
            layout.TopRow = padTop + 1;
            layout.LogoRow = layout.TopRow + 2;
            layout.LogoCol = padLeft + 12;
            layout.EqRow = layout.LogoRow + 3;
            layout.EqCol = padLeft + 77;
            layout.SysRow = layout.TopRow + 8;
            layout.SysLiveCol = padLeft + (OUTER_WIDTH - SYS_LIVE_SLOT_WIDTH - 3) + 1; // padLeft + 47
            layout.BottomRow = layout.TopRow + frameBodyRows - 1;
            layout.ScannerCol = 0;
            layout.PromptRow = layout.TopRow + frameBodyRows + (drawShadow ? 1 : 0) + 1;
            layout.BoxLeftCol = padLeft + 1;
            layout.CardInnerCol = padLeft + 5;
            return layout;
        }

        public static void ComputeLayout(int frameBodyRows, bool centerVertically, out int padLeft, out int padTop, out bool drawShadow)
        {
            HudLayout layout = ComputeHudLayout(frameBodyRows, centerVertically);
            padLeft = layout.PadLeft;
            padTop = layout.PadTop;
            drawShadow = layout.DrawShadow;
        }

        public static string LeftMargin()
        {
            return (CurrentPadLeft > 0) ? new string(' ', CurrentPadLeft) : "";
        }

        public static HudLayout BeginFrameHud(StringBuilder sb, int frameBodyRows, bool centerVertically)
        {
            HudLayout layout = ComputeHudLayout(frameBodyRows, centerVertically);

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

            for (int i = 0; i < layout.PadTop; i++)
            {
                sb.Append(CanvasEol());
            }
            return layout;
        }

        public static void BeginFrame(StringBuilder sb, int frameBodyRows, bool centerVertically)
        {
            BeginFrameHud(sb, frameBodyRows, centerVertically);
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
            if (cc == currentFallbackAccent) return CurrentTheme.AccentA;
            switch (cc)
            {
                case ConsoleColor.Green:    return SEM_OK;
                case ConsoleColor.Yellow:   return SEM_WARN;
                case ConsoleColor.Red:      return SEM_ERR;
                case ConsoleColor.Cyan:     return SEM_INFO;
                case ConsoleColor.Magenta:  return ThemeBenchmark.AccentA;
                case ConsoleColor.White:    return TEXT_PRIMARY;
                case ConsoleColor.Gray:     return TEXT_PRIMARY;
                case ConsoleColor.DarkGray: return TEXT_SECONDARY;
                default:                    return CurrentTheme.AccentA;
            }
        }

        private static ConsoleColor NearestFallbackColor(Rgb c)
        {
            if (c.R == TEXT_PRIMARY.R && c.G == TEXT_PRIMARY.G && c.B == TEXT_PRIMARY.B) return ConsoleColor.White;
            if (c.R == TEXT_SECONDARY.R && c.G == TEXT_SECONDARY.G && c.B == TEXT_SECONDARY.B) return ConsoleColor.DarkGray;
            if (c.R == TEXT_DIM.R && c.G == TEXT_DIM.G && c.B == TEXT_DIM.B) return ConsoleColor.DarkGray;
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
                    BOLD_SEQ + Fg(CurrentTheme.AccentA) + CH_DAQ + " " +
                    NORM_SEQ + Fg(TEXT_PRIMARY) + promptText +
                    Fg(CurrentTheme.AccentA) + " > " +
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
                    BOLD_SEQ + Fg(CurrentTheme.AccentA) + CH_DAQ + " " +
                    NORM_SEQ + Fg(TEXT_PRIMARY) + promptText);
            }
            else
            {
                Console.ForegroundColor = CurrentTheme.FallbackAccent;
                Console.Write(pad + CH_DAQ + " " + promptText);
                Console.ResetColor();
            }
        }

        public static void AppendInteractivePrompt(StringBuilder sb, UiTheme theme, string rangeHint, string digitBuf, string errorHint)
        {
            Rgb bracketCol = CardBracketColor(theme);
            sb.Append(NORM_SEQ);
            sb.Append(Bg(theme.Canvas));
            sb.Append(LeftMargin());
            sb.Append(Bold());
            sb.Append(Fg(theme.AccentA));
            sb.Append(CH_DAQ);
            sb.Append(' ');
            sb.Append(Normal());
            sb.Append(Fg(TEXT_PRIMARY));
            sb.Append("Выбор ");
            sb.Append(Fg(bracketCol));
            sb.Append('[');
            sb.Append(Fg(TEXT_SECONDARY));
            sb.Append(rangeHint);
            sb.Append(Fg(bracketCol));
            sb.Append("] ");
            sb.Append(Fg(theme.AccentA));
            sb.Append(TrueColorEnabled ? CH_TRI : '>');
            sb.Append(' ');
            sb.Append(Bold());
            sb.Append(Fg(TEXT_PRIMARY));
            if (!string.IsNullOrEmpty(digitBuf))
            {
                sb.Append(digitBuf);
            }
            sb.Append(Normal());
            sb.Append(Fg(theme.AccentA));
            sb.Append('_');
            if (!string.IsNullOrEmpty(errorHint))
            {
                sb.Append("   ");
                sb.Append(Fg(SEM_ERR));
                sb.Append(errorHint);
            }
            sb.Append(Normal());
            sb.Append(Bg(theme.Canvas));
            sb.Append(Fg(TEXT_PRIMARY));
            if (TrueColorEnabled) sb.Append(CLEAR_EOL);
        }

        private static void AppendRightShadow(StringBuilder sb, UiTheme theme)
        {
            if (CurrentDrawShadow)
            {
                sb.Append(Bg(theme.Shadow));
                sb.Append("  ");
            }
        }

        public static void AppendBottomShadow(StringBuilder sb, UiTheme theme)
        {
            if (!CurrentDrawShadow) return;
            sb.Append(Bg(theme.Canvas));
            sb.Append(' ', CurrentPadLeft + 2);
            sb.Append(Bg(theme.Shadow));
            sb.Append(' ', OUTER_WIDTH);
            sb.Append(CanvasEol());
        }

        public static void AppendBottomShadow(StringBuilder sb)
        {
            AppendBottomShadow(sb, CurrentTheme);
        }

        public static void AppendHudTop(StringBuilder sb, UiTheme theme, string leftTitle)
        {
            string ver = VersionTag;
            string rightInner1 = " DERRTY ";
            string rightInner2 = " " + ver + " ";
            // [ + " " + ▐▌ + " DERRTY " + • + " v2.0 " + ] + ══ + ╗
            int rightVis = 1 + 1 + 2 + rightInner1.Length + 1 + rightInner2.Length + 1 + 2 + 1;

            // ╔═[ + " " + ░▒▓ + " " + safeTitle + " " + ]
            int maxLeftText = OUTER_WIDTH - rightVis - 11;
            if (maxLeftText < 8) maxLeftText = 8;
            string safeTitle = TruncatePlain(leftTitle ?? "", maxLeftText);

            int leftVis = 10 + safeTitle.Length;
            int fill = OUTER_WIDTH - leftVis - rightVis;
            if (fill < 1) fill = 1;

            sb.Append(Bg(theme.Canvas));
            sb.Append(LeftMargin());
            sb.Append(Bg(theme.Panel));

            int col = 0;
            AppendBorderGrad(sb, theme, BOX_TL.ToString() + BOX_H + "[", col);
            col += 3;

            sb.Append(' ');
            col += 1;

            if (TrueColorEnabled)
            {
                sb.Append(Fg(STEEL_MID));
                sb.Append(CH_SHADE_L);
                sb.Append(Fg(theme.AccentB));
                sb.Append(CH_SHADE_M);
                sb.Append(Fg(theme.AccentA));
                sb.Append(CH_SHADE_D);
            }
            else
            {
                sb.Append("===");
            }
            col += 3;

            sb.Append(' ');
            sb.Append(Fg(TEXT_PRIMARY));
            sb.Append(Bold());
            sb.Append(safeTitle);
            sb.Append(Normal());
            sb.Append(' ');
            col += safeTitle.Length + 2;

            AppendBorderGrad(sb, theme, "]", col);
            col += 1;

            AppendBorderGradRepeat(sb, theme, BOX_H, fill, col);
            col += fill;

            AppendBorderGrad(sb, theme, "[", col);
            col += 1;

            sb.Append(' ');
            col += 1;

            if (TrueColorEnabled)
            {
                sb.Append(Fg(theme.AccentA));
                sb.Append(CH_RIGHT);
                sb.Append(Fg(STEEL_HI));
                sb.Append(CH_LEFT);
            }
            else
            {
                sb.Append("||");
            }
            col += 2;

            sb.Append(Fg(TEXT_PRIMARY));
            sb.Append(Bold());
            sb.Append(rightInner1);
            sb.Append(Normal());
            col += rightInner1.Length;

            AppendBorderGrad(sb, theme, CH_BUL.ToString(), col);
            col += 1;

            sb.Append(Fg(TEXT_PRIMARY));
            sb.Append(Bold());
            sb.Append(rightInner2);
            sb.Append(Normal());
            col += rightInner2.Length;

            AppendBorderGrad(sb, theme, "]" + BOX_H + BOX_H + BOX_TR, col);
            sb.Append(CanvasEol());
        }

        private static void ComputeHudBottomMetrics(
            string leftNavKey,
            string leftNavLabel,
            string rightTagText,
            string scannerLabel,
            out string safeLabel,
            out string safeRight,
            out string safeScanner,
            out int leftVis,
            out int rightVis,
            out int scannerVis,
            out int fillLeft,
            out int fillRight,
            out int scannerArrowsOffset)
        {
            safeLabel = leftNavLabel ?? "";
            safeRight = rightTagText ?? "";
            safeScanner = scannerLabel ?? "";

            rightVis = !string.IsNullOrEmpty(safeRight) ? (7 + safeRight.Length) : 1;
            bool hasScanner = !string.IsNullOrEmpty(safeScanner);
            scannerVis = hasScanner ? (8 + safeScanner.Length) : 0;

            int reserveCenter = hasScanner ? (scannerVis + 2) : 1;

            if (!string.IsNullOrEmpty(leftNavKey))
            {
                int maxLabel = OUTER_WIDTH - rightVis - reserveCenter - (8 + leftNavKey.Length);
                if (maxLabel < 0) maxLabel = 0;
                safeLabel = TruncatePlain(safeLabel, maxLabel);
                leftVis = 8 + leftNavKey.Length + safeLabel.Length;
            }
            else if (!string.IsNullOrEmpty(safeLabel))
            {
                int maxLabel = OUTER_WIDTH - rightVis - reserveCenter - 6;
                if (maxLabel < 0) maxLabel = 0;
                safeLabel = TruncatePlain(safeLabel, maxLabel);
                leftVis = 6 + safeLabel.Length;
            }
            else
            {
                leftVis = 1;
            }

            if (hasScanner)
            {
                int totalFill = OUTER_WIDTH - leftVis - scannerVis - rightVis;
                if (totalFill < 2) totalFill = 2;
                fillLeft = totalFill / 2;
                fillRight = totalFill - fillLeft;
                scannerArrowsOffset = leftVis + fillLeft + 2;
            }
            else
            {
                int totalFill = OUTER_WIDTH - leftVis - rightVis;
                if (totalFill < 1) totalFill = 1;
                fillLeft = totalFill;
                fillRight = 0;
                scannerArrowsOffset = -1;
            }
        }

        public static int ComputeScannerArrowsCol(HudLayout layout, string leftNavKey, string leftNavLabel, string rightTagText, string scannerLabel)
        {
            string safeLabel, safeRight, safeScanner;
            int leftVis, rightVis, scannerVis, fillLeft, fillRight, offset;
            ComputeHudBottomMetrics(
                leftNavKey, leftNavLabel, rightTagText, scannerLabel,
                out safeLabel, out safeRight, out safeScanner,
                out leftVis, out rightVis, out scannerVis,
                out fillLeft, out fillRight, out offset);
            if (offset < 0) return 0;
            return layout.PadLeft + 1 + offset;
        }

        public static void AppendScannerArrows(StringBuilder sb, UiTheme theme, double phase)
        {
            int activeIdx = ((int)(phase * 4.5)) % 3;
            if (activeIdx < 0) activeIdx = 0;
            char arrowCh = TrueColorEnabled ? CH_TRI : '>';

            sb.Append(NORM_SEQ);
            sb.Append(Bg(theme.Panel));
            for (int i = 0; i < 3; i++)
            {
                sb.Append(Fg(i == activeIdx ? theme.AccentA : STEEL_DIM));
                sb.Append(arrowCh);
            }
        }

        public static void AppendScannerPatch(StringBuilder sb, UiTheme theme, HudLayout layout, double phase)
        {
            if (layout.ScannerCol <= 0) return;
            MoveCursor(sb, layout.BottomRow, layout.ScannerCol);
            AppendScannerArrows(sb, theme, phase);
        }

        public static void AppendHudBottomCore(
            StringBuilder sb,
            UiTheme theme,
            string leftNavKey,
            string leftNavLabel,
            string rightTagText,
            string scannerLabel,
            double phase,
            bool highlightLeftKey)
        {
            string safeLabel, safeRight, safeScanner;
            int leftVis, rightVis, scannerVis, fillLeft, fillRight, scannerArrowsOffset;
            ComputeHudBottomMetrics(
                leftNavKey, leftNavLabel, rightTagText, scannerLabel,
                out safeLabel, out safeRight, out safeScanner,
                out leftVis, out rightVis, out scannerVis,
                out fillLeft, out fillRight, out scannerArrowsOffset);

            sb.Append(NORM_SEQ);
            sb.Append(Bg(theme.Panel));

            int col = 0;
            if (!string.IsNullOrEmpty(leftNavKey))
            {
                AppendBorderGrad(sb, theme, BOX_BL.ToString() + BOX_H, col);
                col += 2;

                if (highlightLeftKey)
                {
                    sb.Append(Bg(theme.CardActive));
                    sb.Append(Fg(theme.AccentA));
                    sb.Append("[ ");
                    sb.Append(Bold());
                    sb.Append(Fg(theme.Highlight));
                    sb.Append(leftNavKey);
                    sb.Append(Normal());
                    sb.Append(Fg(theme.AccentA));
                    sb.Append(" ] ");
                    sb.Append(Bold());
                    sb.Append(Fg(TEXT_PRIMARY));
                    sb.Append(safeLabel);
                    sb.Append(' ');
                    sb.Append(Normal());
                    sb.Append(Bg(theme.Panel));
                }
                else
                {
                    AppendBorderGrad(sb, theme, "[ ", col);
                    sb.Append(Bold());
                    sb.Append(Fg(TEXT_PRIMARY));
                    sb.Append(leftNavKey);
                    sb.Append(Normal());
                    AppendBorderGrad(sb, theme, " ] ", col + 2 + leftNavKey.Length);
                    sb.Append(Fg(TEXT_SECONDARY));
                    sb.Append(safeLabel);
                    sb.Append(' ');
                }
                col = leftVis;
            }
            else if (!string.IsNullOrEmpty(safeLabel))
            {
                AppendBorderGrad(sb, theme, BOX_BL.ToString() + BOX_H + "[ ", col);
                col += 4;
                sb.Append(Fg(TEXT_SECONDARY));
                sb.Append(safeLabel);
                col += safeLabel.Length;
                AppendBorderGrad(sb, theme, " ]", col);
                col += 2;
            }
            else
            {
                AppendBorderGrad(sb, theme, BOX_BL.ToString(), col);
                col += 1;
            }

            AppendBorderGradRepeat(sb, theme, BOX_H, fillLeft, col);
            col += fillLeft;

            if (scannerVis > 0)
            {
                AppendBorderGrad(sb, theme, "[ ", col);
                col += 2;

                AppendScannerArrows(sb, theme, phase);
                col += 3;

                sb.Append(' ');
                sb.Append(Fg(STEEL_HI));
                sb.Append(safeScanner);
                col += 1 + safeScanner.Length;

                AppendBorderGrad(sb, theme, " ]", col);
                col += 2;

                AppendBorderGradRepeat(sb, theme, BOX_H, fillRight, col);
                col += fillRight;
            }

            if (!string.IsNullOrEmpty(safeRight))
            {
                AppendBorderGrad(sb, theme, "[ ", col);
                col += 2;
                sb.Append(Fg(TEXT_SECONDARY));
                sb.Append(safeRight);
                col += safeRight.Length;
                AppendBorderGrad(sb, theme, " ]" + BOX_H + BOX_H + BOX_BR, col);
            }
            else
            {
                AppendBorderGrad(sb, theme, BOX_BR.ToString(), OUTER_WIDTH - 1);
            }
        }

        public static void AppendHudBottomCore(StringBuilder sb, UiTheme theme, string leftNavKey, string leftNavLabel, string rightTagText, bool highlightLeftKey)
        {
            AppendHudBottomCore(sb, theme, leftNavKey, leftNavLabel, rightTagText, "", 0.0, highlightLeftKey);
        }

        public static void AppendHudBottom(
            StringBuilder sb,
            UiTheme theme,
            string leftNavKey,
            string leftNavLabel,
            string rightTagText,
            string scannerLabel,
            double phase,
            bool highlightLeftKey)
        {
            sb.Append(Bg(theme.Canvas));
            sb.Append(LeftMargin());
            AppendHudBottomCore(sb, theme, leftNavKey, leftNavLabel, rightTagText, scannerLabel, phase, highlightLeftKey);
            AppendRightShadow(sb, theme);
            sb.Append(CanvasEol());
            AppendBottomShadow(sb, theme);
        }

        public static void AppendHudBottom(StringBuilder sb, UiTheme theme, string leftNavKey, string leftNavLabel, string rightTagText, bool highlightLeftKey)
        {
            AppendHudBottom(sb, theme, leftNavKey, leftNavLabel, rightTagText, "", 0.0, highlightLeftKey);
        }

        public static void AppendHudBottom(StringBuilder sb, UiTheme theme, string leftNavKey, string leftNavLabel, string rightTagText)
        {
            AppendHudBottom(sb, theme, leftNavKey, leftNavLabel, rightTagText, "", 0.0, false);
        }

        public static void AppendPanelRowCore(StringBuilder sb, UiTheme theme, string innerContent)
        {
            sb.Append(NORM_SEQ);
            sb.Append(Bg(theme.Panel));
            sb.Append(Fg(theme.AccentA));
            sb.Append(BOX_V);
            sb.Append(Bg(theme.Panel));
            sb.Append(Fg(TEXT_PRIMARY));
            sb.Append(PadRightAnsi(innerContent, PANEL_INNER));
            sb.Append(Normal());
            sb.Append(Bg(theme.Panel));
            sb.Append(Fg(theme.AccentB));
            sb.Append(BOX_V);
        }

        public static void AppendPanelRow(StringBuilder sb, UiTheme theme, string innerContent)
        {
            sb.Append(Bg(theme.Canvas));
            sb.Append(LeftMargin());
            AppendPanelRowCore(sb, theme, innerContent);
            AppendRightShadow(sb, theme);
            sb.Append(CanvasEol());
        }

        public static void AppendPanelEmpty(StringBuilder sb, UiTheme theme)
        {
            AppendPanelRow(sb, theme, "");
        }

        public static void AppendLogoRowInner(StringBuilder sb, UiTheme theme, int y, double phase)
        {
            string line = LOGO_LINES[y];
            double shinePos = ((phase * 18.0) % 105.0) - 18.0;
            bool hasLast = false;
            Rgb lastCol = new Rgb(0, 0, 0);

            sb.Append(NORM_SEQ);
            sb.Append(Bg(theme.Panel));

            for (int x = 0; x < line.Length; x++)
            {
                char ch = line[x];
                if (ch == ' ')
                {
                    sb.Append(' ');
                    continue;
                }
                if (TrueColorEnabled)
                {
                    double wave = 0.5 + 0.5 * Math.Sin(x * 0.14 - phase * 1.15);
                    Rgb color;
                    if (y == 0)
                    {
                        color = LerpRgb(CHROME_MID, CHROME_TOP, 0.55 + 0.45 * wave);
                    }
                    else if (y == 1)
                    {
                        color = LerpRgb(HORIZON_DARK, CHROME_MID, 0.45 + 0.45 * wave);
                    }
                    else if (y == 2)
                    {
                        Rgb tint = LerpRgb(HORIZON_DARK, theme.AccentB, 0.18 * wave);
                        color = LerpRgb(tint, CHROME_MID, 0.12 * (1.0 - wave));
                    }
                    else if (y == 3)
                    {
                        color = LerpRgb(theme.AccentA, theme.AccentB, wave);
                    }
                    else
                    {
                        color = LerpRgb(LerpRgb(theme.AccentB, theme.AccentA, wave * 0.5), theme.Panel, 0.28);
                    }

                    double dist = Math.Abs((x - y * 2.2) - shinePos);
                    if (dist < 4.5)
                    {
                        double glow = 1.0 - (dist / 4.5);
                        glow = glow * glow * 0.85;
                        color = LerpRgb(color, PURE_WHITE, glow);
                    }

                    if (!hasLast || color.R != lastCol.R || color.G != lastCol.G || color.B != lastCol.B)
                    {
                        sb.Append(Fg(color));
                        lastCol = color;
                        hasLast = true;
                    }
                }
                sb.Append(ch);
            }
        }

        private static void AppendLogoLeftFlank(StringBuilder sb, UiTheme theme, int y)
        {
            sb.Append(NORM_SEQ);
            sb.Append(Bg(theme.Panel));
            if (y == 0)
            {
                sb.Append("  ");
                sb.Append(Fg(theme.AccentA));
                sb.Append('+');
                sb.Append("  ");
                sb.Append(Fg(STEEL_DIM));
                sb.Append("::");
                sb.Append("   ");
            }
            else if (y == 1)
            {
                sb.Append("  ");
                sb.Append(Fg(STEEL_DIM));
                sb.Append(TH_V);
                sb.Append(' ');
                sb.Append(Fg(STEEL_HI));
                sb.Append("X64");
                sb.Append("   ");
            }
            else if (y == 2)
            {
                sb.Append("  ");
                sb.Append(Fg(theme.AccentB));
                sb.Append(CH_CROSS);
                sb.Append(' ');
                sb.Append(Fg(STEEL_HI));
                sb.Append("SYS");
                sb.Append("   ");
            }
            else if (y == 3)
            {
                sb.Append("  ");
                sb.Append(Fg(STEEL_DIM));
                sb.Append(TH_V);
                sb.Append(' ');
                sb.Append(Fg(STEEL_HI));
                sb.Append("2K6");
                sb.Append("   ");
            }
            else
            {
                sb.Append("  ");
                sb.Append(Fg(theme.AccentB));
                sb.Append('+');
                sb.Append("  ");
                sb.Append(Fg(STEEL_DIM));
                sb.Append("::");
                sb.Append("   ");
            }
        }

        public static void AppendEqBars(StringBuilder sb, UiTheme theme, double phase, int ramPct)
        {
            sb.Append(NORM_SEQ);
            sb.Append(Bg(theme.Panel));
            if (!TrueColorEnabled)
            {
                sb.Append("=====");
                return;
            }

            int safeRam = (ramPct < 0) ? 0 : (ramPct > 100 ? 100 : ramPct);
            double energy = 0.35 + (safeRam / 100.0) * 0.45;
            for (int i = 0; i < 5; i++)
            {
                double v = 0.5 + 0.5 * Math.Sin(phase * (2.2 + i * 0.47) + i * 1.35);
                double level = v * energy + 0.12;
                if (level > 1.0) level = 1.0;
                if (level < 0.0) level = 0.0;
                int idx = (int)(level * (EQ_CHARS.Length - 1));
                if (idx < 0) idx = 0;
                if (idx >= EQ_CHARS.Length) idx = EQ_CHARS.Length - 1;
                sb.Append(Fg(LerpRgb(theme.AccentB, theme.AccentA, level)));
                sb.Append(EQ_CHARS[idx]);
            }
        }

        private static void AppendLogoRightFlank(StringBuilder sb, UiTheme theme, int y, double phase, int ramPct)
        {
            sb.Append(NORM_SEQ);
            sb.Append(Bg(theme.Panel));
            if (y == 0)
            {
                sb.Append("   ");
                sb.Append(Fg(STEEL_DIM));
                sb.Append("::");
                sb.Append("  ");
                sb.Append(Fg(theme.AccentB));
                sb.Append('+');
                sb.Append("  ");
            }
            else if (y == 1)
            {
                sb.Append("   ");
                if (TrueColorEnabled)
                {
                    sb.Append(Fg(STEEL_HI));
                    sb.Append("\u2590\u258C\u2588\u258C\u2502");
                }
                else
                {
                    sb.Append("|||||");
                }
                sb.Append("  ");
            }
            else if (y == 2)
            {
                string chTag = string.IsNullOrEmpty(theme.ChannelTag) ? "CH.00" : theme.ChannelTag;
                if (chTag.Length > 5) chTag = chTag.Substring(0, 5);
                else if (chTag.Length < 5) chTag = chTag.PadRight(5);
                sb.Append("   ");
                sb.Append(Fg(TEXT_SECONDARY));
                sb.Append(chTag);
                sb.Append("  ");
            }
            else if (y == 3)
            {
                sb.Append("   ");
                AppendEqBars(sb, theme, phase, ramPct);
                sb.Append("  ");
            }
            else
            {
                sb.Append("   ");
                sb.Append(Fg(STEEL_DIM));
                sb.Append("::");
                sb.Append("  ");
                sb.Append(Fg(theme.AccentA));
                sb.Append('+');
                sb.Append("  ");
            }
        }

        public static void AppendLogoPatch(StringBuilder sb, UiTheme theme, HudLayout layout, double phase)
        {
            for (int y = 0; y < LOGO_LINES.Length; y++)
            {
                MoveCursor(sb, layout.LogoRow + y, layout.LogoCol);
                AppendLogoRowInner(sb, theme, y, phase);
            }
        }

        public static void AppendEqPatch(StringBuilder sb, UiTheme theme, HudLayout layout, double phase, int ramPct)
        {
            MoveCursor(sb, layout.EqRow, layout.EqCol);
            AppendEqBars(sb, theme, phase, ramPct);
        }

        public static void AppendSysLiveZone(StringBuilder sb, UiTheme theme, int ramPct, string timeStr, double phase)
        {
            int filledBars = 0;
            string ramStr;
            if (ramPct >= 0)
            {
                int clamped = (ramPct > 100) ? 100 : ramPct;
                if (clamped > 0)
                {
                    filledBars = (int)Math.Round((clamped / 100.0) * 6.0);
                    if (filledBars < 1) filledBars = 1;
                    if (filledBars > 6) filledBars = 6;
                }
                ramStr = string.Format(CultureInfo.InvariantCulture, "{0,3}%", clamped);
            }
            else
            {
                ramStr = " --%";
            }

            string safeTime = (!string.IsNullOrEmpty(timeStr) && timeStr.Length == 8) ? timeStr : "--:--:--";

            double pulse = 0.5 + 0.5 * Math.Sin(phase * 1.4);
            Rgb dotColor = LerpRgb(STEEL_DIM, theme.AccentA, pulse);
            bool isHighRam = (ramPct >= 80);
            Rgb barFillCol = isHighRam ? RAM_CRIT_HI : theme.AccentA;
            Rgb pctCol = isHighRam ? RAM_CRIT_HI : TEXT_PRIMARY;
            char barFillCh = TrueColorEnabled ? CH_FULL : '#';
            char barEmptyCh = TrueColorEnabled ? CH_SHADE_L : '-';

            // Фиксированная ширина ровно 35 символов:
            // "● LIVE  RAM [██░░░░]  24%  23:17:08"
            sb.Append(NORM_SEQ);
            sb.Append(Bg(theme.Panel));
            sb.Append(Fg(dotColor));
            sb.Append(CH_DOT);
            sb.Append(' ');
            sb.Append(Bold());
            sb.Append(Fg(theme.AccentA));
            sb.Append("LIVE");
            sb.Append(Normal());
            sb.Append("  ");
            sb.Append(Fg(TEXT_DIM));
            sb.Append("RAM ");
            sb.Append(Fg(STEEL_DIM));
            sb.Append('[');
            if (filledBars > 0)
            {
                sb.Append(Fg(barFillCol));
                sb.Append(barFillCh, filledBars);
            }
            if (filledBars < 6)
            {
                sb.Append(Fg(STEEL_MID));
                sb.Append(barEmptyCh, 6 - filledBars);
            }
            sb.Append(Fg(STEEL_DIM));
            sb.Append("] ");
            sb.Append(Fg(pctCol));
            sb.Append(ramStr);
            sb.Append("  ");
            sb.Append(Fg(TEXT_SECONDARY));
            sb.Append(safeTime);
        }

        public static void AppendSysLivePatch(StringBuilder sb, UiTheme theme, HudLayout layout, int ramPct, string timeStr, double phase)
        {
            MoveCursor(sb, layout.SysRow, layout.SysLiveCol);
            AppendSysLiveZone(sb, theme, ramPct, timeStr, phase);
        }

        public static void AppendSysDotPatch(StringBuilder sb, UiTheme theme, HudLayout layout, double phase)
        {
            double pulse = 0.5 + 0.5 * Math.Sin(phase * 1.4);
            Rgb dotColor = LerpRgb(STEEL_DIM, theme.AccentA, pulse);

            MoveCursor(sb, layout.SysRow, layout.SysLiveCol);
            sb.Append(NORM_SEQ);
            sb.Append(Bg(theme.Panel));
            sb.Append(Fg(dotColor));
            sb.Append(CH_DOT);
        }

        public static void AppendLogoBlock(StringBuilder sb, UiTheme theme, string hwLine, double phase, int ramPct, string timeStr)
        {
            // Ровно 1 пустая строка над логотипом
            AppendPanelEmpty(sb, theme);

            // 5 строк логотипа: левый фланг (10) + логотип (62) + правый фланг (10) = 82
            for (int y = 0; y < LOGO_LINES.Length; y++)
            {
                StringBuilder rowSb = new StringBuilder(1024);
                rowSb.Append(Bg(theme.Panel));
                AppendLogoLeftFlank(rowSb, theme, y);
                AppendLogoRowInner(rowSb, theme, y, phase);
                AppendLogoRightFlank(rowSb, theme, y, phase, ramPct);
                AppendPanelRow(sb, theme, rowSb.ToString());
            }

            // Ровно 1 пустая строка под логотипом
            AppendPanelEmpty(sb, theme);

            // Разделитель железа + живая телеметрия LIVE (ровно 84 символа)
            AppendSysDivider(sb, theme, hwLine, ramPct, timeStr, phase);

            // Ровно 1 пустая строка воздуха под разделителем до карточек
            AppendPanelEmpty(sb, theme);
        }

        public static void AppendLogoBlock(StringBuilder sb, UiTheme theme, string hwLine)
        {
            AppendLogoBlock(sb, theme, hwLine, 0.0, NativeApi.GetRamUsagePercent(), DateTime.Now.ToString("HH:mm:ss"));
        }

        public static void AppendSysDivider(StringBuilder sb, UiTheme theme, string hwLine, int ramPct, string timeStr, double phase)
        {
            // ╟─[ SYS ]─ (11) + hw (<=32) + " " (1) + fill (>=1) + " " (1) + LIVE_SLOT (35) + " ─╢" (3) = 84
            const int leftBudget = OUTER_WIDTH - SYS_LIVE_SLOT_WIDTH - 4; // 45
            const int maxHw = leftBudget - 13; // 32
            string hw = TruncatePlain(string.IsNullOrEmpty(hwLine) ? "Система Windows" : hwLine, maxHw);
            int fill = leftBudget - (11 + hw.Length + 1);
            if (fill < 1) fill = 1;

            Rgb bracketCol = CardBracketColor(theme);

            sb.Append(Bg(theme.Canvas));
            sb.Append(LeftMargin());
            sb.Append(Bg(theme.Panel));
            sb.Append(Fg(theme.AccentA));
            sb.Append(BOX_SL);
            sb.Append(Fg(STEEL_MID));
            sb.Append(TH_H);
            sb.Append(Fg(bracketCol));
            sb.Append('[');
            sb.Append(Bold());
            sb.Append(Fg(TEXT_PRIMARY));
            sb.Append(" SYS ");
            sb.Append(Normal());
            sb.Append(Fg(bracketCol));
            sb.Append(']');
            sb.Append(Fg(STEEL_MID));
            sb.Append(TH_H);
            sb.Append(' ');
            sb.Append(Fg(TEXT_SECONDARY));
            sb.Append(hw);
            sb.Append(' ');
            sb.Append(Fg(STEEL_MID));
            sb.Append(TH_H, fill);
            sb.Append(' ');

            AppendSysLiveZone(sb, theme, ramPct, timeStr, phase);

            sb.Append(NORM_SEQ);
            sb.Append(Bg(theme.Panel));
            sb.Append(' ');
            sb.Append(Fg(STEEL_MID));
            sb.Append(TH_H);
            sb.Append(Fg(theme.AccentB));
            sb.Append(BOX_SR);
            AppendRightShadow(sb, theme);
            sb.Append(CanvasEol());
        }

        public static void AppendSysDivider(StringBuilder sb, UiTheme theme, string hwLine)
        {
            AppendSysDivider(sb, theme, hwLine, NativeApi.GetRamUsagePercent(), DateTime.Now.ToString("HH:mm:ss"), 0.0);
        }

        public static string BuildWideCardTopInner(UiTheme theme, string titlePrefix, string titleText, string rightTag, bool active)
        {
            Rgb borderCol = active ? theme.AccentA : STEEL_BEVEL_TOP;
            Rgb bgCol = active ? theme.CardActive : theme.Card;
            Rgb bracketCol = CardBracketColor(theme);
            char tl = active ? BOX_TL : TH_TL;
            char h  = active ? BOX_H  : TH_H;
            char tr = active ? BOX_TR : TH_TR;

            string head;
            if (!string.IsNullOrEmpty(titlePrefix))
            {
                Rgb keyCol = active ? theme.Highlight : theme.AccentA;
                head =
                    Fg(borderCol) + tl + h + h +
                    Fg(bracketCol) + "[ " + Bold() + Fg(keyCol) + titlePrefix + Normal() + Fg(bracketCol) + " ] " +
                    Bold() + Fg(TEXT_PRIMARY) + titleText + Normal() + " ";
            }
            else
            {
                head =
                    Fg(borderCol) + tl + h + h +
                    Fg(bracketCol) + "[" + Bold() + Fg(TEXT_PRIMARY) + " " + titleText + " " + Normal() + Fg(bracketCol) + "]";
            }

            string tail;
            if (!string.IsNullOrEmpty(rightTag))
            {
                tail =
                    Fg(bracketCol) + "[" +
                    Fg(TEXT_SECONDARY) + " " + rightTag + " " +
                    Fg(bracketCol) + "]" +
                    Fg(borderCol) + h + h + tr;
            }
            else
            {
                tail = Fg(borderCol) + tr.ToString();
            }

            int fill = CARD_WIDE - VisibleLength(head) - VisibleLength(tail);
            if (fill < 1) fill = 1;

            return
                "  " +
                Bg(bgCol) + head +
                Fg(borderCol) + new string(h, fill) + tail +
                Bg(theme.Panel) + "  ";
        }

        public static void AppendWideCardTop(StringBuilder sb, UiTheme theme, string titlePrefix, string titleText, string rightTag, bool active)
        {
            AppendPanelRow(sb, theme, BuildWideCardTopInner(theme, titlePrefix, titleText, rightTag, active));
        }

        public static void AppendWideCardTop(StringBuilder sb, UiTheme theme, string titlePrefix, string titleText, string rightTag)
        {
            AppendWideCardTop(sb, theme, titlePrefix, titleText, rightTag, false);
        }

        public static void AppendWideCardTop(StringBuilder sb, UiTheme theme, string titlePrefix, string titleText)
        {
            AppendWideCardTop(sb, theme, titlePrefix, titleText, "", false);
        }

        public static string BuildWideCardRowInner(UiTheme theme, string content, bool activeCard, bool activeRowBg)
        {
            Rgb borderCol = activeCard ? theme.AccentA : theme.BorderMuted;
            Rgb borderBg = activeCard ? theme.CardActive : theme.Card;
            Rgb bodyBg = (activeCard || activeRowBg) ? theme.CardActive : theme.Card;
            char vBar = activeCard ? BOX_V : TH_V;

            return
                "  " +
                Bg(borderBg) + Fg(borderCol) + vBar +
                Bg(bodyBg) + Fg(TEXT_PRIMARY) + PadRightAnsi(content, CARD_WIDE - 2) +
                Normal() + Bg(borderBg) + Fg(borderCol) + vBar +
                Bg(theme.Panel) + "  ";
        }

        public static void AppendWideCardRow(StringBuilder sb, UiTheme theme, string content, bool activeCard, bool activeRowBg)
        {
            AppendPanelRow(sb, theme, BuildWideCardRowInner(theme, content, activeCard, activeRowBg));
        }

        public static void AppendWideCardRow(StringBuilder sb, UiTheme theme, string content)
        {
            AppendWideCardRow(sb, theme, content, false, false);
        }

        public static string BuildWideCardBottomInner(UiTheme theme, bool activeCard)
        {
            Rgb borderCol = activeCard ? theme.AccentA : theme.BorderMuted;
            Rgb bgCol = activeCard ? theme.CardActive : theme.Card;
            char bl = activeCard ? BOX_BL : TH_BL;
            char h  = activeCard ? BOX_H  : TH_H;
            char br = activeCard ? BOX_BR : TH_BR;

            return
                "  " +
                Bg(bgCol) + Fg(borderCol) + bl + new string(h, CARD_WIDE - 2) + br +
                Bg(theme.Panel) + "  ";
        }

        public static void AppendWideCardBottom(StringBuilder sb, UiTheme theme, bool activeCard)
        {
            AppendPanelRow(sb, theme, BuildWideCardBottomInner(theme, activeCard));
        }

        public static void AppendWideCardBottom(StringBuilder sb, UiTheme theme)
        {
            AppendWideCardBottom(sb, theme, false);
        }

        private static string BuildHalfCardTop(UiTheme theme, string numKey, string label, bool active, string badge)
        {
            Rgb borderCol = active ? theme.AccentA : STEEL_BEVEL_TOP;
            Rgb bgCol = active ? theme.CardActive : theme.Card;
            Rgb bracketCol = CardBracketColor(theme);
            Rgb keyCol = active ? theme.Highlight : theme.AccentA;
            char tl = active ? BOX_TL : TH_TL;
            char h  = active ? BOX_H  : TH_H;
            char tr = active ? BOX_TR : TH_TR;

            string leftPart =
                Fg(borderCol) + tl + h + h +
                Fg(bracketCol) + "[ " + Bold() + Fg(keyCol) + numKey + Normal() + Fg(bracketCol) + " ] " +
                Bold() + Fg(TEXT_PRIMARY) + label + Normal() + " ";

            string rightPart;
            if (!string.IsNullOrEmpty(badge))
            {
                Rgb badgeTextCol = active ? theme.Highlight : theme.AccentA;
                rightPart =
                    Fg(bracketCol) + "[ " + Bold() + Fg(badgeTextCol) + badge + Normal() + Fg(bracketCol) + " ]" +
                    Fg(borderCol) + h + h + tr;
            }
            else
            {
                rightPart = Fg(borderCol) + tr.ToString();
            }

            int fill = CARD_HALF - VisibleLength(leftPart) - VisibleLength(rightPart);
            if (fill < 1) fill = 1;

            return Bg(bgCol) + leftPart + Fg(borderCol) + new string(h, fill) + rightPart;
        }

        private static string BuildHalfCardRow(UiTheme theme, string text, Rgb textColor, bool bold, bool active)
        {
            Rgb bgCol = active ? theme.CardActive : theme.Card;
            Rgb borderCol = active ? theme.AccentA : theme.BorderMuted;
            char vBar = active ? BOX_V : TH_V;
            string safeText = TruncatePlain(text ?? "", CARD_HALF - 5);

            string lead;
            if (active && safeText.Length > 0)
            {
                lead = " " + Fg(theme.Highlight) + (TrueColorEnabled ? CH_TRI : '>') + " ";
            }
            else
            {
                lead = "   ";
            }

            string body = lead + (bold ? Bold() : Normal()) + Fg(textColor) + PadRightAnsi(safeText, CARD_HALF - 5);
            return Bg(bgCol) + Fg(borderCol) + vBar + Bg(bgCol) + body + Normal() + Bg(bgCol) + Fg(borderCol) + vBar;
        }

        private static string BuildHalfCardBottom(UiTheme theme, bool active)
        {
            if (active)
            {
                return Bg(theme.CardActive) + Fg(theme.AccentA) + BOX_BL + new string(BOX_H, CARD_HALF - 2) + BOX_BR;
            }
            return Bg(theme.Card) + Fg(theme.BorderMuted) + TH_BL + new string(TH_H, CARD_HALF - 2) + TH_BR;
        }

        public static string[] BuildHalfCardPairRows(
            UiTheme theme,
            string leftKey, string leftLabel, string leftBadge, bool leftActive, string leftLine1, string leftLine2,
            string rightKey, string rightLabel, string rightBadge, bool rightActive, string rightLine1, string rightLine2)
        {
            // Геометрия: 2 + 37 + 4 + 37 + 2 = 82
            string gap = Bg(theme.Panel) + "    ";
            return new string[]
            {
                "  " + BuildHalfCardTop(theme, leftKey, leftLabel, leftActive, leftBadge) +
                gap + BuildHalfCardTop(theme, rightKey, rightLabel, rightActive, rightBadge) +
                Bg(theme.Panel) + "  ",

                "  " + BuildHalfCardRow(theme, "", TEXT_PRIMARY, false, leftActive) +
                gap + BuildHalfCardRow(theme, "", TEXT_PRIMARY, false, rightActive) +
                Bg(theme.Panel) + "  ",

                "  " + BuildHalfCardRow(theme, leftLine1, TEXT_PRIMARY, leftActive, leftActive) +
                gap + BuildHalfCardRow(theme, rightLine1, TEXT_PRIMARY, rightActive, rightActive) +
                Bg(theme.Panel) + "  ",

                "  " + BuildHalfCardRow(theme, leftLine2, TEXT_SECONDARY, false, leftActive) +
                gap + BuildHalfCardRow(theme, rightLine2, TEXT_SECONDARY, false, rightActive) +
                Bg(theme.Panel) + "  ",

                "  " + BuildHalfCardRow(theme, "", TEXT_PRIMARY, false, leftActive) +
                gap + BuildHalfCardRow(theme, "", TEXT_PRIMARY, false, rightActive) +
                Bg(theme.Panel) + "  ",

                "  " + BuildHalfCardBottom(theme, leftActive) +
                gap + BuildHalfCardBottom(theme, rightActive) +
                Bg(theme.Panel) + "  "
            };
        }

        public static void AppendHalfCardPair(
            StringBuilder sb, UiTheme theme,
            string leftKey, string leftLabel, string leftBadge, bool leftActive, string leftLine1, string leftLine2,
            string rightKey, string rightLabel, string rightBadge, bool rightActive, string rightLine1, string rightLine2)
        {
            string[] rows = BuildHalfCardPairRows(
                theme,
                leftKey, leftLabel, leftBadge, leftActive, leftLine1, leftLine2,
                rightKey, rightLabel, rightBadge, rightActive, rightLine1, rightLine2);
            for (int i = 0; i < rows.Length; i++)
            {
                AppendPanelRow(sb, theme, rows[i]);
            }
        }

        public static void BeginScreen(string screenTitle)
        {
            StringBuilder sb = new StringBuilder(1024);
            BeginFrame(sb, 3, false);
            AppendHudTop(sb, CurrentTheme, CurrentTheme.HudTitle);
            string inner = "  " + Fg(CurrentTheme.AccentA) + CH_SQ + " " +
                Bold() + Fg(TEXT_PRIMARY) + TruncatePlain(screenTitle ?? "", PANEL_INNER - 5) + Normal();
            AppendPanelRow(sb, CurrentTheme, inner);
            AppendHudBottom(sb, CurrentTheme, "", "", CurrentTheme.Name);
            sb.Append(CanvasEol());
            FlushFrame(sb);
        }

        public static void DrawResultBox(string title, string[] lines, Rgb borderRgb)
        {
            if (lines == null || lines.Length == 0) return;
            UiTheme theme = CurrentTheme;
            StringBuilder sb = new StringBuilder(1024);
            sb.Append(CanvasEol());

            string topLeft = Fg(borderRgb) + BOX_TL + BOX_H + BOX_H + "[" +
                Fg(TEXT_PRIMARY) + Bold() + " " + CH_SQ + " " + title + " " + Normal() +
                Fg(borderRgb) + "]";
            int fill = OUTER_WIDTH - VisibleLength(topLeft) - 1;
            if (fill < 1) fill = 1;

            sb.Append(Bg(theme.Canvas) + LeftMargin() + Bg(theme.Card));
            sb.Append(topLeft);
            sb.Append(Fg(borderRgb));
            sb.Append(BOX_H, fill);
            sb.Append(BOX_TR);
            sb.Append(CanvasEol());

            for (int i = 0; i < lines.Length; i++)
            {
                sb.Append(Bg(theme.Canvas) + LeftMargin() + Bg(theme.Card));
                sb.Append(Fg(borderRgb) + BOX_V);
                sb.Append(Bg(theme.Card) + Fg(TEXT_PRIMARY));
                sb.Append(PadCenterAnsi(lines[i] ?? "", PANEL_INNER));
                sb.Append(Normal() + Bg(theme.Card) + Fg(borderRgb) + BOX_V);
                AppendRightShadow(sb, theme);
                sb.Append(CanvasEol());
            }

            sb.Append(Bg(theme.Canvas) + LeftMargin() + Bg(theme.Card));
            sb.Append(Fg(borderRgb) + BOX_BL + new string(BOX_H, PANEL_INNER) + BOX_BR);
            AppendRightShadow(sb, theme);
            sb.Append(CanvasEol());
            AppendBottomShadow(sb, theme);
            FlushFrame(sb);
        }

        public static void DrawStandaloneCard(StringBuilder sb, string title, List<string> rows, Rgb accentRgb)
        {
            UiTheme theme = CurrentTheme;
            Rgb bracketCol = LerpRgb(STEEL_HI, accentRgb, 0.5);
            string topLeft = Fg(STEEL_BEVEL_TOP) + TH_TL + TH_H + TH_H +
                Fg(bracketCol) + "[" +
                Fg(accentRgb) + Bold() + " " + CH_SQ + " " + title + " " + Normal() +
                Fg(bracketCol) + "]";
            int fill = OUTER_WIDTH - VisibleLength(topLeft) - 1;
            if (fill < 1) fill = 1;

            sb.Append(Bg(theme.Canvas) + LeftMargin() + Bg(theme.Card));
            sb.Append(topLeft);
            sb.Append(Fg(STEEL_BEVEL_TOP));
            sb.Append(TH_H, fill);
            sb.Append(TH_TR);
            sb.Append(CanvasEol());

            int count = (rows != null) ? rows.Count : 0;
            for (int i = 0; i < count; i++)
            {
                sb.Append(Bg(theme.Canvas) + LeftMargin() + Bg(theme.Card));
                sb.Append(Fg(theme.BorderMuted) + TH_V);
                sb.Append(Bg(theme.Card) + Fg(TEXT_PRIMARY));
                sb.Append(PadRightAnsi(rows[i] ?? "", PANEL_INNER));
                sb.Append(Normal() + Bg(theme.Card) + Fg(theme.BorderMuted) + TH_V);
                AppendRightShadow(sb, theme);
                sb.Append(CanvasEol());
            }

            sb.Append(Bg(theme.Canvas) + LeftMargin() + Bg(theme.Card));
            sb.Append(Fg(theme.BorderMuted) + TH_BL + new string(TH_H, PANEL_INNER) + TH_BR);
            AppendRightShadow(sb, theme);
            sb.Append(CanvasEol());
            AppendBottomShadow(sb, theme);
        }
    }

    partial class Program
    {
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
                    UiCore.Fg(UiCore.CurrentTheme.AccentA) + new string(CH_BLOCK, filled) +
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
            UiCore.DrawStandaloneCard(sb, title, rows, theme.AccentA);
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
    }
}
