namespace ClassicMacIde.Core;

/// <summary>How a mode looks on the monitor that target was used with: pixels are not always square.</summary>
/// <param name="DisplayAspect">Width divided by height of the whole picture on screen.</param>
/// <param name="PixelAspect">Width divided by height of one pixel (above 1 = wide pixels, below 1 = tall pixels).</param>
public sealed record DisplayGeometry(double DisplayAspect, double PixelAspect)
{
    /// <summary>
    /// Low-resolution modes of the CRT era (Amiga 640x256 or 1280x200, CGA 640x200 or 320x200, EGA 640x350, Hercules
    /// 720x348, VGA 320x200) fill a 4:3 monitor, so their pixels are wide or tall. Mac screens (built-in or
    /// separate) and 600-line-and-up modes have square pixels.
    /// </summary>
    public static DisplayGeometry For(string platformId, int width, int height)
    {
        var native = (double)width / height;
        var fillsFourByThree = platformId != "mac" && height < 600 && native > 4.0 / 3.0 + 0.01;
        var display = fillsFourByThree ? 4.0 / 3.0 : native;
        return new DisplayGeometry(display, display / native);
    }

    public static DisplayGeometry For(MacTargetProfile profile) =>
        For(profile.PlatformId, profile.ScreenWidth, profile.ScreenHeight);
}
