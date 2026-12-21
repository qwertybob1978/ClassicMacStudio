namespace ClassicMacIde.Core;

/// <summary>Zoom levels and ruler tick spacing for the form designer.</summary>
public static class DesignerZoom
{
    public const double Minimum = 0.25;
    public const double Maximum = 4.0;

    /// <summary>The fixed zoom choices (the UI adds "Fit").</summary>
    public static IReadOnlyList<double> Levels { get; } = [1.0, 1.5, 2.0, 3.0];

    /// <summary>
    /// Computes the zoom that makes content fit a viewport, leaving
    /// <paramref name="margin"/> pixels on every side. Clamped to the allowed range.
    /// </summary>
    public static double Fit(
        double viewportWidth,
        double viewportHeight,
        double contentWidth,
        double contentHeight,
        double margin = 24)
    {
        if (!double.IsFinite(viewportWidth) || !double.IsFinite(viewportHeight) ||
            contentWidth <= 0 || contentHeight <= 0)
        {
            return 1.0;
        }

        var available = Math.Min(
            (viewportWidth - (2 * margin)) / contentWidth,
            (viewportHeight - (2 * margin)) / contentHeight);
        return available > 0 ? Math.Clamp(available, Minimum, Maximum) : Minimum;
    }

    /// <summary>
    /// Returns minor and major tick spacing in design pixels such that minor
    /// ticks are at least ~6 device pixels apart and labelled major ticks at
    /// least ~50 device pixels apart. Major is always a multiple of minor.
    /// </summary>
    public static (int Minor, int Major) RulerSteps(double zoom)
    {
        if (!double.IsFinite(zoom) || zoom <= 0)
        {
            zoom = 1.0;
        }

        int[] minors = [1, 2, 5, 10, 20, 50, 100, 200];
        int[] majors = [10, 20, 50, 100, 200, 500, 1000];
        var minor = minors.FirstOrDefault(step => step * zoom >= 6);
        if (minor == 0)
        {
            minor = minors[^1];
        }

        var major = majors.FirstOrDefault(
            step => step % minor == 0 && step > minor && step * zoom >= 50);
        if (major == 0)
        {
            major = majors[^1];
        }

        return (minor, major);
    }

    /// <summary>Formats a zoom factor for display, for example <c>150%</c>.</summary>
    public static string Format(double zoom) =>
        $"{Math.Round(zoom * 100):0}%";
}
