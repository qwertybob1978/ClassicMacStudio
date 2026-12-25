using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.App;

/// <summary>
/// The WYSIWYG view of a split screen: the picture part as the VIC-II shows it (the encoded cell colours), the text part
/// with its colours, both borders, the split line (which can be dragged) and a text cursor.
/// </summary>
public sealed class SplitScreenCanvas : FrameworkElement
{
    private const int Border = 16;

    private SplitScreenDocument _document = new();
    private WriteableBitmap? _bitmap;
    private bool _dragSplit, _down;

    public SplitScreenCanvas()
    {
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        Focusable = true;
        FocusVisualStyle = null;
    }

    public double Zoom { get; private set; } = 2;

    /// <summary>The text cursor (column, row) shown in a text part.</summary>
    public (int Column, int Row) TextCursor { get; set; }

    public bool ShowCursor { get; set; }

    public bool ShowGrid { get; set; }

    /// <summary>A pixel was pressed (first) or dragged over; right means the eyedropper.</summary>
    public event Action<int, int, bool, bool>? PixelInput;

    public event Action<int, int>? PixelHover;

    public event Action? SplitDragStarted;

    public event Action<int>? SplitDragged;

    public event Action<char>? CharacterTyped;

    public event Action<Key>? CursorKey;

    public void Show(SplitScreenDocument document)
    {
        _document = document;
        Refresh();
    }

    public void SetZoom(double zoom)
    {
        Zoom = Math.Clamp(zoom, 1, 6);
        InvalidateMeasure();
        InvalidateVisual();
    }

    public static Color Vic(int color)
    {
        var rgb = RetroPalette.Commodore64.Colors[color & 15];
        return Color.FromRgb(rgb.Red, rgb.Green, rgb.Blue);
    }

    public void Refresh()
    {
        _bitmap ??= new WriteableBitmap(SplitScreenDocument.Width, SplitScreenDocument.Height, 96, 96, PixelFormats.Bgr32, null);
        var (matrix, color, bitmap) = _document.Encode();
        var pixels = new int[SplitScreenDocument.Width * SplitScreenDocument.Height];
        for (var row = 0; row < SplitScreenDocument.Rows; row++)
        {
            var part = _document.PartAt(row);
            for (var column = 0; column < SplitScreenDocument.Columns; column++)
            {
                var cell = row * SplitScreenDocument.Columns + column;
                for (var line = 0; line < 8; line++)
                for (var x = 0; x < 8; x++)
                {
                    int shown;
                    if (part.Mode == SplitMode.Text) shown = part.Background;
                    else if (part.Mode == SplitMode.Hires)
                        shown = (bitmap[cell * 8 + line] & (0x80 >> x)) != 0 ? matrix[cell] >> 4 : matrix[cell] & 15;
                    else
                        shown = ((bitmap[cell * 8 + line] >> (6 - (x & 6))) & 3) switch
                        {
                            0 => part.Background,
                            1 => matrix[cell] >> 4,
                            2 => matrix[cell] & 15,
                            _ => color[cell] & 15,
                        };
                    var c = Vic(shown);
                    pixels[(row * 8 + line) * SplitScreenDocument.Width + column * 8 + x] = c.R << 16 | c.G << 8 | c.B;
                }
            }
        }

        _bitmap.WritePixels(new Int32Rect(0, 0, SplitScreenDocument.Width, SplitScreenDocument.Height), pixels, SplitScreenDocument.Width * 4, 0);
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize) =>
        new((SplitScreenDocument.Width + Border * 2) * Zoom, (SplitScreenDocument.Height + Border * 2) * Zoom);

    protected override void OnRender(DrawingContext context)
    {
        var z = Zoom;
        var split = (Border + _document.SplitRow * 8) * z;
        var width = (SplitScreenDocument.Width + Border * 2) * z;
        var height = (SplitScreenDocument.Height + Border * 2) * z;
        context.DrawRectangle(new SolidColorBrush(Vic(_document.Top.Border)), null, new Rect(0, 0, width, split));
        context.DrawRectangle(new SolidColorBrush(Vic(_document.Bottom.Border)), null, new Rect(0, split, width, height - split));
        if (_bitmap is not null)
        {
            context.DrawImage(_bitmap, new Rect(Border * z, Border * z, SplitScreenDocument.Width * z, SplitScreenDocument.Height * z));
        }

        // The text parts use a PC font: the machine shows its own character ROM.
        var face = new Typeface(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        for (var row = 0; row < SplitScreenDocument.Rows; row++)
        {
            if (_document.PartAt(row).Mode != SplitMode.Text) continue;
            for (var column = 0; column < SplitScreenDocument.Columns; column++)
            {
                var character = _document.Text[row][column];
                if (character == ' ') continue;
                var glyph = new FormattedText(character.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    face, 8 * z, new SolidColorBrush(Vic(_document.TextColor(column, row))), dpi);
                context.DrawText(glyph, new Point((Border + column * 8) * z + (8 * z - glyph.Width) / 2, (Border + row * 8) * z + (8 * z - glyph.Height) / 2));
            }
        }

        if (ShowGrid)
        {
            var grid = new Pen(new SolidColorBrush(Color.FromArgb(48, 255, 255, 255)), 1);
            for (var x = 0; x <= SplitScreenDocument.Columns; x++)
                context.DrawLine(grid, new Point((Border + x * 8) * z, Border * z), new Point((Border + x * 8) * z, height - Border * z));
            for (var y = 0; y <= SplitScreenDocument.Rows; y++)
                context.DrawLine(grid, new Point(Border * z, (Border + y * 8) * z), new Point(width - Border * z, (Border + y * 8) * z));
        }

        context.DrawLine(new Pen(Brushes.OrangeRed, 2) { DashStyle = DashStyles.Dash }, new Point(0, split), new Point(width, split));
        if (ShowCursor && _document.PartAt(TextCursor.Row).Mode == SplitMode.Text)
        {
            context.DrawRectangle(null, new Pen(Brushes.White, 1),
                new Rect((Border + TextCursor.Column * 8) * z, (Border + TextCursor.Row * 8) * z, 8 * z, 8 * z));
        }
    }

    private (int X, int Y) At(MouseEventArgs e)
    {
        var p = e.GetPosition(this);
        return ((int)Math.Floor(p.X / Zoom) - Border, (int)Math.Floor(p.Y / Zoom) - Border);
    }

    private static bool Inside((int X, int Y) p) =>
        p is { X: >= 0 and < SplitScreenDocument.Width, Y: >= 0 and < SplitScreenDocument.Height };

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        Focus();
        var at = At(e);
        CaptureMouse();
        if (e.ChangedButton == MouseButton.Left && Math.Abs(at.Y - _document.SplitRow * 8) <= 2)
        {
            _dragSplit = true;
            SplitDragStarted?.Invoke();
        }
        else if (Inside(at))
        {
            _down = true;
            PixelInput?.Invoke(at.X, at.Y, true, e.ChangedButton == MouseButton.Right);
        }

        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var at = At(e);
        Cursor = _dragSplit || Math.Abs(at.Y - _document.SplitRow * 8) <= 2 ? Cursors.SizeNS : Cursors.Pen;
        if (_dragSplit) SplitDragged?.Invoke(Math.Clamp((at.Y + 4) / 8, 1, SplitScreenDocument.Rows - 1));
        else if (Inside(at))
        {
            PixelHover?.Invoke(at.X, at.Y);
            if (_down && e.LeftButton == MouseButtonState.Pressed) PixelInput?.Invoke(at.X, at.Y, false, false);
        }
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        _down = _dragSplit = false;
        ReleaseMouseCapture();
    }

    protected override void OnTextInput(TextCompositionEventArgs e)
    {
        foreach (var character in e.Text)
        {
            if (character is >= ' ' and <= '~') CharacterTyped?.Invoke(character);
        }

        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) return;
        if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down or Key.Back or Key.Delete or Key.Return or Key.Space)
        {
            CursorKey?.Invoke(e.Key);
            e.Handled = true;
        }
    }
}
