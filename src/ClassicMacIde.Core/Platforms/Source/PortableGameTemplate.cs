using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;

namespace ClassicMacIde.Core.Platforms.Source;

internal static class PortableGameTemplate
{
    internal const string PuzzleId = "portable-puzzle";
    internal const string HarborId = "harbor-management";
    internal const string WatershedId = "watershed-strategy";
    internal const string TouchlineId = "touchline-football";
    internal const string DepotId = "depot-shift";
    internal const string HcmId = "hcm";

    /// <summary>
    /// Appended to a game's template id for its graphical variant, for example <c>depot-shift+gfx</c>. The wizard
    /// offers it as a separate template (Graphics or Text), so no wizard page had to change.
    /// </summary>
    internal const string GraphicsSuffix = "+gfx";

    /// <summary>Cellar Chase needs real-time graphics, so it only exists as a graphical template.</summary>
    internal const string MazeId = "cellar-chase" + GraphicsSuffix;

    /// <summary>The other real-time archetypes are graphical only for the same reason as Cellar Chase.</summary>
    internal const string ArcadeBaseId = "starfall-guard";
    internal const string LedgeBaseId = "ember-ledges";
    internal const string CanyonBaseId = "canyon-strike";
    internal const string CryptBaseId = "torchlight-crypt";
    internal const string RaceBaseId = "sunset-circuit";
    internal const string ArcadeId = ArcadeBaseId + GraphicsSuffix;
    internal const string LedgeId = LedgeBaseId + GraphicsSuffix;
    internal const string CanyonId = CanyonBaseId + GraphicsSuffix;
    internal const string CryptId = CryptBaseId + GraphicsSuffix;
    internal const string RaceId = RaceBaseId + GraphicsSuffix;

    internal static RetroProjectTemplate Harbor { get; } = new(
        HarborId, "Breakwater Ledger", "Trade cargo and run a coastal shipping business.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate Watershed { get; } = new(
        WatershedId, "Watershed Councils", "Explore a river basin and build a realm in a turn-based strategy game.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate Touchline { get; } = new(
        TouchlineId, "Touchline Cup", "Play a short turn-based football match against a CPU club.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate Depot { get; } = new(
        DepotId, "Depot Shift", "Push crates onto marked spaces in a warehouse puzzle.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate Hcm { get; } = new(
        HcmId, "HCM", "Identify Qwertybob's mystery media and its computer before the museum closes.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate Maze { get; } = new(
        MazeId, "Cellar Chase (graphics)", "Collect every dot while two ghosts hunt you: a real-time maze chase with sprites on the portable graphics layer.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate Arcade { get; } = new(
        ArcadeId, "Starfall Guard (graphics)", "Defend the ground against a marching invader formation: a fixed-screen arcade shooter with shields, a saucer and five waves.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate Ledge { get; } = new(
        LedgeId, "Ember Ledges (graphics)", "Jump between ledges, collect every gem and reach the door: a single-screen platformer with gravity, spikes and walking cinders.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate Canyon { get; } = new(
        CanyonId, "Canyon Strike (graphics)", "Fly a ship through a scrolling canyon, shoot drones and gunners and beat the boss: a horizontal shooter on a scrolling tile map.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate Crypt { get; } = new(
        CryptId, "Torchlight Crypt (graphics)", "Explore four crypt rooms with a sword, find the key and open the vault: a top-down action adventure.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate Race { get; } = new(
        RaceId, "Sunset Circuit (graphics)", "Race three laps against four rivals on a pseudo-3D coast road with curves, hills and checkpoints: a scanline racing game built from a Track editor file.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate HarborGraphics { get; } = ToGraphics(Harbor);

    internal static RetroProjectTemplate WatershedGraphics { get; } = ToGraphics(Watershed);

    internal static RetroProjectTemplate TouchlineGraphics { get; } = ToGraphics(Touchline);

    internal static RetroProjectTemplate DepotGraphics { get; } = ToGraphics(Depot);

    /// <summary>Every graphical template, in wizard order. They are listed only where a backend exists.</summary>
    internal static IReadOnlyList<RetroProjectTemplate> GraphicsTemplates { get; } =
        [HarborGraphics, WatershedGraphics, TouchlineGraphics, DepotGraphics, Maze, Arcade, Ledge, Canyon, Crypt, Race, ToGraphics(Hcm)];

    private static RetroProjectTemplate ToGraphics(RetroProjectTemplate text) => new(
        text.Id + GraphicsSuffix, text.DisplayName + " (graphics)",
        text.Description + " Graphical version on the portable graphics layer: tiles and sprites instead of characters.",
        RetroSoftwareType.Game);

    internal static bool IsGraphics(string templateId) => templateId.EndsWith(GraphicsSuffix, StringComparison.Ordinal);

    internal static string BaseId(string templateId) => IsGraphics(templateId) ? templateId[..^GraphicsSuffix.Length] : templateId;

    internal static bool IsGame(string templateId) => IsGraphics(templateId)
        ? BaseId(templateId) is HarborId or WatershedId or TouchlineId or DepotId or "cellar-chase" or ArcadeBaseId or LedgeBaseId or CanyonBaseId or CryptBaseId or RaceBaseId or HcmId
        : templateId is PuzzleId or HarborId or WatershedId or TouchlineId or DepotId or HcmId;

    /// <summary>
    /// The graphics backend source of a platform, or null when the platform is text only. DOS picks it from the
    /// selected hardware profile (VGA mode 13h, CGA 320 or 640, Hercules); the other platforms have one.
    /// </summary>
    internal static string? GraphicsBackend(string platformId, string? hardwareId = null) => platformId switch
    {
        "mac" => "retro_gfx_mac.c",
        "amiga" => "retro_gfx_amiga.c",
        "c64" => "retro_gfx_c64.c",
        "apple2" => "retro_gfx_apple2.c",
        "dos-x86" => hardwareId switch
        {
            // One backend source; the build selects the card with -DGFX_HERC / GFX_CGA2 / GFX_CGA4 / GFX_VGA.
            "dos-8088-hercules" or "dos-8088-cga-640" or "dos-8088-cga-320-palette0" or "dos-8088-cga-320-palette1"
                or "dos-80386-vga" => "retro_gfx_dos.c",
            _ => null,
        },
        _ => null,
    };

    /// <summary>True when the backend file for this platform and hardware has been written (it is an embedded resource).</summary>
    internal static bool GraphicsAvailable(string platformId, string? hardwareId = null) =>
        GraphicsBackend(platformId, hardwareId) is { } backend &&
        typeof(PortableGameTemplate).Assembly.GetManifestResourceInfo($"ClassicMacIde.Games.{backend}") is not null;

    /// <summary>The graphical templates offered for a platform and hardware; empty while its backend is missing.</summary>
    internal static IReadOnlyList<RetroProjectTemplate> GraphicsTemplatesFor(string platformId, string? hardwareId = null) =>
        GraphicsAvailable(platformId, hardwareId)
            ? [.. GraphicsTemplates.Where(template => Fits(template.Id, platformId, hardwareId) &&
                (BaseId(template.Id) != HcmId || hardwareId is null || !Petwin.C128Native.IsNative(hardwareId)))]
            : [];

    /// <summary>
    /// False for the games whose code and tables do not fit a platform. The Apple II has about 21 KB for the program
    /// between the Hi-Res page and HIMEM; the graphics backend alone takes 16 KB, so the three biggest games (checked
    /// with cc65: Watershed Councils, Canyon Strike, Torchlight Crypt) are not offered on the 64 KB machines. The
    /// enhanced IIe with 128 KB (<see cref="AppleGraphics.Enhanced128Id"/>) moves part of the backend into the
    /// Language Card, so those three fit there. HCM needs about 3 KB more than the Hi-Res edition has left with seven
    /// rooms, 25 topics and the computer sub-screens; the Apple II plays its text edition.
    /// </summary>
    internal static bool Fits(string templateId, string platformId, string? hardwareId = null) =>
        platformId != "apple2" ||
        (BaseId(templateId) != RaceBaseId && // the racing game needs about 1.7 KB more than the 128 KB profile's program memory holds
         (AppleGraphics.Is128K(hardwareId) ? BaseId(templateId) is not HcmId
            : BaseId(templateId) is not (WatershedId or CanyonBaseId or CryptBaseId or HcmId)));

    internal static Dictionary<string, string> ReadSourceFiles(string backend, string templateId = PuzzleId, string? hardwareId = null)
    {
        var assembly = typeof(PortableGameTemplate).Assembly;
        var sources = new Dictionary<string, string>();
        var graphics = IsGraphics(templateId);
        if (graphics && !backend.StartsWith("retro_gfx_", StringComparison.Ordinal))
        {
            throw new ArgumentException($"'{templateId}' needs a retro_gfx_<platform>.c backend, not '{backend}'.", nameof(backend));
        }

        var drawing = backend is "retro_game_cc65.c" or "retro_game_cpm.c"
            ? "retro_text_cells.h"
            : "retro_bitmap.h";
        var baseId = BaseId(templateId);
        string[] gameFiles = baseId switch
        {
            HarborId => ["harbor_main.c", "management_engine.h", "harbor.cmdata"],
            WatershedId => ["watershed_main.c", "strategy_engine.h", "watershed.cmhex"],
            TouchlineId => ["touchline_main.c", "football_engine.h", "touchline.cmdata"],
            DepotId => ["depot_main.c", "depot_engine.h", "depot.cmdata"],
            "cellar-chase" => ["maze_main.c", "maze_engine.h"],
            ArcadeBaseId => ["arcade_main.c", "arcade_engine.h", "arcade.cmdata", "arcade.cments"],
            LedgeBaseId => ["ledge_main.c", "ledge_engine.h", "ledge.cmdata"],
            CanyonBaseId => ["canyon_main.c", "canyon_engine.h", "canyon.cmdata", "canyon.cments"],
            CryptBaseId => ["crypt_main.c", "crypt_engine.h", "crypt.cmdata", "crypt.cments"],
            RaceBaseId => ["race_main.c", "race_engine.h", "race.cmdata", "race.cmtrack"],
            HcmId => ["hcm_main.c", "hcm_engine.h", "hcm.cmdata", "hcm_rooms.cmscene",
                .. graphics ? [] : new[] { "hcm_terminal.h", "hcm_art.cmsprites" }],
            _ => ["main.c", "puzzle_level.h"],
        };
        // The graphical variant swaps the character backend for retro_gfx_<platform>.c and adds the shared art,
        // the game's presentation header and its sprite dataset (opens in the Sprites editor).
        string[] common = graphics
            ? ["retro_game.h", "retro_gfx.h", "retro_gfx_game.h", backend, .. baseId == HcmId ? [] : new[] { "retro_art.h" }, .. GraphicsFiles(baseId)]
            : ["retro_game.h", backend, drawing, .. baseId == HcmId ? new[] { "retro_gfx_game.h" } : []];
        if (backend is "retro_game_dos.c" or "retro_gfx_dos.c")
        {
            // The DOS backends read the mouse through the shared INT 33h module.
            common = [.. common, "dos_mouse.h"];
        }

        foreach (var fileName in gameFiles.Concat(common))
        {
            using var stream = assembly.GetManifestResourceStream($"ClassicMacIde.Games.{fileName}")
                ?? throw new InvalidOperationException($"Missing game template resource '{fileName}'.");
            using var reader = new StreamReader(stream);
            sources.Add(fileName.EndsWith("_main.c", StringComparison.Ordinal) ? "main.c" : fileName, reader.ReadToEnd());
        }
        var dataName = baseId switch
        {
            HarborId => "harbor",
            TouchlineId => "touchline",
            _ => null,
        };
        if (dataName is not null)
        {
            sources[dataName + "_data.h"] = DataTableExporters.ToC(DataSet.FromJson(sources[dataName + ".cmdata"]));
        }
        foreach (var realTime in new[] { ArcadeBaseId, LedgeBaseId, CanyonBaseId, CryptBaseId })
        {
            // The real-time games read their tuning (and terrain, spawns) from <game>.cmdata through <game>_data.h.
            if (baseId == realTime)
            {
                var stem = realTime switch { ArcadeBaseId => "arcade", LedgeBaseId => "ledge", CanyonBaseId => "canyon", _ => "crypt" };
                sources[stem + "_data.h"] = DataTableExporters.ToC(DataSet.FromJson(sources[stem + ".cmdata"]));
            }
        }
        if (baseId == RaceBaseId)
        {
            // The racing engine reads its tuning from race.cmdata and the road from the Track editor's race.cmtrack.
            sources["race_data.h"] = DataTableExporters.ToC(DataSet.FromJson(sources["race.cmdata"]));
            sources[RaceTrackExporter.HeaderName] = RaceTrackExporter.ToHeader(TrackDocument.FromJson(sources["race.cmtrack"]), TrackPlatform(backend));
            // The 8-bit backends reserve room for 128 tiles; the racing art has 63, and the program must end below $8800 on the C64.
            if (backend == "retro_gfx_c64.c") sources[backend] = "#define RETRO_C64_MAX_TILES 64\n#define SAVE_POOL 8\n" + sources[backend];
            if (backend == "retro_gfx_apple2.c") sources[backend] = "#define RETRO_A2_MAX_TILES 64\n" + sources[backend];
            // The fill-based road of the DOS and host builds is too slow for the Amiga and the 68000 Macintosh: they draw it from tiles.
            if (backend is "retro_gfx_amiga.c" or "retro_gfx_mac.c") sources["main.c"] = "#define RACE_REDUCED 1\n" + sources["main.c"];
        }
        if (baseId == DepotId)
        {
            sources["depot_data.h"] = DepotLevelPack.Export(DataSet.FromJson(sources["depot.cmdata"]));
        }
        if (baseId == WatershedId)
        {
            sources["watershed_map.h"] = HexMapExporters.ToC(HexMap.FromJson(sources["watershed.cmhex"]), "mac");
        }
        if (baseId == HcmId)
        {
            HcmTemplateAssets.Add(sources, backend, graphics, hardwareId);
        }
        foreach (var (name, content) in GameStarterAssets.For(templateId))
        {
            sources[name] = content;
        }

        return sources;
    }

    /// <summary>The platform id the track export notes (8-bit targets need 16-bit positions past 255 slices).</summary>
    private static string TrackPlatform(string backend) => backend switch
    {
        "retro_gfx_c64.c" => "c64",
        "retro_gfx_apple2.c" => "apple2",
        _ => "generic",
    };

    private static string[] GraphicsFiles(string baseId) => baseId switch
    {
        HarborId => ["harbor_gfx.h", "harbor.cmsprites"],
        WatershedId => ["watershed_gfx.h", "watershed.cmsprites"],
        TouchlineId => ["football_gfx.h", "touchline.cmsprites"],
        DepotId => ["depot_gfx.h", "depot.cmsprites"],
        ArcadeBaseId => ["arcade_gfx.h", "arcade.cmsprites"],
        LedgeBaseId => ["ledge_gfx.h", "ledge.cmsprites"],
        CanyonBaseId => ["canyon_gfx.h", "canyon.cmsprites"],
        CryptBaseId => ["crypt_gfx.h", "crypt.cmsprites"],
        RaceBaseId => ["race_gfx.h", "race.cmsprites"],
        HcmId => ["hcm_gfx.h", "hcm_font.h", "hcm_art.cmsprites"],
        _ => ["maze_gfx.h", "maze.cmsprites"],
    };
}
