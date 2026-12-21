using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms.Dos;

namespace ClassicMacIde.App;

/// <summary>Native preview: the generated form drawn by the real LVGL, built with a host C compiler.</summary>
public partial class MainWindow
{
    private Window? _nativePreviewWindow;
    private Image? _nativePreviewImage;
    private TextBlock? _nativePreviewStatus;

    private async void NativePreviewButton_Click(object sender, RoutedEventArgs e)
    {
        if (_projectFilePath is null ||
            TargetProfileSelector.SelectedItem is not MacTargetProfile profile ||
            !GenerateNonMacSources())
        {
            return;
        }

        var roots = new[] { AppContext.BaseDirectory, Environment.CurrentDirectory };
        var tools = DosToolchain.Locate(roots);
        var gcc = DosNativePreview.LocateGcc(roots);
        if (tools.RuntimeDirectory is null || gcc is null)
        {
            StatusText.Text = gcc is null
                ? "Native preview needs a host C compiler (MinGW-w64 gcc). Install MSYS2 mingw64 or set CMS_GCC."
                : "Native preview: the DOS runtime was not found.";
            return;
        }

        var previewDirectory = Path.Combine(Path.GetDirectoryName(tools.RuntimeDirectory)!, "preview");
        var cache = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ClassicMacStudio",
            "native-preview");
        NativePreviewButton.IsEnabled = false;
        StatusText.Text = "Native preview: building with LVGL (the first run compiles LVGL and takes a while)...";
        try
        {
            var image = await DosNativePreview.RenderAsync(new NativePreviewRequest(
                Path.GetDirectoryName(_projectFilePath)!,
                tools.RuntimeDirectory,
                previewDirectory,
                cache,
                profile.ScreenWidth,
                profile.ScreenHeight,
                gcc));
            ShowNativePreview(image, profile);
            StatusText.Text = $"Native preview: {image.Width} x {image.Height}, {image.DepthBits}-bit, drawn by LVGL.";
        }
        catch (Exception exception)
        {
            AppendBuildOutput("Native preview failed: " + exception.Message);
            StatusText.Text = "Native preview failed; see the build output.";
        }
        finally
        {
            NativePreviewButton.IsEnabled = true;
        }
    }

    private void ShowNativePreview(NativePreviewImage image, MacTargetProfile profile)
    {
        var pixels = new byte[image.Pixels.Length];
        for (var i = 0; i < pixels.Length; i++)
        {
            pixels[i] = image.DepthBits == 1 ? (byte)(image.Pixels[i] != 0 ? 255 : 0) : image.Pixels[i];
        }

        var bitmap = BitmapSource.Create(
            image.Width, image.Height, 96, 96, PixelFormats.Gray8, null, pixels, image.Width);
        bitmap.Freeze();
        if (_nativePreviewWindow is null || !_nativePreviewWindow.IsLoaded)
        {
            _nativePreviewImage = new Image { Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(_nativePreviewImage, BitmapScalingMode.NearestNeighbor);
            _nativePreviewStatus = new TextBlock { Margin = new Thickness(8, 4, 8, 4) };
            var layout = new DockPanel { Background = Brushes.Black };
            DockPanel.SetDock(_nativePreviewStatus, Dock.Bottom);
            _nativePreviewStatus.Foreground = Brushes.Gainsboro;
            layout.Children.Add(_nativePreviewStatus);
            layout.Children.Add(_nativePreviewImage);
            _nativePreviewWindow = new Window
            {
                Title = "Native preview",
                Owner = this,
                Width = Math.Min(image.Width + 40, 1400),
                Height = Math.Min(image.Height + 100, 900),
                Content = layout,
            };
            _nativePreviewWindow.Show();
        }

        _nativePreviewImage!.Source = bitmap;
        _nativePreviewStatus!.Text = $"{profile.DisplayName} - real LVGL render";
        _nativePreviewWindow.Activate();
    }
}
