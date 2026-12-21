using ClassicMacIde.Core.Assets;
using Xunit;

namespace ClassicMacIde.Core.Tests.Dos;

public sealed class TileMapTests
{
    [Fact]
    public void C64CharsetEncodesHiresAndMulticolorRows()
    {
        var hires = new TileSet(8, 8, 2, 2);
        for (var x = 0; x < 8; x += 2) hires[1].Set(x, 3, 1);
        var data = TileExporters.ToCommodore64Charset(hires);
        Assert.Equal(16, data.Length);
        Assert.Equal(0b10101010, data[8 + 3]);
        Assert.Equal(0, data[0]);

        var multi = new TileSet(4, 8, 4, 1);
        multi[0].Set(0, 0, 1); multi[0].Set(1, 0, 2); multi[0].Set(3, 0, 3);
        Assert.Equal(0b01_10_00_11, TileExporters.ToCommodore64Charset(multi)[0]);
    }

    [Fact]
    public void AppleShapesUseSevenBitsPerRow()
    {
        var set = new TileSet(7, 2, 2, 1);
        set[0].Set(0, 0, 1); set[0].Set(6, 1, 1);
        Assert.Equal([0x01, 0x40], TileExporters.ToAppleHiResShapes(set));
    }

    [Fact]
    public void AmigaTilesInterleaveBitplanesPerRow()
    {
        var set = new TileSet(16, 2, 4, 1);
        set[0].Set(0, 0, 1);   // plane 0 only
        set[0].Set(0, 1, 2);   // plane 1 only
        var data = TileExporters.ToAmigaInterleavedTiles(set, 2);
        Assert.Equal(8, data.Length);
        Assert.Equal(0x80, data[0]);   // row 0, plane 0
        Assert.Equal(0x00, data[2]);   // row 0, plane 1
        Assert.Equal(0x80, data[6]);   // row 1, plane 1
    }

    [Fact]
    public void MapEditingFloodFillWindowAndOrders()
    {
        var map = new TileMap(4, 3);
        map.Set(1, 1, 5);
        Assert.Equal(11, map.FloodFill(0, 0, 2));
        Assert.Equal(5, map.Get(1, 1));
        var window = map.Window(2, 1, 3, 2);
        Assert.Equal(2, window.Get(0, 0));
        Assert.Equal(0, window.Get(2, 0));          // outside the map
        map = new TileMap(2, 2);
        map.Set(1, 0, 7); map.Set(0, 1, 9);
        Assert.Equal([0, 7, 9, 0], TileExporters.ToScreenBytes(map));
        Assert.Equal([0, 9, 7, 0], TileExporters.ToColumnMajorBytes(map));
    }

    [Fact]
    public void JsonRoundTripsAndRejectsBadData()
    {
        var set = new TileSet(8, 8, 2, 3);
        set[2].Set(4, 4, 1);
        var back = TileSet.FromJson(set.ToJson());
        Assert.Equal(3, back.Count);
        Assert.Equal(1, back[2].Get(4, 4));
        var map = new TileMap(3, 2); map.Set(2, 1, 300);
        Assert.Equal(300, TileMap.FromJson(map.ToJson()).Get(2, 1));
        Assert.Throws<ArgumentException>(() => TileExporters.ToScreenBytes(map));
        Assert.Throws<InvalidDataException>(() => TileMap.FromJson("{\"Columns\":2,\"Rows\":2,\"Cells\":\"AAA=\"}"));
    }
}

public sealed class PlatformEditorTests
{
    [Theory]
    [InlineData("c64", true, true)]
    [InlineData("amiga", true, true)]
    [InlineData("apple2", false, true)]
    [InlineData("dos-x86", true, false)]
    [InlineData("cpm-z80", false, false)]
    [InlineData("mac", false, false)]
    public void EachPlatformHasItsOwnEditors(string platform, bool sprites, bool tiles)
    {
        var set = ClassicMacIde.Core.Platforms.PlatformEditors.For(platform);
        Assert.Equal(sprites, set.Sprites);
        Assert.Equal(tiles, set.Tiles);
    }
}
