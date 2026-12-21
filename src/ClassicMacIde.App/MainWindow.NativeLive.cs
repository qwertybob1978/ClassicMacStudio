using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms.Dos;

namespace ClassicMacIde.App;

/// <summary>Live native view: the real-LVGL render beside the designer, refreshed (debounced) after each edit.</summary>
public partial class MainWindow
{
    private static readonly TimeSpan LiveNativeDelay = TimeSpan.FromMilliseconds(500);
    private readonly SemaphoreSlim _liveNativeGate = new(1, 1);
    private RenderDebouncer? _liveNativeDebouncer;
    private DisplayGeometry _liveGeometry = new(1, 1);
    private (int Width, int Height) _liveImageSize;

    private bool LiveNativeActive => LiveNativeToggle.IsChecked == true;

    private static BitmapSource NativeBitmap(NativePreviewImage image)
    {
        var pixels = new byte[image.Pixels.Length];
        for (var i = 0; i < pixels.Length; i++)
        {
            pixels[i] = image.DepthBits == 1 ? (byte)(image.Pixels[i] != 0 ? 255 : 0) : image.Pixels[i];
        }

        var bitmap = BitmapSource.Create(
            image.Width, image.Height, 96, 96, PixelFormats.Gray8, null, pixels, image.Width);
        bitmap.Freeze();
        return bitmap;
    }

    private void LiveNativeToggle_Changed(object sender, RoutedEventArgs e)
    {
        var on = LiveNativeActive;
        NativePane.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        if (on)
        {
            _liveNativeDebouncer ??= new RenderDebouncer(
                LiveNativeDelay,
                LiveNativeRenderAsync,
                error => Dispatcher.BeginInvoke(() => SetLiveNativeStatus("Native render failed: " + error.Message)));
            RequestLiveNativeRender();
        }
        else
        {
            _liveNativeDebouncer?.Cancel();
        }
    }

    private void NativeSquareToggle_Changed(object sender, RoutedEventArgs e) => ApplyLiveNativeShape();

    private void SetLiveNativeStatus(string text)
    {
        NativeLiveStatus.Text = text;
        NativeLiveOverlay.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Called after every edit; restarts the debounce when the live view is on.</summary>
    private void RequestLiveNativeRender()
    {
        if (!LiveNativeActive || _loadingProject || _liveNativeDebouncer is null)
        {
            return;
        }

        SetLiveNativeStatus("Rendering...");
        _liveNativeDebouncer.Request();
    }

    private async Task LiveNativeRenderAsync(CancellationToken token)
    {
        // Generating the sources reads the designer state, so it runs on the UI thread (quietly).
        var prepared = await Dispatcher.InvokeAsync(PrepareLiveNativeRequest);
        if (token.IsCancellationRequested)
        {
            return;
        }

        if (prepared.Error is not null)
        {
            await Dispatcher.InvokeAsync(() => SetLiveNativeStatus(prepared.Error));
            return;
        }

        await _liveNativeGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            var image = await DosNativePreview.RenderAsync(prepared.Request!, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            await Dispatcher.InvokeAsync(() =>
            {
                if (token.IsCancellationRequested || !LiveNativeActive)
                {
                    return;
                }

                NativeLiveImage.Source = NativeBitmap(image);
                _liveGeometry = DisplayGeometry.For(prepared.Profile!);
                _liveImageSize = (image.Width, image.Height);
                ApplyLiveNativeShape();
                SetLiveNativeStatus(string.Empty);
            });
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            // Keep the last good image; just say why it is stale.
            await Dispatcher.InvokeAsync(() => SetLiveNativeStatus("Render failed (showing last good image): " + exception.Message));
        }
        finally
        {
            _liveNativeGate.Release();
        }
    }

    private (NativePreviewRequest? Request, MacTargetProfile? Profile, string? Error) PrepareLiveNativeRequest()
    {
        if (_projectFilePath is null || TargetProfileSelector.SelectedItem is not MacTargetProfile profile)
        {
            return (null, null, "Save the project to see the native view.");
        }

        try
        {
            if (!GenerateNonMacSources(quiet: true))
            {
                return (null, null, "Could not generate the sources.");
            }
        }
        catch (Exception exception)
        {
            return (null, null, "Could not generate the sources: " + exception.Message);
        }

        var roots = new[] { AppContext.BaseDirectory, Environment.CurrentDirectory };
        var tools = DosToolchain.Locate(roots);
        var gcc = DosNativePreview.LocateGcc(roots);
        if (tools.RuntimeDirectory is null || gcc is null)
        {
            return (null, null, gcc is null
                ? "Native view needs a host C compiler (MinGW-w64 gcc). Install MSYS2 mingw64 or set CMS_GCC."
                : "Native view: the DOS runtime was not found.");
        }

        var request = new NativePreviewRequest(
            Path.GetDirectoryName(_projectFilePath)!,
            tools.RuntimeDirectory,
            Path.Combine(Path.GetDirectoryName(tools.RuntimeDirectory)!, "preview"),
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ClassicMacStudio",
                "native-preview"),
            profile.ScreenWidth,
            profile.ScreenHeight,
            gcc);
        return (request, profile, null);
    }

    private void ApplyLiveNativeShape()
    {
        if (_liveImageSize.Height == 0)
        {
            return;
        }

        var aspect = NativeSquareToggle.IsChecked == true
            ? (double)_liveImageSize.Width / _liveImageSize.Height
            : _liveGeometry.DisplayAspect;
        NativeLiveImage.Width = _liveImageSize.Width;
        NativeLiveImage.Height = _liveImageSize.Width / aspect;
    }

    /// <summary>Clicking the native picture selects the widget under the cursor in the designer.</summary>
    private void NativeLiveImage_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_liveImageSize.Height == 0 || NativeLiveImage.ActualWidth <= 0 || NativeLiveImage.ActualHeight <= 0)
        {
            return;
        }

        var point = e.GetPosition(NativeLiveImage);
        var x = point.X * _liveImageSize.Width / NativeLiveImage.ActualWidth;
        var y = point.Y * _liveImageSize.Height / NativeLiveImage.ActualHeight;
        var hit = _controls.AsEnumerable().Reverse().Select(control => control.Model).FirstOrDefault(model =>
            x >= model.X && x < model.X + model.Width &&
            y >= model.Y && y < model.Y + model.Height);
        if (hit is not null)
        {
            SelectControl(hit.Id);
        }
    }
}
