using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class DisplayGeometryTests
{
    [Theory]
    [InlineData("amiga", 1280, 200, 4.0 / 3.0, 0.2083)]
    [InlineData("amiga", 640, 256, 4.0 / 3.0, 0.5333)]
    [InlineData("dos-x86", 640, 200, 4.0 / 3.0, 0.4167)]
    [InlineData("dos-x86", 320, 200, 4.0 / 3.0, 0.8333)]
    [InlineData("dos-x86", 720, 348, 4.0 / 3.0, 0.6443)]
    [InlineData("dos-x86", 640, 480, 4.0 / 3.0, 1.0)]
    [InlineData("mac", 512, 342, 512.0 / 342.0, 1.0)]
    [InlineData("dos-x86", 1024, 768, 4.0 / 3.0, 1.0)]
    public void PixelAspectFollowsTheMonitor(string platform, int width, int height, double display, double pixel)
    {
        var geometry = DisplayGeometry.For(platform, width, height);
        Assert.Equal(display, geometry.DisplayAspect, 3);
        Assert.Equal(pixel, geometry.PixelAspect, 3);
    }
}
