namespace ClassicMacIde.Core.Platforms;

/// <summary>Whether a window of the IDE is a document (an editor) or a tool pane.</summary>
public enum IdeWindowKind
{
    Document,
    Tool,
}

/// <summary>One entry of the toolbar's Window drop-down. <paramref name="Reason"/> says why a disabled entry is unavailable.</summary>
public sealed record IdeWindowItem(string Id, string Title, IdeWindowKind Kind, bool Enabled, string? Reason);

/// <summary>
/// Every window the IDE can show (editors and tool panes) with the titles used by the Window menu, the Editors menu and
/// the toolbar's Window drop-down, and which of them a platform supports. Hidden windows stay listed so they can be brought back.
/// </summary>
public static class IdeWindows
{
    private static readonly (string Id, string Title)[] Editors =
    [
        (DockIds.Code, "Code"),
        (EditorIds.Designer, "Widget designer (menus and dialogs)"),
        (EditorIds.Flow, "Flow"),
        (EditorIds.Sprites, "Sprites"),
        (EditorIds.Tiles, "Tiles"),
        (EditorIds.Palette, "Palette"),
        (EditorIds.Charset, "Charset (character graphics)"),
        (EditorIds.Data, "Data tables"),
        (EditorIds.Animation, "Animation"),
        (EditorIds.Entities, "Entities (real-time actors)"),
        (EditorIds.Rules, "Rules (puzzle, board, cards)"),
        (EditorIds.Scene, "Scenes (adventure)"),
        (EditorIds.Level, "Level"),
        (EditorIds.Terrain, "Terrain (3D landscape)"),
        (EditorIds.Split, "Split screen (C64 and C128)"),
        (EditorIds.Manual, "Manual (second screen pages)"),
        (EditorIds.Tech, "Tech tree"),
        (EditorIds.Unit, "Units"),
        (EditorIds.Track, "Track (racing)"),
        (EditorIds.Mesh, "Mesh (3D models)"),
        (EditorIds.Generator, "Generator (procedural levels)"),
        (EditorIds.Config, "Config (controls and settings)"),
        (EditorIds.Hex, "Map strategy"),
        (EditorIds.Sound, "Sound"),
    ];

    /// <summary>The menu title of an editor or tool pane id.</summary>
    public static string Title(string id) =>
        Editors.Concat(Tools).Where(item => item.Id == id).Select(item => item.Title).FirstOrDefault() ?? id;

    private static readonly (string Id, string Title)[] Tools =
    [
        (DockIds.Project, "Project"),
        (DockIds.Components, "Components"),
        (DockIds.Inspector, "Inspector (Properties / Events)"),
        (DockIds.Output, "Output"),
        (DockIds.MusicInspector, "Music inspector"),
        (DockIds.Instruments, "Instruments"),
        (DockIds.Mixer, "Mixer and piano"),
        .. DockIds.AssetPanes.Select(id => (id, PanelPlacement.Info(id).Title)),
        (EditorIds.Tests, "Tests (game control scripts)"),
    ];

    /// <summary>The ids of the editors the Window &gt; Editors menu lists (everything but the code document).</summary>
    public static IReadOnlyList<string> EditorIdsInMenu { get; } =
        Editors.Select(item => item.Id).Where(id => id != DockIds.Code).Append(EditorIds.Tests).ToArray();

    /// <summary>All windows with what <paramref name="platformId"/> supports; nothing but the code document and panes without a project.</summary>
    public static IReadOnlyList<IdeWindowItem> For(string platformId, bool projectOpen, string? hardwareId = null, bool gameProject = true)
    {
        var capable = EditorLayouts.Capabilities(platformId, hardwareId);
        var items = new List<IdeWindowItem>();
        foreach (var (id, title) in Editors)
        {
            if (id == DockIds.Code)
            {
                items.Add(new(id, title, IdeWindowKind.Document, true, null));
                continue;
            }

            items.Add(Describe(id, title, IdeWindowKind.Document, projectOpen, capable.Has(id) && (gameProject || !EditorIds.IsNewGameAsset(id))));
        }

        foreach (var (id, title) in Tools)
        {
            var applies = id switch
            {
                DockIds.Components or DockIds.Inspector => capable.Designer,
                DockIds.MusicInspector or DockIds.Instruments or DockIds.Mixer => capable.Sound,
                DockIds.MeshParts or DockIds.MeshInspector => gameProject && capable.Mesh,
                DockIds.GeneratorSteps or DockIds.GeneratorInspector => gameProject && capable.Generator,
                DockIds.ConfigInspector => gameProject && capable.Config,
                DockIds.LevelTiles or DockIds.LevelInspector => gameProject && capable.Level,
                _ => true,
            };
            var needsProject = id is EditorIds.Tests or DockIds.Components or DockIds.Inspector or DockIds.MusicInspector or DockIds.Instruments or DockIds.Mixer ||
                DockIds.AssetPanes.Contains(id);
            items.Add(needsProject
                ? Describe(id, title, IdeWindowKind.Tool, projectOpen, applies)
                : new(id, title, IdeWindowKind.Tool, true, null));
        }

        return items;
    }

    private static IdeWindowItem Describe(string id, string title, IdeWindowKind kind, bool projectOpen, bool capable) =>
        !projectOpen ? new(id, title, kind, false, "Open or create a project first.")
        : !capable ? new(id, title, kind, false,
            id is DockIds.MusicInspector or DockIds.Instruments or DockIds.Mixer
                ? "Needs the music designer, which this platform does not have."
            : id is DockIds.Components or DockIds.Inspector
                ? "Needs the widget designer, which this platform does not have."
                : "This platform cannot do this: its hardware has no use for it.")
        : new(id, title, kind, true, null);
}
