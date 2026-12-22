using System.Diagnostics;
using ClassicMacIde.Core.Data;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.Core.Tests.Games;

/// <summary>Orbit Pinball: the table data, the shipped sound project, the registration and C89 conformance.</summary>
public sealed class OrbitPinballTests
{
    private static IReadOnlyDictionary<string, string> Sources() =>
        PortableGameTemplate.ReadSourceFiles("retro_gfx_host.c", PortableGameTemplate.PinballId);

    [Fact]
    public void TheTableIsA24By72TileMapWithShapesInsideTheWorld()
    {
        var data = DataSet.FromJson(Sources()["pinball.cmdata"]);
        Assert.Empty(data.Validate());
        var rows = data.FindTable("rows")!;
        Assert.Equal(72, rows.Rows.Count);
        Assert.All(rows.Rows, row => Assert.Equal(24, row[0].Length));
        Assert.All(rows.Rows, row => Assert.All(row[0], c => Assert.Contains(c, " .#W|")));

        var segs = data.FindTable("segs")!;
        Assert.InRange(segs.Rows.Count, 10, 64);
        foreach (var row in segs.Rows)
        {
            var values = row.Take(4).Select(int.Parse).ToArray();
            Assert.InRange(values[0], 0, 191);
            Assert.InRange(values[2], 0, 191);
            Assert.InRange(values[1], 0, 575);
            Assert.InRange(values[3], 0, 575);
        }

        Assert.Equal(6, data.FindTable("bumpers")!.Rows.Count);
        Assert.Equal(2, data.FindTable("flippers")!.Rows.Count);
        Assert.Equal(10, data.FindTable("bonus")!.Rows.Count);
        Assert.Equal(3, segs.Rows.Count(row => row[4] == "4"));
        Assert.True(long.Parse(data.FindTable("tuning")!.Rows[0][data.FindTable("tuning")!.ColumnIndex("target_score")]) > 0);
        Assert.Contains("pinball_data.h", Sources().Keys);
        Assert.Contains("SEGS_COUNT", Sources()["pinball_data.h"]);
    }

    [Fact]
    public void TheSoundProjectHasAnEffectForEveryEventAndALoopingTune()
    {
        var sound = SoundProject.FromJson(PinballStarterAssets.CreateSound().ToJson());
        Assert.Empty(sound.Validate());
        Assert.Equal(PinballStarterAssets.EffectNames, sound.Effects.Select(effect => effect.Name));
        Assert.Equal(0, sound.LoopIndex);
        Assert.NotEmpty(sound.Order);
        Assert.True(sound.Patterns.All(pattern => pattern.Channels.Count == sound.ChannelCount));
        Assert.Contains("pinball.cmsound", Sources().Keys);
    }

    [Fact]
    public void ThePinballTemplateIsOfferedWhereTheGraphicsBackendAndMemoryAllow()
    {
        foreach (var platform in new[] { "mac", "dos-x86", "amiga", "c64" })
        {
            Assert.Contains(ExampleGames.For(platform), example => example.TemplateId == PortableGameTemplate.PinballId);
        }

        Assert.DoesNotContain(ExampleGames.For("apple2"), example => example.TemplateId == PortableGameTemplate.PinballId);
        Assert.DoesNotContain(ExampleGames.For("cpm-z80"), example => example.TemplateId == PortableGameTemplate.PinballId);
        Assert.Contains(ExampleGames.For("apple2", AppleGraphics.Enhanced128Id), example => example.TemplateId == PortableGameTemplate.PinballId);
        Assert.True(PortableGameTemplate.IsGame(PortableGameTemplate.PinballId));
    }

    [GameHostFact]
    public void TheEngineAndViewCompileAsStrictC89()
    {
        var directory = Path.Combine(Path.GetTempPath(), "cms-pinball-c89-" + Environment.ProcessId);
        Directory.CreateDirectory(directory);
        try
        {
            foreach (var (name, text) in Sources())
            {
                File.WriteAllText(Path.Combine(directory, name), text);
            }

            var info = new ProcessStartInfo(GameHost.Gcc!) { WorkingDirectory = directory, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            foreach (var argument in new[] { "-std=c89", "-pedantic", "-Wall", "-Wno-unused-function", "-DRETRO_GRAPHICS=1", "-DRETRO_TEST_HOOKS=1", "-fsyntax-only", "main.c" })
            {
                info.ArgumentList.Add(argument);
            }

            if (Path.GetDirectoryName(GameHost.Gcc!) is { } bin)
            {
                info.Environment["PATH"] = bin + Path.PathSeparator + info.Environment["PATH"];
            }

            using var process = Process.Start(info)!;
            var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0 && !output.Contains("warning", StringComparison.Ordinal), output);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }
}
