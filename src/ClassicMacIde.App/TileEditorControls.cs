using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.App;

/// <summary>Reuses a frozen image of each tile instead of drawing each pixel for every placement.</summary>
internal sealed class TileDrawing
{
    private readonly Dictionary<int, BitmapSource> _images = [];
    private RetroPalette _palette = RetroPalette.GrayRamp(2);

    public RetroPalette Palette
    {
        set
        {
            _palette = value;
            Clear();
        }
    }

    public void Clear() => _images.Clear();

    public void InvalidateTile(int index) => _images.Remove(index);

    public void Draw(DrawingContext context, TileSet tiles, int index, double left, double top, double scale)
    {
        if (index < 0 || index >= tiles.Count)
        {
            return;
        }

        if (!_images.TryGetValue(index, out var image))
        {
            var tile = tiles[index];
            var pixels = new int[tile.Width * tile.Height];
            for (var y = 0; y < tile.Height; y++)
            {
                for (var x = 0; x < tile.Width; x++)
                {
                    var color = _palette.Colors[Math.Min(tile.Get(x, y), _palette.Colors.Count - 1)];
                    pixels[(y * tile.Width) + x] = (color.Red << 16) | (color.Green << 8) | color.Blue;
                }
            }

            image = BitmapSource.Create(tile.Width, tile.Height, 96, 96, PixelFormats.Bgr32, null, pixels, tile.Width * sizeof(int));
            image.Freeze();
            _images.Add(index, image);
        }

        context.DrawImage(image, new Rect(left, top, TileDrawWidth(tiles, scale), tiles.TileHeight * scale));
    }

    /// <summary>Multicolor tiles (4 wide) have double-wide pixels.</summary>
    public static double TileDrawWidth(TileSet tiles, double scale) => tiles.TileWidth * (tiles.TileWidth == 4 ? 2 : 1) * scale;
}

/// <summary>Shows every tile of a set in a grid; clicking selects the tile to edit and to paint with.</summary>
public sealed class TileStripControl : FrameworkElement
{
    private TileSet _tiles = new(8, 8, 2, 1);
    private readonly TileDrawing _drawing = new();

    public TileStripControl() => RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);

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
            _drawing.Clear();
            Selected = Math.Min(Selected, value.Count - 1);
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    public RetroPalette Palette
    {
        set
        {
            _drawing.Palette = value;
            InvalidateVisual();
        }
    }

    internal void InvalidateTile(int index)
    {
        _drawing.InvalidateTile(index);
        InvalidateVisual();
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
            _drawing.Draw(drawingContext, _tiles, index, left + 1, top + 1, Scale);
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
    private readonly TileDrawing _drawing = new();

    public TileMapControl() => RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);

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
            _drawing.Clear();
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    public RetroPalette Palette
    {
        set
        {
            _drawing.Palette = value;
            InvalidateVisual();
        }
    }

    internal void InvalidateTile(int index)
    {
        _drawing.InvalidateTile(index);
        InvalidateVisual();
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
                _drawing.Draw(drawingContext, _tiles, _map.Get(column, row), column * CellWidth, row * CellHeight, Scale);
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
