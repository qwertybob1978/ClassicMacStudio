using ClassicMacIde.Core.Sound;
using ClassicMacIde.Core.Video;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class TrackerRecordingTests
{
    [Fact]
    public void TheUltimateRecordsEightSidsAndARamExpansion()
    {
        var song = new SoundProject();
        var request = TrackerRecording.Vice("c64u", "c64u-u64", song, "t.prg", "t.mp4", 30);
        Assert.Contains("-sidextra", request.Options);
        Assert.Equal("7", request.Options[request.Options.ToList().IndexOf("-sidextra") + 1]);
        Assert.Contains("-reu", request.Options);
        Assert.False(request.C128);
        Assert.Equal("x64sc.exe", TrackerRecording.ViceProgram("c64u-u64"));
    }

    [Theory]
    [InlineData("c128-native-80", true, "-80col")]
    [InlineData("c128-native-40", false, "-40col")]
    public void TheC128RecordsItsChosenScreen(string profile, bool vdc, string option)
    {
        var request = TrackerRecording.Vice("c64", profile, new SoundProject(), "t.prg", "t.mp4", 30);
        Assert.True(request.C128);
        Assert.Equal(vdc, request.Vdc);
        Assert.Contains(option, request.Options);
        Assert.Equal("x128.exe", TrackerRecording.ViceProgram(profile));
    }

    [Theory]
    [InlineData("amiga-500", "A500", "kick34005.A500")]
    [InlineData("amiga-1200", "A1200", "kick40068.A1200")]
    public void TheAmigaRecordsItsModelWithItsKickstart(string profile, string model, string kickstart)
    {
        var request = TrackerRecording.Amiga(profile, "puae_libretro.dll", "t.adf", "system", "t.mp4", 30);
        Assert.Equal(model, request.Options["puae_model"]);
        Assert.Equal("auto", request.Options["puae_kickstart"]);
        Assert.Equal(kickstart, TrackerRecording.Kickstart(profile).CoreName);
    }

    [Fact]
    public void AMissingKickstartIsReported()
    {
        var directory = Directory.CreateTempSubdirectory("cms-kick-");
        try
        {
            var error = Assert.Throws<InvalidOperationException>(() =>
                TrackerRecording.PrepareKickstart("amiga-500", Path.Combine(directory.FullName, "system"), directory.FullName));
            Assert.Contains("Kickstart", error.Message);
        }
        finally { directory.Delete(true); }
    }
}
