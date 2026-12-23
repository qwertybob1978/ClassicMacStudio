using ClassicMacIde.Core.Sound;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class SoundTutorialProjectTests
{
    [Fact]
    public void TutorialProjectHasTwoEightSidSongsAndANote()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tutorial-" + Guid.NewGuid().ToString("N"));
        try
        {
            var file = SoundTutorialProject.Create(dir);
            Assert.True(File.Exists(file));
            foreach (var name in new[] { "depot.cmsound", "bach-8sid.cmsound" })
            {
                var song = SoundProject.Load(Path.Combine(dir, "assets", "sound", name));
                Assert.Equal(8, song.SidCount);
                Assert.True(song.ReserveEffectVoices);
                Assert.Empty(song.Validate());
                Assert.True(song.ChannelCount > 8);
            }
            Assert.True(File.Exists(Path.Combine(dir, "docs", "SOUND-TUTORIAL.md")));
        }
        finally { if (Directory.Exists(dir)) { Directory.Delete(dir, true); } }
    }
}
