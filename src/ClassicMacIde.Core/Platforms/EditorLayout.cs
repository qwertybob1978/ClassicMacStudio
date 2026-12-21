using System.Text.Json;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;
using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.Core.Platforms;

/// <summary>Whether a project is an application (forms and widgets) or a game (assets and code).</summary>
public enum ProjectKind
{
    Application,
    Game,
}

/// <summary>Stable editor IDs used by <see cref="EditorLayout"/> and the per-project preferences.</summary>
public static class EditorIds
{
    public const string Designer = "designer";
    public const string Flow = "flow";
    public const string Sprites = "sprites";
    public const string Tiles = "tiles";
    public const string Palette = "palette";
    public const string Data = "data";
    public const string Animation = "animation";
    public const string Entities = "entities";
    public const string Sound = "sound";
    public const string Hex = "hex";

    public static IReadOnlyList<string> All { get; } =
        [Designer, Flow, Sprites, Tiles, Palette, Data, Animation, Entities, Sound, Hex];
}

/// <summary>The editors one project shows. Every flag is false when the platform cannot do it at all.</summary>
public sealed record EditorLayout(
    bool Designer, bool Flow, bool Sprites, bool Tiles, bool Palette,
    bool Data, bool Animation, bool Entities, bool Sound, bool Hex)
{
    public bool Has(string editorId) => editorId switch
    {
        EditorIds.Designer => Designer,
        EditorIds.Flow => Flow,
        EditorIds.Sprites => Sprites,
        EditorIds.Tiles => Tiles,
        EditorIds.Palette => Palette,
        EditorIds.Data => Data,
        EditorIds.Animation => Animation,
        EditorIds.Entities => Entities,
        EditorIds.Sound => Sound,
        EditorIds.Hex => Hex,
        _ => false,
    };

    public IReadOnlyList<string> Ids => EditorIds.All.Where(Has).ToArray();

    public static EditorLayout From(IEnumerable<string> ids)
    {
        var set = ids.ToHashSet(StringComparer.Ordinal);
        return new(
            set.Contains(EditorIds.Designer), set.Contains(EditorIds.Flow), set.Contains(EditorIds.Sprites),
            set.Contains(EditorIds.Tiles), set.Contains(EditorIds.Palette), set.Contains(EditorIds.Data),
            set.Contains(EditorIds.Animation), set.Contains(EditorIds.Entities), set.Contains(EditorIds.Sound),
            set.Contains(EditorIds.Hex));
    }
}

/// <summary>The kind of game a project holds, which decides the editors that make sense for it.</summary>
public sealed record GameProfile(string Id, string Name, IReadOnlyList<string> Editors)
{
    public static GameProfile Puzzle { get; } = new("puzzle-grid", "Grid puzzle",
        [EditorIds.Sprites, EditorIds.Tiles, EditorIds.Palette, EditorIds.Data, EditorIds.Sound]);

    public static GameProfile Sports { get; } = new("sports-turn", "Turn-based sports",
        [EditorIds.Sprites, EditorIds.Palette, EditorIds.Data, EditorIds.Sound]);

    public static GameProfile Management { get; } = new("management", "Management",
        [EditorIds.Sprites, EditorIds.Palette, EditorIds.Data, EditorIds.Sound]);

    public static GameProfile Strategy { get; } = new("strategy-hex", "Map strategy",
        [EditorIds.Sprites, EditorIds.Palette, EditorIds.Data, EditorIds.Hex, EditorIds.Sound]);

    public static GameProfile RealTime { get; } = new("realtime-maze", "Real-time action",
        [EditorIds.Sprites, EditorIds.Tiles, EditorIds.Palette, EditorIds.Data, EditorIds.Animation, EditorIds.Entities, EditorIds.Sound]);

    public static IReadOnlyList<GameProfile> All { get; } = [Puzzle, Sports, Management, Strategy, RealTime];

    /// <summary>Recognises the game from the workspace files; a plain portable game is a grid puzzle.</summary>
    public static GameProfile? Detect(string projectDirectory, string sourceFolder)
    {
        if (!GameWorkspace.IsGameProject(projectDirectory, sourceFolder))
        {
            return null;
        }

        bool Has(string file) => GameWorkspace.FindData(projectDirectory, sourceFolder, file) is not null;
        if (Has("watershed.cmhex")) return Strategy;
        if (Has("touchline.cmdata")) return Sports;
        if (Has("harbor.cmdata")) return Management;
        if (File.Exists(Path.Combine(projectDirectory, sourceFolder, "maze_engine.h"))) return RealTime;
        return Puzzle;
    }
}

/// <summary>Per-project editor choices: editors the user added to or removed from the defaults.</summary>
public sealed record EditorPrefs(IReadOnlyList<string> Show, IReadOnlyList<string> Hide)
{
    public const string FileName = "editors.cmprefs";

    public static EditorPrefs Empty { get; } = new([], []);

    public static EditorPrefs Load(string projectDirectory)
    {
        var path = Path.Combine(projectDirectory, FileName);
        if (!File.Exists(path))
        {
            return Empty;
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            string[] Read(string name) => document.RootElement.TryGetProperty(name, out var array) && array.ValueKind == JsonValueKind.Array
                ? array.EnumerateArray().Select(item => item.GetString() ?? "").Where(id => EditorIds.All.Contains(id)).ToArray()
                : [];
            return new(Read("show"), Read("hide"));
        }
        catch (JsonException)
        {
            return Empty;
        }
    }

    public void Save(string projectDirectory) =>
        File.WriteAllText(
            Path.Combine(projectDirectory, FileName),
            JsonSerializer.Serialize(new { show = Show, hide = Hide }, new JsonSerializerOptions { WriteIndented = true }));

    /// <summary>The preferences after the user turns an editor on or off relative to the defaults.</summary>
    public EditorPrefs With(string editorId, bool visible, bool visibleByDefault)
    {
        var show = Show.Where(id => id != editorId).ToList();
        var hide = Hide.Where(id => id != editorId).ToList();
        if (visible && !visibleByDefault) show.Add(editorId);
        if (!visible && visibleByDefault) hide.Add(editorId);
        return new(show, hide);
    }
}

/// <summary>Decides which editors a project shows: what the platform can do, narrowed to what the project kind needs.</summary>
public static class EditorLayouts
{
    /// <summary>Everything the platform supports (the upper bound; nothing can be shown beyond it).</summary>
    public static EditorLayout Capabilities(string platformId)
    {
        var platform = PlatformEditors.For(platformId);
        var hasDesigner = false;
        try
        {
            hasDesigner = DesignerPlatforms.For(platformId).CreateWidgetRegistry().Definitions.Count > 0;
        }
        catch (ArgumentException)
        {
        }

        return new(
            Designer: hasDesigner,
            Flow: platform.Flow,
            Sprites: platform.Sprites,
            Tiles: platform.Tiles,
            Palette: platform.Palette,
            Data: DataEditorVisibility.IsVisible(platformId),
            Animation: AnimationEditorAvailability.IsAvailable(platformId),
            Entities: EntityEditorVisibility.IsVisible(platformId),
            Sound: SoundEditorAvailability.IsVisible(platformId),
            Hex: HexEditorPlatforms.IsVisible(platformId));
    }

    /// <summary>What a project of this kind shows before the user customises it.</summary>
    public static EditorLayout Defaults(string platformId, ProjectKind kind, GameProfile? game)
    {
        var capable = Capabilities(platformId);
        IEnumerable<string> wanted = kind == ProjectKind.Application
            ? [EditorIds.Designer, EditorIds.Flow]
            : (game ?? GameProfile.Puzzle).Editors;
        return EditorLayout.From(wanted.Where(capable.Has));
    }

    /// <summary>The defaults adjusted by the project's preferences, never beyond what the platform can do.</summary>
    public static EditorLayout Resolve(string platformId, ProjectKind kind, GameProfile? game, EditorPrefs prefs)
    {
        var capable = Capabilities(platformId);
        var defaults = Defaults(platformId, kind, game);
        var ids = EditorIds.All.Where(id => capable.Has(id) &&
            (defaults.Has(id) || prefs.Show.Contains(id)) && !prefs.Hide.Contains(id));
        return EditorLayout.From(ids);
    }

    /// <summary>The ProjectKind of a workspace folder.</summary>
    public static ProjectKind KindOf(string projectDirectory, string sourceFolder) =>
        GameWorkspace.IsGameProject(projectDirectory, sourceFolder) ? ProjectKind.Game : ProjectKind.Application;
}
