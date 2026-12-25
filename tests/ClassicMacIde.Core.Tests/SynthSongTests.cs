using ClassicMacIde.Core.Sound;
using ClassicMacIde.Core.Sound.Songs;
using Xunit;
using Xunit.Abstractions;

namespace ClassicMacIde.Core.Tests;

public sealed class SynthSongTests(ITestOutputHelper output)
{
    public static TheoryData<string> Ids => [.. SynthSongs.All.Select(s => s.Id)];

    [Fact]
    public void TheOriginalSongsDifferInTitleTempoKeyAndForm()
    {
        Assert.Equal(10, SynthSongs.All.Count);
        Assert.Equal(10, SynthSongs.All.Select(s => s.Short).Distinct().Count());
        Assert.Equal(10, SoundExamples.OriginalSongs.Count());
        var songs = SynthSongs.All.Where(s => s.Melody is null).ToList();
        Assert.Equal(9, songs.Count);
        Assert.Equal(9, songs.Select(s => s.Id).Distinct().Count());
        Assert.Equal(9, songs.Select(s => s.Short).Distinct().Count());
        Assert.All(songs, s => Assert.InRange(s.Short.Length, 1, 8));
        Assert.Equal(9, songs.Select(s => Math.Round(s.Bpm)).Distinct().Count());
        Assert.Equal(9, songs.Select(s => string.Join(",", s.Scale.Order()) + "/" + s.Scale[0]).Distinct().Count());
        Assert.Equal("neon-horizon", SidTrackerProject.DefaultExample);
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void ASongLastsTwoToThreeAndAHalfMinutesAndLoops(string id)
    {
        var song = SynthSongs.Find(id)!;
        Assert.InRange(song.Seconds, 130, 210);
        Assert.All(song.Sections, s => Assert.Equal(0, s.Bars % 4));
        var project = SynthSongs.Arrange(id, SynthVariant.Sid8);
        Assert.InRange(project.LoopIndex, 1, project.Order.Count - 1);
        // The buildup: the first pattern has fewer sounding voices than the busiest.
        int Voices(int order) => project.Patterns[project.Order[order]].Channels.Count(c => c.Any(n => n.Pitch >= 0));
        Assert.True(Voices(0) + 5 <= Enumerable.Range(0, project.Order.Count).Max(Voices));
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void EveryMachineGetsAnEditableDocumentWithMelodyBassAndRhythm(string id)
    {
        var channels = new Dictionary<SynthVariant, int>
        {
            [SynthVariant.Sid1] = 3, [SynthVariant.Sid2] = 5, [SynthVariant.Sid4] = 9, [SynthVariant.Sid8] = 18, [SynthVariant.Paula] = 4, [SynthVariant.Dos] = 12,
        };
        foreach (var (variant, count) in channels)
        {
            var project = SynthSongs.Arrange(id, variant);
            Assert.Equal(count, project.ChannelCount);
            Assert.Empty(project.Validate());
            var again = SoundProject.FromJson(project.ToJson());
            Assert.Equal(project.Order, again.Order);

            var names = project.Order.SelectMany(p => project.Patterns[p].Channels.SelectMany(c => c)).Where(n => n.Pitch >= 0)
                .Select(n => project.Instruments[n.Instrument].Name).ToHashSet();
            Assert.Contains("Lead", names);
            Assert.Contains("Bass", names);
            Assert.Contains("Kick", names);
            Assert.Contains("Snare", names);
            // Track 1 is the melody on every machine.
            Assert.True(project.Order.Sum(p => project.Patterns[p].Channels[0].Count(n => n.Pitch >= 0 && project.Instruments[n.Instrument].Name == "Lead")) > 80);
        }
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void TheSidDataFitsTheC64AndThePlayersTakeIt(string id)
    {
        foreach (var (variant, sids, limit) in new[] { (SynthVariant.Sid1, 1, 14000), (SynthVariant.Sid2, 2, 20000), (SynthVariant.Sid4, 4, 24000), (SynthVariant.Sid8, 8, 32000) })
        {
            var project = SynthSongs.Arrange(id, variant);
            var (include, header) = SidTrackerProject.Export(project, 8);
            Assert.Contains($"SIDCOUNT = {sids}", include);
            Assert.Contains("#define SONG_TITLE \"" + SynthSongs.Find(id)!.Title + "\"", header);
            var lines = include.Split('\n').Select(l => l.Trim()).ToList();
            var bytes = lines.Where(l => l.Contains(".byte", StringComparison.Ordinal)).Sum(l => l.Count(c => c == ',') + 1)
                + 2 * lines.Where(l => l.Contains(".word", StringComparison.Ordinal)).Sum(l => l.Count(c => c == ',') + 1);
            output.WriteLine($"{id} {variant}: {project.Order.Count} orders, {project.Patterns.Count} patterns, {bytes} bytes of song data");
            Assert.InRange(bytes, 1000, limit);
        }

        var (_, data) = DosTrackerProject.Export(SynthSongs.Arrange(id, SynthVariant.Dos));
        Assert.Contains("__far sample0[]", data);
        var module = SoundTrackerExporters.BuildTrackerMod(SynthSongs.Arrange(id, SynthVariant.Paula));
        Assert.Equal("M.K.", System.Text.Encoding.ASCII.GetString(module, 1080, 4));
        output.WriteLine($"{id} MOD: {module.Length} bytes, {SynthSongs.Find(id)!.Seconds:0} s, {SynthSongs.Find(id)!.Bpm:0} BPM");
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void AModuleCarriesTheSongsTempo(string id)
    {
        var song = SynthSongs.Find(id)!;
        var project = SynthSongs.Arrange(id, SynthVariant.Paula);
        var module = SoundTrackerExporters.BuildTrackerMod(project);
        var first = 1084 + module[952] * 1024;
        var commands = Enumerable.Range(0, 4).Select(c => (Effect: module[first + c * 4 + 2] & 15, Param: (int)module[first + c * 4 + 3])).Where(x => x.Effect == 0xF).Select(x => x.Param).ToList();
        Assert.Contains(song.Speed, commands);
        Assert.Equal(song.Hz == 60, commands.Contains(150));
    }

    [Theory]
    [InlineData("c64", "c64-pal", 3)]
    [InlineData("c64u", "c64u-u64", 18)]
    public void ASoundEditorExampleSuitsTheMachine(string platformId, string profile, int tracks)
    {
        _ = profile;
        var song = SidTrackerProject.Arrange(SoundExamples.All.Single(e => e.Id == "glass-orbit"), platformId);
        Assert.Equal(tracks, song.ChannelCount);
        Assert.Equal(SidTrackerProject.SidCountFor(platformId), song.SidCount);
    }

    [Fact]
    public void AProjectCanBeCreatedWithAnOriginalSong()
    {
        var directory = Path.Combine(Path.GetTempPath(), "synth-" + Guid.NewGuid().ToString("N"));
        try
        {
            SoundTutorialProject.Create(directory, "voltage-runner", "c64-pal");
            var song = SoundProject.Load(Path.Combine(directory, "assets", "sound", "song.cmsound"));
            Assert.Equal("voltage-runner", song.Name);
            Assert.Equal(3, song.ChannelCount);
            Assert.Contains("Voltage Runner", File.ReadAllText(Path.Combine(directory, "src", "song_info.h")));
        }
        finally { if (Directory.Exists(directory)) { Directory.Delete(directory, true); } }
    }

    [Fact]
    public void TheDosSongFilesDecodeToTheSongsPatterns()
    {
        Assert.Equal(11, DosTrackerProject.SongFiles.Count);
        Assert.All(DosTrackerProject.SongFiles, f => Assert.True(f.FileName.Length <= 12, f.FileName));
        var song = SynthSongs.Arrange("chrome-tide", SynthVariant.Dos);
        var file = DosTrackerProject.SongFileOf(song);
        Assert.Equal("CTS1", System.Text.Encoding.ASCII.GetString(file, 0, 4));
        Assert.Equal((12, 60, 9), (file[4], file[5], file[6]));
        Assert.Equal(song.Order.Count, file[10]);
        Assert.Equal("Chrome Tide", System.Text.Encoding.ASCII.GetString(file, 13, 40).TrimEnd('\0'));
        Assert.InRange(file.Length, 5000, 64000);
    }
}
