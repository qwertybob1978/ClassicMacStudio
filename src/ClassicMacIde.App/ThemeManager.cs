using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClassicMacIde.Core;

namespace ClassicMacIde.App;

/// <summary>
/// Applies an <see cref="IdeTheme"/> to the running application. Each token
/// becomes a <c>Theme.&lt;Token&gt;</c> brush resource, and the standard
/// <see cref="SystemColors"/> keys are overridden so default control
/// templates (menus, tabs, lists, text boxes) follow the theme live.
/// </summary>
public static class ThemeManager
{
    public static IdeTheme Current { get; private set; } = IdeTheme.Light;

    public static event EventHandler? ThemeChanged;

    /// <summary>
    /// Applies the persisted theme before any window exists and makes every
    /// window (dialogs, Help, Options, floating panes) follow the theme: a
    /// window without its own background or foreground references the theme
    /// resources, so a runtime switch repaints it too.
    /// </summary>
    public static void Install(string? persistedThemeId)
    {
        var themes = IdeThemeCatalog.LoadAll(IdeThemeCatalog.DefaultFolder());
        Apply(IdeThemeCatalog.Find(themes, persistedThemeId));
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnWindowInitialized));
    }

    private static void OnWindowInitialized(object sender, RoutedEventArgs e)
    {
        if (sender is not Window window)
        {
            return;
        }

        if (window.ReadLocalValue(Control.BackgroundProperty) == DependencyProperty.UnsetValue)
        {
            window.SetResourceReference(Control.BackgroundProperty, "Theme.Window");
        }

        if (window.ReadLocalValue(Control.ForegroundProperty) == DependencyProperty.UnsetValue)
        {
            window.SetResourceReference(Control.ForegroundProperty, "Theme.WindowText");
        }
    }

    public static void Apply(IdeTheme theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        // The stock Aero2 templates hard-code white; the Fluent dark mode of
        // .NET 10 themes every standard control, so use it for dark themes.
        // Light keeps the classic look.
#pragma warning disable WPF0001
        Application.Current.ThemeMode = theme.IsDark ? ThemeMode.Dark : ThemeMode.None;
#pragma warning restore WPF0001
        var resources = Application.Current.Resources;

        foreach (var (token, value) in theme.Colors)
        {
            resources["Theme." + token] = Frozen(value);
        }

        Brush Brush(string token) => (Brush)resources["Theme." + token];
        Color Color(string token) => ((SolidColorBrush)resources["Theme." + token]).Color;

        resources[SystemColors.WindowBrushKey] = Brush("Window");
        resources[SystemColors.WindowTextBrushKey] = Brush("WindowText");
        resources[SystemColors.ControlBrushKey] = Brush("Surface");
        resources[SystemColors.ControlTextBrushKey] = Brush("WindowText");
        resources[SystemColors.ControlLightBrushKey] = Brush("Surface");
        resources[SystemColors.ControlLightLightBrushKey] = Brush("Window");
        resources[SystemColors.ControlDarkBrushKey] = Brush("SurfaceBorder");
        resources[SystemColors.ControlDarkDarkBrushKey] = Brush("MutedText");
        resources[SystemColors.MenuBrushKey] = Brush("Surface");
        resources[SystemColors.MenuBarBrushKey] = Brush("Surface");
        resources[SystemColors.MenuTextBrushKey] = Brush("WindowText");
        resources[SystemColors.HighlightBrushKey] = Brush("Accent");
        resources[SystemColors.HighlightTextBrushKey] = Brush("AccentText");
        resources[SystemColors.InactiveSelectionHighlightBrushKey] = Brush("Hover");
        resources[SystemColors.InactiveSelectionHighlightTextBrushKey] = Brush("WindowText");
        resources[SystemColors.GrayTextBrushKey] = Brush("MutedText");
        resources[SystemColors.InfoBrushKey] = Brush("Surface");
        resources[SystemColors.InfoTextBrushKey] = Brush("WindowText");
        resources[SystemColors.ControlTextColorKey] = Color("WindowText");
        resources[SystemColors.WindowColorKey] = Color("Window");
        resources[SystemColors.ControlColorKey] = Color("Surface");
        resources[SystemColors.HighlightColorKey] = Color("Accent");

        Current = theme;
        ThemeChanged?.Invoke(null, EventArgs.Empty);
    }

    private static SolidColorBrush Frozen(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}
