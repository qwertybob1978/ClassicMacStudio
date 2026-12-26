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
    SourceApplication,
    /// <summary>A music project (the SID tracker player): the Sound editor and code, nothing else.</summary>
    Sound,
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
    public const string Rules = "rules";
    public const string Scene = "scene";
    public const string Level = "level";
    public const string Track = "track";
    public const string Charset = "charset";
    public const string Mesh = "mesh";
    public const string Generator = "gen";
    public const string Config = "cfg";
    public const string Tech = "tech";
    public const string Unit = "unit";

    /// <summary>The Terrain editor: height-field landscapes.</summary>
    public const string Terrain = "terrain";

    /// <summary>The Tests pane: generated control scripts that play a game to each of its endings. Games only.</summary>
    public const string Tests = "tests";

    /// <summary>The Split screen editor: a raster split screen of the C64 and C128 (<c>.cmsplit</c>).</summary>
    public const string Split = "split";

    /// <summary>The Manual editor: the pages a dual screen program shows on its second screen (<c>.cmmanual</c>).</summary>
    public const string Manual = "manual";

    public static IReadOnlyList<string> All { get; } =
        [Designer, Flow, Sprites, Tiles, Palette, Data, Animation, Entities, Sound, Hex, Rules, Scene, Track, Level, Charset, Mesh, Generator, Config, Tech, Unit, Terrain, Split, Manual, Tests];

    public static bool IsNewGameAsset(string id) => id is Mesh or Generator or Config or Level or Tech or Unit or Terrain;
}

/// <summary>The editors one project shows. Every flag is false when the platform cannot do it at all.</summary>
public sealed record EditorLayout(
    bool Designer, bool Flow, bool Sprites, bool Tiles, bool Palette,
    bool Data, bool Animation, bool Entities, bool Sound, bool Hex,
    bool Rules = false, bool Scene = false, bool Track = false, bool Charset = false, bool Tests = false,
    bool Mesh = false, bool Generator = false, bool Config = false, bool Level = false, bool Tech = false, bool Unit = false, bool Terrain = false, bool Split = false, bool Manual = false)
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
        EditorIds.Rules => Rules,
        EditorIds.Scene => Scene,
        EditorIds.Track => Track,
        EditorIds.Level => Level,
        EditorIds.Charset => Charset,
        EditorIds.Mesh => Mesh,
        EditorIds.Generator => Generator,
        EditorIds.Config => Config,
        EditorIds.Tech => Tech,
        EditorIds.Unit => Unit,
        EditorIds.Terrain => Terrain,
        EditorIds.Split => Split,
        EditorIds.Manual => Manual,
        EditorIds.Tests => Tests,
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
            set.Contains(EditorIds.Hex), set.Contains(EditorIds.Rules), set.Contains(EditorIds.Scene),
            set.Contains(EditorIds.Track), set.Contains(EditorIds.Charset), set.Contains(EditorIds.Tests),
            set.Contains(EditorIds.Mesh), set.Contains(EditorIds.Generator), set.Contains(EditorIds.Config), set.Contains(EditorIds.Level),
            set.Contains(EditorIds.Tech), set.Contains(EditorIds.Unit), set.Contains(EditorIds.Terrain), set.Contains(EditorIds.Split), set.Contains(EditorIds.Manual));
    }
}

/// <summary>The kind of game a project holds, which decides the editors that make sense for it.</summary>
public sealed record GameProfile(string Id, string Name, IReadOnlyList<string> Editors)
{
    public static GameProfile Puzzle { get; } = new("puzzle-grid", "Grid puzzle",
        [EditorIds.Level, EditorIds.Rules, EditorIds.Sprites, EditorIds.Tiles, EditorIds.Palette, EditorIds.Data, EditorIds.Sound]);

    public static GameProfile Board { get; } = new("board-cards", "Board and card game",
        [EditorIds.Rules, EditorIds.Sprites, EditorIds.Palette, EditorIds.Data, EditorIds.Sound, EditorIds.Config]);

    public static GameProfile Adventure { get; } = new("adventure-scene", "Graphic adventure",
        [EditorIds.Scene, EditorIds.Sprites, EditorIds.Palette, EditorIds.Data, EditorIds.Sound]);

    /// <summary>Investigation adventure: rooms are Scenes, clues, computers and tuning are Data tables; no level-pack Rules editor.</summary>
    public static GameProfile MuseumMystery { get; } = new("museum-mystery", "Museum mystery",
        [EditorIds.Scene, EditorIds.Data, EditorIds.Sprites, EditorIds.Palette, EditorIds.Sound]);

    public static GameProfile Racing { get; } = new("racing-track", "Racing",
        [EditorIds.Track, EditorIds.Sprites, EditorIds.Palette, EditorIds.Data, EditorIds.Sound]);

    public static GameProfile TextGame { get; } = new("text-charset", "Text and character game",
        [EditorIds.Charset, EditorIds.Tiles, EditorIds.Palette, EditorIds.Data, EditorIds.Sound]);

    public static GameProfile Sports { get; } = new("sports-turn", "Turn-based sports",
        [EditorIds.Sprites, EditorIds.Palette, EditorIds.Data, EditorIds.Sound, EditorIds.Config]);

    public static GameProfile Management { get; } = new("management", "Management",
        [EditorIds.Sprites, EditorIds.Palette, EditorIds.Data, EditorIds.Sound]);

    public static GameProfile Strategy { get; } = new("strategy-hex", "Map strategy",
        [EditorIds.Level, EditorIds.Sprites, EditorIds.Palette, EditorIds.Data, EditorIds.Hex, EditorIds.Sound]);

    public static GameProfile RealTime { get; } = new("realtime-maze", "Real-time action",
        [EditorIds.Level, EditorIds.Sprites, EditorIds.Tiles, EditorIds.Palette, EditorIds.Data, EditorIds.Animation, EditorIds.Entities, EditorIds.Sound]);

    /// <summary>Fixed-screen shooter: formation waves are Entity data, tuning is Data.</summary>
    public static GameProfile Arcade { get; } = new("fixed-arcade", "Fixed-screen arcade",
        [EditorIds.Sprites, EditorIds.Palette, EditorIds.Data, EditorIds.Entities, EditorIds.Sound, EditorIds.Config]);

    /// <summary>Single-screen platformer: level tiles and physics tuning, no waves.</summary>
    public static GameProfile Platform { get; } = new("platform", "Platformer",
        [EditorIds.Level, EditorIds.Sprites, EditorIds.Tiles, EditorIds.Palette, EditorIds.Data, EditorIds.Sound]);

    /// <summary>Scrolling shooter (and the side-scrolling platformer Comet Courier): terrain or level and spawn tables are Data, enemies are Entity data.</summary>
    public static GameProfile Scroller { get; } = new("scroller", "Scrolling shooter",
        [EditorIds.Level, EditorIds.Sprites, EditorIds.Tiles, EditorIds.Palette, EditorIds.Data, EditorIds.Entities, EditorIds.Sound]);

    /// <summary>Top-down action adventure: room tiles, monsters and patrol routes.</summary>
    public static GameProfile TopDown { get; } = new("action-topdown", "Top-down action",
        [EditorIds.Level, EditorIds.Sprites, EditorIds.Tiles, EditorIds.Palette, EditorIds.Data, EditorIds.Entities, EditorIds.Sound]);

    /// <summary>Pinball: the table is a tile map plus segment, bumper and lane tables (all Data), the art is Sprites.</summary>
    public static GameProfile Pinball { get; } = new("pinball", "Pinball",
        [EditorIds.Level, EditorIds.Sprites, EditorIds.Tiles, EditorIds.Palette, EditorIds.Data, EditorIds.Sound]);

    public static GameProfile Vector { get; } = new("arena-vector", "Vector arena", [EditorIds.Mesh, EditorIds.Palette, EditorIds.Sound]);
    public static GameProfile SpaceTrader { get; } = new("SPACE_TRADER", "Space trading and combat",
        [EditorIds.Mesh, EditorIds.Level, EditorIds.Data, EditorIds.Palette, EditorIds.Sound, EditorIds.Config]);
    public static GameProfile Bomber { get; } = new("BOMBER", "Diagonal bomber",
        [EditorIds.Level, EditorIds.Sprites, EditorIds.Palette, EditorIds.Data, EditorIds.Sound, EditorIds.Config]);
    public static GameProfile Roguelike { get; } = new("roguelike", "Roguelike", [EditorIds.Level, EditorIds.Generator, EditorIds.Tiles, EditorIds.Charset, EditorIds.Palette, EditorIds.Sound]);

    public static GameProfile PartyRpg { get; } = new("RPG_PARTY", "Party RPG",
        [EditorIds.Level, EditorIds.Tiles, EditorIds.Sprites, EditorIds.Palette, EditorIds.Data, EditorIds.Scene, EditorIds.Sound, EditorIds.Config]);
    public static GameProfile GridTactics { get; } = new("TACTICS_GRID", "Grid tactics",
        [EditorIds.Level, EditorIds.Tiles, EditorIds.Sprites, EditorIds.Palette, EditorIds.Data, EditorIds.Sound, EditorIds.Config]);
    public static GameProfile Fighting { get; } = new("FIGHTING", "Fighting",
        [EditorIds.Sprites, EditorIds.Palette, EditorIds.Data, EditorIds.Animation, EditorIds.Sound, EditorIds.Config]);
    public static GameProfile Stealth { get; } = new("STEALTH", "Stealth",
        [EditorIds.Level, EditorIds.Tiles, EditorIds.Sprites, EditorIds.Palette, EditorIds.Data, EditorIds.Entities, EditorIds.Sound, EditorIds.Config]);

    public static GameProfile Rts { get; } = new("RTS", "Real-time strategy",
        [EditorIds.Level, EditorIds.Tiles, EditorIds.Sprites, EditorIds.Palette, EditorIds.Data, EditorIds.Animation,
         EditorIds.Unit, EditorIds.Tech, EditorIds.Entities, EditorIds.Sound, EditorIds.Config]);

    /// <summary>A height-field first person game (Ridgefall): its maps, art, colours and rules.</summary>
    public static GameProfile Terrain3D { get; } = new("terrain-3d", "First person landscape",
        [EditorIds.Terrain, EditorIds.Sprites, EditorIds.Palette, EditorIds.Data, EditorIds.Charset]);

    public static IReadOnlyList<GameProfile> All { get; } = [Terrain3D, Puzzle, Sports, Management, Strategy, RealTime, Arcade, Platform, Scroller, TopDown, Pinball, Board, Adventure, MuseumMystery, Racing, TextGame, Vector, Roguelike, PartyRpg, GridTactics, Fighting, Stealth, Rts, SpaceTrader, Bomber];

    /// <summary>Recognises the game from the workspace files; a plain portable game is a grid puzzle.</summary>
    public static GameProfile? Detect(string projectDirectory, string sourceFolder)
    {
        sourceFolder = GameWorkspace.ResolveSourceFolder(projectDirectory, sourceFolder);
        if (!GameWorkspace.IsGameProject(projectDirectory, sourceFolder))
        {
            return null;
        }

        if (Source.GameBoy.CompiledEditors(projectDirectory, sourceFolder) is { } cartridge)
        {
            return new GameProfile("gameboy", "Game Boy game", cartridge);
        }

        if (Source.MegaDriveSgdk.IsProject(projectDirectory, sourceFolder))
        {
            return new GameProfile("sgdk", "SGDK program", [EditorIds.Sprites, EditorIds.Data, EditorIds.Sound]);
        }

        // Atari 8-bit, Spectrum and VIC-20 games: exactly the editors whose documents the program is built from.
        if (Source.ClassicGameAssets.CompiledEditors(projectDirectory, sourceFolder) is { } compiled)
        {
            return new GameProfile("classic-8bit", "8-bit game", compiled);
        }

        var mesh = HasAsset(projectDirectory, sourceFolder, MeshDocument.FileExtension);
        var generator = HasAsset(projectDirectory, sourceFolder, GeneratorDocument.FileExtension);
        var config = HasAsset(projectDirectory, sourceFolder, ConfigDocument.FileExtension);
        var profile = DetectBase(projectDirectory, sourceFolder, mesh, generator);
        var extra = new List<string>();
        if (mesh) extra.Add(EditorIds.Mesh);
        if (generator) extra.Add(EditorIds.Generator);
        if (config) extra.Add(EditorIds.Config);
        if (HasAsset(projectDirectory, sourceFolder, LevelDocument.FileExtension)) extra.Add(EditorIds.Level);
        return extra.All(profile.Editors.Contains) ? profile : profile with { Editors = profile.Editors.Concat(extra).Distinct().ToArray() };
    }

    private static GameProfile DetectBase(string projectDirectory, string sourceFolder, bool mesh, bool generator)
    {
        bool Has(string file) => GameWorkspace.FindData(projectDirectory, sourceFolder, file) is not null;
        if (File.Exists(Path.Combine(projectDirectory, sourceFolder, "lantern_engine.h"))) return SpaceTrader;
        if (File.Exists(Path.Combine(projectDirectory, sourceFolder, "thistle_engine.h"))) return Bomber;
        if (Has("watershed.cmhex")) return Strategy;
        if (Has("touchline.cmdata")) return Sports;
        if (Has("harbor.cmdata") || Has("metro.cmdata")) return Management;
        bool Engine(string file) => File.Exists(Path.Combine(projectDirectory, sourceFolder, file));
        if (Engine(Source.RidgefallProject.EngineFile)) return Terrain3D;
        if (Engine("mars_engine.h") || HasAsset(projectDirectory, sourceFolder, TechDocument.FileExtension)) return Rts;
        if (Engine("bellroot_engine.h")) return PartyRpg;
        if (Engine("floodplain_engine.h")) return GridTactics;
        if (Engine("kiln_circuit_engine.h")) return Fighting;
        if (Engine("glass_archive_engine.h")) return Stealth;
        if (Engine("hcm_engine.h")) return MuseumMystery;
        if (Engine("maze_engine.h")) return RealTime;
        if (Engine("arcade_engine.h")) return Arcade;
        if (Engine("ledge_engine.h")) return Platform;
        if (Engine("canyon_engine.h")) return Scroller;
        if (Engine("crypt_engine.h")) return TopDown;
        if (Engine("comet_engine.h")) return Scroller;
        if (Engine("race_engine.h")) return Racing;
        // The slot machine keeps its pay table in the Data editor: same editors as a management game, no Rules pack.
        if (Engine("reels_engine.h")) return Management;
        if (Engine("pong_duel_engine.h")) return Sports;
        if (Engine("pinball_engine.h")) return Pinball;
        if (HasAsset(projectDirectory, sourceFolder, SceneDocument.FileExtension)) return Adventure;
        if (HasAsset(projectDirectory, sourceFolder, TrackDocument.FileExtension)) return Racing;
        if (HasAsset(projectDirectory, sourceFolder, CharsetDocument.FileExtension) && !HasAsset(projectDirectory, sourceFolder, RulesPack.FileExtension)) return TextGame;
        if (HasAsset(projectDirectory, sourceFolder, RulesPack.FileExtension) && ProjectRulesKind(projectDirectory, sourceFolder) is RulesKind.Board or RulesKind.Cards) return Board;
        if (mesh) return Vector;
        if (generator) return Roguelike;
        return Puzzle;
    }

    private static bool HasAsset(string projectDirectory, string sourceFolder, string extension) =>
        new[] { GameWorkspace.AssetsFolder, sourceFolder }.Any(folder =>
            Directory.Exists(Path.Combine(projectDirectory, folder)) &&
            Directory.EnumerateFiles(Path.Combine(projectDirectory, folder), "*" + extension, SearchOption.AllDirectories).Any());

    private static RulesKind? ProjectRulesKind(string projectDirectory, string sourceFolder)
    {
        foreach (var folder in new[] { GameWorkspace.AssetsFolder, sourceFolder })
        {
            var path = Path.Combine(projectDirectory, folder);
            if (!Directory.Exists(path)) continue;
            foreach (var file in Directory.EnumerateFiles(path, "*" + RulesPack.FileExtension, SearchOption.AllDirectories))
            {
                try { return RulesPack.Load(file).Kind; }
                catch (Exception error) when (error is InvalidDataException or IOException) { }
            }
        }

        return null;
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
    public static EditorLayout Capabilities(string platformId, string? hardwareId = null)
    {
        if (Source.RetroMachines.Includes(platformId))
        {
            // Text-stage machines: the editors whose documents the text games compile. No graphics, sound or form backend.
            return EditorLayout.From(Source.RetroMachines.EditorsOf(platformId));
        }

        if (Source.ClassicComputers.Includes(platformId))
        {
            // The editors whose documents these machines' games compile (ClassicGameAssets), and the text-mode form designer
            // where its library fits. The VIC-20 games are character games with data tables only.
            string[] games = platformId == Source.ClassicComputers.Vic20Id
                ? [EditorIds.Data, EditorIds.Tests]
                : [EditorIds.Sprites, EditorIds.Tiles, EditorIds.Data, EditorIds.Rules, EditorIds.Hex, EditorIds.Level,
                    EditorIds.Sound, EditorIds.Animation, EditorIds.Entities, EditorIds.Scene, EditorIds.Track,
                    EditorIds.Config, EditorIds.Mesh, EditorIds.Generator, EditorIds.Tests];
            return EditorLayout.From(hardwareId is null || Source.ClassicComputers.SupportsForms(hardwareId)
                ? [EditorIds.Designer, .. games]
                : games);
        }

        if (platformId == Source.GameBoy.Id)
        {
            // The editors whose documents the cartridge games compile (Source.GameBoy).
            // The Color's sprite documents carry the palettes the cartridge loads; the original's four shades are fixed.
            string[] shared = [EditorIds.Sprites, EditorIds.Tiles, EditorIds.Data, EditorIds.Rules, EditorIds.Level, EditorIds.Sound];
            return EditorLayout.From(Source.GameBoy.IsColor(hardwareId) ? [.. shared, EditorIds.Palette] : shared);
        }

        var platform = PlatformEditors.For(platformId);
        var hasDesigner = false;
        try
        {
            hasDesigner = DesignerPlatforms.For(platformId).CreateWidgetRegistry().Definitions.Count > 0;
        }
        catch (ArgumentException)
        {
        }

        // Atari ST and Acorn: the designer serves their LVGL form projects (LvglForms), on machines that can hold LVGL.
        hasDesigner |= Source.LvglForms.Supports(platformId, hardwareId);

        return new(
            Designer: hasDesigner,
            Flow: platform.Flow,
            Sprites: platform.Sprites,
            Tiles: platform.Tiles || platformId is "mac" or "dos-x86" or "cpm-z80",
            // The ST's monochrome monitor shows black and white only: there is no colour to edit.
            Palette: platform.Palette && !(platformId == Source.AtariSt.Id && Source.AtariSt.IsMono(hardwareId)),
            Data: DataEditorVisibility.IsVisible(platformId),
            Animation: AnimationEditorAvailability.IsAvailable(platformId),
            Entities: EntityEditorVisibility.IsVisible(platformId),
            Sound: SoundEditorAvailability.IsVisible(platformId),
            Hex: HexEditorPlatforms.IsVisible(platformId),
            Rules: DataEditorVisibility.IsVisible(platformId),
            Scene: platform.Sprites || platformId == "cpm-z80",
            Track: platform.Sprites,
            Charset: CharsetPlatforms.Supports(platformId),
            Tests: true,
            Mesh: MeshDocument.Supports(platformId, hardwareId),
            Generator: EditorAssetExport.IsSupported(platformId),
            Config: EditorAssetExport.IsSupported(platformId),
            Level: EditorAssetExport.IsSupported(platformId),
            Tech: platformId is not "cpm-z80" && EditorAssetExport.IsSupported(platformId),
            Unit: platform.Sprites && platformId is not "cpm-z80",
            Terrain: platformId == "dos-x86",
            // The VIC-II raster split: the C64, the C64 Ultimate and the C128 (not its 80 column VDC display).
            Split: PlatformFamily.Base(platformId) == "c64" && hardwareId != Source.Petwin.C128Native.Vdc80,
            Manual: PlatformFamily.Base(platformId) == "c64");
    }

    /// <summary>What a project of this kind shows before the user customises it.</summary>
    public static EditorLayout Defaults(string platformId, ProjectKind kind, GameProfile? game, string? hardwareId = null)
    {
        var capable = Capabilities(platformId, hardwareId);
        IEnumerable<string> wanted = kind switch
        {
            ProjectKind.Application => [EditorIds.Designer, EditorIds.Flow],
            // No DOS game reads a character set, so the Charset editor is not offered to one by default.
            ProjectKind.Game => [.. (game ?? GameProfile.Puzzle).Editors.Where(id => platformId != "dos-x86" || id != EditorIds.Charset || game == GameProfile.Terrain3D), EditorIds.Tests],
            // The DOS tracker's Hercules screen draws with the project's own font.
            ProjectKind.Sound => platformId == "dos-x86" ? [EditorIds.Sound, EditorIds.Charset] : [EditorIds.Sound],
            _ => [],
        };
        if (Source.RetroMachines.Find(platformId) is { } machine)
        {
            if (kind == ProjectKind.Game)
            {
                wanted = wanted.Where(id => Source.RetroMachines.EditorApplies(game ?? GameProfile.Puzzle, id));
            }

            // A machine's own editors (the Sorcerer's character set) serve all its games and its starter program.
            if (kind is ProjectKind.Game or ProjectKind.SourceApplication)
            {
                wanted = wanted.Concat(machine.ExtraEditors);
            }
        }

        return EditorLayout.From(wanted.Where(capable.Has));
    }

    /// <summary>The defaults adjusted by the project's preferences, never beyond what the platform can do.</summary>
    public static EditorLayout Resolve(string platformId, ProjectKind kind, GameProfile? game, EditorPrefs prefs, string? hardwareId = null,
        IReadOnlyList<string>? projectEditors = null)
    {
        var capable = Capabilities(platformId, hardwareId);
        if (Source.ClassicComputers.Includes(platformId))
        {
            // On the Atari 8-bit, Spectrum and VIC-20 the asset editors belong to the games and the form designer to the
            // form programs; their other programs are plain C.
            capable = EditorLayout.From(capable.Ids.Where(id => (id == EditorIds.Designer) != (kind == ProjectKind.Game) &&
                (kind == ProjectKind.Game || kind == ProjectKind.Application)));
        }

        if (Source.LvglForms.Includes(platformId) && kind != ProjectKind.Application)
        {
            // Only an LVGL form project (an application) has a form to design; games and plain C programs do not.
            capable = EditorLayout.From(capable.Ids.Where(id => id != EditorIds.Designer));
        }

        var defaults = Defaults(platformId, kind, game, hardwareId);
        var ids = EditorIds.All.Where(id => capable.Has(id) &&
            (AppliesToKind(id, kind) || (kind == ProjectKind.Sound && id == EditorIds.Charset && platformId == "dos-x86")) &&
            (defaults.Has(id) || (projectEditors?.Contains(id) ?? false) || prefs.Show.Contains(id)) && !prefs.Hide.Contains(id));
        return EditorLayout.From(ids);
    }

    /// <summary>
    /// The editors a project's own assets call for, shown by default whatever the project kind: the Split screen editor for a
    /// split screen asset and the Manual editor for manual pages. Pass them to <see cref="Resolve"/>.
    /// </summary>
    public static IReadOnlyList<string> ProjectEditors(string projectDirectory)
    {
        var editors = new List<string>();
        // The songs of an MS-DOS Panels project with the Tracker and Tune Deck windows.
        if (DosPanelsMusic.IsMusicProject(Path.Combine(projectDirectory, GameWorkspace.SourceFolder))) editors.Add(EditorIds.Sound);
        var assets = Path.Combine(projectDirectory, GameWorkspace.AssetsFolder);
        if (!Directory.Exists(assets)) return editors;
        bool Has(string extension) => Directory.EnumerateFiles(assets, "*" + extension, SearchOption.AllDirectories).Any();
        if (Has(SplitScreenDocument.FileExtension)) editors.Add(EditorIds.Split);
        if (Has(ManualDocument.FileExtension)) editors.Add(EditorIds.Manual);
        return editors;
    }

    /// <summary>The ProjectKind of a workspace folder.</summary>
    public static bool AppliesToKind(string editorId, ProjectKind kind) =>
        (kind != ProjectKind.Sound || editorId is EditorIds.Sound or EditorIds.Hex) &&
        (kind == ProjectKind.Game || !EditorIds.IsNewGameAsset(editorId)) &&
        (kind != ProjectKind.SourceApplication || editorId is not (EditorIds.Designer or EditorIds.Flow));

    public static ProjectKind KindOf(string projectDirectory, string sourceFolder, string? platformId = null)
    {
        if (GameWorkspace.IsGameProject(projectDirectory, sourceFolder))
        {
            return ProjectKind.Game;
        }

        var source = Path.Combine(projectDirectory, GameWorkspace.ResolveSourceFolder(projectDirectory, sourceFolder));
        bool Has(string file) => File.Exists(Path.Combine(source, file));
        if (platformId is null or "c64" or "c64u" && Has(ClassicMacIde.Core.Sound.SidTrackerProject.PlayerFile))
        {
            return ProjectKind.Sound;
        }

        if (platformId is null or "amiga" && Has(ClassicMacIde.Core.Sound.ModTrackerProject.PlayerFile))
        {
            return ProjectKind.Sound;
        }

        if (platformId is null or "dos-x86" && Has(ClassicMacIde.Core.Sound.DosTrackerProject.PlayerFile))
        {
            return ProjectKind.Sound;
        }

        // A RetroBASIC program is plain source on every platform: no form, no designer.
        if (Has("main.bas") && !Has("main.c"))
        {
            return ProjectKind.SourceApplication;
        }

        var standalone = Has("ss_config.h") || Has(MacProjectSourceWriter.SpreadsheetBackend) || Has("ss_dos.c") ||
            Has(MacProjectSourceWriter.WordProcessorBackend) || Has("wp_dos_text.c");
        var plainSource = (platformId is "amiga" or "c64" or "c64u" or "apple2" or "cpm-z80" or "atari-st" or "msx" or "nes" or "sms" or "gamegear" or "lynx" or "megadrive" || Source.ClassicComputers.Includes(platformId) || Source.RetroMachines.Includes(platformId) || Source.AcornComputers.Includes(platformId)) &&
            Has("main.c") && !Has("form.c") && !Has("petwin_form.c") && !Has("gfxwin_form.c");
        return standalone || plainSource ? ProjectKind.SourceApplication : ProjectKind.Application;
    }
}
