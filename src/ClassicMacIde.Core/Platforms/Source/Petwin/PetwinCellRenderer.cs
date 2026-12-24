using System.Globalization;

namespace ClassicMacIde.Core.Platforms.Source.Petwin;

/// <summary>One character cell of a petwin preview: a C64 screen code, a VIC-II colour and the reverse flag.</summary>
public readonly record struct PetwinCell(int Code, int Colour, bool Reverse);

/// <summary>The cells of one widget (row-major, <c>Cols</c> x <c>Rows</c>).</summary>
public sealed class PetwinCellGrid(int cols, int rows)
{
    public int Cols { get; } = cols;

    public int Rows { get; } = rows;

    public PetwinCell[] Cells { get; } = new PetwinCell[cols * rows];

    public PetwinCell this[int x, int y]
    {
        get => Cells[y * Cols + x];
        set => Cells[y * Cols + x] = value;
    }

    /// <summary>The grid as text, one line per row (letters and digits as themselves, graphics as '#').</summary>
    public string ToText()
    {
        var builder = new System.Text.StringBuilder();
        for (var y = 0; y < Rows; y++)
        {
            for (var x = 0; x < Cols; x++)
            {
                builder.Append(PetwinPalette.Describe(this[x, y].Code));
            }

            builder.AppendLine();
        }

        return builder.ToString();
    }
}

/// <summary>The default petwin theme and the VIC-II palette used by the designer preview.</summary>
public static class PetwinPalette
{
    public const int Blue = 6;

    /// <summary>The 16 VIC-II colours as 0xRRGGBB (a widely used measured palette).</summary>
    public static IReadOnlyList<int> Vic { get; } =
    [
        0x000000, 0xFFFFFF, 0x68372B, 0x70A4B2, 0x6F3D86, 0x588D43, 0x352879, 0xB8C76F,
        0x6F4F25, 0x433900, 0x9A6759, 0x444444, 0x6C6C6C, 0x9AD284, 0x6C5EB5, 0x959595,
    ];

    /// <summary>
    /// What the 16 colour numbers of a petwin form look like on a platform, following the maps of <c>petwin.c</c>:
    /// the VIC-20 has eight colours, the Spectrum uses its own inks and BRIGHT, and the Atari text screen has one ink
    /// on one paper (black, the window shadow, is not drawn).
    /// </summary>
    public static IReadOnlyList<int> For(string platformId) => platformId switch
    {
        ClassicComputers.Atari8Id => [.. Enumerable.Range(0, 16).Select(colour => colour is 0 or Blue ? 0x005E8A : 0x5FC0EA)],
        ClassicComputers.SpectrumId => [.. ZxMap.Select(SpectrumColour)],
        ClassicComputers.Vic20Id => [.. VicMap.Select(colour => Vic20[colour])],
        _ => Vic,
    };

    private static readonly int[] Vic20 = [0x000000, 0xFFFFFF, 0xB62F2F, 0x80F0FF, 0xA040E0, 0x60F090, 0x6535F5, 0xF8F870];
    private static readonly int[] VicMap = [0, 1, 2, 3, 4, 5, 6, 7, 7, 2, 2, 0, 6, 5, 6, 1];
    private static readonly int[] ZxMap = [0, 15, 2, 5, 3, 4, 1, 14, 6, 2, 10, 1, 1, 12, 9, 7];

    /// <summary>A Spectrum colour: bit 0 blue, bit 1 red, bit 2 green, plus 8 for BRIGHT.</summary>
    private static int SpectrumColour(int colour)
    {
        var level = colour >= 8 ? 0xFF : 0xC0;
        return ((colour & 2) != 0 ? level << 16 : 0) | ((colour & 4) != 0 ? level << 8 : 0) | ((colour & 1) != 0 ? level : 0);
    }

    /// <summary>The roles of the default theme in the order of the C library's <c>PW_R_*</c> constants (colour | 0x80 = reverse).</summary>
    public static IReadOnlyList<int> DefaultTheme { get; } =
    [
        6, 15 | 0x80, 1 | 0x80, 1 | 0x80, 15 | 0x80, 3 | 0x80, 7 | 0x80, 11 | 0x80,
        1 | 0x80, 13 | 0x80, 15 | 0x80, 7 | 0x80, 12 | 0x80, 5 | 0x80, 0 | 0x80, 3 | 0x80,
    ];

    public static char Describe(int code)
    {
        var plain = code & 0x7F;
        return plain switch
        {
            >= 1 and <= 26 => (char)('A' + plain - 1),
            >= 0x20 and <= 0x3F => (char)plain,
            0x00 => '@',
            _ => '#',
        };
    }
}

/// <summary>
/// Renders petwin widgets as character cells for the designer: the same layout rules as the C library
/// (<c>petwin.c</c>), so what the designer shows is what the C64 draws. Text uses the upper-case/graphics set.
/// </summary>
public static class PetwinCellRenderer
{
    private const int RDesktop = 0, RWindow = 1, RTitle = 2, RFrame = 3, RText = 4, RButton = 5, RFocus = 6, RDisabled = 7,
        RInput = 8, RSelect = 9, RMenu = 10, RMenuSel = 11, RBar = 12, RBarFill = 13, RStatus = 15;

    private static readonly int[][] Frames =
    [
        [0x20, 0x20, 0x20, 0x20, 0x20, 0x20, 0x20, 0x20],
        [0x70, 0x40, 0x6E, 0x5D, 0x5D, 0x6D, 0x40, 0x7D],
        [0xA0, 0xE2, 0xA0, 0x61, 0xE1, 0xA0, 0x62, 0xA0],
        [0x55, 0x40, 0x49, 0x5D, 0x5D, 0x4B, 0x40, 0x4A],
    ];

    public static int ScreenCode(char c) => c switch
    {
        >= 'a' and <= 'z' => c - 'a' + 1,
        >= 'A' and <= 'Z' => c - 'A' + 1,
        '@' => 0,
        >= ' ' and <= '?' => c,
        '[' => 0x1B,
        ']' => 0x1D,
        '^' => 0x1E,
        '_' => 0x64,
        _ => 0x20,
    };

    /// <summary>Renders <paramref name="control"/> at its own size; <paramref name="focused"/> draws the focus role.</summary>
    public static PetwinCellGrid Render(DesignerControl control, bool focused = false)
    {
        ArgumentNullException.ThrowIfNull(control);
        var cols = Math.Max(1, PetwinGeometry.ToCells(control.Width));
        var rows = Math.Max(1, PetwinGeometry.ToCells(control.Height));
        var grid = new PetwinCellGrid(cols, rows);
        var canvas = new Canvas(grid);
        var enabled = !(bool.TryParse(control.Properties.GetValueOrDefault("enabled"), out var e) && !e);
        var text = control.Text;
        switch (control.WidgetTypeId)
        {
            case PetwinWidgetCatalog.Window:
                DrawWindow(canvas, control, cols, rows);
                break;
            case PetwinWidgetCatalog.MessageBox:
            case PetwinWidgetCatalog.Confirm:
                DrawDialog(canvas, control, cols, rows);
                break;
            case PetwinWidgetCatalog.Label:
                canvas.Text(0, 0, text, cols, enabled ? RText : RDisabled);
                for (var row = 1; row < rows; row++)
                {
                    canvas.Fill(0, row, cols, 1, 0x20, RText);
                }

                break;
            case PetwinWidgetCatalog.Button:
            {
                var role = !enabled ? RDisabled : focused ? RFocus : RButton;
                canvas.Fill(0, 0, cols, rows, 0x20, role);
                var pad = cols > text.Length ? (cols - text.Length) / 2 : 0;
                canvas.Text(pad, rows / 2, text, cols - pad, role);
                break;
            }

            case PetwinWidgetCatalog.Checkbox:
            case PetwinWidgetCatalog.Radio:
            {
                var check = control.WidgetTypeId == PetwinWidgetCatalog.Checkbox;
                var on = bool.TryParse(control.Properties.GetValueOrDefault("checked"), out var c) && c;
                var role = enabled ? RText : RDisabled;
                canvas.Fill(0, 0, cols, rows, 0x20, role);
                var mark = focused ? RFocus : role;
                canvas.Put(0, 0, check ? 0x1B : 0x28, mark);
                canvas.Put(1, 0, on ? (check ? 0x18 : 0x2A) : 0x20, mark);
                canvas.Put(2, 0, check ? 0x1D : 0x29, mark);
                canvas.Text(4, 0, text, Math.Max(cols - 4, 0), role);
                break;
            }

            case PetwinWidgetCatalog.Input:
            {
                var role = enabled ? RInput : RDisabled;
                canvas.Fill(0, 0, cols, rows, 0x20, role);
                canvas.Text(0, 0, text, cols, role);
                break;
            }

            case PetwinWidgetCatalog.Spin:
            {
                var role = !enabled ? RDisabled : focused ? RFocus : RInput;
                var value = Int(control, "value", 0).ToString(CultureInfo.InvariantCulture);
                canvas.Fill(0, 0, cols, rows, 0x20, role);
                canvas.Put(0, 0, 0x3C, role);
                canvas.Put(cols - 1, 0, 0x3E, role);
                canvas.Text(cols > value.Length ? (cols - value.Length) / 2 : 0, 0, value, value.Length, role);
                break;
            }

            case PetwinWidgetCatalog.List:
            {
                var items = Items(control);
                var selected = Int(control, "selected", 0);
                var textWidth = items.Count > rows ? cols - 1 : cols;
                for (var row = 0; row < rows; row++)
                {
                    canvas.Text(0, row, row < items.Count ? items[row] : string.Empty, textWidth, row == selected ? RSelect : RInput);
                }

                if (items.Count > rows && rows > 1)
                {
                    var thumb = selected * (rows - 1) / (items.Count - 1);
                    for (var row = 0; row < rows; row++)
                    {
                        canvas.Put(cols - 1, row, row == thumb ? 0x20 : 0x66, row == thumb ? RBarFill : RBar);
                    }
                }

                break;
            }

            case PetwinWidgetCatalog.Dropdown:
            {
                var items = Items(control);
                var role = !enabled ? RDisabled : focused ? RFocus : RInput;
                var selected = Math.Clamp(Int(control, "selected", 0), 0, Math.Max(items.Count - 1, 0));
                canvas.Text(0, 0, items.Count > 0 ? items[selected] : string.Empty, cols - 1, role);
                canvas.Put(cols - 1, 0, 0x16, role);
                break;
            }

            case PetwinWidgetCatalog.MenuBar:
            {
                canvas.Fill(0, 0, cols, 1, 0x20, RMenu);
                var x = 1;
                var first = true;
                foreach (var line in Items(control))
                {
                    var title = line.Split('=', 2)[0].Trim();
                    if (first && focused)
                    {
                        canvas.Fill(x - 1, 0, title.Length + 2, 1, 0x20, RMenuSel);
                        canvas.Text(x, 0, title, title.Length, RMenuSel);
                    }
                    else
                    {
                        canvas.Text(x, 0, title, title.Length, RMenu);
                    }

                    first = false;
                    x += title.Length + 2;
                }

                break;
            }

            case PetwinWidgetCatalog.Progress:
                DrawProgress(canvas, control, cols, rows);
                break;
            case PetwinWidgetCatalog.Scrollbar:
            {
                var vertical = Bool(control, "vertical");
                var length = vertical ? rows : cols;
                var minimum = Int(control, "minimum", 0);
                var maximum = Int(control, "maximum", 100);
                var value = Int(control, "value", 0);
                var thumb = maximum > minimum && length > 1 ? (value - minimum) * (length - 1) / (maximum - minimum) : 0;
                for (var i = 0; i < length; i++)
                {
                    canvas.Put(vertical ? 0 : i, vertical ? i : 0, i == thumb ? 0x20 : 0x66, i == thumb ? RBarFill : RBar);
                }

                break;
            }

            case PetwinWidgetCatalog.Tabs:
            {
                canvas.Fill(0, 0, cols, 1, 0x20, RWindow);
                var x = 0;
                var selected = Int(control, "selected", 0);
                var index = 0;
                foreach (var title in Items(control))
                {
                    var role = index == selected ? RSelect : RButton;
                    canvas.Fill(x, 0, title.Length + 2, 1, 0x20, role);
                    canvas.Text(x + 1, 0, title, title.Length, role);
                    x += title.Length + 3;
                    index++;
                }

                break;
            }

            case PetwinWidgetCatalog.Status:
                canvas.Fill(0, 0, cols, 1, 0x20, RStatus);
                canvas.Text(1, 0, text, Math.Max(cols - 1, 0), RStatus);
                break;
            case PetwinWidgetCatalog.HRule:
                canvas.Fill(0, 0, cols, 1, 0x40, RFrame);
                break;
            case PetwinWidgetCatalog.VRule:
                canvas.Fill(0, 0, 1, rows, 0x5D, RFrame);
                break;
            case PetwinWidgetCatalog.Panel:
                canvas.Frame(0, 0, cols, rows, Int(control, "frame", 1), RFrame);
                if (text.Length > 0 && cols > 4)
                {
                    canvas.Put(1, 0, 0x20, RFrame);
                    canvas.Text(2, 0, text, cols - 4, RTitle);
                }

                break;
            default:
                canvas.Fill(0, 0, cols, rows, 0x20, RWindow);
                break;
        }

        return grid;
    }

    private static void DrawWindow(Canvas canvas, DesignerControl control, int cols, int rows)
    {
        canvas.Fill(0, 0, cols, rows, 0x20, RWindow);
        var frame = Int(control, "frame", 1);
        if (frame != 0)
        {
            canvas.Frame(0, 0, cols, rows, frame, RFrame);
            if (control.Text.Length > 0 && cols > 6)
            {
                var length = Math.Min(control.Text.Length, cols - 6);
                canvas.Put(2, 0, 0x20, RTitle);
                canvas.Text(3, 0, control.Text, length, RTitle);
                canvas.Put(3 + length, 0, 0x20, RTitle);
            }
        }
    }

    private static void DrawDialog(Canvas canvas, DesignerControl control, int cols, int rows)
    {
        canvas.Fill(0, 0, cols, rows, 0x20, RWindow);
        canvas.Frame(0, 0, cols, rows, 1, RFrame);
        var title = control.Properties.GetValueOrDefault("title") ?? "Message";
        canvas.Text(2, 0, title, Math.Max(cols - 4, 0), RTitle);
        var lines = control.Text.Replace("\\n", "\n", StringComparison.Ordinal).Split('\n');
        for (var i = 0; i < lines.Length && 2 + i < rows - 2; i++)
        {
            canvas.Text(2, 2 + i, lines[i], Math.Max(cols - 4, 0), RText);
        }

        var buttons = control.WidgetTypeId == PetwinWidgetCatalog.Confirm ? new[] { "Yes", "No" } : ["OK"];
        var x = 2;
        for (var i = 0; i < buttons.Length; i++)
        {
            var role = i == 0 ? RFocus : RButton;
            canvas.Fill(x, rows - 2, buttons[i].Length + 4, 1, 0x20, role);
            canvas.Text(x + 2, rows - 2, buttons[i], buttons[i].Length, role);
            x += buttons[i].Length + 7;
        }
    }

    private static void DrawProgress(Canvas canvas, DesignerControl control, int cols, int rows)
    {
        var vertical = Bool(control, "vertical");
        var length = vertical ? rows : cols;
        var maximum = Math.Max(Int(control, "maximum", 100), 1);
        var value = Math.Clamp(Int(control, "value", 50), 0, maximum);
        var half = (int)((long)value * length * 2 / maximum);
        var full = half / 2;
        for (var i = 0; i < length; i++)
        {
            var code = 0x66;
            var role = RBar;
            if (i < full)
            {
                code = 0x20;
                role = RBarFill;
            }
            else if (i == full && (half & 1) == 1 && !vertical)
            {
                code = 0x61;
                role = RBarFill;
            }

            canvas.Put(vertical ? 0 : i, vertical ? rows - 1 - i : 0, code, role);
        }
    }

    private static int Int(DesignerControl control, string property, int fallback) =>
        int.TryParse(control.Properties.GetValueOrDefault(property), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : fallback;

    private static bool Bool(DesignerControl control, string property) =>
        bool.TryParse(control.Properties.GetValueOrDefault(property), out var value) && value;

    private static List<string> Items(DesignerControl control) =>
        (control.Properties.GetValueOrDefault("items") ?? string.Empty)
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

    private sealed class Canvas(PetwinCellGrid grid)
    {
        public void Put(int x, int y, int code, int role)
        {
            if (x < 0 || y < 0 || x >= grid.Cols || y >= grid.Rows)
            {
                return;
            }

            var attribute = PetwinPalette.DefaultTheme[role];
            var reverse = (attribute & 0x80) != 0;
            if ((code & 0x80) != 0)
            {
                reverse = !reverse;
            }

            grid[x, y] = new PetwinCell(code & 0x7F, attribute & 15, reverse);
        }

        public void Fill(int x, int y, int w, int h, int code, int role)
        {
            for (var j = 0; j < h; j++)
            {
                for (var i = 0; i < w; i++)
                {
                    Put(x + i, y + j, code, role);
                }
            }
        }

        public void Text(int x, int y, string text, int width, int role)
        {
            for (var i = 0; i < width; i++)
            {
                Put(x + i, y, i < text.Length ? ScreenCode(text[i]) : 0x20, role);
            }
        }

        public void Frame(int x, int y, int w, int h, int style, int role)
        {
            if (style == 0 || w < 2 || h < 2)
            {
                return;
            }

            var f = Frames[Math.Clamp(style, 0, 3)];
            Put(x, y, f[0], role);
            Put(x + w - 1, y, f[2], role);
            Put(x, y + h - 1, f[5], role);
            Put(x + w - 1, y + h - 1, f[7], role);
            for (var i = 1; i + 1 < w; i++)
            {
                Put(x + i, y, f[1], role);
                Put(x + i, y + h - 1, f[6], role);
            }

            for (var i = 1; i + 1 < h; i++)
            {
                Put(x, y + i, f[3], role);
                Put(x + w - 1, y + i, f[4], role);
            }
        }
    }
}
