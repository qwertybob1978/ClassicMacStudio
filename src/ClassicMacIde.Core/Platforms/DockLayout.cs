using System.Text.Json;

namespace ClassicMacIde.Core.Platforms;

/// <summary>The logical panels the editors are grouped into in the docking workspace.</summary>
public enum PanelGroup
{
    /// <summary>Source code documents.</summary>
    Source,
    /// <summary>Visual design: widget designer and flow.</summary>
    Design,
    /// <summary>Pixel art: sprites, tiles, palette (and character sets).</summary>
    Art,
    /// <summary>The game world: entities, scenes, rules, tracks.</summary>
    World,
    /// <summary>Behaviour and data: animation, sound, data tables, map/hex data.</summary>
    Behaviour,
}

/// <summary>Stable IDs of the dockable contents that are not editors (the code document and the tool panes).</summary>
public static class DockIds
{
    public const string Code = "code";
    public const string Project = "project";
    public const string Components = "components";
    public const string Inspector = "inspector";
    public const string Output = "output";

    /// <summary>The Music designer panes: song/pattern/instrument properties, the instrument list and the channel mixer.</summary>
    public const string MusicInspector = "music-inspector";
    public const string Instruments = "music-instruments";
    public const string Mixer = "music-mixer";
    public const string MeshInspector = "mesh-inspector";
    public const string MeshParts = "mesh-parts";
    public const string GeneratorInspector = "gen-inspector";
    public const string GeneratorSteps = "gen-steps";
    public const string LevelTiles = "level-tiles";
    public const string LevelInspector = "level-inspector";
    public const string ConfigInspector = "cfg-inspector";

    /// <summary>Reserved for the game test pane (not built yet); a saved layout may already mention it.</summary>
    public const string Tests = "tests";

    public static IReadOnlyList<string> AssetPanes { get; } = [MeshInspector, MeshParts, GeneratorInspector, GeneratorSteps, ConfigInspector, LevelTiles, LevelInspector];
    public static IReadOnlyList<string> ToolPanes { get; } = [Project, Components, Inspector, Output, MusicInspector, Instruments, Mixer, .. AssetPanes];

    /// <summary>The panes that belong to the Music designer; they follow the Sound document.</summary>
    public static IReadOnlyList<string> MusicPanes { get; } = [MusicInspector, Instruments, Mixer];
}

/// <summary>Maps each editor to its panel group, in the order the panes appear.</summary>
public static class EditorPanels
{
    public static IReadOnlyList<PanelGroup> Groups { get; } = Enum.GetValues<PanelGroup>();

    public static PanelGroup GroupOf(string editorId) => editorId switch
    {
        DockIds.Code => PanelGroup.Source,
        EditorIds.Designer or EditorIds.Flow => PanelGroup.Design,
        EditorIds.Sprites or EditorIds.Tiles or EditorIds.Palette or EditorIds.Charset or EditorIds.Mesh or EditorIds.Split => PanelGroup.Art,
        EditorIds.Entities or EditorIds.Rules or EditorIds.Scene or EditorIds.Level or EditorIds.Track or EditorIds.Generator or EditorIds.Terrain => PanelGroup.World,
        EditorIds.Animation or EditorIds.Sound or EditorIds.Data or EditorIds.Hex or EditorIds.Config or EditorIds.Tech or EditorIds.Unit or EditorIds.Manual => PanelGroup.Behaviour,
        _ => throw new ArgumentException($"Unknown editor '{editorId}'.", nameof(editorId)),
    };

    public static string Title(PanelGroup group) => group switch
    {
        PanelGroup.Source => "Code",
        PanelGroup.Design => "Design",
        PanelGroup.Art => "Art",
        PanelGroup.World => "World",
        _ => "Behaviour",
    };

    /// <summary>The editors of one group in tab order (the code document leads the Source group).</summary>
    public static IReadOnlyList<string> Editors(PanelGroup group) => group switch
    {
        PanelGroup.Source => [DockIds.Code],
        PanelGroup.Design => [EditorIds.Designer, EditorIds.Flow],
        PanelGroup.Art => [EditorIds.Sprites, EditorIds.Tiles, EditorIds.Palette, EditorIds.Charset, EditorIds.Mesh, EditorIds.Split],
        PanelGroup.World => [EditorIds.Entities, EditorIds.Rules, EditorIds.Scene, EditorIds.Level, EditorIds.Terrain, EditorIds.Track, EditorIds.Generator],
        _ => [EditorIds.Animation, EditorIds.Sound, EditorIds.Data, EditorIds.Hex, EditorIds.Config, EditorIds.Tech, EditorIds.Unit, EditorIds.Manual],
    };

    /// <summary>
    /// The document pane a group docks into by default: every editor is a tab of the one big central area (the panel
    /// groups only fix the tab order). A user can drag a tab out to split the area or to float it.
    /// </summary>
    public static PanelGroup PaneOf(PanelGroup group) => PanelGroup.Source;
}

public enum DockSide
{
    Left,
    Right,
    Bottom,
}

/// <summary>One tool pane in the default arrangement.</summary>
public sealed record ToolPaneSpec(string Id, string Title, DockSide Side, double Size, bool Visible);

/// <summary>One document pane of the default arrangement and the editors tabbed in it.</summary>
public sealed record DocumentPaneSpec(PanelGroup Group, IReadOnlyList<string> Editors, double Weight);

/// <summary>The default arrangement of a project: which tool panes show and which editors share which document pane.</summary>
public sealed record DockPlan(IReadOnlyList<ToolPaneSpec> Tools, IReadOnlyList<DocumentPaneSpec> Documents)
{
    public ToolPaneSpec Tool(string id) => Tools.First(tool => tool.Id == id);

    public IEnumerable<string> VisibleEditors => Documents.SelectMany(pane => pane.Editors);
}

public static class DockLayouts
{
    /// <summary>
    /// Version of the saved arrangement format. A saved layout of an older version is ignored and the default is used
    /// (version 1 had a document pane per panel group; version 2 has one central area and zoned side panes).
    /// </summary>
    public const int LayoutVersion = 2;

    /// <summary>
    /// The default arrangement: all editors of <paramref name="editors"/> as tabs of one central area, tool panes in the
    /// zone their content calls for (see <see cref="PanelPlacement"/>) and shown when the front editor uses them.
    /// </summary>
    public static DockPlan DefaultPlan(ProjectKind kind, EditorLayout editors)
    {
        var ids = EditorPanels.Groups
            .SelectMany(EditorPanels.Editors)
            .Where(id => id == DockIds.Code || editors.Has(id))
            .ToList();

        // A project kind decides which tab fronts the area: an application designer fronts it, a game keeps code first.
        if (kind == ProjectKind.Application && ids.Remove(EditorIds.Designer))
        {
            ids.Insert(0, EditorIds.Designer);
        }

        var front = ids[0];
        ToolPaneSpec ToolSpec(string id, bool visible)
        {
            var info = PanelPlacement.Info(id);
            var side = info.Zone switch { DockZone.Left => DockSide.Left, DockZone.Right => DockSide.Right, _ => DockSide.Bottom };
            return new ToolPaneSpec(id, info.Title, side, info.Size, visible);
        }

        var designer = editors.Designer;
        ToolPaneSpec[] tools =
        [
            ToolSpec(DockIds.Project, true),
            ToolSpec(DockIds.Components, designer && PanelPlacement.Relevant(front, DockIds.Components)),
            ToolSpec(DockIds.Inspector, designer && PanelPlacement.Relevant(front, DockIds.Inspector)),
            ToolSpec(DockIds.Output, kind == ProjectKind.Game && editors.Tests),
            // The Music designer panes show while the Sound document is in front (see PanelPlacement.Relevant).
            ToolSpec(DockIds.Instruments, false),
            ToolSpec(DockIds.MusicInspector, false),
            .. DockIds.AssetPanes.Select(id => ToolSpec(id, false)),
            ToolSpec(DockIds.Mixer, false),
        ];

        return new DockPlan(tools, [new DocumentPaneSpec(PanelGroup.Source, ids, 1.0)]);
    }
}

/// <summary>A saved arrangement: the docking library's layout XML plus a name and the project kind it was made for.</summary>
public sealed record DockLayoutFile(string Name, string Kind, string Xml, int Version = 0)
{
    /// <summary>False for a layout saved by an older arrangement format: it is not applied.</summary>
    public bool IsCurrent => Version >= DockLayouts.LayoutVersion;

    public string ToJson() => JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });

    public static DockLayoutFile? FromJson(string json)
    {
        try
        {
            var file = JsonSerializer.Deserialize<DockLayoutFile>(json);
            return file is { Name: not null, Xml: { Length: > 0 } } ? file : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>Named layouts kept in the user's settings folder (<c>layouts/&lt;name&gt;.cmlayout</c>).</summary>
public sealed class DockLayoutStore(string folder)
{
    public const string Extension = ".cmlayout";

    public string Folder { get; } = folder;

    public static string DefaultFolder() =>
        Path.Combine(Path.GetDirectoryName(ClassicMacIdeSettingsStore.DefaultPath())!, "layouts");

    /// <summary>A file-system safe form of a user-typed name.</summary>
    public static string SafeName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(name.Trim().Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        return cleaned.Length == 0 ? "layout" : cleaned;
    }

    public IReadOnlyList<string> List() =>
        !Directory.Exists(Folder)
            ? []
            : Directory.GetFiles(Folder, "*" + Extension)
                .Select(path => Load(Path.GetFileNameWithoutExtension(path)))
                .OfType<DockLayoutFile>()
                .Select(file => file.Name)
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                .ToArray();

    public void Save(string name, string kind, string xml)
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(PathOf(name), new DockLayoutFile(name.Trim(), kind, xml, DockLayouts.LayoutVersion).ToJson());
    }

    public DockLayoutFile? Load(string name)
    {
        var path = PathOf(name);
        return File.Exists(path) ? DockLayoutFile.FromJson(File.ReadAllText(path)) : null;
    }

    public bool Delete(string name)
    {
        var path = PathOf(name);
        if (!File.Exists(path))
        {
            return false;
        }

        File.Delete(path);
        return true;
    }

    private string PathOf(string name) => Path.Combine(Folder, SafeName(name) + Extension);
}

/// <summary>The layout a project remembers: <c>docking.cmlayout</c> beside <c>editors.cmprefs</c>.</summary>
public static class ProjectDockLayout
{
    public const string FileName = "docking.cmlayout";

    public static DockLayoutFile? Load(string projectDirectory)
    {
        var path = Path.Combine(projectDirectory, FileName);
        return File.Exists(path) ? DockLayoutFile.FromJson(File.ReadAllText(path)) : null;
    }

    public static void Save(string projectDirectory, DockLayoutFile file) =>
        File.WriteAllText(Path.Combine(projectDirectory, FileName), (file with { Version = DockLayouts.LayoutVersion }).ToJson());

    public static void Delete(string projectDirectory)
    {
        var path = Path.Combine(projectDirectory, FileName);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }
}
