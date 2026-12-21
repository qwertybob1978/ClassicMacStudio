using System.Globalization;

namespace ClassicMacIde.Core.Platforms.Dos;

/// <summary>One showcase page: the catalog widgets shown on it plus its navigation label.</summary>
public sealed record ShowcasePage(int Index, int Count, IReadOnlyList<DesignerControl> Widgets, DesignerControl Label)
{
    /// <summary>Widgets followed by the page label (what the page form contains).</summary>
    public IReadOnlyList<DesignerControl> AllControls => [.. Widgets, Label];
}

/// <summary>
/// Generates a showcase of every FreeRTOSx86 catalog widget, spread over pages that each fit the target display.
/// Widget controls are named <c>w_*</c>; the page label is <c>nav_label</c>.
/// </summary>
public static class WidgetShowcaseGenerator
{
    private const int Margin = 4;
    private const int Gap = 4;
    private const int HeaderHeight = 16;

    /// <summary>Lays the whole catalog out as pages sized for <paramref name="profile"/>.</summary>
    public static IReadOnlyList<ShowcasePage> CreatePages(MacTargetProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var registry = FreeRTOSx86WidgetCatalog.CreateRegistry();
        var width = profile.ScreenWidth;
        var height = profile.ScreenHeight;
        var maxWidth = width - 2 * Margin;
        var maxHeight = height - 2 * Margin - HeaderHeight;
        var top = Margin + HeaderHeight;

        var pages = new List<List<DesignerControl>> { new() };
        double x = Margin, y = top, rowHeight = 0;
        foreach (var descriptor in FreeRTOSx86WidgetCatalog.Descriptors)
        {
            var definition = descriptor.Definition;
            var w = Math.Min(definition.DefaultWidth, maxWidth);
            var h = Math.Min(definition.DefaultHeight, maxHeight);
            if (x + w > width - Margin)
            {
                x = Margin;
                y += rowHeight + Gap;
                rowHeight = 0;
            }

            if (y + h > height - Margin)
            {
                pages.Add(new());
                x = Margin;
                y = top;
                rowHeight = 0;
            }

            var id = "w_" + definition.Id.Replace('-', '_');
            var control = registry.CreateControl(id, definition.Id, x, y, definition.DefaultText)
                .WithGeometry(x, y, w, h);
            pages[^1].Add(control);
            x += w + Gap;
            rowHeight = Math.Max(rowHeight, h);
        }

        var result = new List<ShowcasePage>();
        for (var i = 0; i < pages.Count; i++)
        {
            var label = registry.CreateControl(
                    "nav_label",
                    "static-text",
                    Margin,
                    2,
                    string.Create(CultureInfo.InvariantCulture, $"PAGE {i + 1}/{pages.Count}"))
                .WithGeometry(Margin, 2, Math.Min(120, maxWidth), 12);
            result.Add(new ShowcasePage(i, pages.Count, pages[i], label));
        }

        return result;
    }

    /// <summary>The project for one showcase page.</summary>
    public static ClassicMacProject CreatePageProject(MacTargetProfile profile, ShowcasePage page)
    {
        var form = new MacFormProperties
        {
            ShowTitleBar = false,
            CenterOnScreen = true,
            Movable = false,
            Resizable = false,
            HasCloseBox = false,
            HasZoomBox = false,
            Width = profile.ScreenWidth,
            Height = profile.ScreenHeight,
        };
        var name = string.Create(CultureInfo.InvariantCulture, $"Showcase{page.Index + 1:00}");
        return new ClassicMacProject(
            name, profile.Id, name, page.AllControls, "MainForm", null, form, null, DosRetroPlatform.PlatformId);
    }

    /// <summary>
    /// Writes one project per page into <c>directory/page-NN/</c> (project file plus generated sources) and returns
    /// the project file paths in page order; open the first one in the IDE.
    /// </summary>
    public static IReadOnlyList<string> CreateShowcaseProject(string directory, string profileId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        var profile = FreeRTOSx86TargetProfiles.All.FirstOrDefault(item => item.Id == profileId) ??
            throw new ArgumentException($"'{profileId}' is not a buildable DOS profile.", nameof(profileId));
        var platform = new DosRetroPlatform();
        var files = new List<string>();
        foreach (var page in CreatePages(profile))
        {
            var project = CreatePageProject(profile, page);
            var pageDirectory = Path.Combine(directory, string.Create(CultureInfo.InvariantCulture, $"page-{page.Index + 1:00}"));
            Directory.CreateDirectory(pageDirectory);
            platform.WriteGeneratedSources(project, pageDirectory);
            var file = Path.Combine(pageDirectory, project.Name + ".cmideproj");
            ClassicMacProjectSerializer.Save(file, project);
            files.Add(file);
        }

        return files;
    }

    /// <summary>Fraction (0..1) of pixels that differ by more than <paramref name="channelTolerance"/>; 1 if sizes differ.</summary>
    public static double CompareImages(NativePreviewImage expected, NativePreviewImage actual, int channelTolerance = 0)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(actual);
        if (expected.Width != actual.Width || expected.Height != actual.Height || expected.DepthBits != actual.DepthBits)
        {
            return 1;
        }

        var differing = 0;
        for (var i = 0; i < expected.Pixels.Length; i++)
        {
            if (Math.Abs(expected.Pixels[i] - actual.Pixels[i]) > channelTolerance)
            {
                differing++;
            }
        }

        return expected.Pixels.Length == 0 ? 0 : (double)differing / expected.Pixels.Length;
    }
}
