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
            Assert.Equal("depot.cmsound", Path.GetFileName(Assert.Single(tuneFiles)));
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
