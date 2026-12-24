using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;
using Xunit;

namespace ClassicMacIde.Core.Tests;

/// <summary>The terrain document's brushes, generators, resampling and registration.</summary>
public sealed class TerrainEditorTests
{
    [Fact]
    public void BrushesChangeOnlyTheirDisc()
    {
        var map = TerrainDocument.Create(64, 100);
        TerrainMath.Apply(map, TerrainMath.Brush.Raise, 10, 10, 4, 8, 0);
        Assert.True(TerrainMath.Height(map, 10, 10) > 100);
        Assert.Equal(100, TerrainMath.Height(map, 20, 20));
        TerrainMath.Apply(map, TerrainMath.Brush.Paint, 10, 10, 1, 0, 5);
        Assert.Equal(5, TerrainMath.Material(map, 10, 10));
        for (var i = 0; i < 20; i++) { TerrainMath.Apply(map, TerrainMath.Brush.Flatten, 10, 10, 4, 8, 90); }
        Assert.Equal(90, TerrainMath.Height(map, 10, 10));
    }

    [Fact]
    public void ErosionSpreadsAPeakAndTerracesMakeSteps()
    {
        var map = TerrainDocument.Create(64, 50);
        map.Heights[32 * 64 + 32] = 200;
        var total = map.Heights.Sum(h => (long)h);
        TerrainMath.Erode(map, 1);
        Assert.True(TerrainMath.Height(map, 32, 32) < 200);
        Assert.True(map.Heights.Count(h => h > 50) > 1);
        Assert.Equal(total, map.Heights.Sum(h => (long)h));
        TerrainMath.Terraces(map, 32);
        Assert.All(map.Heights, h => Assert.Equal(0, h % 32));
    }

    [Fact]
    public void AnIslandSinksItsEdges()
    {
        var map = TerrainDocument.Create(64, 150);
        TerrainMath.Island(map);
        Assert.True(TerrainMath.Height(map, 0, 0) < map.WaterLevel);
        Assert.Equal(150, TerrainMath.Height(map, 32, 32));
    }

    [Fact]
    public void ResamplingKeepsTheShapeAndMovesTheObjects()
    {
        var map = TerrainDocument.Create(128, 80);
        TerrainMath.Apply(map, TerrainMath.Brush.Raise, 64, 64, 16, 40, 0);
        map.Objects.Add(new TerrainObject { Type = "start", X = 100, Y = 20 });
        var small = TerrainMath.Resample(map, 64);
        Assert.Empty(small.Validate());
        Assert.Equal((50, 10), (small.Objects[0].X, small.Objects[0].Y));
        Assert.True(TerrainMath.Height(small, 32, 32) > 100);
        Assert.Equal(128, map.Size);
    }

    [Fact]
    public void TheTerrainEditorBelongsToDosLandscapeGames()
    {
        Assert.True(EditorLayouts.Defaults("dos-x86", ProjectKind.Game, GameProfile.Terrain3D).Terrain);
        Assert.False(EditorLayouts.Defaults("dos-x86", ProjectKind.Game, GameProfile.Puzzle).Terrain);
        Assert.False(EditorLayouts.Capabilities("c64").Terrain);
        Assert.Equal("assets/terrain", GameWorkspace.AssetFolderFor("hills.cmterrain"));
        Assert.Contains("assets/terrain", GameWorkspace.AssetFolders("dos-x86", GameProfile.Terrain3D));
    }
}
