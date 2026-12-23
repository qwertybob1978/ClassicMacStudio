using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms.Source.Gfxwin;

namespace ClassicMacIde.App;

/// <summary>
/// Designer preview of gfxwin (C64/C128 pixel-graphics) widgets: the Core renderer draws each widget with the real
/// bitmap font into a one-bit picture, shown here at one screen pixel per device-independent pixel.
/// </summary>
public partial class MainWindow
{
    /// <summary>True for a C64/C128 project built from gfxwin widgets (its registry differs from the petwin text widgets).</summary>
    private bool CurrentProjectIsGfxWinForm =>
        AssetPlatformId == "c64" && _formTypeName == GfxWinForm.FormTypeName;

    private static FrameworkElement CreateGfxWinPreview(DesignerControl model)
    {
        var image = GfxWinRenderer.Render(model);
        var ink = Color.FromRgb((byte)(image.Ink >> 16), (byte)(image.Ink >> 8), (byte)image.Ink);
        var paper = Color.FromRgb((byte)(image.Paper >> 16), (byte)(image.Paper >> 8), (byte)image.Paper);
        var pixels = new byte[image.Width * image.Height * 4];
        for (var index = 0; index < image.Pixels.Length; index++)
        {
            var color = image.Pixels[index] == 1 ? ink : paper;
            pixels[index * 4] = color.B;
            pixels[index * 4 + 1] = color.G;
            pixels[index * 4 + 2] = color.R;
            pixels[index * 4 + 3] = 255;
        }

        var bitmap = BitmapSource.Create(image.Width, image.Height, 96, 96, PixelFormats.Bgra32, null, pixels, image.Width * 4);
        bitmap.Freeze();
        var element = new Image { Source = bitmap, Width = image.Width, Height = image.Height, Stretch = Stretch.None };
        RenderOptions.SetBitmapScalingMode(element, BitmapScalingMode.NearestNeighbor);
        element.SnapsToDevicePixels = true;
        return element;
    }
}
