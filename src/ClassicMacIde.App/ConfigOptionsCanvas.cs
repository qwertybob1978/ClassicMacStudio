
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.App;

internal sealed class ConfigOptionsCanvas : FrameworkElement
{
    internal IReadOnlyList<ConfigSetting> Settings { get; set; } = [];
    internal CharsetDocument? Charset { get; set; }

    protected override void OnRender(DrawingContext dc)
    {
        var background = (Brush)FindResource("Theme.Surface");
        var foreground = (Brush)FindResource("Theme.WindowText");
        dc.DrawRectangle(background, new Pen((Brush)FindResource("Theme.SurfaceBorder"), 1), new Rect(0, 0, ActualWidth, ActualHeight));
        var lines = new List<string> { "Options", "" };
        foreach (var s in Settings.Take(10))
        {
            var value = s.Type switch
            {
                "choice" when s.Default.Value >= 0 && s.Default.Value < s.Values.Count => s.Values[s.Default.Value],
                "bool" => s.Default.Value != 0 ? "On" : "Off",
                _ => s.Default.Value.ToString(CultureInfo.InvariantCulture),
            };
            var label = s.Label[..Math.Min(s.Label.Length, 17)];
            lines.Add((lines.Count == 2 ? "> " : "  ") + label + ": " + value[..Math.Min(value.Length, 9)]);
        }
        lines.Add("Enter apply  Esc cancel");
        var size = Math.Max(1, Math.Min((ActualHeight - 14) / lines.Count / 8, (ActualWidth - 14) / 32 / 8));
        for (var y = 0; y < lines.Count; y++)
        {
            var text = lines[y];
            for (var x = 0; x < text.Length; x++)
            {
                var p = new Point(7 + x * 8 * size, 7 + y * 8 * size);
                var glyph = Charset is { } charset ? text[x] - charset.First : -1;
                if (Charset is { } art && glyph >= 0 && glyph < art.Count && art.GetGlyph(glyph).Any(b => b != 0))
                {
                    for (var gy = 0; gy < 8; gy++)
                    for (var gx = 0; gx < art.PixelWidth; gx++)
                        if (art.GetPixel(glyph, gx, gy) != 0)
                            dc.DrawRectangle(foreground, null, new Rect(p.X + gx * size, p.Y + gy * size, size, size));
                }
                else dc.DrawText(new FormattedText(text[x].ToString(), CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                    new Typeface("Consolas"), 8 * size, foreground, VisualTreeHelper.GetDpi(this).PixelsPerDip), p);
            }
        }
    }
}
