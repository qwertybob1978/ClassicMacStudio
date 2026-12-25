using System.Diagnostics;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Sound;
using ClassicMacIde.Core.Testing;

namespace ClassicMacIde.Core.Tests.Games;

/// <summary>Metro Planner: its generated assets (rule tables, terrain, art, sound), the template wiring and a headless play.</summary>
public sealed class MetroPlannerTests
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "cms-metro-" + Environment.ProcessId);

    static MetroPlannerTests() =>
        AppDomain.CurrentDomain.ProcessExit += (_, _) => { try { Directory.Delete(Root, true); } catch (IOException) { } };

    private static Dictionary<string, string> Sources(string backend = "retro_gfx_host.c") =>
        PortableGameTemplate.ReadSourceFiles(backend, PortableGameTemplate.MetroId + PortableGameTemplate.GraphicsSuffix);

    [Fact]
    public void TheRuleTablesValidateAndTheTerrainIsAFullMap()
    {
        var data = MetroTemplateAssets.CreateData();
        Assert.Empty(data.Validate());
        Assert.Equal(10, data.FindTable("tools")!.Rows.Count);
        Assert.Equal(MetroTemplateAssets.MapHeight * data.FindTable("scenarios")!.Rows.Count, data.FindTable("terrain")!.Rows.Count);
        // Every city has land of its own.
        Assert.Equal(data.FindTable("scenarios")!.Rows.Count, data.FindTable("terrain")!.Rows.Select(row => row[0]).Chunk(MetroTemplateAssets.MapHeight)
            .Select(rows => string.Concat(rows)).Distinct().Count());
        Assert.All(MetroTemplateAssets.Terrain, row =>
        {
            Assert.Equal(MetroTemplateAssets.MapWidth, row.Length);
            Assert.All(row, c => Assert.Contains(c, ".~T"));
        });
        // The start cell and the street of the example city are open land.
        Assert.All(Enumerable.Range(9, 17), x => Assert.NotEqual('~', MetroTemplateAssets.Terrain[9][x]));
        var files = Sources();
        Assert.Equal(data.ToJson(), files["metro.cmdata"]);
        Assert.Contains("#define TOOLS_COUNT 10", files["metro_data.h"]);
    }

    [Fact]
    public void TheArtIsEightByEightAndTheSpriteSheetMatchesTheHeader()
    {
        Assert.Equal(MetroTemplateAssets.Tiles.Length, MetroTemplateAssets.Tiles.Select(tile => tile.Name).Distinct().Count());
        foreach (var (name, rows) in MetroTemplateAssets.Tiles)
        {
            Assert.True(rows.Length == 8, name);
            Assert.All(rows, row => Assert.Matches("^[0-9a-f.]{8}$", row));
        }

        var files = Sources();
        var sheet = SpriteDataset.FromJson(files["metro.cmsprites"]);
        Assert.Equal(MetroTemplateAssets.Tiles.Length, sheet.Sprites.Count);
        Assert.Contains("MA_COUNT", files["metro_art.h"]);
        Assert.True(MetroTemplateAssets.Tiles.Length <= 128, "The C64 backend keeps 128 tiles by default.");
    }

    [Fact]
    public void TheSoundSheetHasEffectsAndATuneAndExportsItsTables()
    {
        var sound = MetroTemplateAssets.CreateSound();
        Assert.Empty(sound.Validate());
        Assert.Equal(["click", "build", "alarm", "error"], sound.Effects.Select(effect => effect.Name));
        Assert.Equal(sound.ToJson(), SoundProject.FromJson(sound.ToJson()).ToJson());
        var header = Sources()["game_sound.h"];
        Assert.Contains("SFX_CLICK", header);
        Assert.Contains("SFX_JINGLE_CITY_THRIVES", header);
        Assert.Contains("RETRO_SOUND_SONG", header);
    }

    [Fact]
    public void EveryGraphicsBackendGetsTheSameGameFiles()
    {
        foreach (var backend in new[] { "retro_gfx_mac.c", "retro_gfx_dos.c", "retro_gfx_amiga.c", "retro_gfx_c64.c", "retro_gfx_apple2.c" })
        {
            var files = Sources(backend);
            foreach (var name in new[] { "main.c", "metro_engine.h", "metro_gfx.h", "metro_data.h", "metro_art.h", "game_sound.h", "metro.cmdata", "metro.cmsprites", "metro.cmsound", backend })
            {
                Assert.True(files.ContainsKey(name), backend + " " + name);
            }
        }

        Assert.True(PortableGameTemplate.IsGame("metro-planner+gfx"));
        Assert.False(PortableGameTemplate.IsGame("metro-planner"));
        Assert.Contains(PortableGameTemplate.GraphicsTemplatesFor("amiga"), template => template.Id == "metro-planner+gfx");
        Assert.DoesNotContain(PortableGameTemplate.GraphicsTemplatesFor("apple2", "apple-iie-hires"), template => template.Id == "metro-planner+gfx");
        Assert.DoesNotContain(PortableGameTemplate.GraphicsTemplatesFor("c64"), template => template.Id == "metro-planner+gfx");
        Assert.DoesNotContain(PortableGameTemplate.GraphicsTemplatesFor("apple2", "apple-iiee-128k"), template => template.Id == "metro-planner+gfx");
        Assert.DoesNotContain(ExampleGames.For("cpm-z80"), example => example.TemplateId.StartsWith("metro-planner", StringComparison.Ordinal));
    }

    [Fact]
    public void TheGameCompilesAsPedanticC89WithAndWithoutTheTestHooks()
    {
        if (HostGameTestDriver.FindGcc() is not { } gcc && Environment.GetEnvironmentVariable("CMS_REQUIRE_GCC") != "1") return;
        gcc = HostGameTestDriver.FindGcc()!;
        var directory = Path.Combine(Root, "c89");
        Directory.CreateDirectory(directory);
        foreach (var (name, text) in Sources()) File.WriteAllText(Path.Combine(directory, name), text);
        foreach (var hooks in new[] { "-DRETRO_TEST_HOOKS=1", "-DNO_HOOKS=1" })
        {
            var info = new ProcessStartInfo(gcc) { WorkingDirectory = directory, RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
            foreach (var argument in new[] { "-fsyntax-only", "-std=c89", "-pedantic", "-Wall", "-Wextra", "-Wno-unused-function", "-Wno-unused-parameter", "-Werror", "-DRETRO_GRAPHICS=1", hooks, "main.c" }) info.ArgumentList.Add(argument);
            if (Path.GetDirectoryName(gcc) is { Length: > 0 } bin) info.Environment["PATH"] = bin + Path.PathSeparator + info.Environment["PATH"];
            using var process = Process.Start(info)!;
            var output = process.StandardError.ReadToEnd() + process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, hooks + ":\n" + output);
        }
    }

    [GameHostFact]
    public void TheCityGrowsWhenBuiltAndTheFrameShowsMapToolbarAndBars()
    {
        var exe = GameHost.Build("metro-planner", Path.Combine(Root, "host"));
        var blank = GameHost.Play(exe, "");
        var city = GameHost.Play(exe, MetroScripts.Keys("win")!);
        Assert.True(int.Parse(city["colors"]) >= 8);
        Assert.NotEqual(blank["checksum"], city["checksum"]);
        Assert.Equal(city["checksum"], GameHost.Play(exe, MetroScripts.Keys("win")!)["checksum"]);
        Assert.Equal("0", city["ending"]);
        Assert.True(int.Parse(city["pop"]) >= 400);
        Assert.Equal("20000", blank["funds"]);
    }

    [GameHostFact]
    public void BuildingNeedsFundsAndFreeLandAndTheTaxCannotLeaveItsRange()
    {
        var exe = GameHost.Build("metro-planner", Path.Combine(Root, "host2"));
        // A power plant costs 1500: thirteen of them leave 500, a fourteenth would not be built.
        var plants = GameHost.Play(exe, "6" + string.Concat(Enumerable.Range(0, 14).Select(_ => " d")));
        Assert.Equal("500", plants["funds"]);
        // The same cell twice costs once; the tax rises to 20 and stops there.
        Assert.Equal("19980", GameHost.Play(exe, "1  ")["funds"]);
        Assert.Equal("20", GameHost.Play(exe, new string('+', 30) + "n")["approval"]);
        Assert.Equal("1", GameHost.Play(exe, "n")["months"]);
    }
}
