using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms.Source.Petwin;

namespace ClassicMacIde.App;

/// <summary>
/// Designer preview of petwin (C64/C128 text-cell) widgets: each widget is drawn as 8 x 8 pixel character cells
/// with self-drawn PETSCII-style glyphs (lines, corners, blocks, shades) and the UI's monospaced font for letters.
/// No Commodore font or ROM data is used.
/// </summary>
public partial class MainWindow
{
    /// <summary>The desktop colour of the petwin theme (VIC-II blue) behind the form.</summary>
    private static readonly Brush PetwinDesktopBrush = new SolidColorBrush(
        Color.FromRgb((byte)(PetwinPalette.Vic[PetwinPalette.Blue] >> 16), (byte)(PetwinPalette.Vic[PetwinPalette.Blue] >> 8), (byte)PetwinPalette.Vic[PetwinPalette.Blue]));

    private static FrameworkElement CreatePetwinPreview(DesignerControl model) =>
        new PetwinCellElement(PetwinCellRenderer.Render(model));

    /// <summary>The C64 designer works on the 8 x 8 character grid: grid spacing 8 with snapping on.</summary>
    private void ApplyPetwinGrid()
    {
        if (AssetPlatformId != "c64" || GridSpacingSelector is null || SnapToGridToggle is null)
        {
            return;
        }

        GridSpacingSelector.Text = PetwinGeometry.CellSize.ToString(CultureInfo.InvariantCulture);
        SnapToGridToggle.IsChecked = true;
        UpdateGridAppearance();
    }

    private sealed class PetwinCellElement : FrameworkElement
    {
        private const double Cell = PetwinGeometry.CellSize;
        private static readonly Typeface Face = new("Consolas");
        private static readonly Brush[] Palette = PetwinPalette.Vic
            .Select(rgb => (Brush)new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)))
            .ToArray();

        private readonly PetwinCellGrid _grid;

        public PetwinCellElement(PetwinCellGrid grid)
        {
            _grid = grid;
            Width = grid.Cols * Cell;
            Height = grid.Rows * Cell;
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;
            RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
        }

        protected override void OnRender(DrawingContext dc)
        {
            var background = Palette[PetwinPalette.Blue];
            for (var y = 0; y < _grid.Rows; y++)
            {
                for (var x = 0; x < _grid.Cols; x++)
                {
                    var cell = _grid[x, y];
                    var area = new Rect(x * Cell, y * Cell, Cell, Cell);
                    var foreground = Palette[cell.Colour];
                    var paper = cell.Reverse ? foreground : background;
                    var ink = cell.Reverse ? background : foreground;
                    dc.DrawRectangle(paper, null, area);
                    DrawGlyph(dc, cell.Code, area, ink);
                }
            }
        }

        private static void DrawGlyph(DrawingContext dc, int code, Rect a, Brush ink)
        {
            double cx = a.X + 3, cy = a.Y + 3;      // the 1 px line position inside the cell
            switch (code)
            {
                case 0x20:
                    return;
                case 0x40:
                    dc.DrawRectangle(ink, null, new Rect(a.X, cy, Cell, 1));
                    return;
                case 0x5D:
                    dc.DrawRectangle(ink, null, new Rect(cx, a.Y, 1, Cell));
                    return;
                case 0x70:
                case 0x55:
                    Corner(dc, ink, a, cx, cy, right: true, down: true, round: code == 0x55);
                    return;
                case 0x6E:
                case 0x49:
                    Corner(dc, ink, a, cx, cy, right: false, down: true, round: code == 0x49);
                    return;
                case 0x6D:
                case 0x4B:
                    Corner(dc, ink, a, cx, cy, right: true, down: false, round: code == 0x4B);
                    return;
                case 0x7D:
                case 0x4A:
                    Corner(dc, ink, a, cx, cy, right: false, down: false, round: code == 0x4A);
                    return;
                case 0x60:
                    dc.DrawRectangle(ink, null, a);
                    return;
                case 0x61:
                    dc.DrawRectangle(ink, null, new Rect(a.X, a.Y, 4, Cell));
                    return;
                case 0x62:
                    dc.DrawRectangle(ink, null, new Rect(a.X, a.Y + 4, Cell, 4));
                    return;
                case 0x66:
                    for (var py = 0; py < 8; py++)
                    {
                        for (var px = (py & 1); px < 8; px += 2)
                        {
                            dc.DrawRectangle(ink, null, new Rect(a.X + px, a.Y + py, 1, 1));
                        }
                    }

                    return;
            }

            var letter = code switch
            {
                >= 1 and <= 26 => ((char)('A' + code - 1)).ToString(),
                0x00 => "@",
                0x1B => "[",
                0x1D => "]",
                0x1E => "^",
                >= 0x20 and <= 0x3F => ((char)code).ToString(),
                _ => null,
            };
            if (letter is null)
            {
                dc.DrawRectangle(ink, null, new Rect(a.X + 2, a.Y + 2, 4, 4));
                return;
            }

            var text = new FormattedText(
                letter, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, 10, ink, 1.0);
            dc.PushTransform(new TranslateTransform(a.X, a.Y));
            dc.PushTransform(new ScaleTransform(7.0 / Math.Max(text.WidthIncludingTrailingWhitespace, 1), 8.0 / Math.Max(text.Height, 1)));
            dc.DrawText(text, new Point(0, 0));
            dc.Pop();
            dc.Pop();
        }

        private static void Corner(DrawingContext dc, Brush ink, Rect a, double cx, double cy, bool right, bool down, bool round)
        {
            // horizontal arm toward the open side, vertical arm toward the open side; rounded corners cut the joint
            var hx = right ? cx + (round ? 1 : 0) : a.X;
            var hw = right ? a.Right - hx : cx + 1 - a.X - (round ? 1 : 0);
            dc.DrawRectangle(ink, null, new Rect(hx, cy, hw, 1));
            var vy = down ? cy + (round ? 1 : 0) : a.Y;
            var vh = down ? a.Bottom - vy : cy + 1 - a.Y - (round ? 1 : 0);
            dc.DrawRectangle(ink, null, new Rect(cx, vy, 1, vh));
            if (round)
            {
                dc.DrawRectangle(ink, null, new Rect(right ? cx + 1 : cx - 1, down ? cy + 1 : cy - 1, 1, 1));
            }
        }
    }
}
