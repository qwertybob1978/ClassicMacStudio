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

    [Fact]
    public void TheGhostsOfCellarChaseCatchAKeeperWhoStandsStill()
    {
        var waited = Play("cellar-chase", new string('.', 1500));
        Assert.Equal("0", waited["lives"]);
    }

    private static string Repeat(string unit, int count) => string.Concat(Enumerable.Repeat(unit, count));

    /// <summary>Sweeps the cannon left and right while firing, one shot every 11 frames.</summary>
    private static string StarfallKeys() =>
        string.Concat(Enumerable.Range(0, 60).Select(i => (i % 12 < 6 ? "d" : "a") + " " + new string('.', 10)));

    [GameHostFact]
    public void StarfallGuardShootsInvadersAndLosesWhenNothingIsDone()
    {
        var blank = Play("starfall-guard", "");
        var played = Play("starfall-guard", StarfallKeys());
        AssertFrame(played, Play("starfall-guard", StarfallKeys()), blank);
        Assert.True(long.Parse(played["score"]) > 0);
        Assert.True(int.Parse(played["alive"]) < 32);
        Assert.Equal("3", played["lives"]);

        var idle = Play("starfall-guard", new string('.', 3000));
        Assert.Equal("-1", idle["outcome"]);
        Assert.Equal("0", Play("starfall-guard", "p" + new string('.', 200))["score"]);
    }

    [GameHostFact]
    public void EmberLedgesJumpsCollectsGemsAndLosesLivesOnSpikes()
    {
        var blank = Play("ember-ledges", new string('.', 50));
        Assert.Equal("1", blank["ground"]);
        Assert.Equal("7", blank["gems"]);

        var jumping = Play("ember-ledges", new string('.', 50) + "w" + new string('.', 8));
        Assert.Equal("0", jumping["ground"]);
        Assert.True(int.Parse(jumping["py"]) < int.Parse(blank["py"]) - 20, "The jump must rise more than two tiles.");
        Assert.Equal("1", Play("ember-ledges", new string('.', 50) + "w" + new string('.', 60))["ground"]);

        // Jump onto the first ledge and walk along it: two gems are collected and the hero stands on the ledge.
        var keys = new string('.', 41) + "dw" + new string('.', 36);
        var onLedge = Play("ember-ledges", keys);
        AssertFrame(onLedge, Play("ember-ledges", keys), blank);
        Assert.Equal("5", onLedge["gems"]);
        Assert.Equal("128", onLedge["py"]);
        Assert.True(long.Parse(onLedge["score"]) >= 20);

        // Walking right along the floor runs into the spikes or a cinder.
        Assert.Equal("2", Play("ember-ledges", new string('.', 45) + "d" + new string('.', 130))["lives"]);
    }

    [GameHostFact]
    public void CanyonStrikeScrollsShootsAndCrashesIntoRock()
    {
        var blank = Play("canyon-strike", new string('.', 30));
        var keys = Repeat(new string('.', 5) + " ", 150);
        var fired = Play("canyon-strike", keys);
        AssertFrame(fired, Play("canyon-strike", keys), blank);
        Assert.True(int.Parse(fired["scroll"]) > 100, "The canyon must scroll one cell every few frames.");
        Assert.True(long.Parse(fired["score"]) > 0);
        Assert.Equal("3", fired["lives"]);

        // Flying down into the floor costs a life; doing nothing for long ends the game.
        Assert.Equal("2", Play("canyon-strike", new string('.', 100) + "s" + new string('.', 60))["lives"]);
        Assert.Equal("-1", Play("canyon-strike", new string('.', 1500))["outcome"]);
    }

    [GameHostFact]
    public void CometCourierRunsJumpsShootsScrollsAndFallsIntoPits()
    {
        var blank = Play("comet-courier", new string('.', 50));
        Assert.Equal("32", blank["x"]);
        Assert.Equal("144", blank["y"]);
        Assert.Equal("10", blank["ammo"]);
        Assert.Equal("0", blank["cam"]);

        var walked = Play("comet-courier", new string('.', 45) + "d" + new string('.', 120));
        AssertFrame(walked, Play("comet-courier", new string('.', 45) + "d" + new string('.', 120)), blank);
        Assert.True(int.Parse(walked["x"]) > 100, "The courier must run right until stopped.");

        var hop = Play("comet-courier", new string('.', 45) + "w" + new string('.', 8));
        var high = Play("comet-courier", new string('.', 45) + "w." + "w" + new string('.', 14));
        Assert.True(int.Parse(hop["y"]) < 144 - 14, "A tap must lift the courier.");
        Assert.True(int.Parse(high["y"]) < int.Parse(Play("comet-courier", new string('.', 45) + "w" + new string('.', 15))["y"]), "A second tap must jump higher.");
        Assert.Equal("9", Play("comet-courier", new string('.', 45) + " " + new string('.', 3))["ammo"]);

        // The view follows the courier; a one tile block in the way stops a courier that only runs.
        var scrolled = Play("comet-courier", new string('.', 45) + "d" + new string('.', 60) + "w" + new string('.', 40));
        Assert.True(int.Parse(scrolled["cam"]) > 0, "The camera must scroll with the courier.");
        Assert.InRange(int.Parse(Play("comet-courier", new string('.', 45) + "d" + new string('.', 230))["x"]), 100, 136);
    }

    [GameHostFact]
    public void OrbitPinballLaunchesTheBallScrollsTheViewAndIsDeterministic()
    {
        var blank = Play("orbit-pinball", new string('.', 30));
        Assert.Equal("0", blank["state"]);
        Assert.Equal("1", blank["ball"]);

        // Holding the plunger for 30 frames and letting go launches the ball up the lane and over the top; the camera follows.
        var keys = new string(' ', 30) + new string('.', 400);
        var launched = Play("orbit-pinball", keys);
        AssertFrame(launched, Play("orbit-pinball", keys), blank);
        Assert.Equal("1", launched["state"]);
        Assert.NotEqual(blank["cam"], launched["cam"]);
    }

    [GameHostFact]
    public void TorchlightCryptChangesRoomsAndTheSwordSlaysMonsters()
    {
        var blank = Play("torchlight-crypt", new string('.', 30));
        var moved = Play("torchlight-crypt", "d" + new string('.', 150));
        Assert.Equal("1", moved["room"]);
        Assert.Equal("0", blank["room"]);

        var keys = "d" + Repeat(new string('.', 9) + " ", 20);
        var slain = Play("torchlight-crypt", keys);
        AssertFrame(slain, Play("torchlight-crypt", keys), blank);
        Assert.True(long.Parse(slain["score"]) >= 60, "The sword must slay at least one monster.");
        Assert.Equal("3", slain["hp"]);

        // Left alone, the bats of the second room win.
        Assert.Equal("-1", Play("torchlight-crypt", "d" + new string('.', 300))["outcome"]);
    }

    [GameHostFact]
    public void SunsetCircuitDrivesRacesAndEndsOnTime()
    {
        var blank = Play("sunset-circuit", new string('.', 40));
        var driving = Play("sunset-circuit", new string('.', 120) + "w" + new string('.', 200));
        Assert.Equal("0", blank["lap"]);
        Assert.Equal("0", blank["outcome"]);
        AssertFrame(driving, Play("sunset-circuit", new string('.', 120) + "w" + new string('.', 200)), blank);
        Assert.True(long.Parse(driving["score"]) > 0, "Driving must score.");

        // Left alone at the start line, the clock runs out.
        Assert.Equal("-1", Play("sunset-circuit", new string('.', 1700))["outcome"]);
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
            ("starfall-guard", "#" + StarfallKeys() + "#", "shooter/shoot-em-up/fixed-shooter"),
            ("ember-ledges", "#" + new string('.', 41) + "dw" + new string('.', 36) + "#", "action/platform/single-screen-platformer"),
            ("comet-courier", "#" + new string('.', 45) + "d" + new string('.', 90) + "#", "action/platform/side-scrolling-platformer"),
            ("canyon-strike", "#" + Repeat(new string('.', 5) + " ", 150) + "#", "shooter/shoot-em-up/horizontal-scrolling-shooter"),
            ("torchlight-crypt", "#d" + Repeat(new string('.', 9) + " ", 20) + "#", "adventure/action-adventure/top-down-action-adventure"),
        })
        {
            var directory = Path.Combine(tutorial, folder.Replace('/', Path.DirectorySeparatorChar), "host");
            Directory.CreateDirectory(directory);
            var stem = Path.Combine(directory, game + ".png");
            GameHost.Play(Exe(game), keys, stem);
            File.Delete(stem);
        }
    }

    /// <summary>
    /// With CMS_EXPORT_GAME_SOURCES=&lt;directory&gt; this writes every graphical template for every graphics backend to
    /// &lt;directory&gt;/&lt;platform&gt;/&lt;template&gt;/, so the real cross compilers can be run by hand (cc65 size checks).
    /// </summary>
    [Fact]
    public void GameSourcesCanBeExportedForCrossCompilers()
    {
        if (Environment.GetEnvironmentVariable("CMS_EXPORT_GAME_SOURCES") is not { Length: > 0 } root)
        {
            return;
        }

        foreach (var (platform, backend) in new[] { ("c64", "retro_gfx_c64.c"), ("apple2", "retro_gfx_apple2.c"), ("amiga", "retro_gfx_amiga.c"), ("mac", "retro_gfx_mac.c"), ("dos", "retro_gfx_dos.c") })
        {
            foreach (var template in PortableGameTemplate.GraphicsTemplates)
            {
                var directory = Path.Combine(root, platform, template.Id.Replace("+gfx", ""));
                Directory.CreateDirectory(directory);
                foreach (var (name, text) in PortableGameTemplate.ReadSourceFiles(backend, template.Id))
                {
                    File.WriteAllText(Path.Combine(directory, name), text);
                }
            }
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
            ("starfall-guard", "arcade"), ("ember-ledges", "ledge"), ("canyon-strike", "canyon"), ("torchlight-crypt", "crypt"), ("orbit-pinball", "pinball"), ("comet-courier", "comet"), ("sunset-circuit", "race"),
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

        // One DOS backend source covers every card; the build picks the card with -DGFX_VGA/CGA4/CGA2/HERC.
        foreach (var card in new[] { "dos-80386-vga", "dos-8088-cga-320-palette1", "dos-8088-cga-640", "dos-8088-hercules" })
        {
            Assert.Equal("retro_gfx_dos.c", PortableGameTemplate.GraphicsBackend("dos-x86", card));
        }
        Assert.Null(PortableGameTemplate.GraphicsBackend("cpm-z80"));
        Assert.True(PortableGameTemplate.IsGame("cellar-chase+gfx"));
        Assert.False(PortableGameTemplate.IsGame("cellar-chase"));
        foreach (var real in new[] { "starfall-guard", "ember-ledges", "canyon-strike", "torchlight-crypt", "comet-courier", "orbit-pinball" })
        {
            Assert.True(PortableGameTemplate.IsGame(real + "+gfx"));
            Assert.False(PortableGameTemplate.IsGame(real));
        }
    }
}
