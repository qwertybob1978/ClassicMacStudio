using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.App;

internal static class TileDrawing
{
    public static Brush[] Brushes(RetroPalette palette) =>
        palette.Colors.Select(color => (Brush)new SolidColorBrush(Color.FromRgb(color.Red, color.Green, color.Blue))).ToArray();

    /// <summary>Draws one tile; multicolor tiles (4 wide) have double wide pixels like the hardware.</summary>
    public static void Draw(DrawingContext context, TileSet tiles, int index, Brush[] brushes, double left, double top, double scale)
    {
        if (index < 0 || index >= tiles.Count)
        {
            return;
        }

        var xScale = tiles.TileWidth == 4 ? 2 : 1;
        for (var y = 0; y < tiles.TileHeight; y++)
        {
            for (var x = 0; x < tiles.TileWidth; x++)
            {
                var color = Math.Min(tiles[index].Get(x, y), brushes.Length - 1);
                context.DrawRectangle(brushes[color], null, new Rect(left + (x * xScale * scale), top + (y * scale), xScale * scale, scale));
            }
        }
    }

    public static double TileDrawWidth(TileSet tiles, double scale) => tiles.TileWidth * (tiles.TileWidth == 4 ? 2 : 1) * scale;
}

/// <summary>Shows every tile of a set in a grid; clicking selects the tile to edit and to paint with.</summary>
public sealed class TileStripControl : FrameworkElement
{
    private TileSet _tiles = new(8, 8, 2, 1);
    private Brush[] _brushes = TileDrawing.Brushes(RetroPalette.GrayRamp(2));

    public event EventHandler? SelectionChanged;

    public int Columns { get; set; } = 16;

    public double Scale { get; set; } = 3;

    public int Selected { get; private set; }

    public TileSet Tiles
    {
        get => _tiles;
        set
        {
            _tiles = value;
            Selected = Math.Min(Selected, value.Count - 1);
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    public RetroPalette Palette
    {
        set
        {
            _brushes = TileDrawing.Brushes(value);
            InvalidateVisual();
        }
    }

    private double CellWidth => TileDrawing.TileDrawWidth(_tiles, Scale) + 2;

    private double CellHeight => (_tiles.TileHeight * Scale) + 2;

    public void Select(int index)
    {
        Selected = Math.Clamp(index, 0, _tiles.Count - 1);
        InvalidateVisual();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override Size MeasureOverride(Size availableSize) =>
        new(Columns * CellWidth, Math.Ceiling(_tiles.Count / (double)Columns) * CellHeight);

    protected override void OnRender(DrawingContext drawingContext)
    {
        drawingContext.DrawRectangle(System.Windows.Media.Brushes.Black, null, new Rect(RenderSize));
        var selection = new Pen(System.Windows.Media.Brushes.Yellow, 1.5);
        for (var index = 0; index < _tiles.Count; index++)
        {
            var left = (index % Columns) * CellWidth;
            var top = (index / Columns) * CellHeight;
            TileDrawing.Draw(drawingContext, _tiles, index, _brushes, left + 1, top + 1, Scale);
            if (index == Selected)
            {
                drawingContext.DrawRectangle(null, selection, new Rect(left, top, CellWidth, CellHeight));
            }
        }
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        var position = e.GetPosition(this);
        var index = ((int)(position.Y / CellHeight) * Columns) + (int)(position.X / CellWidth);
        if (position.X >= 0 && position.Y >= 0 && index < _tiles.Count && position.X / CellWidth < Columns)
        {
            Select(index);
        }
    }
}

/// <summary>Paints tiles into a <see cref="TileMap"/>: left button paints the selected tile, right button erases (tile 0).</summary>
public sealed class TileMapControl : FrameworkElement
{
    private TileMap _map = new(40, 25);
    private TileSet _tiles = new(8, 8, 2, 1);
    private Brush[] _brushes = TileDrawing.Brushes(RetroPalette.GrayRamp(2));

    public event EventHandler? MapChanged;

    public double Scale { get; set; } = 2;

    public int SelectedTile { get; set; }

    public bool FillMode { get; set; }

    public TileMap Map
    {
        get => _map;
        set
        {
            _map = value;
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    public TileSet Tiles
    {
        get => _tiles;
        set
        {
            _tiles = value;
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    public RetroPalette Palette
    {
        set
        {
            _brushes = TileDrawing.Brushes(value);
            InvalidateVisual();
        }
    }

    private double CellWidth => TileDrawing.TileDrawWidth(_tiles, Scale);

    private double CellHeight => _tiles.TileHeight * Scale;

    protected override Size MeasureOverride(Size availableSize) => new(_map.Columns * CellWidth, _map.Rows * CellHeight);

    protected override void OnRender(DrawingContext drawingContext)
    {
        drawingContext.DrawRectangle(System.Windows.Media.Brushes.Black, null, new Rect(RenderSize));
        for (var row = 0; row < _map.Rows; row++)
        {
            for (var column = 0; column < _map.Columns; column++)
            {
                TileDrawing.Draw(drawingContext, _tiles, _map.Get(column, row), _brushes, column * CellWidth, row * CellHeight, Scale);
            }
        }
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        CaptureMouse();
        Apply(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsMouseCaptured && !FillMode)
        {
            Apply(e);
        }
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        ReleaseMouseCapture();
    }

    private void Apply(MouseEventArgs e)
    {
        var position = e.GetPosition(this);
        var column = (int)(position.X / CellWidth);
        var row = (int)(position.Y / CellHeight);
        if (position.X < 0 || position.Y < 0 || column >= _map.Columns || row >= _map.Rows)
        {
            return;
        }

        var tile = e.RightButton == MouseButtonState.Pressed ? 0 : SelectedTile;
        if (FillMode)
        {
            _map.FloodFill(column, row, tile);
        }
        else if (_map.Get(column, row) == tile)
        {
            return;
        }
        else
        {
            _map.Set(column, row, tile);
        }

        InvalidateVisual();
        MapChanged?.Invoke(this, EventArgs.Empty);
    }
}
