using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Testing;

namespace ClassicMacIde.Core.Tests.Games;

public class MarsConquestTests
{
    private const string Template = "mars-conquest+gfx";

    [Theory]
    [InlineData("mac", "mac-plus-68k", 48, 32, 18)]
    [InlineData("mac", "mac-color-classic-68k", 64, 48, 18)]
    [InlineData("dos-x86", "dos-8088-hercules", 48, 32, 18)]
    [InlineData("dos-x86", "dos-8088-cga-320-palette1", 48, 32, 18)]
    [InlineData("dos-x86", "dos-80386-vga", 64, 48, 18)]
    [InlineData("amiga", "amiga-1200", 64, 48, 18)]
    [InlineData("c64", "c64-pal", 32, 20, 8)]
    [InlineData("c64", "c128-native-40", 32, 20, 8)]
    [InlineData("c64u", PlatformFamily.UltimateStock, 32, 20, 8)]
    [InlineData("c64u", PlatformFamily.UltimateU64, 64, 48, 18)]
    [InlineData("apple2", AppleGraphics.Enhanced128Id, 32, 20, 8)]
    public void TheEditionExportsItsTerrainAndUnitBudget(string platform, string hardware, int size, int cap, int entries)
    {
        Assert.Contains(PortableGameTemplate.GraphicsTemplatesFor(platform, hardware), t => t.Id == Template);
        var backend = PortableGameTemplate.GraphicsBackend(platform, hardware)!;
        var files = PortableGameTemplate.ReadSourceFiles(backend, Template, hardware);
        Assert.Contains("#define MARS_CAP " + cap, files["mars_edition.h"]);
        Assert.Contains("#define TECH_COUNT " + entries, files["tech_table.h"]);

        foreach (var mission in new[] { "red_plain", "valley_of_winds", "test_map" })
        {
            var json = files[mission + ".cmlevel"];
            var map = LevelDocument.FromJson(json);
            Assert.Equal(json, LevelDocument.FromJson(map.ToJson()).ToJson());
            Assert.Equal(mission == "test_map" ? 16 : size, map.Width);
            Assert.Equal(map.Width, map.Height);
            Assert.Equal(2, map.Objects.Count(o => o.Start && o.Kind == "castrum"));
            Assert.Contains(map.Objects, o => o.Kind == "ferrite" && map.Cells[o.Y * map.Width + o.X] == 7);
        }

        var tree = TechDocument.FromJson(files["mars.cmtech"]);
        Assert.Empty(tree.Validate(root: "castrum"));
        Assert.Equal(files["mars.cmtech"], tree.ToJson());
        var units = UnitDocument.FromJson(files["mars.cmunit"]);
        var sprites = SpriteDataset.FromJson(files["mars.cmsprites"]);
        Assert.Empty(units.Validate(sprites));
        Assert.Contains(units.Units, u => u.Id == "legionary" && u.Members > 1);
        Assert.Equal(5, files.Keys.Count(n => n.EndsWith(".cmtest", StringComparison.Ordinal)));
    }

    [Fact]
    public void CompactProfilesAndFullProfilesHaveTheirOwnMaps()
    {
        string Terrain(string backend, string hardware) =>
            PortableGameTemplate.ReadSourceFiles(backend, Template, hardware)["valley_of_winds.cmlevel"];
        Assert.NotEqual(Terrain("retro_gfx_c64.c", "c64-pal"), Terrain("retro_gfx_c64.c", "c128-native-40"));
        Assert.NotEqual(Terrain("retro_gfx_c64.c", "c64-pal"), Terrain("retro_gfx_apple2.c", AppleGraphics.Enhanced128Id));
        Assert.NotEqual(Terrain("retro_gfx_amiga.c", "amiga-1200"), Terrain("retro_gfx_dos.c", "dos-80386-vga"));
        Assert.False(PortableGameTemplate.Fits(Template, "apple2", "apple-iie"));
        Assert.False(PortableGameTemplate.Fits(Template, "cpm-z80"));
    }

    [Fact]
    public void TechTreeReportsCyclesAndDependenciesLockedByTheMission()
    {
        var doc = MarsContent.Tech(MarsEdition.For("retro_gfx_dos.c", "dos-80386-vga"));
        var solar = doc.Nodes.Single(n => n.Id == "solar");
        var factory = doc.Nodes.Single(n => n.Id == "fabrica");
        solar.Requires.All.Add(factory.Id);
        Assert.Contains(doc.Validate(root: "castrum"), problem => problem.Contains("Cycle", StringComparison.Ordinal));
        solar.Requires.All.Remove(factory.Id);
        factory.AvailableIn = [2];
        Assert.Contains(doc.Validate(root: "castrum"), problem => problem.Contains("testudo: unreachable in mission 1", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("dos-80386-vga")]
    [InlineData("c64-pal")]
    public void EndingScriptsReachTheirConditionsDeterministically(string profile)
    {
        if (HostGameTestDriver.FindGcc() is null) return;
        var files = PortableGameTemplate.ReadSourceFiles("retro_gfx_host.c", Template, profile);
        var game = GameTestGames.Find("mars-conquest")!;
        var directory = Directory.CreateTempSubdirectory("mars-conquest-");
        try
        {
            var driver = new HostGameTestDriver(files, directory.FullName);
            var probe = driver.Play(new GameTestScript
            {
                Name = "mars-rules",
                Steps = [GameTestStep.Press("8q")],
            }, 1);
            Assert.Equal("1", probe.State["path_distances"]);
            Assert.Equal("1", probe.State["fog_reveal"]);
            Assert.Equal("40", probe.State["first_wave_tick"]);
            Assert.Equal("100", probe.State["first_cargo"]);
            Assert.Equal("100", probe.State["harvest_credits"]);
            foreach (var script in GameTestGenerator.ForGame(game, files))
            {
                var result = GameTestRunner.Run(script, driver);
                Assert.True(result.Status == GameTestStatus.Passed, $"{script.Name}: {result.Message}");
                var first = driver.Play(script, script.Steps.Count);
                var second = driver.Play(script, script.Steps.Count);
                Assert.Equal(first.Frames, second.Frames);
                Assert.InRange(first.Frames, 1, 1801);
                Assert.Equal(first.Ending, second.Ending);
                Assert.Equal(first.State.OrderBy(p => p.Key), second.State.OrderBy(p => p.Key));
            }
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
