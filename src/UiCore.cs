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

    static partial class UiCore
    {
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
    }
}
