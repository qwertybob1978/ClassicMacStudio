using ClassicMacIde.Core.Platforms.Toolchains;
using ClassicMacIde.Core.Sound;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class SoundTutorialProjectTests
{
    [Theory]
    [InlineData("grieg-mountain-king")]
    [InlineData("bach-wtk1-prelude1")]
    [InlineData("neon-horizon")]
    public void TutorialProjectHasThreeEightSidSongsAndTheChosenOneIsTheTune(string tune)
    {
        var dir = Path.Combine(Path.GetTempPath(), "tutorial-" + Guid.NewGuid().ToString("N"));
        try
        {
            var file = SoundTutorialProject.Create(dir, tune);
            Assert.True(File.Exists(file));
            var tuneFiles = Directory.GetFiles(Path.Combine(dir, "assets", "sound"), "*.cmsound");
            Assert.Equal("song.cmsound", Path.GetFileName(Assert.Single(tuneFiles)));
            Assert.True(File.Exists(Path.Combine(dir, "src", "sid_player.s")));
            Assert.False(File.Exists(Path.Combine(dir, "src", "retro_game.h")));
            Assert.Equal(tune, SoundProject.Load(tuneFiles[0]).Name);
            var songs = tuneFiles.Concat(Directory.GetFiles(Path.Combine(dir, "docs", "songs"), "*.cmsound")).ToArray();
            Assert.Equal(3, songs.Length);
            foreach (var path in songs)
            {
                var song = SoundProject.Load(path);
                Assert.Equal(8, song.SidCount);
                Assert.True(song.ReserveEffectVoices);
                Assert.Empty(song.Validate());
                Assert.True(song.ChannelCount > 8);
            }
            Assert.True(File.Exists(Path.Combine(dir, "docs", "SOUND-TUTORIAL.md")));
        }
        finally { if (Directory.Exists(dir)) { Directory.Delete(dir, true); } }
    }

    public static TheoryData<string> EverySong => new(SoundTutorialProject.Songs.Concat(SoundTutorialProject.OriginalSongs).Select(s => s.Id).Distinct());

    [Theory]
    [MemberData(nameof(EverySong))]
    public void TheEightSidTutorialBuildsWithEverySong(string tune)
    {
        var dir = Path.Combine(Path.GetTempPath(), "tutorial-" + Guid.NewGuid().ToString("N"));
        try
        {
            SoundTutorialProject.Create(dir, tune);
            var plan = SourceBuildPlan.Create("c64u", "c64u-u64", "Tune", dir, GuestEmulator.RepoRoot());
            if (!plan.CanBuild) { return; } // cc65 is not installed on this machine
            Directory.CreateDirectory(Path.Combine(dir, "build"));
            foreach (var copy in plan.Copies) { File.Copy(copy.Source, copy.Destination, overwrite: true); }
            foreach (var file in plan.Files) { File.WriteAllText(file.Path, file.Content); }
            foreach (var step in plan.Steps)
            {
                var info = new System.Diagnostics.ProcessStartInfo(step.FileName)
                {
                    WorkingDirectory = step.WorkingDirectory, RedirectStandardOutput = true, RedirectStandardError = true,
                };
                foreach (var argument in step.Arguments) { info.ArgumentList.Add(argument); }
                foreach (var (key, value) in step.Environment ?? new Dictionary<string, string>()) { info.Environment[key] = value; }
                using var process = System.Diagnostics.Process.Start(info)!;
                var stdout = process.StandardOutput.ReadToEndAsync();
                var stderr = process.StandardError.ReadToEndAsync();
                Assert.True(process.WaitForExit(120_000), step.FileName);
                Assert.True(process.ExitCode == 0, stdout.Result + stderr.Result);
            }
        }
        finally { if (Directory.Exists(dir)) { Directory.Delete(dir, true); } }
    }

    [Theory]
    [InlineData("c64-pal")]
    [InlineData("c128-native-80")]
    public void TutorialProjectForAC64OrC128HasThreeVoiceSongs(string profile)
    {
        var dir = Path.Combine(Path.GetTempPath(), "tutorial-" + Guid.NewGuid().ToString("N"));
        try
        {
            SoundTutorialProject.Create(dir, "neon-horizon", profile);
            var songs = Directory.GetFiles(dir, "*.cmsound", SearchOption.AllDirectories);
            Assert.Equal(3, songs.Length);
            foreach (var path in songs)
            {
                var song = SoundProject.Load(path);
                Assert.Equal(1, song.SidCount);
                Assert.Empty(song.Validate());
            }
        }
        finally { if (Directory.Exists(dir)) { Directory.Delete(dir, true); } }
    }

    [Theory]
    [InlineData("amiga-500")]
    [InlineData("amiga-1200")]
    public void TutorialProjectForAnAmigaIsAModProject(string profile)
    {
        var dir = Path.Combine(Path.GetTempPath(), "tutorial-" + Guid.NewGuid().ToString("N"));
        try
        {
            SoundTutorialProject.Create(dir, "neon-horizon", profile);
            Assert.True(File.Exists(Path.Combine(dir, "src", "modplayer.c")));
            var songs = Directory.GetFiles(dir, "*.cmsound", SearchOption.AllDirectories);
            Assert.Equal(3, songs.Length);
            Assert.All(songs, path => Assert.Equal(4, SoundProject.Load(path).ChannelCount));
        }
        finally { if (Directory.Exists(dir)) { Directory.Delete(dir, true); } }
    }

    [Fact]
    public void TutorialProjectForDosIsADosTrackerProject()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tutorial-" + Guid.NewGuid().ToString("N"));
        try
        {
            SoundTutorialProject.Create(dir, "neon-horizon", "dos-80386-vga");
            Assert.True(File.Exists(Path.Combine(dir, "src", "dosplayer.c")));
            var songs = Directory.GetFiles(dir, "*.cmsound", SearchOption.AllDirectories);
            Assert.Equal(3, songs.Length);
            Assert.All(songs, path => Assert.Equal(12, SoundProject.Load(path).ChannelCount));
        }
        finally { if (Directory.Exists(dir)) { Directory.Delete(dir, true); } }
    }

    [Fact]
    public void NeonHorizonIsAnOriginalMultiThemeSongWithManyNotes()
    {
        var result = SoundExamples.Import(SoundExamples.All.Single(e => e.Id == "neon-horizon"), "sid6581");
        Assert.True(result.Project.Patterns.Count >= 8, "several patterns");
        var notes = result.Project.Patterns.SelectMany(p => p.Channels.SelectMany(c => c)).Count(n => n.Pitch >= 0);
        Assert.True(notes > 1000);
        Assert.Equal("CC0 1.0", SoundExamples.All.Single(e => e.Id == "neon-horizon").Licence);
    }
}
