using System.Text.RegularExpressions;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.Core.Tests.Games;

/// <summary>
/// The graphical games define their 8 x 8 art once, in retro_art.h, and ship the same art as a .cmsprites dataset
/// so the Sprites editor opens it. These tests keep the two in step; run with UPDATE_GAME_ART=1 to rewrite the datasets.
/// </summary>
public sealed class GameArtDatasetTests
{
    private static readonly string[] Palette =
    [
        "#000000", "#FFFFFF", "#68372B", "#70A4B2", "#6F3D86", "#588D43", "#352879", "#B8C76F",
        "#6F4F25", "#433900", "#9A6759", "#444444", "#6C6C6C", "#9AD284", "#6C5EB5", "#959595",
        "#FF00FF",
    ];

    public static TheoryData<string, string> Sets => new()
    {
        { "DEPOT", "depot" },
        { "TOUCHLINE", "touchline" },
        { "WATERSHED", "watershed" },
        { "HARBOR", "harbor" },
        { "MAZE", "maze" },
        { "ARCADE", "arcade" },
        { "LEDGE", "ledge" },
        { "CANYON", "canyon" },
        { "CRYPT", "crypt" },
        { "COMET", "comet" },
        { "RACE", "race" },
        { "PINBALL", "pinball" },
    };

    internal static string GamesDirectory
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ClassicMacIde.slnx")))
            {
                directory = directory.Parent;
            }

            return Path.Combine(directory?.FullName ?? throw new DirectoryNotFoundException("Repository root not found."),
                "src", "ClassicMacIde.Core", "Platforms", "Source", "Games");
        }
    }

    internal static IReadOnlyList<(string Name, string[] Rows)> ParseSet(string header, string set)
    {
        var block = Regex.Match(header, $@"#ifdef RETRO_ART_{set}\b(.*?)#endif", RegexOptions.Singleline);
        Assert.True(block.Success, $"Art set {set} is missing from retro_art.h.");
        var tiles = new List<(string, string[])>();
        foreach (Match tile in Regex.Matches(block.Groups[1].Value, @"/\* (\w+) \*/ \{([^}]*)\}"))
        {
            var rows = Regex.Matches(tile.Groups[2].Value, "\"([^\"]*)\"").Select(m => m.Groups[1].Value).ToArray();
            tiles.Add((tile.Groups[1].Value, rows));
        }

        return tiles;
    }

    private static SpriteDataset Build(string header, string set)
    {
        var dataset = new SpriteDataset { PlatformId = "generic" };
        foreach (var text in Palette)
        {
            Assert.True(ClassicMacRgbColor.TryParse(text, out var color));
            dataset.Palette.Add(color);
        }

        foreach (var (name, rows) in ParseSet(header, set))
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
    public void ArtSetsAreWellFormed(string set, string file)
    {
        _ = file;
        var tiles = ParseSet(File.ReadAllText(Path.Combine(GamesDirectory, "retro_art.h")), set);
        Assert.NotEmpty(tiles);
        foreach (var (name, rows) in tiles)
        {
            Assert.True(rows.Length == 8, $"{set}/{name} needs 8 rows.");
            Assert.All(rows, row => Assert.Matches("^[0-9a-f.]{8}$", row));
        }

        Assert.Equal(tiles.Count, tiles.Select(t => t.Name).Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(Sets))]
    public void SpriteDatasetMatchesTheArtHeader(string set, string file)
    {
        var header = File.ReadAllText(Path.Combine(GamesDirectory, "retro_art.h"));
        var expected = Build(header, set).ToJson().Replace("\r\n", "\n");
        var path = Path.Combine(GamesDirectory, file + ".cmsprites");
        if (Environment.GetEnvironmentVariable("UPDATE_GAME_ART") == "1")
        {
            File.WriteAllText(path, expected, new System.Text.UTF8Encoding(false));
        }

        Assert.True(File.Exists(path), $"{file}.cmsprites is missing; run the tests with UPDATE_GAME_ART=1.");
        Assert.Equal(expected, File.ReadAllText(path).Replace("\r\n", "\n"));

        // The Sprites editor must be able to open it.
        var dataset = SpriteDataset.FromJson(File.ReadAllText(path));
        Assert.Equal(ParseSet(header, set).Count, dataset.Sprites.Count);
        Assert.All(dataset.Sprites, sprite => Assert.Equal(8, sprite.Width));
    }
}
