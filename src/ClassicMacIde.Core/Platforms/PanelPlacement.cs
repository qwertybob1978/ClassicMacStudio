namespace ClassicMacIde.Core.Platforms;

/// <summary>The area of the main window a pane docks into by default.</summary>
public enum DockZone
{
    /// <summary>The one big central area: editors as tabbed documents.</summary>
    Centre,
    /// <summary>Tall, narrow side area (trees, lists, palettes).</summary>
    Left,
    /// <summary>Tall side area for inspectors and property grids.</summary>
    Right,
    /// <summary>Wide, short area under the centre (logs, results, timelines).</summary>
    Bottom,
}

/// <summary>What a tool pane shows; the role and the preferred size decide its zone.</summary>
public enum PaneRole
{
    /// <summary>Trees and lists the user picks from: tall and narrow, so a left column.</summary>
    Navigator,
    /// <summary>A property grid for the selection: tall, so a right column.</summary>
    Properties,
    /// <summary>Output, test results, problems: wide and short, so the bottom strip.</summary>
    Log,
}

/// <summary>One tool pane with the size its content wants (device-independent pixels).</summary>
public sealed record PaneInfo(string Id, string Title, PaneRole Role, double Width, double Height)
{
    public DockZone Zone => Role switch
    {
        PaneRole.Navigator => DockZone.Left,
        PaneRole.Properties => DockZone.Right,
        _ => DockZone.Bottom,
    };

    /// <summary>The size of the pane along the axis of its zone: the width of a column, the height of the strip.</summary>
    public double Size => Zone == DockZone.Bottom ? Height : Width;
}

/// <summary>
/// The placement rule: editors are tabs of the one central area; tool panes go to the side or bottom by the shape of
/// their content, and a pane is shown only while an editor that uses it is in front (or the user opened it).
/// </summary>
public static class PanelPlacement
{
    /// <summary>Splitter and border allowance per docked side column.</summary>
    public const double SplitterWidth = 6;

    public static IReadOnlyList<PaneInfo> Panes { get; } =
    [
        new(DockIds.Project, "Project", PaneRole.Navigator, 230, 520),
        new(DockIds.Components, "Components", PaneRole.Navigator, 230, 520),
        new(DockIds.Inspector, "Inspector", PaneRole.Properties, 300, 520),
        new(DockIds.Output, "Output", PaneRole.Log, 720, 200),
        // The Music designer: instrument list (tall list), song/pattern properties, channel mixer (wide and short).
        new(DockIds.Instruments, "Instruments", PaneRole.Navigator, 230, 520),
        new(DockIds.MusicInspector, "Music Inspector", PaneRole.Properties, 300, 520),
        new(DockIds.Mixer, "Mixer", PaneRole.Log, 720, 200),
        new(DockIds.MeshParts, "Parts", PaneRole.Navigator, 200, 520),
        new(DockIds.MeshInspector, "Mesh inspector", PaneRole.Properties, 360, 520),
        new(DockIds.GeneratorSteps, "Steps", PaneRole.Navigator, 250, 520),
        new(DockIds.GeneratorInspector, "Generator inspector", PaneRole.Properties, 320, 520),
        new(DockIds.LevelTiles, "Level tiles", PaneRole.Navigator, 280, 520),
        new(DockIds.LevelInspector, "Level inspector", PaneRole.Properties, 270, 520),
        new(DockIds.ConfigInspector, "Config inspector", PaneRole.Properties, 280, 520),
    ];

    /// <summary>Panes that every editor offers: they show regardless of the front editor.</summary>
    public static IReadOnlyList<string> AlwaysVisible { get; } = [DockIds.Project, DockIds.Output];

    public static PaneInfo Info(string paneId) =>
        Panes.FirstOrDefault(pane => pane.Id == paneId) ?? throw new ArgumentException($"Unknown pane '{paneId}'.", nameof(paneId));

    /// <summary>The zone of an editor (always the centre) or of a tool pane.</summary>
    public static DockZone Zone(string id) =>
        Panes.FirstOrDefault(pane => pane.Id == id)?.Zone ?? DockZone.Centre;

    /// <summary>Whether a tool pane belongs to the editor in front: the form designer uses Components and the Inspector.</summary>
    public static bool Relevant(string? editorId, string paneId)
    {
        if (AlwaysVisible.Contains(paneId))
        {
            return true;
        }

        return paneId switch
        {
            DockIds.Components or DockIds.Inspector => editorId == EditorIds.Designer,
            DockIds.MusicInspector or DockIds.Instruments or DockIds.Mixer => editorId == EditorIds.Sound,
            DockIds.MeshParts or DockIds.MeshInspector => editorId == EditorIds.Mesh,
            DockIds.GeneratorSteps or DockIds.GeneratorInspector => editorId == EditorIds.Generator,
            DockIds.LevelTiles or DockIds.LevelInspector => editorId == EditorIds.Level,
            DockIds.ConfigInspector => editorId == EditorIds.Config,
            _ => false,
        };
    }

    /// <summary>The tool panes shown for an editor.</summary>
    public static IReadOnlyList<string> RelevantPanes(string? editorId) =>
        Panes.Where(pane => Relevant(editorId, pane.Id)).Select(pane => pane.Id).ToArray();

    /// <summary>The share of the window width left to the central area when the given tool panes are docked.</summary>
    public static double CentreShare(double windowWidth, IEnumerable<string> shownPanes)
    {
        var infos = shownPanes.Select(Info).ToArray();
        double Column(DockZone zone) =>
            infos.Where(pane => pane.Zone == zone).Select(pane => pane.Width).DefaultIfEmpty(0).Max() is var width and > 0
                ? width + SplitterWidth
                : 0;
        return (windowWidth - Column(DockZone.Left) - Column(DockZone.Right)) / windowWidth;
    }
}
