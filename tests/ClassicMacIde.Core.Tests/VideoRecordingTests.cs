using ClassicMacIde.Core.Video;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class VideoRecordingTests
{
    private static VideoRecordingRequest Request(string program = @"C:\work\build\TRACKER.EXE") => new()
    {
        ProgramPath = program, OutputPath = @"C:\videos\song.mp4", Seconds = 204,
    };

    [Fact]
    public void ASongWithoutARowSpeedStillHasALength()
    {
        var song = new ClassicMacIde.Core.Sound.SoundProject { Tempo = 125, RowsPerBeat = 4, Speed = 0, FrameHz = 50 };
        song.Patterns.Clear();
        song.Patterns.Add(new ClassicMacIde.Core.Sound.SoundPattern { Rows = 64 });
        song.Order = [0, 0];
        Assert.Equal(128 * 6 / 50.0, ClassicMacIde.Core.Sound.SoundSequencer.Seconds(song), 6);
    }

    [Fact]
    public void TheRecordingMachineHasASoundBlasterAndNoOtherSoundSource()
    {
        var text = DosboxRecorder.Configuration(DosboxRecorder.ForTracker(Request()), @"C:\work\capture");

        Assert.Contains("sbtype=sb16", text);
        Assert.Contains("pcspeaker=false", text);
        Assert.Contains("gus=false", text);
        Assert.Contains("cycles=max", text);
        Assert.Contains("machine=svga_s3", text);
        Assert.Contains("mount c \"C:\\work\\build\"", text);
        Assert.Contains("TRACKER.EXE /C:sb16 /V:vga /R:44100", text);
    }

    [Fact]
    public void TheTrackerStartsPausedSoTheSongIsRecordedFromItsFirstRow()
    {
        var request = DosboxRecorder.ForTracker(Request());

        Assert.Equal(" r", request.KeysBefore);
        Assert.Equal(" ", request.KeysAfter);
    }

    [Fact]
    public void TheVideoKeepsAFourByThreePictureAndMapsSound()
    {
        var arguments = DosboxRecorder.FfmpegArguments([@"C:\c\a.avi", @"C:\c\b.avi"], Request());
        var graph = arguments[arguments.ToList().IndexOf("-filter_complex") + 1];

        Assert.Equal(1440, Request().Width);
        Assert.Contains("scale=1440:1080", graph);
        Assert.Contains("concat=n=2:v=1:a=1", graph);
        Assert.Contains("atrim=start=0", graph);
        Assert.Contains("afade=t=out:st=202:d=2", graph);
        Assert.Contains("[a]", arguments);
        Assert.Contains("aac", arguments);
    }

    [Fact]
    public void ASilentOrMissingSoundTrackIsRecognised()
    {
        Assert.Equal(-3.4, VideoSound.PeakOf("[Parsed_volumedetect_0 @ 1] max_volume: -3.4 dB"));
        Assert.True(VideoSound.PeakOf("max_volume: -91.0 dB") < VideoSound.SilenceDb);
        Assert.Null(VideoSound.PeakOf("Output file does not contain any stream"));
    }
}
