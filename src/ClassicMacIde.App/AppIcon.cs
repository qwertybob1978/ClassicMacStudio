using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ClassicMacIde.App;

/// <summary>
/// The application icon (rainbow stripes, <c>Assets/ClassicStudio.ico</c>). <see cref="Install"/> makes it the default
/// <see cref="Window.Icon"/> of every window of the process, including windows created later, so the main window,
/// the wizards, dialogs and tool windows all share it (and the taskbar shows it).
/// </summary>
internal static class AppIcon
{
    private static readonly Uri IconUri = new("pack://application:,,,/Assets/ClassicStudio.ico");
    private static readonly Uri ImageUri = new("pack://application:,,,/Assets/ClassicStudio.png");
    private static bool _installed;

    /// <summary>The multi-size icon, frozen.</summary>
    public static ImageSource Icon { get; } = Load(IconUri);

    /// <summary>The large picture used in the About box and the start wizard.</summary>
    public static ImageSource Picture { get; } = Load(ImageUri);

    /// <summary>Gives every window of the process the icon unless it set its own. Call once, before the first window.</summary>
    public static void Install()
    {
        if (_installed)
        {
            return;
        }

        _installed = true;
        // Window.Icon cannot get a new default (its metadata is already registered for Window), so every window
        // receives the icon when it loads; the taskbar picks it up when the property changes.
        RoutedEventHandler apply = (sender, _) =>
        {
            if (sender is Window { Icon: null } window)
            {
                window.Icon = Icon;
            }
        };
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, apply);
    }

    private static ImageSource Load(Uri uri)
    {
        var frame = BitmapFrame.Create(uri);
        frame.Freeze();
        return frame;
    }
}
