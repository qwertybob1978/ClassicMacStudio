using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.Core.Tests.Games;

/// <summary>
/// The table games (Flip Fields, Twenty-One Table, Lucky Reels) keep their 8 x 8 art in their own headers
/// (flip_art.h, cards_art.h, reels_art.h) and ship the same art as a .cmsprites dataset for the Sprites editor.
/// Run with UPDATE_GAME_ART=1 to rewrite the datasets.
/// </summary>
public sealed class TableGameArtTests
{
    public static TheoryData<string, string, string> Sets => new()
    {
        { "FLIP", "flip_art.h", "flip" },
        { "CARDS", "cards_art.h", "twentyone" },
        { "REELS", "reels_art.h", "reels" },
    };

    private static readonly string[] Palette =
    [
        "#000000", "#FFFFFF", "#68372B", "#70A4B2", "#6F3D86", "#588D43", "#352879", "#B8C76F",
        "#6F4F25", "#433900", "#9A6759", "#444444", "#6C6C6C", "#9AD284", "#6C5EB5", "#959595",
        "#FF00FF",
    ];

    private static SpriteDataset Build(string header, string set)
    {
        var dataset = new SpriteDataset { PlatformId = "generic" };
        foreach (var text in Palette)
        {
            Assert.True(ClassicMacRgbColor.TryParse(text, out var color));
            dataset.Palette.Add(color);
        }

        foreach (var (name, rows) in GameArtDatasetTests.ParseSet(header, set))
        {
            var sprite = new DatasetSprite(name.ToLowerInvariant(), 8, 8, "indexed-16+key", 17);
            var frame = sprite.AddFrame();
            for (var y = 0; y < 8; y++)
            {
                for (var x = 0; x < 8; x++)
                {
                    var c = rows[y][x];
                    frame.Set(x, y, c == '.' ? 16 : Convert.ToInt32(c.ToString(), 16));
                }
            }

            dataset.Sprites.Add(sprite);
        }

        return dataset;
    }

    [Theory]
    [MemberData(nameof(Sets))]
    public void ArtSetsAreWellFormedAndOpaque(string set, string header, string file)
    {
        _ = file;
        var tiles = GameArtDatasetTests.ParseSet(File.ReadAllText(Path.Combine(GameArtDatasetTests.GamesDirectory, header)), set);
        Assert.NotEmpty(tiles);
        foreach (var (name, rows) in tiles)
        {
            Assert.True(rows.Length == 8, $"{set}/{name} needs 8 rows.");
            Assert.All(rows, row => Assert.Matches("^[0-9a-f]{8}$", row));
        }

        Assert.Equal(tiles.Count, tiles.Select(t => t.Name).Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(Sets))]
    public void SpriteDatasetMatchesTheArtHeader(string set, string header, string file)
    {
        var text = File.ReadAllText(Path.Combine(GameArtDatasetTests.GamesDirectory, header));
        var expected = Build(text, set).ToJson().Replace("\r\n", "\n");
        var path = Path.Combine(GameArtDatasetTests.GamesDirectory, file + ".cmsprites");
        if (Environment.GetEnvironmentVariable("UPDATE_GAME_ART") == "1")
        {
            File.WriteAllText(path, expected, new System.Text.UTF8Encoding(false));
        }

        Assert.True(File.Exists(path), $"{file}.cmsprites is missing; run the tests with UPDATE_GAME_ART=1.");
        Assert.Equal(expected, File.ReadAllText(path).Replace("\r\n", "\n"));
        Assert.Equal(GameArtDatasetTests.ParseSet(text, set).Count, SpriteDataset.FromJson(File.ReadAllText(path)).Sprites.Count);
    }
}
