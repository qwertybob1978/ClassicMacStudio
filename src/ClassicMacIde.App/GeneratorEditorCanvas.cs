
using System.Windows;
using System.Windows.Media;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.App;

internal sealed class GeneratorEditorCanvas : FrameworkElement
{
    internal GeneratedLevel? Level { get; set; }
    internal TileSet? Art { get; set; }
    internal GeneratorTiles Roles { get; set; } = new();
    private readonly TileDrawing _art = new();

    internal void UpdateArt(TileSet? tiles, RetroPalette palette)
    {
        Art = tiles;
        _art.Palette = palette;
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (Level is not { } level || ActualWidth < 4 || ActualHeight < 4) return;
        var surface = (Brush)FindResource("Theme.Surface");
        var border = (Brush)FindResource("Theme.SurfaceBorder");
        var foreground = (Brush)FindResource("Theme.WindowText");
        var muted = (Brush)FindResource("Theme.MutedText");
        dc.DrawRectangle(surface, null, new Rect(0, 0, ActualWidth, ActualHeight));
        var cell = Math.Max(0.1, Math.Min((ActualWidth - 4) / level.Width, (ActualHeight - 4) / level.Height));
        var left = (ActualWidth - cell * level.Width) / 2;
        var top = (ActualHeight - cell * level.Height) / 2;
        for (var i = 0; i < level.Tiles.Length; i++)
        {
            var tile = level.Tiles[i];
            var x = left + i % level.Width * cell;
            var y = top + i / level.Width * cell;
            if (Art is { } art && tile < art.Count)
            {
                _art.Draw(dc, art, tile, x, y, cell / art.TileHeight);
                continue;
            }
            var brush = tile == Roles.Wall ? border : tile == Roles.Floor ? surface :
                tile == Roles.Door ? muted : tile == Roles.Stairs ? foreground :
                tile == Roles.Water ? Brushes.SteelBlue : tile == Roles.Hill ? Brushes.DarkOliveGreen : Brushes.DarkOrange;
            dc.DrawRectangle(brush, null, new Rect(x, y, cell + 0.1, cell + 0.1));
        }
        foreach (var obj in level.Objects)
            dc.DrawEllipse(obj.Type == "enemy" ? Brushes.IndianRed : Brushes.Goldenrod, null,
                new Point(left + (obj.X + 0.5) * cell, top + (obj.Y + 0.5) * cell), cell * 0.24, cell * 0.24);
        if (level.Start >= 0)
            dc.DrawEllipse(Brushes.MediumSeaGreen, null,
                new Point(left + (level.Start % level.Width + 0.5) * cell, top + (level.Start / level.Width + 0.5) * cell), cell * 0.28, cell * 0.28);
    }
}
