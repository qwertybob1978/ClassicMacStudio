using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests;

public sealed class FloppySetupTests
{
    [Fact]
    public void ReadsABoardFromGreaseweazleInfo()
    {
        var check = FloppySetup.EvaluateGreaseweazleInfo(
            ["Host Tools: 1.23", "Device:", "  Port:     COM3", "  Model:    Greaseweazle V4", "  Firmware: 1.6"]);
        Assert.True(check.Passed);
        Assert.Equal("Greaseweazle V4, firmware 1.6.", check.Summary);
        Assert.Null(check.Advice);
    }

    [Fact]
    public void ReportsAMissingBoardUpdateModeAndNewerFirmware()
    {
        Assert.False(FloppySetup.EvaluateGreaseweazleInfo(["Host Tools: 1.23", "Device:", "  Not found"]).Passed);
        Assert.False(FloppySetup.EvaluateGreaseweazleInfo(["  Model: Greaseweazle V4", "  Firmware: 1.6 (Bootloader)"]).Passed);
        var older = FloppySetup.EvaluateGreaseweazleInfo(
            ["  Model: Greaseweazle V4", "  Firmware: 1.4", "*** New firmware version 1.6 is available"]);
        Assert.True(older.Passed);
        Assert.Contains("gw update", older.Advice, StringComparison.Ordinal);
    }

    [Fact]
    public void ChecksTheDetectedCommodoreDriveAgainstTheDisk()
    {
        Assert.True(FloppySetup.EvaluateXumDetect([" 8: 1541 "], ProjectDiskImage.Commodore, 8).Passed);
        Assert.False(FloppySetup.EvaluateXumDetect([" 8: 1541 "], ProjectDiskImage.Commodore, 9).Passed);
        Assert.False(FloppySetup.EvaluateXumDetect(["error: no xum1541 device found"], ProjectDiskImage.Commodore, 8).Passed);
        Assert.False(FloppySetup.EvaluateXumDetect([" 8: 1541 "], ProjectDiskImage.Commodore1581, 8).Passed);
    }

    [Theory]
    [InlineData("Ar.Mean: 200.02ms = 299.97 RPM", 0, 300, true)]
    [InlineData("Ar.Mean: 166.66ms = 360.01 RPM", 0, 300, false)]
    [InlineData("** FATAL ERROR:", 1, 300, false)]
    public void ChecksTheMeasuredSpeed(string line, int exitCode, int expected, bool passed) =>
        Assert.Equal(passed, FloppySetup.EvaluateSpeed([line], exitCode, expected).Passed);

    [Fact]
    public void TheScratchTestWritesAndVerifiesOnlyTheFirstTrack()
    {
        var image = Path.Combine(Path.GetTempPath(), "scratch.img");
        var command = FloppySetup.ScratchTrackWrite(ProjectDiskImage.Dos360, Path.Combine(Path.GetTempPath(), "gw.exe"), image,
            new() { GreaseweazleDoubleStep = true, GreaseweazleVerify = false });
        Assert.Equal("write", command.Arguments[0]);
        Assert.Equal(image, command.Arguments[^1]);
        Assert.Equal("--tracks=c=0:h=0", Assert.Single(command.Arguments, argument => argument.StartsWith("--tracks=", StringComparison.Ordinal)));
        Assert.DoesNotContain("--no-verify", command.Arguments);
    }

    [Fact]
    public void XumIsOnlyExplainedForTheCommodoreDrive() =>
        Assert.Contains("works only with Commodore", FloppySetup.InterfaceExplanation(FloppyWriter.Greaseweazle, ProjectDiskImage.Dos),
            StringComparison.Ordinal);
}
