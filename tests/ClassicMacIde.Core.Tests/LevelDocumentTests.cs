using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class LevelDocumentTests
{
    [Fact]
    public void JsonRoundTripsLayersAndRejectsFutureVersions()
    {
        var document = LevelDocument.Sample();
        document.Foreground = Enumerable.Repeat(byte.MaxValue, document.Cells.Length).ToArray();
        document.Collision = new byte[document.Cells.Length];
        document.Collision[7] = (byte)LevelCollision.Hazard;
        document.Objects.Add(new("door", 5, 6, Properties: new() { ["destination"] = "cellar" }));
        var json = document.ToJson();
        Assert.Contains("\"version\": 1", json);
        Assert.Equal(json, LevelDocument.FromJson(json).ToJson());
        Assert.Empty(document.Validate());
        Assert.Throws<InvalidDataException>(() => LevelDocument.FromJson(json.Replace("\"version\": 1", "\"version\": 2")));
    }

    [Fact]
    public void DimensionsAndByteCostsUseTheTargetBudget()
    {
        var document = LevelDocument.Sample();
        Assert.False(LevelDocument.FitsDimensions(257, 1));
        Assert.False(LevelDocument.FitsDimensions(256, 256));
        Assert.Throws<ArgumentOutOfRangeException>(() => document.Resize(256, 256));
        document.Resize(96, 64);
        Assert.Equal(6144 + 64 * 3, document.StaticBytes("apple2"));
        Assert.Equal(6144 + 64 * 5, document.StaticBytes("mac"));
        Assert.Contains(document.Validate("apple2"), error => error.Contains("budget"));
        document.Encoding = LevelEncoding.Bytes;
        Assert.Empty(document.Validate("apple2"));
        document.Collision = new byte[document.Cells.Length];
        Assert.Contains(document.Validate("apple2"), error => error.Contains("budget"));
        Assert.Empty(document.Validate("c64"));
    }

    [Fact]
    public void GridValidationReportsUnreachableDotsAndEveryBlockedStart()
    {
        var level = new LevelDocument
        {
            Width = 3, Height = 2, GridValidation = true,
            Tiles = [new("floor", 32), new("wall", 35, Solid: true), new("dot", 46, Collectible: true)],
            Cells = [0, 1, 2, 0, 1, 2],
            Objects = [new("player", 0, 0, PlayerStart: true), new("ghost", 1, 1, Start: true)],
        };
        var errors = level.Validate();
        Assert.Contains(errors, error => error.Contains("ghost start") && error.Contains("wall"));
        Assert.Contains(errors, error => error.Contains("2 unreachable"));
        level.Cells[4] = 0;
        Assert.Empty(level.Validate());
        level.Collision = [1, 0, 0, 0, 0, 0];
        Assert.Contains(level.Validate(), error => error.Contains("player start") && error.Contains("wall"));
    }

    [Fact]
    public void CellarChaseWorkspacePersistsArtAndKeepsTheOriginalMaze()
    {
        var folder = Path.Combine(Path.GetTempPath(), "cellar-level-" + Guid.NewGuid());
        try
        {
            ExampleGames.Create("mac", "cellar-chase+gfx", folder);
            var levelPath = GameWorkspace.FindData(folder, "src", "maze.cmlevel")!;
            var spritePath = GameWorkspace.FindData(folder, "src", "maze.cmsprites")!;
            var level = LevelDocument.Load(levelPath);
            Assert.Equal(27, level.Width);
            Assert.Equal(17, level.Height);
            Assert.Empty(level.Validate("mac"));
            var headers = LevelProjectAssets.Headers(folder, "src", "mac");
            var rows = LevelExporters.FindArrays(headers["maze_level.h"]).Single(array => array.Name == "maze_rows");
            var text = System.Text.Encoding.ASCII.GetString(rows.Values);
            Assert.Equal('#', text[0]);
            Assert.Equal('B', text[4 * 27 + 13]);
            Assert.Equal('A', text[6 * 27 + 13]);
            Assert.Equal('P', text[15 * 27 + 13]);
            Assert.Equal(459, text.Length);
            Assert.Equal(File.ReadAllText(Path.Combine(folder, "src", "maze_level.h")), headers["maze_level.h"]);

            var art = SpriteDataset.FromJson(File.ReadAllText(spritePath));
            DatasetTiles.Items(art)[1].Frames[0].Set(0, 0, 1);
            art.Sprites.Single(sprite => sprite.Name == "player_open").Frames[0].Set(2, 0, 1);
            art.Palette[7] = art.Palette[1];
            GameWorkspace.WriteAsset(spritePath, art.ToJson());
            LevelProjectAssets.Refresh(folder, "src", "mac");
            var reopened = SpriteDataset.FromJson(File.ReadAllText(spritePath));
            Assert.Equal(1, DatasetTiles.Items(reopened)[1].Frames[0].Get(0, 0));
            Assert.Equal(1, reopened.Sprites.Single(sprite => sprite.Name == "player_open").Frames[0].Get(2, 0));
            Assert.Equal(reopened.Palette[1], reopened.Palette[7]);
            Assert.NotEqual(headers["maze_art.h"], File.ReadAllText(Path.Combine(folder, "src", "maze_art.h")));
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }
}
