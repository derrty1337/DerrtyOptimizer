using System;
using System.Collections.Generic;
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
        public int SysRow;
        public int SysLiveCol;
        public int BottomRow;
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
        public const int SYS_LIVE_SLOT_WIDTH = 24;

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

        // Безопасные моноширинные глифы (строго Unicode-escape, без решёток)
        public const char CH_FULL  = '\u2588'; // █
        public const char CH_UP    = '\u2580'; // ▀
        public const char CH_LOW   = '\u2584'; // ▄
        public const char CH_LEFT  = '\u258C'; // ▌
        public const char CH_RIGHT = '\u2590'; // ▐
        public const char CH_SQ    = '\u25A0'; // ■
        public const char CH_DOT   = '\u25CF'; // ●
        public const char CH_TRI   = '\u25B8'; // ▸
        public const char CH_UP_A  = '\u2191'; // ↑
        public const char CH_DN_A  = '\u2193'; // ↓
        public const char CH_LT_A  = '\u2190'; // ←
        public const char CH_ARROW = '\u2192'; // →
        public const char CH_DASH  = '\u2014'; // —
        public const char CH_BUL   = '\u2022'; // •
        public const char CH_DAQ   = '\u00BB'; // »

        // Семантические цвета статусов
        public static readonly Rgb SEM_OK   = new Rgb(16, 185, 129);
        public static readonly Rgb SEM_WARN = new Rgb(245, 158, 11);
        public static readonly Rgb SEM_ERR  = new Rgb(244, 63, 94);
        public static readonly Rgb SEM_INFO = new Rgb(56, 189, 248);

        // 4 тинтованные темы (Canvas, Panel, Card, CardActive, BorderMuted, Shadow, AccentA, AccentB, Highlight, TextPrimary, TextSecondary, TextDim)
        public static readonly UiTheme ThemeStartHub = new UiTheme(
            "START HUB",
            "OPTIMIZER // START HUB",
            new Rgb(10, 14, 21),
            new Rgb(14, 20, 30),
            new Rgb(20, 29, 43),
            new Rgb(21, 39, 58),
            new Rgb(38, 54, 78),
            new Rgb(5, 7, 11),
            new Rgb(56, 189, 248),
            new Rgb(129, 140, 248),
            new Rgb(210, 245, 255),
            new Rgb(232, 238, 246),
            new Rgb(138, 149, 168),
            new Rgb(92, 104, 124),
            ConsoleColor.Cyan);

        public static readonly UiTheme ThemeDesktop = new UiTheme(
            "DESKTOP",
            "OPTIMIZER // DESKTOP",
            new Rgb(14, 11, 19),
            new Rgb(20, 16, 28),
            new Rgb(28, 22, 40),
            new Rgb(46, 27, 64),
            new Rgb(56, 42, 78),
            new Rgb(7, 5, 10),
            new Rgb(232, 121, 249),
            new Rgb(139, 92, 246),
            new Rgb(252, 228, 255),
            new Rgb(232, 238, 246),
            new Rgb(138, 149, 168),
            new Rgb(92, 104, 124),
            ConsoleColor.Magenta);

        public static readonly UiTheme ThemeLaptop = new UiTheme(
            "LAPTOP",
            "OPTIMIZER // LAPTOP",
            new Rgb(17, 14, 11),
            new Rgb(24, 20, 15),
            new Rgb(34, 28, 21),
            new Rgb(56, 41, 22),
            new Rgb(68, 55, 40),
            new Rgb(8, 7, 5),
            new Rgb(251, 191, 36),
            new Rgb(249, 115, 22),
            new Rgb(255, 244, 204),
            new Rgb(242, 236, 226),
            new Rgb(174, 160, 140),
            new Rgb(122, 110, 94),
            ConsoleColor.Yellow);

        public static readonly UiTheme ThemeBenchmark = new UiTheme(
            "BENCHMARK HUB",
            "OPTIMIZER // BENCHMARK HUB",
            new Rgb(10, 16, 14),
            new Rgb(14, 23, 20),
            new Rgb(20, 33, 29),
            new Rgb(19, 48, 39),
            new Rgb(38, 66, 57),
            new Rgb(5, 8, 7),
            new Rgb(52, 211, 153),
            new Rgb(20, 184, 166),
            new Rgb(210, 255, 238),
            new Rgb(232, 238, 246),
            new Rgb(138, 149, 168),
            new Rgb(92, 104, 124),
            ConsoleColor.Green);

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
            return LerpRgb(theme.BorderMuted, theme.AccentA, 0.5);
        }

        public static Rgb BorderGradColor(UiTheme theme, int col)
        {
            if (col <= 0) return theme.AccentA;
            if (col >= OUTER_WIDTH - 1) return theme.AccentB;
            return LerpRgb(theme.AccentA, theme.AccentB, (double)col / (OUTER_WIDTH - 1));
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
            layout.SysRow = layout.TopRow + 8;
            layout.SysLiveCol = padLeft + (OUTER_WIDTH - SYS_LIVE_SLOT_WIDTH - 3) + 1; // padLeft + 58
            layout.BottomRow = layout.TopRow + frameBodyRows - 1;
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
                case ConsoleColor.Magenta:  return ThemeDesktop.AccentA;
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
            sb.Append(CH_TRI);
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
            // [ + " DERRTY " + • + " v1.0 " + ] + ═══ + ╗
            int rightVis = 1 + rightInner1.Length + 1 + rightInner2.Length + 1 + 3 + 1;

            int maxLeftText = OUTER_WIDTH - rightVis - 8;
            if (maxLeftText < 8) maxLeftText = 8;
            string safeTitle = TruncatePlain(leftTitle ?? "", maxLeftText);

            // ╔══[ + " " + safeTitle + " " + ]
            int leftVis = 4 + 1 + safeTitle.Length + 1 + 1;
            int fill = OUTER_WIDTH - leftVis - rightVis;
            if (fill < 1) fill = 1;

            sb.Append(Bg(theme.Canvas));
            sb.Append(LeftMargin());
            sb.Append(Bg(theme.Panel));

            int col = 0;
            AppendBorderGrad(sb, theme, BOX_TL.ToString() + BOX_H + BOX_H + "[", col);
            col += 4;

            sb.Append(Fg(TEXT_PRIMARY));
            sb.Append(Bold());
            sb.Append(' ');
            sb.Append(safeTitle);
            sb.Append(' ');
            sb.Append(Normal());
            col += safeTitle.Length + 2;

            AppendBorderGrad(sb, theme, "]", col);
            col += 1;

            AppendBorderGradRepeat(sb, theme, BOX_H, fill, col);
            col += fill;

            AppendBorderGrad(sb, theme, "[", col);
            col += 1;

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

            AppendBorderGrad(sb, theme, "]" + new string(BOX_H, 3) + BOX_TR, col);
            sb.Append(CanvasEol());
        }

        public static void AppendHudBottomCore(StringBuilder sb, UiTheme theme, string leftNavKey, string leftNavLabel, string rightTagText, bool highlightLeftKey)
        {
            string safeLabel = leftNavLabel ?? "";
            string safeRight = rightTagText ?? "";

            int rightVis = !string.IsNullOrEmpty(safeRight) ? (9 + safeRight.Length) : 1;
            int leftVis;

            if (!string.IsNullOrEmpty(leftNavKey))
            {
                int maxLabel = OUTER_WIDTH - rightVis - (9 + leftNavKey.Length) - 1;
                if (maxLabel < 0) maxLabel = 0;
                safeLabel = TruncatePlain(safeLabel, maxLabel);
                leftVis = 9 + leftNavKey.Length + safeLabel.Length;
            }
            else if (!string.IsNullOrEmpty(safeLabel))
            {
                int maxLabel = OUTER_WIDTH - rightVis - 7 - 1;
                if (maxLabel < 0) maxLabel = 0;
                safeLabel = TruncatePlain(safeLabel, maxLabel);
                leftVis = 7 + safeLabel.Length;
            }
            else
            {
                leftVis = 1;
            }

            int fill = OUTER_WIDTH - leftVis - rightVis;
            if (fill < 1) fill = 1;

            sb.Append(NORM_SEQ);
            sb.Append(Bg(theme.Panel));

            int col = 0;
            if (!string.IsNullOrEmpty(leftNavKey))
            {
                AppendBorderGrad(sb, theme, BOX_BL.ToString() + BOX_H + BOX_H, col);
                col += 3;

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
                AppendBorderGrad(sb, theme, BOX_BL.ToString() + BOX_H + BOX_H + "[ ", col);
                col += 5;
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

            AppendBorderGradRepeat(sb, theme, BOX_H, fill, col);
            col += fill;

            if (!string.IsNullOrEmpty(safeRight))
            {
                AppendBorderGrad(sb, theme, "[ ", col);
                col += 2;
                sb.Append(Fg(TEXT_SECONDARY));
                sb.Append(safeRight);
                col += safeRight.Length;
                AppendBorderGrad(sb, theme, " ]" + new string(BOX_H, 4) + BOX_BR, col);
            }
            else
            {
                AppendBorderGrad(sb, theme, BOX_BR.ToString(), OUTER_WIDTH - 1);
            }
        }

        public static void AppendHudBottom(StringBuilder sb, UiTheme theme, string leftNavKey, string leftNavLabel, string rightTagText, bool highlightLeftKey)
        {
            sb.Append(Bg(theme.Canvas));
            sb.Append(LeftMargin());
            AppendHudBottomCore(sb, theme, leftNavKey, leftNavLabel, rightTagText, highlightLeftKey);
            AppendRightShadow(sb, theme);
            sb.Append(CanvasEol());
            AppendBottomShadow(sb, theme);
        }

        public static void AppendHudBottom(StringBuilder sb, UiTheme theme, string leftNavKey, string leftNavLabel, string rightTagText)
        {
            AppendHudBottom(sb, theme, leftNavKey, leftNavLabel, rightTagText, false);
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
            double shinePos = ((phase * 14.0) % 110.0) - 20.0;
            double shade = y * 0.07;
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
                    double wave = 0.5 + 0.5 * Math.Sin(x * 0.11 + y * 0.45 - phase);
                    Rgb c = LerpRgb(theme.AccentA, theme.AccentB, wave);
                    c = LerpRgb(c, theme.Panel, shade);
                    double dist = Math.Abs((x - y * 2.5) - shinePos);
                    if (dist < 5.5)
                    {
                        double k = 1.0 - (dist / 5.5);
                        c = LerpRgb(c, theme.Highlight, k * k * 0.72);
                    }
                    if (!hasLast || c.R != lastCol.R || c.G != lastCol.G || c.B != lastCol.B)
                    {
                        sb.Append(Fg(c));
                        lastCol = c;
                        hasLast = true;
                    }
                }
                sb.Append(ch);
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

        private static void FormatLiveMeta(int ramPct, string timeStr, out int leadDashes, out string ramStr, out string safeTime)
        {
            ramStr = (ramPct >= 0) ? (ramPct.ToString() + "%") : "--%";
            safeTime = (!string.IsNullOrEmpty(timeStr) && timeStr.Length == 5) ? timeStr : "--:--";
            // "● LIVE  RAM " (12) + ramStr (2..4) + "  " (2) + safeTime (5) = 21..23
            int bodyLen = 12 + ramStr.Length + 2 + safeTime.Length;
            leadDashes = SYS_LIVE_SLOT_WIDTH - 1 - bodyLen;
            if (leadDashes < 0) leadDashes = 0;
        }

        public static void AppendSysLiveZone(StringBuilder sb, UiTheme theme, int ramPct, string timeStr, double phase)
        {
            int leadDashes;
            string ramStr;
            string safeTime;
            FormatLiveMeta(ramPct, timeStr, out leadDashes, out ramStr, out safeTime);

            double pulse = 0.5 + 0.5 * Math.Sin(phase * 1.4);
            Rgb dotColor = LerpRgb(theme.BorderMuted, theme.AccentA, pulse);

            sb.Append(NORM_SEQ);
            sb.Append(Bg(theme.Panel));
            if (leadDashes > 0)
            {
                sb.Append(Fg(theme.BorderMuted));
                sb.Append(TH_H, leadDashes);
            }
            sb.Append(' ');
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
            sb.Append(Fg(TEXT_PRIMARY));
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

        public static void AppendSysDotPatch(StringBuilder sb, UiTheme theme, HudLayout layout, int ramPct, string timeStr, double phase)
        {
            int leadDashes;
            string ramStr;
            string safeTime;
            FormatLiveMeta(ramPct, timeStr, out leadDashes, out ramStr, out safeTime);

            int dotCol = layout.SysLiveCol + leadDashes + 1;
            double pulse = 0.5 + 0.5 * Math.Sin(phase * 1.4);
            Rgb dotColor = LerpRgb(theme.BorderMuted, theme.AccentA, pulse);

            MoveCursor(sb, layout.SysRow, dotCol);
            sb.Append(NORM_SEQ);
            sb.Append(Bg(theme.Panel));
            sb.Append(Fg(dotColor));
            sb.Append(CH_DOT);
        }

        public static void AppendLogoBlock(StringBuilder sb, UiTheme theme, string hwLine, double phase, int ramPct, string timeStr)
        {
            // Ровно 1 пустая строка над логотипом
            AppendPanelEmpty(sb, theme);

            // 5 строк логотипа (62 символа + по 10 пробелов слева и справа = 82)
            string sidePad = new string(' ', 10);
            for (int y = 0; y < LOGO_LINES.Length; y++)
            {
                StringBuilder rowSb = new StringBuilder(1024);
                rowSb.Append(Bg(theme.Panel));
                rowSb.Append(sidePad);
                AppendLogoRowInner(rowSb, theme, y, phase);
                rowSb.Append(NORM_SEQ);
                rowSb.Append(Bg(theme.Panel));
                rowSb.Append(sidePad);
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
            AppendLogoBlock(sb, theme, hwLine, 0.0, NativeApi.GetRamUsagePercent(), DateTime.Now.ToString("HH:mm"));
        }

        public static void AppendSysDivider(StringBuilder sb, UiTheme theme, string hwLine, int ramPct, string timeStr, double phase)
        {
            // ╟──[ SYS ]── (13) + hw (<=42) + " " (1) + fill (>=1) + LIVE_SLOT (24) + " ─╢" (3) = 84
            const int leftBudget = OUTER_WIDTH - SYS_LIVE_SLOT_WIDTH - 3; // 57
            const int maxHw = leftBudget - 15; // 42
            string hw = TruncatePlain(string.IsNullOrEmpty(hwLine) ? "Система Windows" : hwLine, maxHw);
            int fill = leftBudget - (13 + hw.Length + 1);
            if (fill < 1) fill = 1;

            Rgb bracketCol = CardBracketColor(theme);

            sb.Append(Bg(theme.Canvas));
            sb.Append(LeftMargin());
            sb.Append(Bg(theme.Panel));
            sb.Append(Fg(theme.AccentA));
            sb.Append(BOX_SL);
            sb.Append(Fg(theme.BorderMuted));
            sb.Append(TH_H);
            sb.Append(TH_H);
            sb.Append(Fg(bracketCol));
            sb.Append('[');
            sb.Append(Bold());
            sb.Append(Fg(TEXT_PRIMARY));
            sb.Append(" SYS ");
            sb.Append(Normal());
            sb.Append(Fg(bracketCol));
            sb.Append(']');
            sb.Append(Fg(theme.BorderMuted));
            sb.Append(TH_H);
            sb.Append(TH_H);
            sb.Append(' ');
            sb.Append(Fg(TEXT_SECONDARY));
            sb.Append(hw);
            sb.Append(' ');
            sb.Append(Fg(theme.BorderMuted));
            sb.Append(TH_H, fill);

            AppendSysLiveZone(sb, theme, ramPct, timeStr, phase);

            sb.Append(NORM_SEQ);
            sb.Append(Bg(theme.Panel));
            sb.Append(' ');
            sb.Append(Fg(theme.BorderMuted));
            sb.Append(TH_H);
            sb.Append(Fg(theme.AccentB));
            sb.Append(BOX_SR);
            AppendRightShadow(sb, theme);
            sb.Append(CanvasEol());
        }

        public static void AppendSysDivider(StringBuilder sb, UiTheme theme, string hwLine)
        {
            AppendSysDivider(sb, theme, hwLine, NativeApi.GetRamUsagePercent(), DateTime.Now.ToString("HH:mm"), 0.0);
        }

        public static string BuildWideCardTopInner(UiTheme theme, string titlePrefix, string titleText, string rightTag, bool active)
        {
            Rgb borderCol = active ? theme.AccentA : theme.BorderMuted;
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
            Rgb borderCol = active ? theme.AccentA : theme.BorderMuted;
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
                lead = " " + Fg(theme.Highlight) + CH_TRI + " ";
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
            Rgb bracketCol = LerpRgb(theme.BorderMuted, accentRgb, 0.5);
            string topLeft = Fg(theme.BorderMuted) + TH_TL + TH_H + TH_H +
                Fg(bracketCol) + "[" +
                Fg(accentRgb) + Bold() + " " + CH_SQ + " " + title + " " + Normal() +
                Fg(bracketCol) + "]";
            int fill = OUTER_WIDTH - VisibleLength(topLeft) - 1;
            if (fill < 1) fill = 1;

            sb.Append(Bg(theme.Canvas) + LeftMargin() + Bg(theme.Card));
            sb.Append(topLeft);
            sb.Append(Fg(theme.BorderMuted));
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
