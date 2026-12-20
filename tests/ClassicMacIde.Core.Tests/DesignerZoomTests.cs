using ClassicMacIde.Core;

namespace ClassicMacIde.Core.Tests;

public class DesignerZoomTests
{
    [Fact]
    public void FitScalesToTheLimitingDimensionWithMargins()
    {
        // 512x342 content in a 1100x800 viewport with 24px margins:
        // width allows (1100-48)/512 = 2.05, height (800-48)/342 = 2.19.
        var zoom = DesignerZoom.Fit(1100, 800, 512, 342);

        Assert.Equal((1100 - 48) / 512.0, zoom, 6);
    }

    [Theory]
    [InlineData(10, 10)]
    [InlineData(0, 0)]
    [InlineData(double.NaN, 500)]
    public void FitIsClampedAndNeverInvalid(double width, double height)
    {
        var zoom = DesignerZoom.Fit(width, height, 512, 342);

        Assert.InRange(zoom, DesignerZoom.Minimum, DesignerZoom.Maximum);
    }

    [Fact]
    public void FitIsCappedAtTheMaximum() =>
        Assert.Equal(DesignerZoom.Maximum, DesignerZoom.Fit(9000, 9000, 100, 100));

    [Theory]
    [InlineData(1.0, 10, 50)]
    [InlineData(2.0, 5, 50)]
    [InlineData(3.0, 2, 20)]
    [InlineData(0.5, 20, 100)]
    public void RulerStepsKeepTicksReadable(double zoom, int minor, int major)
    {
        var steps = DesignerZoom.RulerSteps(zoom);

        Assert.Equal((minor, major), steps);
    }

    [Theory]
    [InlineData(0.25)]
    [InlineData(0.5)]
    [InlineData(1.0)]
    [InlineData(1.5)]
    [InlineData(2.0)]
    [InlineData(3.0)]
    [InlineData(4.0)]
    public void MajorIsAlwaysAMultipleOfMinorAndSpacedForLabels(double zoom)
    {
        var (minor, major) = DesignerZoom.RulerSteps(zoom);

        Assert.Equal(0, major % minor);
        Assert.True(major > minor);
        Assert.True(minor * zoom >= 6 || minor == 200);
    }

    [Fact]
    public void FormatShowsWholePercent() =>
        Assert.Equal("150%", DesignerZoom.Format(1.5));
}
