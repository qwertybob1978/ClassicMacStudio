using System.Collections.Concurrent;
using ClassicMacIde.Core.Platforms.Source;

namespace ClassicMacIde.Core.Tests.Games;

/// <summary>
/// Runs every graphical game on the host backend with scripted keys: the frame must not be blank, must be
/// deterministic and must change with play, and the game state must match what the keys should have done.
/// </summary>
public sealed class GameHostTests
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "cms-game-host-" + Environment.ProcessId);
    private static readonly ConcurrentDictionary<string, Lazy<string>> Builds = new();

    static GameHostTests() =>
        AppDomain.CurrentDomain.ProcessExit += (_, _) => { try { Directory.Delete(Root, true); } catch (IOException) { } };

    private static string Exe(string game) =>
        Builds.GetOrAdd(game, name => new Lazy<string>(() => GameHost.Build(name, Path.Combine(Root, name)))).Value;

    private static Dictionary<string, string> Play(string game, string keys) => GameHost.Play(Exe(game), keys);

    private static void AssertFrame(Dictionary<string, string> first, Dictionary<string, string> second, Dictionary<string, string> blank)
    {
        Assert.True(int.Parse(first["colors"]) >= 6, "The frame uses too few colours to be a picture.");
        Assert.Equal(first["checksum"], second["checksum"]);
        Assert.NotEqual(blank["checksum"], first["checksum"]);
    }

    [GameHostFact]
    public void DepotShiftSolvesTheFirstLevelAndDrawsBoardAndWorker()
    {
        var blank = Play("depot-shift", "");
        var solved = Play("depot-shift", "ddwsaaaaw");
        AssertFrame(solved, Play("depot-shift", "ddwsaaaaw"), blank);
        Assert.Equal("1", solved["solved"]);
        Assert.Equal("0", solved["level"]);
        Assert.Equal("2", solved["pushes"]);

        var next = Play("depot-shift", "ddwsaaaawn");
        Assert.Equal("1", next["level"]);
        Assert.Equal("0", next["solved"]);

        var undone = Play("depot-shift", "ddu");
        Assert.Equal("1", undone["moves"]);
    }

    [GameHostFact]
    public void TouchlineCupPlaysTurnsOnThePitch()
    {
        var blank = Play("touchline-football", "");
        var waited = Play("touchline-football", "eeee");
        AssertFrame(waited, Play("touchline-football", "eeee"), blank);
        Assert.Equal("4", waited["elapsed"]);
        Assert.Equal("24", Play("touchline-football", new string('e', 40))["elapsed"]);
    }

    [GameHostFact]
    public void WatershedCouncilsAdvancesTheYearAndShowsTheMap()
    {
        var blank = Play("watershed-strategy", "");
        var turns = Play("watershed-strategy", "ee");
        AssertFrame(turns, Play("watershed-strategy", "ee"), blank);
        Assert.Equal("1", blank["year"]);
        Assert.Equal("3", turns["year"]);
    }

    [GameHostFact]
    public void BreakwaterLedgerTradesAndSails()
    {
        var blank = Play("harbor-management", "");
        var sailed = Play("harbor-management", "bbbsvlg.");
        AssertFrame(sailed, Play("harbor-management", "bbbsvlg."), blank);
        Assert.Equal("1", blank["day"]);
        Assert.NotEqual("1", sailed["day"]);
        Assert.Equal("1", sailed["port"]);
    }

    [GameHostFact]
    public void CellarChaseRunsInRealTimeFramesAndEatsDots()
    {
        var blank = Play("cellar-chase", "");
        var keys = "dddddddddddd" + new string('.', 140);
        var played = Play("cellar-chase", keys);
        AssertFrame(played, Play("cellar-chase", keys), blank);
        Assert.True(long.Parse(played["frames"]) >= 140, "Every key or idle step must present one frame.");
        Assert.True(long.Parse(played["score"]) > 0);
        Assert.True(int.Parse(played["dots"]) < int.Parse(blank["dots"]));

        var paused = Play("cellar-chase", "p" + new string('.', 100));
        Assert.Equal("0", paused["score"]);
    }

    /// <summary>
    /// With UPDATE_GAME_SCREENSHOTS=1 this rewrites the documentation screenshots under tutorial/games/**/host/.
    /// Each entry is a game, its key script ('#' takes a screenshot) and the folder (below tutorial/games) that shows it.
    /// </summary>
    [GameHostFact]
    public void DocumentationScreenshotsCanBeRegenerated()
    {
        if (Environment.GetEnvironmentVariable("UPDATE_GAME_SCREENSHOTS") != "1")
        {
            return;
        }

        var tutorial = Path.GetFullPath(Path.Combine(GameArtDatasetTests.GamesDirectory, "..", "..", "..", "..", "..", "tutorial", "games"));
        foreach (var (game, keys, folder) in new[]
        {
            ("depot-shift", "#ddwsaaaaw#", "puzzle/logic-and-spatial/sokoban-puzzle"),
            ("touchline-football", "#ddddpeeee#", "sports/team/association-football"),
            ("watershed-strategy", "#dddwwdgdd#", "strategy/other/4x-strategy-precursor"),
            ("harbor-management", "#bbbsvl#", "strategy/other/logistics-strategy"),
            ("cellar-chase", "#dddddddddd" + new string('.', 150) + "#", "maze/maze/maze-chase"),
        })
        {
            var directory = Path.Combine(tutorial, folder.Replace('/', Path.DirectorySeparatorChar), "host");
            Directory.CreateDirectory(directory);
            var stem = Path.Combine(directory, game + ".png");
            GameHost.Play(Exe(game), keys, stem);
            File.Delete(stem);
        }
    }

    [GameHostFact]
    public void ScreenshotsAreSmallIndexedPngs()
    {
        var png = Path.Combine(Root, "shot.png");
        GameHost.Play(Exe("depot-shift"), "ddw#d", png);
        foreach (var file in new[] { png, Path.Combine(Root, "shot_1.png") })
        {
            var bytes = File.ReadAllBytes(file);
            Assert.Equal(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a }, bytes[..8]);
            Assert.Equal(256, (bytes[16] << 24) | (bytes[17] << 16) | (bytes[18] << 8) | bytes[19]);
            Assert.Equal(192, (bytes[20] << 24) | (bytes[21] << 16) | (bytes[22] << 8) | bytes[23]);
            Assert.Equal(4, bytes[24]);
            Assert.InRange(bytes.Length, 10_000, 60_000);
        }
    }

    [Fact]
    public void GraphicalTemplatesCarryTheirArtAndBackendSelection()
    {
        foreach (var (game, art) in new[]
        {
            ("depot-shift", "depot"), ("touchline-football", "touchline"), ("watershed-strategy", "watershed"),
            ("harbor-management", "harbor"), ("cellar-chase", "maze"),
        })
        {
            var files = PortableGameTemplate.ReadSourceFiles("retro_gfx_host.c", game + PortableGameTemplate.GraphicsSuffix);
            Assert.Contains("retro_gfx_host.c", files.Keys);
            Assert.Contains("retro_art.h", files.Keys);
            Assert.Contains(art + ".cmsprites", files.Keys);
            Assert.DoesNotContain("retro_bitmap.h", files.Keys);
            Assert.DoesNotContain("retro_text_cells.h", files.Keys);
            Assert.NotEmpty(ClassicMacIde.Core.Assets.SpriteDataset.FromJson(files[art + ".cmsprites"]).Sprites);
        }

        // The text templates are untouched: the character backend, no graphics files.
        var text = PortableGameTemplate.ReadSourceFiles("retro_game_mac.c", PortableGameTemplate.DepotId);
        Assert.Equal(7, text.Count);
        Assert.DoesNotContain("retro_gfx.h", text.Keys);
        Assert.Throws<ArgumentException>(() => PortableGameTemplate.ReadSourceFiles("retro_game_mac.c", PortableGameTemplate.DepotId + PortableGameTemplate.GraphicsSuffix));

        Assert.Equal("retro_gfx_vga13h.c", PortableGameTemplate.GraphicsBackend("dos-x86", "dos-80386-vga"));
        Assert.Equal("retro_gfx_cga320.c", PortableGameTemplate.GraphicsBackend("dos-x86", "dos-8088-cga-320-palette1"));
        Assert.Equal("retro_gfx_cga640.c", PortableGameTemplate.GraphicsBackend("dos-x86", "dos-8088-cga-640"));
        Assert.Equal("retro_gfx_hercules.c", PortableGameTemplate.GraphicsBackend("dos-x86", "dos-8088-hercules"));
        Assert.Null(PortableGameTemplate.GraphicsBackend("cpm-z80"));
        Assert.True(PortableGameTemplate.IsGame("cellar-chase+gfx"));
        Assert.False(PortableGameTemplate.IsGame("cellar-chase"));
    }
}
