using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Testing;

namespace ClassicMacIde.Core.Tests.Games;

public class MarsConquestTests
{
    private const string Template = "mars-conquest+gfx";

    [Theory]
    [InlineData("mac", "mac-plus-68k", 64, 48, 18)]
    [InlineData("mac", "mac-color-classic-68k", 64, 48, 18)]
    [InlineData("dos-x86", "dos-8088-hercules", 48, 32, 18)]
    [InlineData("dos-x86", "dos-8088-cga-320-palette1", 48, 32, 18)]
    [InlineData("dos-x86", "dos-80386-vga", 64, 48, 18)]
    [InlineData("amiga", "amiga-1200", 64, 48, 18)]
    [InlineData("c64", "c64-pal", 32, 20, 8)]
    [InlineData("c64", "c128-native-40", 32, 20, 8)]
    [InlineData("c64u", PlatformFamily.UltimateStock, 32, 20, 8)]
    [InlineData("c64u", PlatformFamily.UltimateU64, 48, 48, 18)]
    [InlineData("apple2", AppleGraphics.Enhanced128Id, 32, 20, 8)]
    public void TheEditionExportsItsTerrainAndUnitBudget(string platform, string hardware, int size, int cap, int entries)
    {
        Assert.Contains(PortableGameTemplate.GraphicsTemplatesFor(platform, hardware), t => t.Id == Template);
        var backend = PortableGameTemplate.GraphicsBackend(platform, hardware)!;
        var files = PortableGameTemplate.ReadSourceFiles(backend, Template, hardware);
        Assert.Contains("#define MARS_CAP " + cap, files["mars_edition.h"]);
        Assert.Contains("#define TECH_COUNT " + entries, files["tech_table.h"]);

        Assert.Equal(6, MarsContent.Missions);
        foreach (var mission in MarsContent.MapNames)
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
        Assert.Equal(2 * MarsContent.Missions + 1, files.Keys.Count(n => n.EndsWith(".cmtest", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("dos-x86", "dos-8088-hercules", "retro_gfx_dos.c", "mars_herc.c", 720, 348, 35, 21)]
    [InlineData("mac", "mac-plus-68k", "retro_gfx_mac.c", "mars_mac1.c", 512, 342, 23, 20)]
    [InlineData("mac", "mac-se-68k", "retro_gfx_mac.c", "mars_mac1.c", 512, 342, 23, 20)]
    public void OneBitEditionsAreNativeFullScreenWithTheirOwnArt(string platform, string hardware, string backend, string renderer,
        int width, int height, int columns, int rows)
    {
        var files = PortableGameTemplate.ReadSourceFiles(backend, Template, hardware);
        var edition = files["mars_edition.h"];
        Assert.Contains("#define MARS_NATIVE_MONO 1", edition);
        Assert.Contains($"#define MARS_SCREEN_W {width}", edition);
        Assert.Contains($"#define MARS_SCREEN_H {height}", edition);
        Assert.Contains($"#define MARS_VIEW_COLS {columns}", edition);
        Assert.Contains($"#define MARS_VIEW_ROWS {rows}", edition);
        Assert.Contains("native", files["mars_target.h"], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("MONO_W " + width, files["mars_target.h"]);

        // The backend file is the Mars renderer: no portable 256 x 192 canvas, no scaling or dithering, no CGA or colour mode.
        var native = files[backend];
        Assert.DoesNotContain("GFX_HERC", native);
        Assert.DoesNotContain("GFX_CGA", native);
        Assert.DoesNotContain("RETRO_GFX_WIDTH", native);
        Assert.DoesNotContain("gfx_luma", native);
        Assert.DoesNotContain("gfx_scale", native);
        Assert.Contains("mars_mono_screen", native);
        Assert.False(files.ContainsKey("retro_gfx_dirty.h"));
        Assert.DoesNotContain("RETRO_MARS_PALETTE", native);
        Assert.False(files.ContainsKey("mars_palette.h"));
        Assert.False(files.ContainsKey("mars.cmspal"));
        Assert.Contains(platform == "mac" ? "NewWindow" : "0xB000", native);
        Assert.Equal(EditorAssetExport.RuntimeFile(renderer), native);

        // The art is the 1-bit set: 16 x 16 cells, two hand-built frames (friendly, hostile) for every unit and building.
        var sprites = SpriteDataset.FromJson(files["mars.cmsprites"]);
        Assert.All(sprites.Sprites, sprite => Assert.Equal(2, sprite.ColorCount));
        Assert.Contains(sprites.Sprites, s => s.Name == "castrum_body" && s.Width == 32 && s.Height == 32 && s.Frames.Count == 2);
        Assert.Contains(sprites.Sprites, s => s.Name == "legionary_body" && s.Width == 16 && s.Frames.Count == 2);
        Assert.Contains(sprites.Sprites, s => s.Name == "sand" && s.Width == 16 && s.Frames[0].Get(0, 0) is 0 or 1);
        var units = UnitDocument.FromJson(files["mars.cmunit"]);
        Assert.Equal(16, units.CellSize);
        Assert.Empty(units.Validate(sprites));
        Assert.DoesNotContain("static const unsigned char mars_pixels8", files["mars_art.h"]);
        Assert.Contains("16 x 16", files["mars_art.h"]);
        Assert.Contains("mars_pixels[MARS_ART_COUNT][32]", files["mars_art.h"]);
        Assert.NotEqual(files["mars_art.h"], PortableGameTemplate.ReadSourceFiles("retro_gfx_dos.c", Template, "dos-80386-vga")["mars_art.h"]);
    }

    [Fact]
    public void TheColourAndCgaEditionsKeepTheSharedBackends()
    {
        foreach (var (backend, hardware) in new[] { ("retro_gfx_dos.c", "dos-80386-vga"), ("retro_gfx_dos.c", "dos-8088-cga-320-palette1"),
                     ("retro_gfx_dos.c", "dos-8088-cga-640"), ("retro_gfx_mac.c", "mac-color-classic-68k") })
        {
            var files = PortableGameTemplate.ReadSourceFiles(backend, Template, hardware);
            Assert.DoesNotContain("MARS_NATIVE_MONO", files["mars_edition.h"]);
            Assert.Contains("RETRO_GFX_WIDTH", files[backend]);
            Assert.True(files.ContainsKey("mars_palette.h"));
        }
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
    [InlineData("dos-8088-hercules")]
    [InlineData("mac-plus-68k")]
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
                Assert.InRange(first.Frames, 1, 3601);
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
