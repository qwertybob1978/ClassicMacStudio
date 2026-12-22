using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms.Source;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class RaceTrackExporterTests
{
    private static TrackDocument Sample() => TrackDocument.FromJson(
        PortableGameTemplate.ReadSourceFiles("retro_gfx_host.c", PortableGameTemplate.RaceId)["race.cmtrack"]);

    [Fact]
    public void TheBundledTrackFitsTheEngineAndGetsTheGenericNames()
    {
        var track = Sample();
        Assert.Empty(RaceTrackExporter.Check(track));
        var header = RaceTrackExporter.ToHeader(track, "generic");
        Assert.Contains("#define SUNSET_SLICES " + track.TotalSlices, header, StringComparison.Ordinal);
        Assert.Contains("#define TRK_SEGMENTS SUNSET_SEGMENTS", header, StringComparison.Ordinal);
        foreach (var table in new[] { "trk_length", "trk_curve", "trk_hill", "trk_obj_segment", "trk_checkpoints", "trk_car_speed" })
        {
            Assert.Contains(table, header, StringComparison.Ordinal);
        }

        Assert.All(header.Split('\n'), line => Assert.True(line.All(c => c < 128), line));
    }

    [Fact]
    public void TracksBeyondTheEngineLimitsAreRefused()
    {
        var track = Sample();
        track.Segments[0].Length = 4000;
        Assert.NotEmpty(RaceTrackExporter.Check(track));
        Assert.Throws<ArgumentException>(() => RaceTrackExporter.ToHeader(track, "generic"));

        var crowded = Sample();
        for (var i = 0; i < 13; i++) crowded.Segments[0].Objects.Add(new TrackObject { Type = "palm", Offset = 100 });
        Assert.Contains(RaceTrackExporter.Check(crowded), problem => problem.Contains("12", StringComparison.Ordinal));
    }

    [Fact]
    public void TheRacingGameIsAWorkspaceWithTheTrackAndSoundStarters()
    {
        var files = PortableGameTemplate.ReadSourceFiles("retro_gfx_c64.c", PortableGameTemplate.RaceId);
        Assert.Contains("race_track.h", files.Keys);
        Assert.Contains("race_data.h", files.Keys);
        Assert.StartsWith("#define RETRO_C64_MAX_TILES 64", files["retro_gfx_c64.c"], StringComparison.Ordinal);
        Assert.StartsWith("#define RACE_REDUCED 1", PortableGameTemplate.ReadSourceFiles("retro_gfx_amiga.c", PortableGameTemplate.RaceId)["main.c"], StringComparison.Ordinal);
        Assert.DoesNotContain("RACE_REDUCED 1", PortableGameTemplate.ReadSourceFiles("retro_gfx_dos.c", PortableGameTemplate.RaceId)["main.c"], StringComparison.Ordinal);
        Assert.Contains("race.cmsound", GameStarterAssets.For(PortableGameTemplate.RaceId).Keys);
    }
}
