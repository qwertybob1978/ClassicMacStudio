using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Testing;

namespace ClassicMacIde.Core.Tests.Games;

/// <summary>Lantern Reach and Thistle Raid: their rules on the host, their platforms and their native 1-bit editions.</summary>
public class FlightGamesTests
{
    private static Dictionary<string, string> Play(string game, string keys)
    {
        var directory = Directory.CreateTempSubdirectory("flight-host-").FullName;
        try
        {
            return GameHost.Play(GameHost.Build(game, directory), keys);
        }
        finally
        {
            try { Directory.Delete(directory, true); } catch (IOException) { }
        }
    }

    private static string Script(string game, string ending) =>
        EditorGameScripts.Keys(game, ending, GameTestGames.TemplateSources(game))!;

    [GameHostFact]
    public void LanternReachCanBeWonLostAndQuit()
    {
        var won = Play("lantern-reach", Script("lantern-reach", "win"));
        Assert.Equal("0", won["ending"]);
        Assert.True(long.Parse(won["credits"]) >= 1600);
        var lost = Play("lantern-reach", Script("lantern-reach", "lose"));
        Assert.Equal("1", lost["ending"]);
        Assert.Equal("0", lost["hull"]);
        Assert.Equal("2", Play("lantern-reach", "q")["ending"]);
    }

    [GameHostFact]
    public void ThistleRaidCanBeWonLostAndQuit()
    {
        var won = Play("thistle-raid", Script("thistle-raid", "win"));
        Assert.Equal("0", won["ending"]);
        Assert.Equal("3", won["mission"]);
        Assert.True(int.Parse(won["done"]) >= 8);
        var lost = Play("thistle-raid", Script("thistle-raid", "lose"));
        Assert.Equal("1", lost["ending"]);
        Assert.Equal("0", lost["lives"]);
        Assert.Equal("2", Play("thistle-raid", "q")["ending"]);
    }

    [Theory]
    [InlineData("lantern-reach")]
    [InlineData("thistle-raid")]
    public void OnlyTheSixteenAndThirtyTwoBitPlatformsOfferTheGame(string game)
    {
        foreach (var platform in new[] { "mac", "dos-x86", "amiga" })
            Assert.Contains(ExampleGames.For(platform), example => example.TemplateId == game + "+gfx");
        foreach (var platform in new[] { "c64", "c64u", "apple2", "cpm-z80" })
            Assert.DoesNotContain(ExampleGames.For(platform), example => example.TemplateId == game + "+gfx");
        foreach (var card in new[] { "dos-8088-cga-640", "dos-8088-cga-320-palette0", "dos-8088-cga-320-palette1" })
            Assert.False(PortableGameTemplate.Fits(game + "+gfx", "dos-x86", card));
        foreach (var card in new[] { "dos-80386-vga", "dos-8088-hercules" })
            Assert.True(PortableGameTemplate.Fits(game + "+gfx", "dos-x86", card));
    }

    [Theory]
    [InlineData("lantern-reach", "retro_gfx_dos.c", "dos-8088-hercules", 720, 348)]
    [InlineData("thistle-raid", "retro_gfx_dos.c", "dos-8088-hercules", 720, 348)]
    [InlineData("lantern-reach", "retro_gfx_mac.c", "mac-plus-68k", 512, 342)]
    [InlineData("thistle-raid", "retro_gfx_mac.c", "mac-se-68k", 512, 342)]
    public void OneBitScreensGetTheirOwnNativeEdition(string game, string backend, string hardware, int width, int height)
    {
        var files = PortableGameTemplate.ReadSourceFiles(backend, game + "+gfx", hardware);
        Assert.Contains($"#define FLIGHT_W {width}", files["flight_edition.h"]);
        Assert.Contains($"#define FLIGHT_H {height}", files["flight_edition.h"]);
        Assert.Contains("#define FLIGHT_MONO 1", files["flight_edition.h"]);
        Assert.Contains("flight_mono.c", files.Keys);
        Assert.Contains("mars_mono_screen", files[backend]);
        Assert.DoesNotContain("retro_gfx_dirty.h", files.Keys);
        Assert.DoesNotContain("GFX_CGA", files[backend]);
        if (game == "thistle-raid")
        {
            Assert.Contains("thistle_mono.cmsprites", files.Keys);
            Assert.DoesNotContain("thistle.cmsprites", files.Keys);
            Assert.Contains("art_mask", files["thistle_art.h"]);
        }
    }

    [Theory]
    [InlineData("lantern-reach", "lantern.cmdata", "\"1600\"", "\"1650\"", "lantern_data.h")]
    [InlineData("thistle-raid", "thistle.cmdata", "\"600\"", "\"650\"", "thistle_data.h")]
    public void AnEditedAssetIsExportedAtTheNextBuild(string game, string asset, string before, string after, string header)
    {
        var root = Directory.CreateTempSubdirectory("flight-refresh-").FullName;
        try
        {
            var platform = DesignerPlatforms.For("amiga");
            GameWorkspace.CreateProject(platform, game + "+gfx", ExampleGames.ProfileOf("amiga"), Path.Combine(root, "g.cmideproj"));
            var path = GameWorkspace.FindData(root, "src", asset)!;
            var text = File.ReadAllText(path);
            Assert.Contains(before, text);
            Assert.Empty(FlightGameAssets.Refresh(root, "src", "amiga"));
            File.WriteAllText(path, text.Replace(before, after));
            Assert.Contains(header, FlightGameAssets.Refresh(root, "src", "amiga"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
