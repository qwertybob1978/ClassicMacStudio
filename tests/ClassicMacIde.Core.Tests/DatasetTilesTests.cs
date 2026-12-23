using ClassicMacIde.Core.Assets;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class DatasetTilesTests
{
    [Fact]
    public void AddMoveRemoveAndRemapKeepTileIdentity()
    {
        var data = new SpriteDataset();
        var bitmap = new IndexedBitmap(8, 8, 2);
        var one = DatasetTiles.Add(data, bitmap);
        var two = DatasetTiles.Add(data, bitmap);
        var three = DatasetTiles.Add(data, bitmap);
        two.Tile = new("Water", Hazard: true);
        var level = new LevelDocument
        {
            Width = 3, Height = 1, Cells = [0, 1, 2],
            Tiles = [new("floor", 32, 0), new("water", 87, 1), new("wall", 35, 2)],
        };
        var firstMove = DatasetTiles.Move(data, 2, 0);
        Assert.Equal(new[] { 1, 2, 0 }, firstMove);
        level.RemapArt(firstMove);
        Assert.Equal(new[] { three, one, two }, DatasetTiles.Items(data));
        var removal = DatasetTiles.Remove(data, 1, 2);
        Assert.Equal(new[] { 0, 1, 1 }, removal);
        level.RemapArt(removal);
        Assert.Equal(new[] { 1, 1, 0 }, level.Tiles.Select(tile => tile.Art));
        Assert.Equal(new byte[] { 32, 87, 35 }, level.Cells.Select(id => level.Tiles[id].Value));
        Assert.Equal(new[] { three, two }, DatasetTiles.Items(data));
        Assert.Equal("Water", DatasetTiles.Items(SpriteDataset.FromJson(data.ToJson()))[1].Tile!.Name);
    }

    [Fact]
    public void AlignmentComparesOnlyTheTouchingEdges()
    {
        var first = new IndexedBitmap(8, 8, 2);
        var next = first.Clone();
        next.Set(0, 3, 1);
        Assert.False(TileAlignment.Matches(first, next, horizontal: true));
        Assert.True(TileAlignment.Matches(first, next, horizontal: false));
        first.Set(7, 3, 1);
        Assert.True(TileAlignment.Matches(first, next, horizontal: true));
    }
}
