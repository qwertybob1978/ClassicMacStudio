using System.Globalization;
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
    private readonly Dictionary<(int Index, int X, int Y), BitmapSource> _images = [];
    private Func<byte, int, int, bool>? _dither;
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

    public Func<byte, int, int, bool>? Dither
    {
        get => _dither;
        set { _dither = value; Clear(); }
    }

    public void InvalidateTile(int index)
    {
        foreach (var key in _images.Keys.Where(key => key.Index == index).ToArray()) _images.Remove(key);
    }

    public void Draw(DrawingContext context, TileSet tiles, int index, double left, double top, double scale, int pixelX = 0, int pixelY = 0, Rect? bounds = null)
    {
        if (index < 0 || index >= tiles.Count)
        {
            return;
        }

        var key = (index, _dither is null ? 0 : pixelX & 3, _dither is null ? 0 : pixelY & 3);
        if (!_images.TryGetValue(key, out var image))
        {
            var tile = tiles[index];
            var pixels = new int[tile.Width * tile.Height];
            for (var y = 0; y < tile.Height; y++)
            {
                for (var x = 0; x < tile.Width; x++)
                {
                    var color = _palette.Colors[Math.Min(tile.Get(x, y), _palette.Colors.Count - 1)];
                    pixels[(y * tile.Width) + x] = _dither is { } dither
                        ? (dither(tile.Get(x, y), pixelX + x, pixelY + y) ? 0xffffff : 0)
                        : (color.Red << 16) | (color.Green << 8) | color.Blue;
                }
            }

            image = BitmapSource.Create(tile.Width, tile.Height, 96, 96, PixelFormats.Bgr32, null, pixels, tile.Width * sizeof(int));
            image.Freeze();
            _images.Add(key, image);
        }

        context.DrawImage(image, bounds ?? new Rect(left, top, TileDrawWidth(tiles, scale), tiles.TileHeight * scale));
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

    public int Columns { get; set; } = 4;

    public event Action<int, int>? ReorderRequested;
    public Func<int, string> NameOf { get; set; } = _ => "";
    public Func<int, string>? UsageOf { get; set; }
    private readonly HashSet<int> _selectedTiles = [0];
    public bool AllowMultiple { get; set; }
    public IReadOnlyCollection<int> SelectedTiles => _selectedTiles;
    private int _dragIndex = -1;
    private Point _dragStart;
    public string Search { get; set; } = "";
    private int[] VisibleTiles => Enumerable.Range(0, _tiles.Count)
        .Where(i => $"{i} {NameOf(i)}".Contains(Search, StringComparison.OrdinalIgnoreCase)).ToArray();

    public void Refresh() { InvalidateMeasure(); InvalidateVisual(); }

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
            _selectedTiles.RemoveWhere(index => index >= value.Count);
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

    private double CellWidth => Math.Max(64, TileDrawing.TileDrawWidth(_tiles, Scale) + 4);

    private double CellHeight => (_tiles.TileHeight * Scale) + 31;

    public void Select(int index)
    {
        Selected = Math.Clamp(index, 0, _tiles.Count - 1);
        _selectedTiles.Clear();
        _selectedTiles.Add(Selected);
        InvalidateVisual();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override Size MeasureOverride(Size availableSize) =>
        new(Columns * CellWidth, Math.Ceiling(VisibleTiles.Length / (double)Columns) * CellHeight);

    protected override void OnRender(DrawingContext drawingContext)
    {
        drawingContext.DrawRectangle(System.Windows.Media.Brushes.Black, null, new Rect(RenderSize));
        var selection = new Pen(System.Windows.Media.Brushes.Yellow, 1.5);
        var visible = VisibleTiles;
        for (var slot = 0; slot < visible.Length; slot++)
        {
            var index = visible[slot];
            var left = (slot % Columns) * CellWidth;
            var top = (slot / Columns) * CellHeight;
            _drawing.Draw(drawingContext, _tiles, index, left + 1, top + 1, Scale);
            var label = new FormattedText($"{index}\n{NameOf(index)}", CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, new Typeface("Segoe UI"), 10, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip)
            { MaxTextWidth = CellWidth - 4, MaxLineCount = 2, Trimming = TextTrimming.CharacterEllipsis };
            drawingContext.DrawText(label, new Point(left + 2, top + _tiles.TileHeight * Scale + 2));
            if (_selectedTiles.Contains(index))
            {
                drawingContext.DrawRectangle(null, selection, new Rect(left, top, CellWidth, CellHeight));
            }
        }
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        _dragStart = e.GetPosition(this);
        _dragIndex = Hit(_dragStart);
        if (_dragIndex < 0) return;
        if (AllowMultiple && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            if (!_selectedTiles.Add(_dragIndex) && _selectedTiles.Count > 1) _selectedTiles.Remove(_dragIndex);
            Selected = _selectedTiles.Contains(_dragIndex) ? _dragIndex : _selectedTiles.First();
            InvalidateVisual();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
            return;
        }
        if (!AllowMultiple || !_selectedTiles.Contains(_dragIndex)) Select(_dragIndex);
        if (ReorderRequested is not null && e.ChangedButton == MouseButton.Left) CaptureMouse();
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        if (!IsMouseCaptured) return;
        ReleaseMouseCapture();
        var position = e.GetPosition(this);
        var target = Hit(position);
        if (target >= 0 && target != _dragIndex && (position - _dragStart).Length >= 4)
            ReorderRequested?.Invoke(_dragIndex, target);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var index = Hit(e.GetPosition(this));
        ToolTip = index < 0 ? null : $"{NameOf(index)} ({_tiles.TileWidth} x {_tiles.TileHeight}, " +
            $"{AssetExporters.ToChunky(_tiles[index]).Distinct().Count()} colours)\n{UsageOf?.Invoke(index)}";
    }

    private int Hit(Point position)
    {
        if (position.X < 0 || position.Y < 0 || position.X >= Columns * CellWidth) return -1;
        var slot = (int)(position.Y / CellHeight) * Columns + (int)(position.X / CellWidth);
        var visible = VisibleTiles;
        return slot < visible.Length ? visible[slot] : -1;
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
    public bool Grid { get; set; }
    public bool HighlightSeams { get; set; }
    public bool WrapSeams { get; set; }
    public bool CanPaint { get; set; } = true;
    public Func<byte, int, int, bool>? Dither
    {
        get => _drawing.Dither;
        set { _drawing.Dither = value; InvalidateVisual(); }
    }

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
        var grid = new Pen(Brushes.Gray, 0.5);
        var seam = new Pen(Brushes.OrangeRed, 2);
        for (var row = 0; row < _map.Rows; row++)
        {
            for (var column = 0; column < _map.Columns; column++)
            {
                var left = column * CellWidth;
                var top = row * CellHeight;
                var tile = _map.Get(column, row);
                var pixelX = column * _tiles.TileWidth;
                var pixelY = row * _tiles.TileHeight;
                _drawing.Draw(drawingContext, _tiles, tile, left, top, Scale, pixelX, pixelY);
                if (Grid) drawingContext.DrawRectangle(null, grid, new Rect(left, top, CellWidth, CellHeight));
                if (!HighlightSeams || tile >= _tiles.Count) continue;
                var right = _map.Get((column + 1) % _map.Columns, row);
                var down = _map.Get(column, (row + 1) % _map.Rows);
                if ((WrapSeams || column + 1 < _map.Columns) && right < _tiles.Count &&
                    !TileAlignment.Matches(_tiles[tile], _tiles[right], true, Dither, pixelX, pixelY,
                        (column + 1) % _map.Columns * _tiles.TileWidth, pixelY))
                    drawingContext.DrawLine(seam, new Point(left + CellWidth, top), new Point(left + CellWidth, top + CellHeight));
                if ((WrapSeams || row + 1 < _map.Rows) && down < _tiles.Count &&
                    !TileAlignment.Matches(_tiles[tile], _tiles[down], false, Dither, pixelX, pixelY,
                        pixelX, (row + 1) % _map.Rows * _tiles.TileHeight))
                    drawingContext.DrawLine(seam, new Point(left, top + CellHeight), new Point(left + CellWidth, top + CellHeight));
            }
        }
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        if (!CanPaint) return;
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
