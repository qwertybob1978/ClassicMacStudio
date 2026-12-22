namespace ClassicMacIde.Core.Platforms.Source.Gfxwin;

/// <summary>A rendered widget: one byte per pixel (1 = ink, 0 = paper) plus the ink and paper colours (0xRRGGBB).</summary>
public sealed class GfxWinImage(int width, int height, int ink, int paper)
{
    public int Width { get; } = width;

    public int Height { get; } = height;

    public int Ink { get; } = ink;

    public int Paper { get; } = paper;

    public byte[] Pixels { get; } = new byte[width * height];

    public byte this[int x, int y]
    {
        get => x < 0 || y < 0 || x >= Width || y >= Height ? (byte)0 : Pixels[y * Width + x];
        set
        {
            if (x >= 0 && y >= 0 && x < Width && y < Height)
            {
                Pixels[y * Width + x] = value;
            }
        }
    }

    public string ToText() =>
        string.Join('\n', Enumerable.Range(0, Height).Select(y => new string(Enumerable.Range(0, Width).Select(x => this[x, y] == 1 ? '#' : '.').ToArray())));
}

/// <summary>The VIC-II colours (a commonly published measured palette) and the gfxwin colour roles.</summary>
public static class GfxWinPalette
{
    public static IReadOnlyList<int> Vic { get; } =
    [
        0x000000, 0xFFFFFF, 0x68372B, 0x70A4B2, 0x6F3D86, 0x588D43, 0x352879, 0xB8C76F,
        0x6F4F25, 0x433900, 0x9A6759, 0x444444, 0x6C6C6C, 0x9AD284, 0x6C5EB5, 0x959595,
    ];

    public const int Black = 0, White = 1, Blue = 6, LightBlue = 14, LightGrey = 15;
}

/// <summary>
/// Draws a gfxwin widget into a one-bit picture with the same font, icons and shapes the C runtime uses, for the form
/// designer's preview and for the text-fits-widget tests.
/// </summary>
public static class GfxWinRenderer
{
    public static GfxWinImage Render(DesignerControl control)
    {
        var width = (int)control.Width;
        var height = (int)control.Height;
        var (ink, paper) = Colors(control.WidgetTypeId);
        var image = new GfxWinImage(width, height, ink, paper);
        var disabled = control.Properties.GetValueOrDefault("enabled") == "false";
        var text = control.Text;
        var textY = (height - 7) / 2;
        switch (control.WidgetTypeId)
        {
            case GfxWinWidgetCatalog.Window:
                Fill(image, 0, 0, width, GfxWinGeometry.TitleBarHeight);
                Rect(image, 0, 0, width, height);
                if (control.Properties.GetValueOrDefault("shadow") != "false")
                {
                    Fill(image, width - 2, 0, 1, height);
                    Fill(image, 0, height - 2, width, 1);
                }

                TextCentered(image, 2, 4, width - 4, text, true, false);
                break;
            case GfxWinWidgetCatalog.Label:
                Text(image, 0, textY, text, width, false, disabled);
                break;
            case GfxWinWidgetCatalog.Button:
                RoundRect(image, 0, 0, width, height);
                TextCentered(image, 3, textY, width - 6, text, false, disabled);
                break;
            case GfxWinWidgetCatalog.Checkbox:
            case GfxWinWidgetCatalog.Radio:
                CheckMark(image, 0, (height - 9) / 2, control.Properties.GetValueOrDefault("checked") == "true", control.WidgetTypeId == GfxWinWidgetCatalog.Radio);
                Text(image, 14, textY, text, width - 14, false, disabled);
                break;
            case GfxWinWidgetCatalog.Input:
                Rect(image, 0, 0, width, height);
                Text(image, 4, textY, Tail(text, width - 12), width - 8, false, disabled);
                break;
            case GfxWinWidgetCatalog.List:
            {
                Rect(image, 0, 0, width, height);
                var items = GfxWinLayout.Lines(control, "items");
                var rows = (height - 4) / 8;
                var selected = int.TryParse(control.Properties.GetValueOrDefault("selected"), out var value) ? value : 0;
                var scroll = items.Count > rows ? 6 : 0;
                for (var row = 0; row < rows && row < items.Count; row++)
                {
                    var y = 2 + row * 8;
                    if (row == selected)
                    {
                        Fill(image, 2, y, width - 4 - scroll, 8);
                    }

                    Text(image, 4, y, items[row], width - 10 - scroll, row == selected, disabled);
                }

                if (scroll > 0)
                {
                    Fill(image, width - 6, 2, 1, height - 4);
                    Fill(image, width - 5, 4, 3, Math.Max(4, (height - 8) * rows / items.Count));
                }

                break;
            }

            case GfxWinWidgetCatalog.Dropdown:
            {
                Rect(image, 0, 0, width, height);
                Fill(image, width - 14, 0, 1, height);
                for (var i = 0; i < 4; i++)
                {
                    Fill(image, width - 11 + i, height / 2 - 1 + i, 7 - 2 * i, 1);
                }

                var items = GfxWinLayout.Lines(control, "items");
                var selected = int.TryParse(control.Properties.GetValueOrDefault("selected"), out var value) ? value : 0;
                if (items.Count > 0)
                {
                    Text(image, 4, textY, items[Math.Clamp(selected, 0, items.Count - 1)], width - 20, false, disabled);
                }

                break;
            }

            case GfxWinWidgetCatalog.Slider:
            {
                Fill(image, 4, height / 2 - 1, width - 8, 2);
                var min = Prop(control, "minimum", 0);
                var max = Prop(control, "maximum", 100);
                var value = Math.Clamp(Prop(control, "value", 50), min, max);
                var thumb = max > min ? (value - min) * (width - 15) / (max - min) : 0;
                Clear(image, 4 + thumb, 2, 7, height - 4);
                Rect(image, 4 + thumb, 2, 7, height - 4);
                break;
            }

            case GfxWinWidgetCatalog.Progress:
            {
                Rect(image, 0, 0, width, height);
                var max = Math.Max(Prop(control, "maximum", 100), 1);
                var value = Math.Clamp(Prop(control, "value", 50), 0, max);
                Fill(image, 2, 2, (width - 4) * value / max, height - 4);
                break;
            }

            case GfxWinWidgetCatalog.MenuBar:
            {
                Fill(image, 0, height - 1, width, 1);
                var x = 4;
                foreach (var (title, _) in GfxWinLayout.Menus(control))
                {
                    Text(image, x + 6, textY, title, width, false, false);
                    x += GfxWinAssets.TextWidth(title) + 12;
                }

                break;
            }

            case GfxWinWidgetCatalog.Status:
                Fill(image, 0, 0, width, 1);
                Text(image, 4, (height - 7) / 2 + 1, text, width - 8, false, false);
                break;
            case GfxWinWidgetCatalog.HRule:
                Fill(image, 0, height / 2, width, 1);
                break;
            case GfxWinWidgetCatalog.Panel:
            {
                Rect(image, 0, 3, width, height - 3);
                var textWidth = GfxWinAssets.TextWidth(text);
                if (textWidth > 0)
                {
                    Clear(image, 6, 0, textWidth + 6, 8);
                    Text(image, 9, 0, text, width - 12, false, false);
                }

                break;
            }

            case GfxWinWidgetCatalog.Icon:
            {
                var art = GfxWinAssets.Icons[Math.Clamp(Prop(control, "icon", 2), 0, GfxWinAssets.IconCount - 1)];
                var left = (width - 16) / 2;
                for (var row = 0; row < 16; row++)
                {
                    for (var column = 0; column < 16; column++)
                    {
                        image[left + column, 2 + row] = (byte)(art[row][column] == 'X' ? 1 : 0);
                    }
                }

                TextCentered(image, 0, height - 8, width, text, false, disabled);
                break;
            }

            case GfxWinWidgetCatalog.MessageBox:
            case GfxWinWidgetCatalog.Confirm:
            {
                Fill(image, 0, 0, width, GfxWinGeometry.TitleBarHeight);
                Rect(image, 0, 0, width, height);
                Fill(image, width - 2, 0, 1, height);
                Fill(image, 0, height - 2, width, 1);
                TextCentered(image, 2, 4, width - 4, control.Properties.GetValueOrDefault("title") ?? "Message", true, false);
                var line = 0;
                foreach (var part in text.Replace("\\n", "\n", StringComparison.Ordinal).Split('\n'))
                {
                    Text(image, 16, 24 + line++ * 8, part, width - 32, false, false);
                }

                var buttons = control.WidgetTypeId == GfxWinWidgetCatalog.Confirm ? new[] { "Yes", "No" } : ["OK"];
                for (var i = 0; i < buttons.Length; i++)
                {
                    var x = width / 2 - (buttons.Length == 2 ? 48 : 20) + i * 56;
                    RoundRect(image, x, height - 24, 40, 16);
                    TextCentered(image, x + 3, height - 24 + 4, 34, buttons[i], false, false);
                }

                break;
            }
        }

        return image;
    }

    private static (int Ink, int Paper) Colors(string type)
    {
        var vic = GfxWinPalette.Vic;
        return type switch
        {
            GfxWinWidgetCatalog.Window or GfxWinWidgetCatalog.MessageBox or GfxWinWidgetCatalog.Confirm => (vic[GfxWinPalette.Blue], vic[GfxWinPalette.White]),
            GfxWinWidgetCatalog.Button or GfxWinWidgetCatalog.MenuBar or GfxWinWidgetCatalog.Status => (vic[GfxWinPalette.Black], vic[GfxWinPalette.LightGrey]),
            _ => (vic[GfxWinPalette.Black], vic[GfxWinPalette.White]),
        };
    }

    private static int Prop(DesignerControl control, string name, int fallback) =>
        int.TryParse(control.Properties.GetValueOrDefault(name), out var value) ? value : fallback;

    private static string Tail(string text, int maxWidth)
    {
        while (text.Length > 0 && GfxWinAssets.TextWidth(text) > maxWidth)
        {
            text = text[1..];
        }

        return text;
    }

    private static void Fill(GfxWinImage image, int x, int y, int w, int h)
    {
        for (var row = y; row < y + h; row++)
        {
            for (var column = x; column < x + w; column++)
            {
                image[column, row] = 1;
            }
        }
    }

    private static void Clear(GfxWinImage image, int x, int y, int w, int h)
    {
        for (var row = y; row < y + h; row++)
        {
            for (var column = x; column < x + w; column++)
            {
                image[column, row] = 0;
            }
        }
    }

    private static void Rect(GfxWinImage image, int x, int y, int w, int h)
    {
        Fill(image, x, y, w, 1);
        Fill(image, x, y + h - 1, w, 1);
        Fill(image, x, y, 1, h);
        Fill(image, x + w - 1, y, 1, h);
    }

    private static void RoundRect(GfxWinImage image, int x, int y, int w, int h)
    {
        Fill(image, x + 1, y, w - 2, 1);
        Fill(image, x + 1, y + h - 1, w - 2, 1);
        Fill(image, x, y + 1, 1, h - 2);
        Fill(image, x + w - 1, y + 1, 1, h - 2);
    }

    private static void CheckMark(GfxWinImage image, int x, int y, bool on, bool round)
    {
        int[] ring = [0x07C, 0x082, 0x101, 0x101, 0x101, 0x101, 0x101, 0x082, 0x07C];
        for (var row = 0; row < 9; row++)
        {
            var value = round ? ring[row] : row is 0 or 8 ? 0x1FF : 0x101;
            if (on)
            {
                if (round)
                {
                    if (row is >= 3 and <= 5)
                    {
                        value |= 0x038;
                    }
                }
                else if (row is >= 2 and <= 6)
                {
                    value |= (1 << (8 - row)) | (1 << row);
                }
            }

            for (var column = 0; column < 9; column++)
            {
                image[x + column, y + row] = (byte)((value >> (8 - column)) & 1);
            }
        }
    }

    /// <summary>Draws text opaque; <paramref name="inverse"/> draws paper on ink (as on a title bar).</summary>
    private static void Text(GfxWinImage image, int x, int y, string text, int maxWidth, bool inverse, bool dim)
    {
        var x0 = x;
        foreach (var character in text)
        {
            var (first, width) = GfxWinAssets.GlyphExtent(character);
            if (x - x0 + width > maxWidth)
            {
                break;
            }

            var glyph = GfxWinAssets.Font[GfxWinAssets.GlyphIndex(character)];
            for (var row = 0; row < GfxWinAssets.GlyphRows; row++)
            {
                for (var column = 0; column <= width; column++)
                {
                    var set = column < width && ((glyph[first + column] >> row) & 1) == 1;
                    if (dim && ((x + column + row) & 1) == 0)
                    {
                        set = false;
                    }

                    image[x + column, y + row] = (byte)(set ^ inverse ? 1 : 0);
                }
            }

            x += width + 1;
        }
    }

    private static void TextCentered(GfxWinImage image, int x, int y, int width, string text, bool inverse, bool dim)
    {
        var textWidth = GfxWinAssets.TextWidth(text);
        Text(image, textWidth >= width ? x : x + (width - textWidth) / 2, y, text, width, inverse, dim);
    }
}
