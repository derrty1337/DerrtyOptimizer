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
        public Rgb Canvas;
        public Rgb Panel;
        public Rgb Card;
        public Rgb CardActive;
        public Rgb CardShadow;
        public Rgb BorderMuted;
        public Rgb Shadow;
        public Rgb AccentLight;
        public Rgb AccentDeep;
        public Rgb ExtrudeDark;
        public Rgb Highlight;
        public Rgb TextPrimary;
        public Rgb TextSecondary;
        public Rgb TextDim;
        public ConsoleColor FallbackAccent;

        public Rgb Accent { get { return AccentLight; } }

        public UiTheme(
            string name,
            string hudTitle,
            Rgb canvas,
            Rgb panel,
            Rgb card,
            Rgb cardActive,
            Rgb cardShadow,
            Rgb borderMuted,
            Rgb shadow,
            Rgb accentLight,
            Rgb accentDeep,
            Rgb extrudeDark,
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
            CardShadow = cardShadow;
            BorderMuted = borderMuted;
            Shadow = shadow;
            AccentLight = accentLight;
            AccentDeep = accentDeep;
            ExtrudeDark = extrudeDark;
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

    enum ConfirmKeyAction
    {
        Ignore,
        Toggle,
        AcceptSelected,
        Confirm,
        Cancel,
        CancelWithRuNHint
    }

    static partial class UiCore
    {
        private static readonly Regex AnsiRegex = new Regex("\u001b\\[\\??[0-9;]*[A-Za-z]", RegexOptions.Compiled);

        public const string RESET_ALL   = "\u001b[0m";
        public const string BOLD_SEQ    = "\u001b[1m";
        public const string NORM_SEQ    = "\u001b[22m";
        public const string CLEAR_EOL   = "\u001b[K";
        public const string CURSOR_HIDE = "\u001b[?25l";
        public const string CURSOR_SHOW = "\u001b[?25h";
        public const string WRAP_OFF    = "\u001b[?7l";
        public const string WRAP_ON     = "\u001b[?7h";

        // Геометрия сетки: 84 символа окно (+ 2 пробела гладкой тени справа при достаточной ширине)
        public const int OUTER_WIDTH         = 84;
        public const int PANEL_INNER         = 82;
        public const int CARD_WIDE           = 78;
        public const int CARD_HALF           = 37;
        public const int SYS_LIVE_SLOT_WIDTH = 35;
        public const int LOGO_3D_ROWS        = 6;
        public const int LOGO_3D_COLS        = 63;
        public const int LOGO_PAD_LEFT       = 9;
        public const int LOGO_PAD_RIGHT      = 10;

        // Двойная внешняя рамка с разделителем (одинаковый вид в Windows Terminal и conhost)
        public const char BOX_TL = '\u2554'; // U+2554
        public const char BOX_H  = '\u2550'; // U+2550
        public const char BOX_TR = '\u2557'; // U+2557
        public const char BOX_V  = '\u2551'; // U+2551
        public const char BOX_BL = '\u255A'; // U+255A
        public const char BOX_BR = '\u255D'; // U+255D
        public const char BOX_SL = '\u255F'; // U+255F
        public const char BOX_SR = '\u2562'; // U+2562

        // Тонкие внутренние рамки карточек
        public const char TH_TL = '\u250C'; // U+250C
        public const char TH_H  = '\u2500'; // U+2500
        public const char TH_TR = '\u2510'; // U+2510
        public const char TH_V  = '\u2502'; // U+2502
        public const char TH_BL = '\u2514'; // U+2514
        public const char TH_BR = '\u2518'; // U+2518

        // Безопасные моноширинные глифы (строго Unicode-escape)
        public const char CH_FULL    = '\u2588'; // U+2588 full block
        public const char CH_UP      = '\u2580'; // U+2580 upper half block
        public const char CH_SHADE_L = '\u2591'; // U+2591 light shade (only for 6-segment RAM bar)
        public const char CH_SQ      = '\u25A0'; // U+25A0 black square
        public const char CH_DOT     = '\u25CF'; // U+25CF black circle
        public const char CH_TRI     = '\u25B8'; // U+25B8 small right triangle
        public const char CH_UP_A    = '\u2191'; // U+2191 up arrow
        public const char CH_DN_A    = '\u2193'; // U+2193 down arrow
        public const char CH_LT_A    = '\u2190'; // U+2190 left arrow
        public const char CH_ARROW   = '\u2192'; // U+2192 right arrow
        public const char CH_DASH    = '\u2014'; // U+2014 em dash
        public const char CH_BUL     = '\u2022'; // U+2022 bullet
        public const char CH_DAQ     = '\u00BB'; // U+00BB right guillemet

        // Единый металлический корпус (для всех 4 экранов и подэкранов)
        public static readonly Rgb TITAN_CANVAS         = new Rgb(16, 20, 29);
        public static readonly Rgb TITAN_WINDOW_SHADOW  = new Rgb(5, 7, 11);
        public static readonly Rgb TITAN_PANEL          = new Rgb(21, 26, 37);
        public static readonly Rgb TITAN_CARD_SHADOW    = new Rgb(10, 13, 20);
        public static readonly Rgb TITAN_CARD           = new Rgb(28, 35, 49);
        public static readonly Rgb TITAN_TEXT_PRIMARY   = new Rgb(240, 245, 252);
        public static readonly Rgb TITAN_TEXT_SECONDARY = new Rgb(146, 159, 182);
        public static readonly Rgb TITAN_TEXT_DIM       = new Rgb(104, 118, 142);

        // 3D-фаски (матовый металл без неона)
        public static readonly Rgb FRAME_LIGHT          = new Rgb(148, 165, 192);
        public static readonly Rgb FRAME_CORNER         = new Rgb(98, 114, 140);
        public static readonly Rgb FRAME_DARK           = new Rgb(58, 70, 92);
        public static readonly Rgb CARD_BEVEL_LIGHT     = new Rgb(92, 108, 134);
        public static readonly Rgb CARD_BEVEL_DARK      = new Rgb(38, 47, 66);

        // Мягкий белый блик для шейдера 3D-логотипа и фокуса
        private static readonly Rgb SHINE_WHITE         = new Rgb(245, 250, 255);

        // Семантические цвета статусов
        public static readonly Rgb SEM_OK      = new Rgb(16, 185, 129);
        public static readonly Rgb SEM_WARN    = new Rgb(245, 158, 11);
        public static readonly Rgb SEM_ERR     = new Rgb(244, 63, 94);
        public static readonly Rgb SEM_INFO    = new Rgb(56, 189, 248);
        public static readonly Rgb RAM_CRIT_HI = new Rgb(255, 60, 90);

        // Фоны интерактивных кнопок подтверждения (PromptConfirm)
        public static readonly Rgb BTN_DANGER_BG  = new Rgb(74, 22, 34);
        public static readonly Rgb BTN_NEUTRAL_BG = new Rgb(42, 52, 70);

        // 4 однотоновые гармоничные темы на едином металлическом корпусе
        public static readonly UiTheme ThemeStartHub = new UiTheme(
            "START HUB",
            "OPTIMIZER // START HUB",
            TITAN_CANVAS,
            TITAN_PANEL,
            TITAN_CARD,
            new Rgb(24, 44, 64),
            TITAN_CARD_SHADOW,
            FRAME_DARK,
            TITAN_WINDOW_SHADOW,
            new Rgb(138, 222, 255),
            new Rgb(14, 155, 224),
            new Rgb(20, 60, 92),
            SHINE_WHITE,
            TITAN_TEXT_PRIMARY,
            TITAN_TEXT_SECONDARY,
            TITAN_TEXT_DIM,
            ConsoleColor.Cyan);

        public static readonly UiTheme ThemeDesktop = new UiTheme(
            "DESKTOP",
            "OPTIMIZER // DESKTOP",
            TITAN_CANVAS,
            TITAN_PANEL,
            TITAN_CARD,
            new Rgb(38, 30, 62),
            TITAN_CARD_SHADOW,
            FRAME_DARK,
            TITAN_WINDOW_SHADOW,
            new Rgb(204, 160, 255),
            new Rgb(130, 74, 232),
            new Rgb(72, 42, 130),
            SHINE_WHITE,
            TITAN_TEXT_PRIMARY,
            TITAN_TEXT_SECONDARY,
            TITAN_TEXT_DIM,
            ConsoleColor.Magenta);

        public static readonly UiTheme ThemeLaptop = new UiTheme(
            "LAPTOP",
            "OPTIMIZER // LAPTOP",
            TITAN_CANVAS,
            TITAN_PANEL,
            TITAN_CARD,
            new Rgb(48, 37, 26),
            TITAN_CARD_SHADOW,
            FRAME_DARK,
            TITAN_WINDOW_SHADOW,
            new Rgb(255, 214, 102),
            new Rgb(232, 128, 24),
            new Rgb(84, 46, 16),
            SHINE_WHITE,
            TITAN_TEXT_PRIMARY,
            TITAN_TEXT_SECONDARY,
            TITAN_TEXT_DIM,
            ConsoleColor.Yellow);

        public static readonly UiTheme ThemeBenchmark = new UiTheme(
            "BENCHMARK HUB",
            "OPTIMIZER // BENCHMARK HUB",
            TITAN_CANVAS,
            TITAN_PANEL,
            TITAN_CARD,
            new Rgb(22, 46, 40),
            TITAN_CARD_SHADOW,
            FRAME_DARK,
            TITAN_WINDOW_SHADOW,
            new Rgb(118, 236, 190),
            new Rgb(16, 178, 124),
            new Rgb(16, 68, 52),
            SHINE_WHITE,
            TITAN_TEXT_PRIMARY,
            TITAN_TEXT_SECONDARY,
            TITAN_TEXT_DIM,
            ConsoleColor.Green);

        // Активная палитра поверхностей и текста (автоматически наследуется всеми подэкранами)
        public static Rgb BG_CANVAS      { get { return CurrentTheme.Canvas; } }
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

        // Статический кэш 2-слойной 3D-сетки логотипа (6x63, без аллокаций на тике)
        private static readonly int[,] Logo3DLayer = new int[LOGO_3D_ROWS, LOGO_3D_COLS];
        private static readonly char[,] Logo3DChar = new char[LOGO_3D_ROWS, LOGO_3D_COLS];

        static UiCore()
        {
            int rows = LOGO_LINES.Length;
            int cols = LOGO_LINES[0].Length;

            for (int y = 0; y < LOGO_3D_ROWS; y++)
            {
                for (int x = 0; x < LOGO_3D_COLS; x++)
                {
                    Logo3DLayer[y, x] = 0;
                    Logo3DChar[y, x] = ' ';
                }
            }

            // Проход 1: экструзия (layer = 1, сдвиг +1 вправо, +1 вниз)
            for (int y = 0; y < rows; y++)
            {
                string line = LOGO_LINES[y];
                int lineLen = (line.Length < cols) ? line.Length : cols;
                for (int x = 0; x < lineLen; x++)
                {
                    char ch = line[x];
                    if (ch == ' ') continue;

                    int ny = y + 1;
                    int nx = x + 1;
                    if (y == rows - 1)
                    {
                        if (ch == CH_UP) continue;
                        Logo3DLayer[ny, nx] = 1;
                        Logo3DChar[ny, nx] = CH_UP;
                    }
                    else
                    {
                        Logo3DLayer[ny, nx] = 1;
                        Logo3DChar[ny, nx] = ch;
                    }
                }
            }

            // Проход 2: лицевая грань (layer = 2, без сдвига)
            for (int y = 0; y < rows; y++)
            {
                string line = LOGO_LINES[y];
                int lineLen = (line.Length < cols) ? line.Length : cols;
                for (int x = 0; x < lineLen; x++)
                {
                    char ch = line[x];
                    if (ch == ' ') continue;
                    Logo3DLayer[y, x] = 2;
                    Logo3DChar[y, x] = ch;
                }
            }
        }

        public static bool TrueColorEnabled = false;
        public static volatile bool ConsoleExiting = false;
        public static UiTheme CurrentTheme = ThemeStartHub;

        public static int CurrentPadLeft = 0;
        public static bool CurrentDrawShadow = false;
        public static int CurrentWinW = 94;

        private static IntPtr SavedStdInHandle = IntPtr.Zero;
        private static uint SavedStdInMode = 0u;
        private static bool HasSavedStdInMode = false;
        private static IntPtr SavedStdOutHandle = IntPtr.Zero;
        private static uint SavedStdOutMode = 0u;
        private static bool HasSavedStdOutMode = false;
        private static Encoding SavedOutputEncoding = null;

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

        public static void DisableQuickEdit()
        {
            try
            {
                if (Console.IsInputRedirected) return;
                IntPtr hIn = GetStdHandle(STD_INPUT_HANDLE);
                if (hIn == IntPtr.Zero || hIn == new IntPtr(-1)) return;

                uint mode;
                if (!GetConsoleMode(hIn, out mode)) return;

                if (!HasSavedStdInMode)
                {
                    SavedStdInHandle = hIn;
                    SavedStdInMode = mode;
                    HasSavedStdInMode = true;
                }

                if ((mode & ENABLE_QUICK_EDIT_MODE) != 0u)
                {
                    uint newMode = (mode & ~ENABLE_QUICK_EDIT_MODE) | ENABLE_EXTENDED_FLAGS;
                    SetConsoleMode(hIn, newMode);
                }
            }
            catch { }
        }

        public static void RestoreConsoleModes()
        {
            try
            {
                if (HasSavedStdInMode && SavedStdInHandle != IntPtr.Zero && SavedStdInHandle != new IntPtr(-1))
                {
                    uint restoreInMode = SavedStdInMode;
                    if ((restoreInMode & ENABLE_QUICK_EDIT_MODE) != 0u)
                    {
                        restoreInMode |= ENABLE_EXTENDED_FLAGS;
                    }
                    SetConsoleMode(SavedStdInHandle, restoreInMode);
                }
            }
            catch { }

            try
            {
                if (HasSavedStdOutMode && SavedStdOutHandle != IntPtr.Zero && SavedStdOutHandle != new IntPtr(-1))
                {
                    SetConsoleMode(SavedStdOutHandle, SavedStdOutMode);
                }
            }
            catch { }

            try
            {
                if (SavedOutputEncoding != null)
                {
                    Console.OutputEncoding = SavedOutputEncoding;
                }
            }
            catch { }
        }

        public static bool EnableTrueColor()
        {
            try
            {
                if (SavedOutputEncoding == null)
                {
                    SavedOutputEncoding = Console.OutputEncoding;
                }
                Console.OutputEncoding = Encoding.UTF8;
            }
            catch { }
            // ВАЖНО: Console.InputEncoding НЕ трогать (оставить системный OEM для кириллицы в .NET 4.8)

            DisableQuickEdit();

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

                if (!HasSavedStdOutMode)
                {
                    SavedStdOutHandle = handle;
                    SavedStdOutMode = mode;
                    HasSavedStdOutMode = true;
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
            ConsoleExiting = true;
            bool wasTrueColor = TrueColorEnabled;
            TrueColorEnabled = false;
            try
            {
                if (wasTrueColor) Console.Write(WRAP_ON + CURSOR_SHOW + RESET_ALL + "\r\n");
                Console.ResetColor();
            }
            catch { }
            RestoreConsoleModes();
        }

        public static void ShutdownConsole()
        {
            ConsoleExiting = true;
            bool wasTrueColor = TrueColorEnabled;
            TrueColorEnabled = false;
            try
            {
                if (wasTrueColor)
                {
                    Console.Write(WRAP_ON + CURSOR_SHOW + RESET_ALL + "\u001b[2J\u001b[3J\u001b[H");
                }
                Console.ResetColor();
                if (!wasTrueColor && !Console.IsOutputRedirected)
                {
                    Console.Clear();
                }
            }
            catch { }
            RestoreConsoleModes();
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

        public static void MoveCursor(StringBuilder sb, int row1, int col1)
        {
            sb.Append("\u001b[");
            sb.Append(row1);
            sb.Append(';');
            sb.Append(col1);
            sb.Append('H');
        }

        public static void AppendFg(StringBuilder sb, Rgb c)
        {
            if (!TrueColorEnabled) return;
            sb.Append("\u001b[38;2;");
            sb.Append(c.R);
            sb.Append(';');
            sb.Append(c.G);
            sb.Append(';');
            sb.Append(c.B);
            sb.Append('m');
        }

        public static void AppendBg(StringBuilder sb, Rgb c)
        {
            if (!TrueColorEnabled) return;
            sb.Append("\u001b[48;2;");
            sb.Append(c.R);
            sb.Append(';');
            sb.Append(c.G);
            sb.Append(';');
            sb.Append(c.B);
            sb.Append('m');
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

        private static bool IsExactFullWidthBox()
        {
            return CurrentWinW > 0 && !CurrentDrawShadow && (CurrentPadLeft + OUTER_WIDTH) >= CurrentWinW;
        }

        private static string CanvasBoxEol()
        {
            if (TrueColorEnabled)
            {
                if (IsExactFullWidthBox())
                {
                    return NORM_SEQ + Bg(BG_CANVAS) + Fg(TEXT_PRIMARY) + WRAP_ON + "\r\n";
                }
                return CanvasEol();
            }

            bool outRedir = false;
            try { outRedir = Console.IsOutputRedirected; } catch { }
            if (!outRedir && CurrentPadLeft == 0 && CurrentWinW == OUTER_WIDTH)
            {
                return "";
            }
            return Environment.NewLine;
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

        public static string TruncateAnsi(string text, int maxVisibleWidth)
        {
            if (string.IsNullOrEmpty(text) || maxVisibleWidth <= 0) return "";
            int totalVis = VisibleLength(text);
            if (totalVis <= maxVisibleWidth) return text;

            bool useEllipsis = (maxVisibleWidth >= 3);
            int targetVis = useEllipsis ? (maxVisibleWidth - 3) : maxVisibleWidth;
            StringBuilder sb = new StringBuilder(text.Length);
            int vis = 0;
            int i = 0;
            int n = text.Length;
            bool hasAnsi = false;
            bool truncated = false;

            while (i < n)
            {
                if (vis >= targetVis && targetVis > 0)
                {
                    truncated = true;
                    break;
                }

                if (text[i] == '\u001b' && i + 1 < n && text[i + 1] == '[')
                {
                    int j = i + 2;
                    if (j < n && text[j] == '?')
                    {
                        j++;
                    }
                    while (j < n && ((text[j] >= '0' && text[j] <= '9') || text[j] == ';'))
                    {
                        j++;
                    }
                    if (j < n && ((text[j] >= 'A' && text[j] <= 'Z') || (text[j] >= 'a' && text[j] <= 'z')))
                    {
                        j++;
                        sb.Append(text, i, j - i);
                        hasAnsi = true;
                        i = j;
                        continue;
                    }
                }

                if (vis < targetVis)
                {
                    sb.Append(text[i]);
                    vis++;
                    i++;
                }
                else
                {
                    truncated = true;
                    break;
                }
            }

            if (useEllipsis)
            {
                sb.Append("...");
            }
            if (truncated && hasAnsi)
            {
                sb.Append(NORM_SEQ);
            }
            return sb.ToString();
        }

        public static string PadRightAnsi(string text, int totalWidth)
        {
            if (text == null) text = "";
            if (totalWidth <= 0) return "";
            int len = VisibleLength(text);
            if (len > totalWidth) return TruncateAnsi(text, totalWidth);
            if (len == totalWidth) return text;
            return text + new string(' ', totalWidth - len);
        }

        public static string PadCenterAnsi(string text, int totalWidth)
        {
            if (text == null) text = "";
            if (totalWidth <= 0) return "";
            int len = VisibleLength(text);
            if (len > totalWidth) return TruncateAnsi(text, totalWidth);
            if (len == totalWidth) return text;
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
            CurrentWinW = winW;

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
                && (winW >= boxWidth);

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
            layout.LogoCol = padLeft + 1 + LOGO_PAD_LEFT + 1; // padLeft + 11
            layout.SysRow = layout.TopRow + 8;
            layout.SysLiveCol = padLeft + (OUTER_WIDTH - SYS_LIVE_SLOT_WIDTH - 3) + 1; // padLeft + 47
            layout.BottomRow = layout.TopRow + frameBodyRows - 1;
            layout.PromptRow = layout.TopRow + frameBodyRows + (drawShadow ? 1 : 0) + 1;
            layout.BoxLeftCol = padLeft + 1;
            layout.CardInnerCol = padLeft + 5;
            return layout;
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
            else if (!Console.IsOutputRedirected)
            {
                try { Console.Clear(); } catch { }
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
            if (cc == currentFallbackAccent) return CurrentTheme.AccentLight;
            switch (cc)
            {
                case ConsoleColor.Green:    return SEM_OK;
                case ConsoleColor.Yellow:   return SEM_WARN;
                case ConsoleColor.Red:      return SEM_ERR;
                case ConsoleColor.Cyan:     return SEM_INFO;
                case ConsoleColor.Magenta:  return ThemeDesktop.AccentLight;
                case ConsoleColor.White:    return TEXT_PRIMARY;
                case ConsoleColor.Gray:     return TEXT_PRIMARY;
                case ConsoleColor.DarkGray: return TEXT_SECONDARY;
                default:                    return CurrentTheme.AccentLight;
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
                string visSource = outText.StartsWith("\r") ? outText.Substring(1) : outText;
                bool exactEdge = (CurrentWinW > 0 && VisibleLength(visSource) == CurrentWinW);
                string eol = exactEdge
                    ? (NORM_SEQ + Bg(BG_CANVAS) + Fg(TEXT_PRIMARY) + WRAP_ON + "\r\n")
                    : CanvasEol();
                Console.Write(
                    (exactEdge ? WRAP_OFF : "") +
                    (bold ? BOLD_SEQ : NORM_SEQ) +
                    Bg(BG_CANVAS) +
                    Fg(fg) +
                    outText +
                    eol);
            }
            else
            {
                Console.ForegroundColor = NearestFallbackColor(fg);
                Console.WriteLine(StripAnsi(outText));
                Console.ResetColor();
            }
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
                    BOLD_SEQ + Fg(CurrentTheme.AccentLight) + CH_DAQ + " " +
                    NORM_SEQ + Fg(TEXT_PRIMARY) + promptText +
                    Fg(CurrentTheme.AccentLight) + " > " +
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
                    BOLD_SEQ + Fg(CurrentTheme.AccentLight) + CH_DAQ + " " +
                    NORM_SEQ + Fg(TEXT_PRIMARY) + promptText +
                    Fg(CurrentTheme.AccentLight) + " > " +
                    Fg(TEXT_PRIMARY));
            }
            else
            {
                Console.ForegroundColor = CurrentTheme.FallbackAccent;
                Console.Write(pad + CH_DAQ + " " + promptText + " > ");
                Console.ResetColor();
            }
        }

        // ==================== ФИЛЬТР СИСТЕМНЫХ КЛАВИШ, PROMPTCONFIRM И МАППЕР КОМАНД ====================
        public static bool IsIgnoredSystemKey(ConsoleKey key)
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

        public static bool IsIgnoredSystemKey(ConsoleKeyInfo key)
        {
            return IsIgnoredSystemKey(key.Key);
        }

        public static ConfirmKeyAction ClassifyConfirmKey(ConsoleKeyInfo key)
        {
            if (IsIgnoredSystemKey(key))
            {
                return ConfirmKeyAction.Ignore;
            }

            bool hasCtrlOrAlt = (key.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) != 0;
            if (hasCtrlOrAlt)
            {
                return ConfirmKeyAction.Ignore;
            }

            if (key.Key == ConsoleKey.Escape)
            {
                return ConfirmKeyAction.Cancel;
            }
            if (key.Key == ConsoleKey.LeftArrow || key.Key == ConsoleKey.RightArrow || key.Key == ConsoleKey.Tab)
            {
                return ConfirmKeyAction.Toggle;
            }
            if (key.Key == ConsoleKey.Enter)
            {
                return ConfirmKeyAction.AcceptSelected;
            }

            if (key.KeyChar == '\0')
            {
                return ConfirmKeyAction.Ignore;
            }

            // Буквенные клавиши разбираем строго по KeyChar (никогда по виртуальному коду латинской Y:
            // в русской раскладке эта физическая клавиша даёт символ 'н' = Нет).
            char ch = char.ToLowerInvariant(key.KeyChar);
            switch (ch)
            {
                case '1':
                case 'y':
                case '\u0434': // 'д'
                case 'l':      // физическая клавиша русской 'Д' (без коллизий)
                    return ConfirmKeyAction.Confirm;

                case '\u043D': // 'н' (безопасная отмена + подсказка)
                    return ConfirmKeyAction.CancelWithRuNHint;

                case '0':
                case 'n':
                case '\u0442': // 'т' (физическая клавиша 'N')
                    return ConfirmKeyAction.Cancel;

                default:
                    return ConfirmKeyAction.Ignore;
            }
        }

        private static string SelectConfirmHint(int availWidth, bool useUnicode)
        {
            string fullHint = useUnicode
                ? "\u2190/\u2192 Enter \u2022 1/Y/\u0414 \u0414\u0430 \u2022 0/Esc/N/\u041D \u041D\u0435\u0442"
                : "<-/-> Enter | 1/Y/\u0414 \u0414\u0430 | 0/Esc/N/\u041D \u041D\u0435\u0442";
            if (availWidth >= 3 + fullHint.Length)
            {
                return fullHint;
            }

            string shortHint = useUnicode
                ? "1/Y/\u0414 \u0414\u0430 \u2022 0/Esc/N/\u041D \u041D\u0435\u0442"
                : "1/Y/\u0414 \u0414\u0430 | 0/Esc/N/\u041D \u041D\u0435\u0442";
            if (availWidth >= 3 + shortHint.Length)
            {
                return shortHint;
            }

            return "";
        }

        public static string BuildConfirmRow(bool yesSelected, bool isDanger, int maxWidth)
        {
            int limit = (maxWidth > 0 && maxWidth < OUTER_WIDTH) ? maxWidth : OUTER_WIDTH;
            UiTheme theme = CurrentTheme;
            StringBuilder sb = new StringBuilder(256);

            if (TrueColorEnabled)
            {
                sb.Append(Normal());
                AppendBg(sb, theme.Canvas);
                sb.Append("  ");

                if (yesSelected)
                {
                    if (isDanger)
                    {
                        AppendFg(sb, SEM_ERR);
                        sb.Append(CH_TRI);
                        sb.Append(' ');
                        AppendBg(sb, BTN_DANGER_BG);
                        AppendFg(sb, SEM_ERR);
                        sb.Append('[');
                        sb.Append(Bold());
                        AppendFg(sb, TEXT_PRIMARY);
                        sb.Append(" \u0414\u0430 ");
                        sb.Append(Normal());
                        AppendBg(sb, BTN_DANGER_BG);
                        AppendFg(sb, SEM_ERR);
                        sb.Append(']');
                        AppendBg(sb, theme.Canvas);
                    }
                    else
                    {
                        AppendFg(sb, theme.AccentLight);
                        sb.Append(CH_TRI);
                        sb.Append(' ');
                        AppendBg(sb, theme.CardActive);
                        AppendFg(sb, theme.AccentLight);
                        sb.Append('[');
                        sb.Append(Bold());
                        AppendFg(sb, theme.Highlight);
                        sb.Append(" \u0414\u0430 ");
                        sb.Append(Normal());
                        AppendBg(sb, theme.CardActive);
                        AppendFg(sb, theme.AccentLight);
                        sb.Append(']');
                        AppendBg(sb, theme.Canvas);
                    }
                }
                else
                {
                    sb.Append("  ");
                    AppendBg(sb, theme.Card);
                    AppendFg(sb, TEXT_DIM);
                    sb.Append("[ \u0414\u0430 ]");
                    AppendBg(sb, theme.Canvas);
                }

                sb.Append("  ");

                if (!yesSelected)
                {
                    AppendFg(sb, FRAME_LIGHT);
                    sb.Append(CH_TRI);
                    sb.Append(' ');
                    AppendBg(sb, BTN_NEUTRAL_BG);
                    AppendFg(sb, FRAME_LIGHT);
                    sb.Append('[');
                    sb.Append(Bold());
                    AppendFg(sb, TEXT_PRIMARY);
                    sb.Append(" \u041D\u0435\u0442 ");
                    sb.Append(Normal());
                    AppendBg(sb, BTN_NEUTRAL_BG);
                    AppendFg(sb, FRAME_LIGHT);
                    sb.Append(']');
                    AppendBg(sb, theme.Canvas);
                }
                else
                {
                    sb.Append("  ");
                    AppendBg(sb, theme.Card);
                    AppendFg(sb, TEXT_DIM);
                    sb.Append("[ \u041D\u0435\u0442 ]");
                    AppendBg(sb, theme.Canvas);
                }

                string hint = SelectConfirmHint(limit - 21, true);
                if (hint.Length > 0)
                {
                    sb.Append("   ");
                    AppendFg(sb, TEXT_DIM);
                    sb.Append(hint);
                }

                sb.Append(Normal());
                AppendBg(sb, theme.Canvas);
                AppendFg(sb, TEXT_PRIMARY);
            }
            else
            {
                sb.Append("  ");
                sb.Append(yesSelected ? "> [ \u0414\u0430 ]" : "  [ \u0414\u0430 ]");
                sb.Append("  ");
                sb.Append(!yesSelected ? "> [ \u041D\u0435\u0442 ]" : "  [ \u041D\u0435\u0442 ]");
                string hint = SelectConfirmHint(limit - 21, false);
                if (hint.Length > 0)
                {
                    sb.Append("   ");
                    sb.Append(hint);
                }
            }

            return sb.ToString();
        }

        private static void RenderConfirmRow(bool yesSelected, bool isDanger)
        {
            int winW, winH;
            GetWindowSizeSafe(out winW, out winH);
            string pad = LeftMargin();
            int avail = winW - 1 - pad.Length;
            if (avail < 21) avail = 21;
            int maxW = (avail < OUTER_WIDTH) ? avail : OUTER_WIDTH;

            if (TrueColorEnabled)
            {
                string row = BuildConfirmRow(yesSelected, isDanger, maxW);
                Console.Write("\r" + Bg(BG_CANVAS) + pad + row + CLEAR_EOL);
            }
            else
            {
                Console.Write("\r" + pad + "  ");
                if (yesSelected)
                {
                    Console.ForegroundColor = isDanger ? ConsoleColor.Red : CurrentTheme.FallbackAccent;
                    Console.Write("> [ \u0414\u0430 ]");
                }
                else
                {
                    Console.ForegroundColor = ConsoleColor.DarkGray;
                    Console.Write("  [ \u0414\u0430 ]");
                }
                Console.ResetColor();
                Console.Write("  ");

                if (!yesSelected)
                {
                    Console.ForegroundColor = ConsoleColor.White;
                    Console.Write("> [ \u041D\u0435\u0442 ]");
                }
                else
                {
                    Console.ForegroundColor = ConsoleColor.DarkGray;
                    Console.Write("  [ \u041D\u0435\u0442 ]");
                }
                Console.ResetColor();

                string hint = SelectConfirmHint(maxW - 21, false);
                int written = 21;
                if (hint.Length > 0)
                {
                    Console.ForegroundColor = ConsoleColor.DarkGray;
                    Console.Write("   " + hint);
                    Console.ResetColor();
                    written += 3 + hint.Length;
                }

                int padClear = maxW - written;
                if (padClear > 0)
                {
                    Console.Write(new string(' ', padClear));
                }
            }
        }

        private static void WriteConfirmRuNHint()
        {
            string msg = TrueColorEnabled
                ? "  Отменено (\u00ABН\u00BB = Нет). Для подтверждения: 1, Д, Y или стрелки \u2190/\u2192 + Enter."
                : "  Отменено (\"Н\" = Нет). Для подтверждения: 1, Д, Y или стрелки <-/-> + Enter.";
            WriteLine(msg, TEXT_SECONDARY, false);
        }

        public static bool PromptConfirm(string question, bool defaultYes, bool isDanger)
        {
            if (!string.IsNullOrEmpty(question))
            {
                string safeQ = TruncatePlain(question, OUTER_WIDTH - 4);
                string pad = LeftMargin();
                if (TrueColorEnabled)
                {
                    Rgb chevronCol = isDanger ? SEM_WARN : CurrentTheme.AccentLight;
                    Console.Write(
                        Bg(BG_CANVAS) +
                        pad +
                        "  " +
                        BOLD_SEQ + Fg(chevronCol) + CH_DAQ + " " +
                        NORM_SEQ + Fg(TEXT_PRIMARY) + safeQ +
                        CanvasEol());
                }
                else
                {
                    Console.ForegroundColor = isDanger ? ConsoleColor.Yellow : CurrentTheme.FallbackAccent;
                    Console.Write(pad + "  " + CH_DAQ + " ");
                    Console.ResetColor();
                    Console.WriteLine(safeQ);
                }
            }

            if (Console.IsInputRedirected)
            {
                RenderConfirmRow(defaultYes, isDanger);
                WriteEmptyLine();
                string raw = Console.ReadLine();
                if (raw == null) return false;
                string s = raw.Trim().ToLowerInvariant();
                if (s.Length == 0) return defaultYes;
                if (s == "1" || s == "y" || s == "yes" || s == "\u0434" || s == "\u0434\u0430" || s == "l")
                {
                    return true;
                }
                if (s == "\u043D")
                {
                    WriteConfirmRuNHint();
                }
                return false;
            }

            bool yesSelected = defaultYes;
            bool cursorHidden = false;
            bool result = false;
            bool showRuNHint = false;

            try
            {
                if (TrueColorEnabled)
                {
                    HideCursor();
                    cursorHidden = true;
                }

                RenderConfirmRow(yesSelected, isDanger);

                while (true)
                {
                    ConsoleKeyInfo ki = Console.ReadKey(true);
                    ConfirmKeyAction action = ClassifyConfirmKey(ki);

                    if (action == ConfirmKeyAction.Ignore)
                    {
                        continue;
                    }
                    if (action == ConfirmKeyAction.Toggle)
                    {
                        yesSelected = !yesSelected;
                        RenderConfirmRow(yesSelected, isDanger);
                        continue;
                    }
                    if (action == ConfirmKeyAction.AcceptSelected)
                    {
                        result = yesSelected;
                        break;
                    }
                    if (action == ConfirmKeyAction.Confirm)
                    {
                        yesSelected = true;
                        RenderConfirmRow(true, isDanger);
                        result = true;
                        break;
                    }
                    if (action == ConfirmKeyAction.Cancel)
                    {
                        yesSelected = false;
                        RenderConfirmRow(false, isDanger);
                        result = false;
                        break;
                    }
                    if (action == ConfirmKeyAction.CancelWithRuNHint)
                    {
                        yesSelected = false;
                        RenderConfirmRow(false, isDanger);
                        result = false;
                        showRuNHint = true;
                        break;
                    }
                }
            }
            finally
            {
                if (TrueColorEnabled)
                {
                    Console.Write(CanvasEol());
                    if (cursorHidden)
                    {
                        ShowCursor();
                    }
                }
                else
                {
                    Console.WriteLine();
                }
            }

            if (showRuNHint)
            {
                WriteConfirmRuNHint();
                try
                {
                    for (int slice = 0; slice < 14 && !Console.KeyAvailable; slice++)
                    {
                        System.Threading.Thread.Sleep(100);
                    }
                }
                catch { }
            }

            return result;
        }

        public static char MapCyrillicPhysicalToLatin(char ch)
        {
            char c = char.ToLowerInvariant(ch);
            switch (c)
            {
                case '\u0439': return 'q'; // й
                case '\u0446': return 'w'; // ц
                case '\u0443': return 'e'; // у
                case '\u043A': return 'r'; // к
                case '\u0435': return 't'; // е
                case '\u043D': return 'y'; // н
                case '\u0433': return 'u'; // г
                case '\u0448': return 'i'; // ш
                case '\u0449': return 'o'; // щ
                case '\u0437': return 'p'; // з
                case '\u0444': return 'a'; // ф
                case '\u044B': return 's'; // ы
                case '\u0432': return 'd'; // в
                case '\u0430': return 'f'; // а
                case '\u043F': return 'g'; // п
                case '\u0440': return 'h'; // р
                case '\u043E': return 'j'; // о
                case '\u043B': return 'k'; // л
                case '\u0434': return 'l'; // д
                case '\u044F': return 'z'; // я
                case '\u0447': return 'x'; // ч
                case '\u0441': return 'c'; // с
                case '\u043C': return 'v'; // м
                case '\u0438': return 'b'; // и
                case '\u0442': return 'n'; // т
                case '\u044C': return 'm'; // ь
                default:       return c;
            }
        }

        public static char NormalizeCommandChar(char raw, string allowedLatinCommands, string semanticRuToLatinPairs)
        {
            if (string.IsNullOrEmpty(allowedLatinCommands))
            {
                return '\0';
            }

            string allowed = allowedLatinCommands.ToLowerInvariant();
            char c = char.ToLowerInvariant(raw);

            // Приоритет 1: явная латинская команда
            if (allowed.IndexOf(c) >= 0)
            {
                return c;
            }

            // Приоритет 2: явная русская буква по смыслу (имеет приоритет над физической клавишей при коллизии)
            if (!string.IsNullOrEmpty(semanticRuToLatinPairs))
            {
                int pairCount = semanticRuToLatinPairs.Length - 1;
                for (int i = 0; i < pairCount; i += 2)
                {
                    if (c == char.ToLowerInvariant(semanticRuToLatinPairs[i]))
                    {
                        char target = char.ToLowerInvariant(semanticRuToLatinPairs[i + 1]);
                        if (allowed.IndexOf(target) >= 0)
                        {
                            return target;
                        }
                    }
                }
            }

            // Приоритет 3: физическая клавиша ЙЦУКЕН -> QWERTY (только если не перехвачена приоритетами 1-2)
            char phys = MapCyrillicPhysicalToLatin(c);
            if (phys != c && allowed.IndexOf(phys) >= 0)
            {
                return phys;
            }

            return '\0';
        }

        public static char NormalizeStartupCommand(char raw)
        {
            return NormalizeCommandChar(raw, "w", null);
        }

        public static char NormalizeWatchdogLiveCommand(char raw)
        {
            return NormalizeCommandChar(raw, "q", null);
        }

        public static char NormalizeWatchdogFsoCommand(char raw)
        {
            return NormalizeCommandChar(raw, "p", "\u043Fp");
        }

        public static char NormalizeMsiCommand(char raw)
        {
            return NormalizeCommandChar(raw, "pa", "\u043Fp\u0430a");
        }

        public static void AppendInteractivePrompt(StringBuilder sb, UiTheme theme, string rangeHint, string digitBuf, string errorHint)
        {
            sb.Append(Normal());
            sb.Append(Bg(theme.Canvas));
            sb.Append(LeftMargin());
            sb.Append(Bold());
            sb.Append(Fg(theme.AccentLight));
            sb.Append(CH_DAQ);
            sb.Append(' ');
            sb.Append(Normal());
            sb.Append(Fg(TEXT_PRIMARY));
            sb.Append("Выбор ");
            sb.Append(Fg(FRAME_CORNER));
            sb.Append('[');
            sb.Append(Fg(TEXT_SECONDARY));
            sb.Append(rangeHint);
            sb.Append(Fg(FRAME_CORNER));
            sb.Append("] ");
            sb.Append(Fg(theme.AccentLight));
            sb.Append(TrueColorEnabled ? CH_TRI : '>');
            sb.Append(' ');
            sb.Append(Bold());
            sb.Append(Fg(TEXT_PRIMARY));
            if (!string.IsNullOrEmpty(digitBuf))
            {
                sb.Append(digitBuf);
            }
            sb.Append(Normal());
            sb.Append(Fg(theme.AccentLight));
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

        public static void AppendHudTop(StringBuilder sb, UiTheme theme, string leftTitle)
        {
            string ver = VersionTag;
            string rightInner1 = " DERRTY ";
            string rightInner2 = " " + ver + " ";
            // [ + " DERRTY " + bullet + " v3.0 " + ] + 3*BOX_H + BOX_TR
            int rightVis = 1 + rightInner1.Length + 1 + rightInner2.Length + 1 + 3 + 1;

            // BOX_TL + 2*BOX_H + "[ " + safeTitle + " ]"
            int maxLeftText = OUTER_WIDTH - rightVis - 8;
            if (maxLeftText < 8) maxLeftText = 8;
            string safeTitle = TruncatePlain(leftTitle ?? "", maxLeftText);

            int leftVis = 7 + safeTitle.Length;
            int fill = OUTER_WIDTH - leftVis - rightVis;
            if (fill < 1) fill = 1;

            if (TrueColorEnabled && IsExactFullWidthBox()) sb.Append(WRAP_OFF);
            sb.Append(Bg(theme.Canvas));
            sb.Append(LeftMargin());
            sb.Append(Normal());
            AppendBg(sb, theme.Panel);

            AppendFg(sb, FRAME_LIGHT);
            sb.Append(BOX_TL);
            sb.Append(BOX_H);
            sb.Append(BOX_H);
            sb.Append("[ ");
            sb.Append(Bold());
            AppendFg(sb, theme.AccentLight);
            sb.Append(safeTitle);
            sb.Append(Normal());
            AppendFg(sb, FRAME_LIGHT);
            sb.Append(" ]");
            sb.Append(BOX_H, fill);
            sb.Append('[');
            AppendFg(sb, TEXT_PRIMARY);
            sb.Append(rightInner1);
            AppendFg(sb, theme.AccentLight);
            sb.Append(CH_BUL);
            sb.Append(Bold());
            AppendFg(sb, theme.AccentLight);
            sb.Append(rightInner2);
            sb.Append(Normal());
            AppendFg(sb, FRAME_LIGHT);
            sb.Append(']');
            sb.Append(BOX_H, 3);
            AppendFg(sb, FRAME_CORNER);
            sb.Append(BOX_TR);
            sb.Append(CanvasBoxEol());
        }

        public static void AppendHudBottomCore(
            StringBuilder sb,
            UiTheme theme,
            string leftNavKey,
            string leftNavLabel,
            string rightTagText,
            bool highlightLeftKey)
        {
            string safeKey = !string.IsNullOrEmpty(leftNavKey) ? TruncatePlain(leftNavKey, 24) : "";
            string safeLabel = leftNavLabel ?? "";
            string safeRight = !string.IsNullOrEmpty(rightTagText) ? TruncatePlain(rightTagText, 36) : "";

            // Правый бейдж: "[ " + right + " ]" + 3*BOX_H + BOX_BR => 8 + right.Length (или BOX_BR => 1)
            int rightVis = !string.IsNullOrEmpty(safeRight) ? (8 + safeRight.Length) : 1;

            int leftVis;
            if (!string.IsNullOrEmpty(safeKey))
            {
                // BOX_BL + 2*BOX_H + "[ " + key + " ] " + label + " " => 9 + key.Length + label.Length
                int maxLabel = OUTER_WIDTH - rightVis - 1 - (9 + safeKey.Length);
                if (maxLabel < 0) maxLabel = 0;
                safeLabel = TruncatePlain(safeLabel, maxLabel);
                leftVis = 9 + safeKey.Length + safeLabel.Length;
            }
            else if (!string.IsNullOrEmpty(safeLabel))
            {
                // BOX_BL + 2*BOX_H + "[ " + label + " ]" => 7 + label.Length
                int maxLabel = OUTER_WIDTH - rightVis - 1 - 7;
                if (maxLabel < 0) maxLabel = 0;
                safeLabel = TruncatePlain(safeLabel, maxLabel);
                leftVis = 7 + safeLabel.Length;
            }
            else
            {
                // BOX_BL => 1
                leftVis = 1;
            }

            int fill = OUTER_WIDTH - leftVis - rightVis;
            if (fill < 1) fill = 1;

            if (TrueColorEnabled && IsExactFullWidthBox()) sb.Append(WRAP_OFF);
            sb.Append(Normal());
            AppendBg(sb, theme.Panel);
            AppendFg(sb, FRAME_CORNER);
            sb.Append(BOX_BL);

            if (!string.IsNullOrEmpty(safeKey))
            {
                AppendFg(sb, FRAME_DARK);
                sb.Append(BOX_H);
                sb.Append(BOX_H);

                if (highlightLeftKey)
                {
                    AppendBg(sb, theme.CardActive);
                    AppendFg(sb, theme.AccentLight);
                    sb.Append("[ ");
                    sb.Append(Bold());
                    AppendFg(sb, theme.Highlight);
                    sb.Append(safeKey);
                    sb.Append(Normal());
                    AppendFg(sb, theme.AccentLight);
                    sb.Append(" ] ");
                    sb.Append(Bold());
                    AppendFg(sb, TEXT_PRIMARY);
                    sb.Append(safeLabel);
                    sb.Append(' ');
                    sb.Append(Normal());
                    AppendBg(sb, theme.Panel);
                }
                else
                {
                    AppendFg(sb, FRAME_DARK);
                    sb.Append("[ ");
                    sb.Append(Bold());
                    AppendFg(sb, theme.AccentLight);
                    sb.Append(safeKey);
                    sb.Append(Normal());
                    AppendFg(sb, FRAME_DARK);
                    sb.Append(" ] ");
                    AppendFg(sb, TEXT_SECONDARY);
                    sb.Append(safeLabel);
                    sb.Append(' ');
                }
            }
            else if (!string.IsNullOrEmpty(safeLabel))
            {
                AppendFg(sb, FRAME_DARK);
                sb.Append(BOX_H);
                sb.Append(BOX_H);
                sb.Append("[ ");
                AppendFg(sb, TEXT_SECONDARY);
                sb.Append(safeLabel);
                AppendFg(sb, FRAME_DARK);
                sb.Append(" ]");
            }

            AppendFg(sb, FRAME_DARK);
            sb.Append(BOX_H, fill);

            if (!string.IsNullOrEmpty(safeRight))
            {
                sb.Append("[ ");
                AppendFg(sb, TEXT_SECONDARY);
                sb.Append(safeRight);
                AppendFg(sb, FRAME_DARK);
                sb.Append(" ]");
                sb.Append(BOX_H, 3);
                sb.Append(BOX_BR);
            }
            else
            {
                sb.Append(BOX_BR);
            }
            if (TrueColorEnabled && IsExactFullWidthBox()) sb.Append(WRAP_ON);
        }

        public static void AppendHudBottom(
            StringBuilder sb,
            UiTheme theme,
            string leftNavKey,
            string leftNavLabel,
            string rightTagText,
            bool highlightLeftKey)
        {
            sb.Append(Bg(theme.Canvas));
            sb.Append(LeftMargin());
            AppendHudBottomCore(sb, theme, leftNavKey, leftNavLabel, rightTagText, highlightLeftKey);
            AppendRightShadow(sb, theme);
            sb.Append(CanvasBoxEol());
            AppendBottomShadow(sb, theme);
        }

        public static void AppendHudBottom(StringBuilder sb, UiTheme theme, string leftNavKey, string leftNavLabel, string rightTagText)
        {
            AppendHudBottom(sb, theme, leftNavKey, leftNavLabel, rightTagText, false);
        }

        public static void AppendPanelRowCore(StringBuilder sb, UiTheme theme, string innerContent)
        {
            if (TrueColorEnabled && IsExactFullWidthBox()) sb.Append(WRAP_OFF);
            sb.Append(Normal());
            AppendBg(sb, theme.Panel);
            AppendFg(sb, FRAME_LIGHT);
            sb.Append(BOX_V);
            AppendBg(sb, theme.Panel);
            AppendFg(sb, TEXT_PRIMARY);
            sb.Append(PadRightAnsi(innerContent, PANEL_INNER));
            sb.Append(Normal());
            AppendBg(sb, theme.Panel);
            AppendFg(sb, FRAME_DARK);
            sb.Append(BOX_V);
            if (TrueColorEnabled && IsExactFullWidthBox()) sb.Append(WRAP_ON);
        }

        public static void AppendPanelRow(StringBuilder sb, UiTheme theme, string innerContent)
        {
            sb.Append(Bg(theme.Canvas));
            sb.Append(LeftMargin());
            AppendPanelRowCore(sb, theme, innerContent);
            AppendRightShadow(sb, theme);
            sb.Append(CanvasBoxEol());
        }

        public static void AppendPanelEmpty(StringBuilder sb, UiTheme theme)
        {
            AppendPanelRow(sb, theme, "");
        }

        public static void Render3DLogoRow(StringBuilder sb, UiTheme theme, int y, double phase)
        {
            double shinePos = ((phase * 15.0) % 115.0) - 20.0;
            bool hasLast = false;
            Rgb lastCol = new Rgb(0, 0, 0);

            sb.Append(Normal());
            AppendBg(sb, theme.Panel);

            if (!TrueColorEnabled)
            {
                for (int x = 0; x < LOGO_3D_COLS; x++)
                {
                    if (Logo3DLayer[y, x] == 2)
                    {
                        sb.Append(Logo3DChar[y, x]);
                    }
                    else
                    {
                        sb.Append(' ');
                    }
                }
                return;
            }

            Rgb extrudeCol = LerpRgb(theme.ExtrudeDark, theme.Panel, y * 0.06);
            double yRatio = (y / 4.0) * 0.45;
            double yGrad = y * 0.28 - phase * 0.9;
            double yShine = y * 2.0;

            for (int x = 0; x < LOGO_3D_COLS; x++)
            {
                int l = Logo3DLayer[y, x];
                if (l == 0)
                {
                    sb.Append(' ');
                    continue;
                }

                Rgb color;
                if (l == 1)
                {
                    color = extrudeCol;
                }
                else
                {
                    double grad = 0.5 + 0.5 * Math.Sin(x * 0.08 + yGrad);
                    double mix = grad * 0.55 + yRatio;
                    color = LerpRgb(theme.AccentLight, theme.AccentDeep, mix);

                    double dist = Math.Abs((x - yShine) - shinePos);
                    if (dist < 5.5)
                    {
                        double glow = 1.0 - (dist / 5.5);
                        glow = glow * glow * 0.65;
                        color = LerpRgb(color, SHINE_WHITE, glow);
                    }
                }

                if (!hasLast || color.R != lastCol.R || color.G != lastCol.G || color.B != lastCol.B)
                {
                    AppendFg(sb, color);
                    lastCol = color;
                    hasLast = true;
                }
                sb.Append(Logo3DChar[y, x]);
            }
        }

        public static void Render3DLogo(StringBuilder sb, UiTheme theme, HudLayout layout, double phase)
        {
            for (int y = 0; y < LOGO_3D_ROWS; y++)
            {
                MoveCursor(sb, layout.LogoRow + y, layout.LogoCol);
                Render3DLogoRow(sb, theme, y, phase);
            }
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
            Rgb dotColor = LerpRgb(FRAME_DARK, theme.AccentLight, pulse);
            bool isHighRam = (ramPct >= 80);
            Rgb barFillCol = isHighRam ? RAM_CRIT_HI : theme.AccentLight;
            Rgb pctCol = isHighRam ? RAM_CRIT_HI : TEXT_PRIMARY;
            char barFillCh = TrueColorEnabled ? CH_FULL : '#';
            char barEmptyCh = TrueColorEnabled ? CH_SHADE_L : '-';

            // Фиксированная ширина ровно 35 символов:
            // [dot] LIVE  RAM [6-bar] {0,3}%  HH:mm:ss
            sb.Append(Normal());
            AppendBg(sb, theme.Panel);
            AppendFg(sb, dotColor);
            sb.Append(CH_DOT);
            sb.Append(' ');
            sb.Append(Bold());
            AppendFg(sb, theme.AccentLight);
            sb.Append("LIVE");
            sb.Append(Normal());
            sb.Append("  ");
            AppendFg(sb, TEXT_DIM);
            sb.Append("RAM ");
            AppendFg(sb, TEXT_DIM);
            sb.Append('[');
            if (filledBars > 0)
            {
                AppendFg(sb, barFillCol);
                sb.Append(barFillCh, filledBars);
            }
            if (filledBars < 6)
            {
                AppendFg(sb, FRAME_DARK);
                sb.Append(barEmptyCh, 6 - filledBars);
            }
            AppendFg(sb, TEXT_DIM);
            sb.Append("] ");
            AppendFg(sb, pctCol);
            sb.Append(ramStr);
            sb.Append("  ");
            AppendFg(sb, TEXT_SECONDARY);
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
            Rgb dotColor = LerpRgb(FRAME_DARK, theme.AccentLight, pulse);

            MoveCursor(sb, layout.SysRow, layout.SysLiveCol);
            sb.Append(Normal());
            AppendBg(sb, theme.Panel);
            AppendFg(sb, dotColor);
            sb.Append(CH_DOT);
        }

        public static void AppendLogoBlock(StringBuilder sb, UiTheme theme, string hwLine, double phase, int ramPct, string timeStr)
        {
            // Ровно 1 пустая строка над логотипом
            AppendPanelEmpty(sb, theme);

            // 6 строк 3D-логотипа: 9 (Panel) + 63 (3D-логотип) + 10 (Panel) = 82
            for (int y = 0; y < LOGO_3D_ROWS; y++)
            {
                if (TrueColorEnabled && IsExactFullWidthBox()) sb.Append(WRAP_OFF);
                sb.Append(Bg(theme.Canvas));
                sb.Append(LeftMargin());
                sb.Append(Normal());
                AppendBg(sb, theme.Panel);
                AppendFg(sb, FRAME_LIGHT);
                sb.Append(BOX_V);
                AppendBg(sb, theme.Panel);
                sb.Append(' ', LOGO_PAD_LEFT);
                Render3DLogoRow(sb, theme, y, phase);
                sb.Append(Normal());
                AppendBg(sb, theme.Panel);
                sb.Append(' ', LOGO_PAD_RIGHT);
                AppendFg(sb, FRAME_DARK);
                sb.Append(BOX_V);
                AppendRightShadow(sb, theme);
                sb.Append(CanvasBoxEol());
            }

            // 6-я строка 3D-логотипа (полублоки U+2580) сама служит нижним отступом перед [ SYS ]
            // Разделитель железа + живая телеметрия LIVE (ровно 84 символа)
            AppendSysDivider(sb, theme, hwLine, ramPct, timeStr, phase);

            // Ровно 1 пустая строка воздуха под разделителем до карточек
            AppendPanelEmpty(sb, theme);
        }

        public static void AppendSysDivider(StringBuilder sb, UiTheme theme, string hwLine, int ramPct, string timeStr, double phase)
        {
            // BOX_SL + TH_H + "[ SYS ]" + TH_H + " " (11) + hw (<=32) + " " (1) + fill (>=1) + " " (1) + LIVE_SLOT (35) + " " + TH_H + BOX_SR (3) = 84
            const int leftBudget = OUTER_WIDTH - SYS_LIVE_SLOT_WIDTH - 4; // 45
            const int maxHw = leftBudget - 13; // 32
            string hw = TruncatePlain(string.IsNullOrEmpty(hwLine) ? "Система Windows" : hwLine, maxHw);
            int fill = leftBudget - (11 + hw.Length + 1);
            if (fill < 1) fill = 1;

            if (TrueColorEnabled && IsExactFullWidthBox()) sb.Append(WRAP_OFF);
            sb.Append(Bg(theme.Canvas));
            sb.Append(LeftMargin());
            sb.Append(Normal());
            AppendBg(sb, theme.Panel);
            AppendFg(sb, FRAME_LIGHT);
            sb.Append(BOX_SL);
            AppendFg(sb, FRAME_DARK);
            sb.Append(TH_H);
            AppendFg(sb, FRAME_LIGHT);
            sb.Append('[');
            sb.Append(Bold());
            AppendFg(sb, theme.AccentLight);
            sb.Append(" SYS ");
            sb.Append(Normal());
            AppendFg(sb, FRAME_LIGHT);
            sb.Append(']');
            AppendFg(sb, FRAME_DARK);
            sb.Append(TH_H);
            sb.Append(' ');
            AppendFg(sb, TEXT_SECONDARY);
            sb.Append(hw);
            sb.Append(' ');
            AppendFg(sb, FRAME_DARK);
            sb.Append(TH_H, fill);
            sb.Append(' ');

            AppendSysLiveZone(sb, theme, ramPct, timeStr, phase);

            sb.Append(Normal());
            AppendBg(sb, theme.Panel);
            sb.Append(' ');
            AppendFg(sb, FRAME_DARK);
            sb.Append(TH_H);
            AppendFg(sb, FRAME_DARK);
            sb.Append(BOX_SR);
            AppendRightShadow(sb, theme);
            sb.Append(CanvasBoxEol());
        }

        public static string BuildWideCardTopInner(UiTheme theme, string titlePrefix, string titleText, string rightTag, bool active)
        {
            Rgb borderCol = active ? theme.AccentLight : CARD_BEVEL_LIGHT;
            Rgb bgCol = active ? theme.CardActive : theme.Card;
            char tl = active ? BOX_TL : TH_TL;
            char h  = active ? BOX_H  : TH_H;
            char tr = active ? BOX_TR : TH_TR;

            string safeRight = !string.IsNullOrEmpty(rightTag) ? TruncatePlain(rightTag, 24) : "";
            string tail;
            int tailVis;
            if (!string.IsNullOrEmpty(safeRight))
            {
                tail =
                    Fg(borderCol) + "[" +
                    Fg(TEXT_SECONDARY) + " " + safeRight + " " +
                    Fg(borderCol) + "]" + h + h + tr;
                tailVis = 7 + safeRight.Length;
            }
            else
            {
                tail = Fg(borderCol) + tr.ToString();
                tailVis = 1;
            }

            string head;
            if (!string.IsNullOrEmpty(titlePrefix))
            {
                string safePrefix = TruncatePlain(titlePrefix, 10);
                int maxTitle = CARD_WIDE - tailVis - 1 - (9 + safePrefix.Length);
                if (maxTitle < 0) maxTitle = 0;
                string safeTitle = TruncatePlain(titleText ?? "", maxTitle);
                Rgb keyCol = active ? theme.Highlight : theme.AccentLight;
                head =
                    Fg(borderCol) + tl + h + h +
                    "[ " + Bold() + Fg(keyCol) + safePrefix + Normal() + Fg(borderCol) + " ] " +
                    Bold() + Fg(TEXT_PRIMARY) + safeTitle + Normal() + " ";
            }
            else
            {
                int maxTitle = CARD_WIDE - tailVis - 1 - 7;
                if (maxTitle < 0) maxTitle = 0;
                string safeTitle = TruncatePlain(titleText ?? "", maxTitle);
                head =
                    Fg(borderCol) + tl + h + h +
                    "[" + Bold() + Fg(theme.AccentLight) + " " + safeTitle + " " + Normal() + Fg(borderCol) + "]";
            }

            int fill = CARD_WIDE - VisibleLength(head) - tailVis;
            if (fill < 1) fill = 1;

            // 1-я строка карточки (без CardShadow справа): 2 (Panel) + 78 (Card) + 2 (Panel) = 82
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

        public static string BuildWideCardRowInner(UiTheme theme, string content, bool activeCard, bool activeRowBg)
        {
            Rgb leftBorderCol = activeCard ? theme.AccentLight : CARD_BEVEL_LIGHT;
            Rgb rightBorderCol = activeCard ? theme.AccentDeep : CARD_BEVEL_DARK;
            Rgb borderBg = activeCard ? theme.CardActive : theme.Card;
            Rgb bodyBg = (activeCard || activeRowBg) ? theme.CardActive : theme.Card;
            char vBar = activeCard ? BOX_V : TH_V;

            // 2 (Panel) + 78 (Card) + 1 (CardShadow) + 1 (Panel) = 82
            return
                "  " +
                Bg(borderBg) + Fg(leftBorderCol) + vBar +
                Bg(bodyBg) + Fg(TEXT_PRIMARY) + PadRightAnsi(content, CARD_WIDE - 2) +
                Normal() + Bg(borderBg) + Fg(rightBorderCol) + vBar +
                Bg(theme.CardShadow) + " " +
                Bg(theme.Panel) + " ";
        }

        public static void AppendWideCardRow(StringBuilder sb, UiTheme theme, string content, bool activeCard, bool activeRowBg)
        {
            AppendPanelRow(sb, theme, BuildWideCardRowInner(theme, content, activeCard, activeRowBg));
        }

        public static string BuildWideCardBottomInner(UiTheme theme, bool activeCard)
        {
            Rgb borderCol = activeCard ? theme.AccentDeep : CARD_BEVEL_DARK;
            Rgb bgCol = activeCard ? theme.CardActive : theme.Card;
            char bl = activeCard ? BOX_BL : TH_BL;
            char h  = activeCard ? BOX_H  : TH_H;
            char br = activeCard ? BOX_BR : TH_BR;

            // 2 (Panel) + 78 (Card) + 1 (CardShadow) + 1 (Panel) = 82
            return
                "  " +
                Bg(bgCol) + Fg(borderCol) + bl + new string(h, CARD_WIDE - 2) + br +
                Bg(theme.CardShadow) + " " +
                Bg(theme.Panel) + " ";
        }

        public static string BuildWideCardShadowInner(UiTheme theme)
        {
            // Нижняя тень карточки (сдвинута на +1 вправо): 3 (Panel) + 78 (CardShadow) + 1 (Panel) = 82
            return
                "   " +
                Bg(theme.CardShadow) + new string(' ', CARD_WIDE) +
                Bg(theme.Panel) + " ";
        }

        public static void AppendWideCardBottom(StringBuilder sb, UiTheme theme, bool activeCard)
        {
            AppendPanelRow(sb, theme, BuildWideCardBottomInner(theme, activeCard));
        }

        public static void AppendWideCardShadow(StringBuilder sb, UiTheme theme)
        {
            AppendPanelRow(sb, theme, BuildWideCardShadowInner(theme));
        }

        private static string BuildHalfCardTop(UiTheme theme, string numKey, string label, bool active, string badge)
        {
            Rgb borderCol = active ? theme.AccentLight : CARD_BEVEL_LIGHT;
            Rgb bgCol = active ? theme.CardActive : theme.Card;
            Rgb keyCol = active ? theme.Highlight : theme.AccentLight;
            char tl = active ? BOX_TL : TH_TL;
            char h  = active ? BOX_H  : TH_H;
            char tr = active ? BOX_TR : TH_TR;

            string safeBadge = !string.IsNullOrEmpty(badge) ? TruncatePlain(badge, 12) : "";
            string rightPart;
            int rightVis;
            if (!string.IsNullOrEmpty(safeBadge))
            {
                Rgb badgeTextCol = active ? theme.Highlight : theme.AccentLight;
                rightPart =
                    Fg(borderCol) + "[ " + Bold() + Fg(badgeTextCol) + safeBadge + Normal() + Fg(borderCol) + " ]" +
                    h + h + tr;
                rightVis = 7 + safeBadge.Length;
            }
            else
            {
                rightPart = Fg(borderCol) + tr.ToString();
                rightVis = 1;
            }

            string safeKey = TruncatePlain(numKey ?? "", 4);
            int maxLabel = CARD_HALF - rightVis - 1 - (9 + safeKey.Length);
            if (maxLabel < 0) maxLabel = 0;
            string safeLabel = TruncatePlain(label ?? "", maxLabel);

            string leftPart =
                Fg(borderCol) + tl + h + h +
                "[ " + Bold() + Fg(keyCol) + safeKey + Normal() + Fg(borderCol) + " ] " +
                Bold() + Fg(TEXT_PRIMARY) + safeLabel + Normal() + " ";

            int fill = CARD_HALF - VisibleLength(leftPart) - rightVis;
            if (fill < 1) fill = 1;

            return Bg(bgCol) + leftPart + Fg(borderCol) + new string(h, fill) + rightPart;
        }

        private static string BuildHalfCardRow(UiTheme theme, string text, Rgb textColor, bool bold, bool active)
        {
            Rgb bgCol = active ? theme.CardActive : theme.Card;
            Rgb leftBorderCol = active ? theme.AccentLight : CARD_BEVEL_LIGHT;
            Rgb rightBorderCol = active ? theme.AccentDeep : CARD_BEVEL_DARK;
            char vBar = active ? BOX_V : TH_V;
            string safeText = TruncatePlain(text ?? "", CARD_HALF - 5);

            string lead;
            if (active && safeText.Length > 0)
            {
                lead = " " + Fg(theme.AccentLight) + (TrueColorEnabled ? CH_TRI : '>') + " ";
            }
            else
            {
                lead = "   ";
            }

            string body = lead + (bold ? Bold() : Normal()) + Fg(textColor) + PadRightAnsi(safeText, CARD_HALF - 5);
            return Bg(bgCol) + Fg(leftBorderCol) + vBar + Bg(bgCol) + body + Normal() + Bg(bgCol) + Fg(rightBorderCol) + vBar;
        }

        private static string BuildHalfCardBottom(UiTheme theme, bool active)
        {
            Rgb borderCol = active ? theme.AccentDeep : CARD_BEVEL_DARK;
            Rgb bgCol = active ? theme.CardActive : theme.Card;
            char bl = active ? BOX_BL : TH_BL;
            char h  = active ? BOX_H  : TH_H;
            char br = active ? BOX_BR : TH_BR;
            return Bg(bgCol) + Fg(borderCol) + bl + new string(h, CARD_HALF - 2) + br;
        }

        public static string[] BuildHalfCardPairRows(
            UiTheme theme,
            string leftKey, string leftLabel, string leftBadge, bool leftActive, string leftLine1, string leftLine2,
            string rightKey, string rightLabel, string rightBadge, bool rightActive, string rightLine1, string rightLine2)
        {
            // Геометрия строк 2..6: 2 (Panel) + 37 (Card1) + 1 (CardShadow) + 2 (Panel) + 37 (Card2) + 1 (CardShadow) + 2 (Panel) = 82
            string topGap = Bg(theme.Panel) + "   ";
            string topEnd = Bg(theme.Panel) + "   ";
            string shGap  = Bg(theme.CardShadow) + " " + Bg(theme.Panel) + "  ";
            string shEnd  = Bg(theme.CardShadow) + " " + Bg(theme.Panel) + "  ";
            string bottomShadowRow =
                "   " +
                Bg(theme.CardShadow) + new string(' ', CARD_HALF) +
                Bg(theme.Panel) + "   " +
                Bg(theme.CardShadow) + new string(' ', CARD_HALF) +
                Bg(theme.Panel) + "  ";

            return new string[]
            {
                "  " + BuildHalfCardTop(theme, leftKey, leftLabel, leftActive, leftBadge) +
                topGap + BuildHalfCardTop(theme, rightKey, rightLabel, rightActive, rightBadge) +
                topEnd,

                "  " + BuildHalfCardRow(theme, "", TEXT_PRIMARY, false, leftActive) +
                shGap + BuildHalfCardRow(theme, "", TEXT_PRIMARY, false, rightActive) +
                shEnd,

                "  " + BuildHalfCardRow(theme, leftLine1, TEXT_PRIMARY, leftActive, leftActive) +
                shGap + BuildHalfCardRow(theme, rightLine1, TEXT_PRIMARY, rightActive, rightActive) +
                shEnd,

                "  " + BuildHalfCardRow(theme, leftLine2, TEXT_SECONDARY, false, leftActive) +
                shGap + BuildHalfCardRow(theme, rightLine2, TEXT_SECONDARY, false, rightActive) +
                shEnd,

                "  " + BuildHalfCardRow(theme, "", TEXT_PRIMARY, false, leftActive) +
                shGap + BuildHalfCardRow(theme, "", TEXT_PRIMARY, false, rightActive) +
                shEnd,

                "  " + BuildHalfCardBottom(theme, leftActive) +
                shGap + BuildHalfCardBottom(theme, rightActive) +
                shEnd,

                bottomShadowRow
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
            string inner = "  " + Fg(CurrentTheme.AccentLight) + CH_SQ + " " +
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

            string safeTitle = TruncatePlain(title ?? "", OUTER_WIDTH - 11);
            string topLeft = Fg(borderRgb) + BOX_TL + BOX_H + BOX_H + "[" +
                Fg(TEXT_PRIMARY) + Bold() + " " + CH_SQ + " " + safeTitle + " " + Normal() +
                Fg(borderRgb) + "]";
            int fill = OUTER_WIDTH - VisibleLength(topLeft) - 1;
            if (fill < 1) fill = 1;

            if (TrueColorEnabled && IsExactFullWidthBox()) sb.Append(WRAP_OFF);
            sb.Append(Bg(theme.Canvas) + LeftMargin() + Bg(theme.Card));
            sb.Append(topLeft);
            sb.Append(Fg(borderRgb));
            sb.Append(BOX_H, fill);
            sb.Append(BOX_TR);
            sb.Append(CanvasBoxEol());

            for (int i = 0; i < lines.Length; i++)
            {
                if (TrueColorEnabled && IsExactFullWidthBox()) sb.Append(WRAP_OFF);
                sb.Append(Bg(theme.Canvas) + LeftMargin() + Bg(theme.Card));
                sb.Append(Fg(borderRgb) + BOX_V);
                sb.Append(Bg(theme.Card) + Fg(TEXT_PRIMARY));
                sb.Append(PadCenterAnsi(lines[i] ?? "", PANEL_INNER));
                sb.Append(Normal() + Bg(theme.Card) + Fg(borderRgb) + BOX_V);
                AppendRightShadow(sb, theme);
                sb.Append(CanvasBoxEol());
            }

            if (TrueColorEnabled && IsExactFullWidthBox()) sb.Append(WRAP_OFF);
            sb.Append(Bg(theme.Canvas) + LeftMargin() + Bg(theme.Card));
            sb.Append(Fg(borderRgb) + BOX_BL + new string(BOX_H, PANEL_INNER) + BOX_BR);
            AppendRightShadow(sb, theme);
            sb.Append(CanvasBoxEol());
            AppendBottomShadow(sb, theme);
            FlushFrame(sb);
        }

        public static void DrawStandaloneCard(StringBuilder sb, string title, List<string> rows, Rgb accentRgb)
        {
            UiTheme theme = CurrentTheme;
            string safeTitle = TruncatePlain(title ?? "", OUTER_WIDTH - 11);
            string topLeft = Fg(CARD_BEVEL_LIGHT) + TH_TL + TH_H + TH_H + "[" +
                Fg(accentRgb) + Bold() + " " + CH_SQ + " " + safeTitle + " " + Normal() +
                Fg(CARD_BEVEL_LIGHT) + "]";
            int fill = OUTER_WIDTH - VisibleLength(topLeft) - 1;
            if (fill < 1) fill = 1;

            if (TrueColorEnabled && IsExactFullWidthBox()) sb.Append(WRAP_OFF);
            sb.Append(Bg(theme.Canvas) + LeftMargin() + Bg(theme.Card));
            sb.Append(topLeft);
            sb.Append(Fg(CARD_BEVEL_LIGHT));
            sb.Append(TH_H, fill);
            sb.Append(TH_TR);
            sb.Append(CanvasBoxEol());

            int count = (rows != null) ? rows.Count : 0;
            for (int i = 0; i < count; i++)
            {
                if (TrueColorEnabled && IsExactFullWidthBox()) sb.Append(WRAP_OFF);
                sb.Append(Bg(theme.Canvas) + LeftMargin() + Bg(theme.Card));
                sb.Append(Fg(CARD_BEVEL_LIGHT) + TH_V);
                sb.Append(Bg(theme.Card) + Fg(TEXT_PRIMARY));
                sb.Append(PadRightAnsi(rows[i] ?? "", PANEL_INNER));
                sb.Append(Normal() + Bg(theme.Card) + Fg(CARD_BEVEL_DARK) + TH_V);
                AppendRightShadow(sb, theme);
                sb.Append(CanvasBoxEol());
            }

            if (TrueColorEnabled && IsExactFullWidthBox()) sb.Append(WRAP_OFF);
            sb.Append(Bg(theme.Canvas) + LeftMargin() + Bg(theme.Card));
            sb.Append(Fg(CARD_BEVEL_DARK) + TH_BL + new string(TH_H, PANEL_INNER) + TH_BR);
            AppendRightShadow(sb, theme);
            sb.Append(CanvasBoxEol());
            AppendBottomShadow(sb, theme);
        }

        public static Rgb GetSummaryAccentColor(int okCount, int skippedCount, int errorCount)
        {
            if (errorCount > 0)
            {
                return (okCount > 0) ? SEM_WARN : SEM_ERR;
            }
            if (okCount > 0) return SEM_OK;
            if (skippedCount > 0) return SEM_WARN;
            return TEXT_SECONDARY;
        }

        public static string BuildOperationSummaryLine(string label, int okCount, int skippedCount, int errorCount)
        {
            return BuildOperationSummaryLine(label, okCount, skippedCount, errorCount, null);
        }

        public static string BuildOperationSummaryLine(string label, int okCount, int skippedCount, int errorCount, string extra)
        {
            string title = string.IsNullOrEmpty(label) ? "Итог" : label;
            Rgb badgeCol = GetSummaryAccentColor(okCount, skippedCount, errorCount);
            Rgb okCol = (okCount > 0) ? SEM_OK : TEXT_SECONDARY;
            Rgb skipCol = (skippedCount > 0) ? SEM_WARN : TEXT_SECONDARY;
            Rgb errCol = (errorCount > 0) ? SEM_ERR : TEXT_SECONDARY;

            StringBuilder sb = new StringBuilder(256);
            sb.Append("  ");
            sb.Append(Bold());
            sb.Append(Fg(badgeCol));
            sb.Append(CH_SQ);
            sb.Append(' ');
            sb.Append(Fg(TEXT_PRIMARY));
            sb.Append(title);
            sb.Append(':');
            sb.Append(Normal());
            sb.Append(' ');

            sb.Append(Fg(TEXT_SECONDARY));
            sb.Append("Успешно: ");
            sb.Append(Bold());
            sb.Append(Fg(okCol));
            sb.Append(okCount.ToString(CultureInfo.InvariantCulture));
            sb.Append(Normal());

            sb.Append("  ");
            sb.Append(Fg(BORDER_MUTED));
            sb.Append(CH_BUL);
            sb.Append("  ");

            sb.Append(Fg(TEXT_SECONDARY));
            sb.Append("Пропущено: ");
            sb.Append(Bold());
            sb.Append(Fg(skipCol));
            sb.Append(skippedCount.ToString(CultureInfo.InvariantCulture));
            sb.Append(Normal());

            sb.Append("  ");
            sb.Append(Fg(BORDER_MUTED));
            sb.Append(CH_BUL);
            sb.Append("  ");

            sb.Append(Fg(TEXT_SECONDARY));
            sb.Append("Ошибок: ");
            sb.Append(Bold());
            sb.Append(Fg(errCol));
            sb.Append(errorCount.ToString(CultureInfo.InvariantCulture));
            sb.Append(Normal());

            if (!string.IsNullOrEmpty(extra))
            {
                sb.Append("  ");
                sb.Append(Fg(TEXT_SECONDARY));
                sb.Append(extra);
            }

            return TruncateAnsi(sb.ToString(), 80);
        }

        public static void WriteOperationSummary(string label, int okCount, int skippedCount, int errorCount)
        {
            WriteOperationSummary(label, okCount, skippedCount, errorCount, null);
        }

        public static void WriteOperationSummary(string label, int okCount, int skippedCount, int errorCount, string extra)
        {
            Rgb fallbackCol = GetSummaryAccentColor(okCount, skippedCount, errorCount);
            string line = BuildOperationSummaryLine(label, okCount, skippedCount, errorCount, extra);
            WriteLine(line, fallbackCol, false);
        }
    }

    partial class Program
    {
        static void TrySetupWindowSize()
        {
            try
            {
                bool isWt = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WT_SESSION"));
                int desiredW = isWt ? Math.Max(94, Console.WindowWidth) : 94;
                int desiredH = isWt ? Math.Max(34, Console.WindowHeight) : 34;
                int targetW = Math.Min(desiredW, Console.LargestWindowWidth);
                int targetH = Math.Min(desiredH, Console.LargestWindowHeight);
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
            double ratio = (total > 0) ? ((double)current / (double)total) : 0.0;
            if (double.IsNaN(ratio) || double.IsInfinity(ratio) || ratio < 0.0) ratio = 0.0;
            if (ratio > 1.0) ratio = 1.0;
            int filled = (int)Math.Round(ratio * barWidth);
            if (filled < 0) filled = 0;
            if (filled > barWidth) filled = barWidth;
            int pct = (int)Math.Round(ratio * 100.0);
            string pad = UiCore.LeftMargin();

            string safeLabel = PadFixed(UiCore.TruncatePlain(label, 42), 42);
            if (UiCore.TrueColorEnabled)
            {
                string line =
                    "\r" +
                    UiCore.Bg(UiCore.BG_CANVAS) +
                    pad +
                    UiCore.Fg(UiCore.TEXT_PRIMARY) + "  [" +
                    UiCore.Fg(UiCore.CurrentTheme.AccentLight) + new string(CH_BLOCK, filled) +
                    UiCore.Fg(UiCore.BORDER_MUTED) + new string(CH_TRACK, barWidth - filled) +
                    UiCore.Fg(UiCore.TEXT_PRIMARY) + string.Format("] {0,3}%  ", pct) +
                    UiCore.Fg(UiCore.TEXT_SECONDARY) + safeLabel +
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
                Console.Write(string.Format("] {0,3}%  {1}", pct, safeLabel));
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

                int prefixLen = 4 + tag.Length + 2; // "  \u00BB TAG: "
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
                        string row = "    " + UiCore.Fg(UiCore.TEXT_PRIMARY) + lines[w];
                        rows.Add(row);
                    }
                }
            }

            StringBuilder sb = new StringBuilder(2048);
            sb.Append(UiCore.CanvasEol());
            UiCore.DrawStandaloneCard(sb, title, rows, theme.AccentLight);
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

        static string PadLeftFixed(string text, int width)
        {
            if (text == null) text = "";
            if (text.Length > width) return text.Substring(0, width);
            return text.PadLeft(width);
        }
    }
}
