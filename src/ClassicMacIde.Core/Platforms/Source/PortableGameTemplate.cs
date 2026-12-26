using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;
using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.Core.Platforms.Source;

internal static class PortableGameTemplate
{
    internal const string PuzzleId = "portable-puzzle";
    internal const string HarborId = "harbor-management";
    internal const string WatershedId = "watershed-strategy";
    internal const string TouchlineId = "touchline-football";
    internal const string DepotId = "depot-shift";
    internal const string BellrootId = "bellroot-caravan";
    internal const string FloodplainId = "floodplain-signals";
    internal const string KilnId = "kiln-circuit";
    internal const string GlassId = "glass-archive";
    internal const string HcmId = "hcm";
    internal const string FlipId = "flip-fields";
    internal const string TwentyOneId = "twentyone-table";
    internal const string ReelsId = "lucky-reels";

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
    internal const string CometBaseId = "comet-courier";
    internal const string RaceBaseId = "sunset-circuit";
    internal const string VectorArenaId = "vector-arena";
    internal const string CryptDelveId = "crypt-delve";
    internal const string PongDuelId = "pong-duel";
    internal const string MarsId = "mars-conquest";
    internal const string MetroId = "metro-planner";
    internal const string LanternId = FlightGameAssets.LanternId;
    internal const string ThistleId = FlightGameAssets.ThistleId;
    internal const string PinballBaseId = "orbit-pinball";
    internal const string PinballId = PinballBaseId + GraphicsSuffix;
    internal const string ArcadeId = ArcadeBaseId + GraphicsSuffix;
    internal const string LedgeId = LedgeBaseId + GraphicsSuffix;
    internal const string CanyonId = CanyonBaseId + GraphicsSuffix;
    internal const string CryptId = CryptBaseId + GraphicsSuffix;
    internal const string CometId = CometBaseId + GraphicsSuffix;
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

    internal static RetroProjectTemplate Flip { get; } = new(
        FlipId, "Flip Fields", "Trap and flip your rival's discs on an 8 x 8 board against a computer opponent with three levels, or play two players.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate TwentyOne { get; } = new(
        TwentyOneId, "Twenty-One Table", "Beat the dealer to 21 with hit, stand and double down, a seeded shuffle and a chip bankroll.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate Reels { get; } = new(
        ReelsId, "Lucky Reels", "Spin three reels against a pay table from the Data editor: bet, hold reels and chase the jackpot target.", RetroSoftwareType.Game);

    /// <summary>The board, card and casino games of the Rules and Data editors; each also exists as a graphical template.</summary>
    internal static IReadOnlyList<RetroProjectTemplate> TableGames { get; } = [Flip, TwentyOne, Reels];

    internal static RetroProjectTemplate Maze { get; } = new(
        MazeId, "Cellar Chase (graphics)", "Collect every dot while two ghosts hunt you: a real-time maze chase with sprites on the portable graphics layer.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate Arcade { get; } = new(
        ArcadeId, "Starfall Guard (graphics)", "Defend the ground against a marching invader formation: a fixed-screen arcade shooter with shields, a saucer and ten waves.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate Ledge { get; } = new(
        LedgeId, "Ember Ledges (graphics)", "Jump between ledges, collect every gem and reach the door: a single-screen platformer with gravity, spikes and walking cinders.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate Canyon { get; } = new(
        CanyonId, "Canyon Strike (graphics)", "Fly a ship through a scrolling canyon, shoot drones and gunners and beat the boss: a horizontal shooter on a scrolling tile map.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate Crypt { get; } = new(
        CryptId, "Torchlight Crypt (graphics)", "Explore four crypt rooms with a sword, find the key and open the vault: a top-down action adventure.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate Comet { get; } = new(
        CometId, "Comet Courier (graphics)", "Run, jump and spring through a side-scrolling world three screens wide: collect gems and a keycard, shoot crawlers, drones and turrets with a limited blaster and reach the exit.", RetroSoftwareType.Game);
    internal static RetroProjectTemplate Race { get; } = new(
        RaceId, "Sunset Circuit (graphics)", "Race three laps against four rivals on a pseudo-3D coast road with curves, hills and checkpoints: a scanline racing game built from a Track editor file.", RetroSoftwareType.Game);
    internal static RetroProjectTemplate VectorArena { get; } = new(
        VectorArenaId + GraphicsSuffix, "Vector Arena (graphics)", "Pilot a wireframe ship through six waves of drifting and splitting asteroids.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate CryptDelve { get; } = new(
        CryptDelveId, "Crypt Delve", "Descend eight seeded floors and find a way out of the crypt.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate PongDuel { get; } = new(
        PongDuelId, "Pong Duel", "Play a shared-screen match against a friend or the computer.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate Bellroot { get; } = new(
        BellrootId, "Bellroot Caravan", "Lead three travellers from a bell village to a buried cistern.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate Floodplain { get; } = new(
        FloodplainId, "Floodplain Signals", "Command a squad across five turn-based floodplain battles.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate Kiln { get; } = new(
        KilnId, "Kiln Circuit", "Box, kick and guard in a best-of-three match against one of five CPU boxers or a friend.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate Glass { get; } = new(
        GlassId, "Glass Archive", "Slip through five guarded galleries and unlock the lifts.", RetroSoftwareType.Game);
    internal static RetroProjectTemplate Metro { get; } = new(
        MetroId + GraphicsSuffix, "Metro Planner (graphics)", "Zone, build and run a small city: roads, power, taxes, services and disasters on a tile map.", RetroSoftwareType.Game);
    internal static RetroProjectTemplate Pinball { get; } = new(
        PinballId, "Orbit Pinball (graphics)", "Flip the ball up a tall scrolling table: bumpers, slingshots, lanes, drop targets, multipliers, tilt and three balls. Integer physics from a table you edit in the Data editor.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate Lantern { get; } = new(
        LanternId + GraphicsSuffix, "Lantern Reach (graphics)", "Carry goods between lantern ports and fight off raiders in first-person wireframe: trade, chart a course, fly it.", RetroSoftwareType.Game);
    internal static RetroProjectTemplate Thistle { get; } = new(
        ThistleId + GraphicsSuffix, "Thistle Raid (graphics)", "Take off from a grass strip and bomb and strafe your way up two diagonally scrolling valleys, then land again.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate HarborGraphics { get; } = ToGraphics(Harbor);

    internal static RetroProjectTemplate WatershedGraphics { get; } = ToGraphics(Watershed);

    internal static RetroProjectTemplate TouchlineGraphics { get; } = ToGraphics(Touchline);

    internal static RetroProjectTemplate DepotGraphics { get; } = ToGraphics(Depot);

    /// <summary>Every graphical template, in wizard order. They are listed only where a backend exists.</summary>
    internal static IReadOnlyList<RetroProjectTemplate> GraphicsTemplates { get; } =
        [HarborGraphics, WatershedGraphics, TouchlineGraphics, DepotGraphics, Maze, Arcade, Ledge, Canyon, Crypt, Comet, Race, Pinball, ToGraphics(Hcm),
         VectorArena, ToGraphics(CryptDelve), ToGraphics(PongDuel), Metro, ToGraphics(Bellroot), ToGraphics(Floodplain), ToGraphics(Kiln), ToGraphics(Glass), .. TableGames.Select(ToGraphics),
         new(MarsId + GraphicsSuffix, "Mars Conquest (graphics)", "Prospect the Red Plain, build a legion, and face the Ceres Syndicate in two real-time campaigns.", RetroSoftwareType.Game),
         Lantern, Thistle];

    private static RetroProjectTemplate ToGraphics(RetroProjectTemplate text) => new(
        text.Id + GraphicsSuffix, text.DisplayName + " (graphics)",
        text.Description + " Graphical version on the portable graphics layer: tiles and sprites instead of characters.",
        RetroSoftwareType.Game);

    internal static bool IsGraphics(string templateId) => templateId.EndsWith(GraphicsSuffix, StringComparison.Ordinal);

    internal static string BaseId(string templateId) => IsGraphics(templateId) ? templateId[..^GraphicsSuffix.Length] : templateId;

    internal static bool IsGame(string templateId) => IsGraphics(templateId)
        ? BaseId(templateId) is HarborId or WatershedId or TouchlineId or DepotId or "cellar-chase" or ArcadeBaseId or LedgeBaseId or CanyonBaseId or CryptBaseId or CometBaseId or RaceBaseId or PinballBaseId or HcmId or FlipId or TwentyOneId or ReelsId
            or VectorArenaId or CryptDelveId or PongDuelId or MetroId or BellrootId or FloodplainId or KilnId or GlassId or MarsId or LanternId or ThistleId
        : templateId is PuzzleId or HarborId or WatershedId or TouchlineId or DepotId or HcmId or CryptDelveId or PongDuelId or BellrootId or FloodplainId or FlipId or TwentyOneId or ReelsId;

    /// <summary>
    /// The graphics backend source of a platform, or null when the platform is text only. DOS picks it from the
    /// selected hardware profile (VGA mode 13h, CGA 320 or 640, Hercules); the other platforms have one.
    /// </summary>
    internal static string? GraphicsBackend(string platformId, string? hardwareId = null) => PlatformFamily.Base(platformId) switch
    {
        "mac" => "retro_gfx_mac.c",
        "amiga" => "retro_gfx_amiga.c",
        AcornComputers.ArchimedesId => "retro_gfx_riscos.c",
        "c64" when hardwareId != Petwin.C128Native.Vdc80 => "retro_gfx_c64.c",
        "apple2" => "retro_gfx_apple2.c",
        "atari-st" => "retro_gfx_atarist.c",
        "atari8" => "retro_gfx_atari.c",
        "zx-spectrum" => "retro_gfx_spectrum.c",
        "msx" => "retro_gfx_msx.c",
        Nes.Id => "retro_gfx_nes.c",
        Sega.SmsId or Sega.GameGearId => "retro_gfx_sega.c",
        Lynx.Id => "retro_gfx_lynx.c",
        MegaDrive.Id => MegaDrive.Backend,
        "dos-x86" => hardwareId switch
        {
            // One backend source; the build selects the card with -DGFX_HERC / GFX_CGA2 / GFX_CGA4 / GFX_VGA.
            "dos-8088-hercules" or "dos-8088-cga-640" or "dos-8088-cga-320-palette0" or "dos-8088-cga-320-palette1"
                or "dos-80386-vga" or HiResEditions.DosVga => "retro_gfx_dos.c",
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
                (hardwareId != Petwin.C128Native.Vic40 || BaseId(template.Id) == MarsId) &&
                (!DualScreenEditions.IsDual(hardwareId) || DualScreenEditions.Offers(template.Id)))]
            : [];

    /// <summary>
    /// False for the games whose code and tables do not fit a platform. The Apple II has about 21 KB for the program
    /// between the Hi-Res page and HIMEM; the graphics backend alone takes 16 KB, so the three biggest games (checked
    /// with cc65: Watershed Councils, Canyon Strike, Torchlight Crypt) are not offered on the 64 KB machines. The
    /// enhanced IIe with 128 KB (<see cref="AppleGraphics.Enhanced128Id"/>) moves part of the backend into the
    /// Language Card, so those three fit there. HCM needs about 3 KB more than the Hi-Res edition has left with seven
    /// rooms, 25 topics and the computer sub-screens; the Apple II plays its text edition.
    /// </summary>
    internal static bool Fits(string templateId, string platformId, string? hardwareId = null)
    {
        // The ST's monochrome monitor gets no dithered copies of the colour art: only the games with native 1-bit art
        // (and those drawn with lines and text) and Mars Conquest run full screen there.
        if (platformId == AtariSt.Id && AtariSt.IsMono(hardwareId) && IsGraphics(templateId) && BaseId(templateId) != MarsId &&
            !MonoGameArt.Handles(BaseId(templateId)) && !FlightGameAssets.Handles(BaseId(templateId)) && BaseId(templateId) is not (VectorArenaId or CryptDelveId or PongDuelId))
            return false;

        if (ClassicComputers.Includes(platformId)) return ClassicComputers.Offers(platformId, templateId, hardwareId);
        if (platformId == Nes.Id) return Nes.Offers(templateId);
        if (Sega.Includes(platformId)) return Sega.Offers(platformId, templateId);
        if (platformId == Lynx.Id) return Lynx.Offers(templateId);
        if (platformId == MegaDrive.Id) return MegaDrive.Offers(templateId);
        if (BaseId(templateId) == MarsId)
            return IsGraphics(templateId) && PlatformFamily.Base(platformId) is "mac" or "dos-x86" or "amiga" or "c64" or "apple2" or "atari-st" &&
                (platformId != "apple2" || AppleGraphics.Is128K(hardwareId));
        if (FlightGameAssets.Handles(BaseId(templateId))) return IsGraphics(templateId) && FlightGameAssets.Runs(platformId, hardwareId);
        // HCM with graphics overflows the Z80's 64 KB address space with Z88DK (checked on every MSX profile).
        if (platformId == "msx" && BaseId(templateId) == HcmId && IsGraphics(templateId)) return false;
        // The Commodore 64 Ultimate offers exactly what the C64 offers until its own editions land (spec phase 3).
        platformId = PlatformFamily.Base(platformId);
        if (WorkshopGameAssets.Stem(BaseId(templateId)) is not null)
        {
            if (!IsGraphics(templateId)) return WorkshopGameAssets.IsTextGame(templateId);
            return platformId != "cpm-z80" && (platformId != "apple2" || AppleGraphics.Is128K(hardwareId));
        }

        return (platformId is not ("c64" or "apple2") || BaseId(templateId) is not MetroId) && // code and tables exceed the C64 ($8800) and Apple II (128K profile) memory
        // Orbit Pinball keeps 32-bit fixed point physics and a 24 x 72 tile map: its code and tables alone are about 27 KB, so it
        // overflows the C64 (program and tables must end below $8800) and the Apple II 128 KB layout (checked with cc65).
        (BaseId(templateId) != PinballBaseId || platformId is not ("apple2" or "c64")) &&
        (platformId != "apple2" || BaseId(templateId) != RaceBaseId) && // the racing game needs about 1.7 KB more than the 128 KB profile's program memory holds
        (platformId != "apple2" ||
        (AppleGraphics.Is128K(hardwareId) ? BaseId(templateId) is not HcmId
            : BaseId(templateId) is not (WatershedId or CanyonBaseId or CryptBaseId or CometBaseId or PinballBaseId or HcmId or VectorArenaId or CryptDelveId or PongDuelId)));
    }

    /// <summary>The embedded runtime files of the given names.</summary>
    internal static Dictionary<string, string> Resources(params string[] names) =>
        names.ToDictionary(name => name, name =>
        {
            using var stream = typeof(PortableGameTemplate).Assembly.GetManifestResourceStream("ClassicMacIde.Games." + name)
                ?? throw new InvalidOperationException($"Missing runtime resource '{name}'.");
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        });

    /// <summary>The files an MSX program on the text backend needs besides its own <c>main.c</c>.</summary>
    internal static Dictionary<string, string> MsxTextRuntime() =>
        Resources("retro_game.h", "retro_game_msx.c", "retro_msx.h", "retro_msx_keys.h", "retro_msx_text.h", "retro_hgr_font.h", "retro_text_cells.h");
    /// <summary>The character-cell backends: they draw each tile as its fallback character.</summary>
    internal static bool IsTextBackend(string backend) =>
        backend is "retro_game_cc65.c" or "retro_game_cpm.c" or "retro_game_mcc65.c" or "retro_game_z88dk.c" or "retro_game_bbc.c" or "retro_game_cpc.c" or "retro_game_trs80.c" or "retro_game_sorcerer.c" or "retro_game_osborne.c";

    internal static Dictionary<string, string> ReadSourceFiles(string backend, string templateId = PuzzleId, string? hardwareId = null)
    {
        var assembly = typeof(PortableGameTemplate).Assembly;
        var sources = new Dictionary<string, string>();
        var graphics = IsGraphics(templateId);
        if (graphics && !backend.StartsWith("retro_gfx_", StringComparison.Ordinal))
        {
            throw new ArgumentException($"'{templateId}' needs a retro_gfx_<platform>.c backend, not '{backend}'.", nameof(backend));
        }

        var drawing = backend switch
        {
            "retro_game_sorcerer.c" => null, // its tiles are programmable characters, in the backend
            _ when IsTextBackend(backend) => "retro_text_cells.h",
            "retro_game_atari.c" or "retro_game_vic20.c" or "retro_game_msx.c" => "retro_text_cells.h",
            "retro_game_spectrum.c" => null, // its tiles and sprites are in the backend
            _ => "retro_bitmap.h",
        };
        var baseId = BaseId(templateId);
        if (WorkshopGameAssets.Stem(baseId) is not null &&
            !Fits(templateId, WorkshopGameAssets.PlatformFor(backend, hardwareId), hardwareId))
            throw new ArgumentException($"'{templateId}' is unavailable on this target.", nameof(templateId));

        string[] gameFiles = WorkshopGameAssets.Stem(baseId) is { } workshopStem
            ? [workshopStem + "_main.c", workshopStem + "_engine.h", "expedition_view.h", "expedition_loop.h", "retro_input.h", "retro_input.c",
                .. baseId == KilnId ? [] : new[] { "expedition_grid.h" },
                .. baseId is BellrootId or KilnId ? new[] { "expedition_rng.h" } : []]
            : baseId switch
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
            CometBaseId => ["comet_main.c", "comet_engine.h", "comet.cmdata", "comet.cments"],
            RaceBaseId => ["race_main.c", "race_engine.h", "race.cmdata", "race.cmtrack"],
            FlipId => ["flip_main.c", "flip_engine.h", "flip.cmrules", "table_ui.h", "table_rng.h"],
            TwentyOneId => ["twentyone_main.c", "twentyone_engine.h", "twentyone.cmrules", "table_ui.h", "table_rng.h"],
            ReelsId => ["reels_main.c", "reels_engine.h", "reels.cmdata", "table_ui.h", "table_rng.h"],
            VectorArenaId => ["vector_arena_main.c", "vector_arena_engine.h", "arena.cmdata", "retro_mesh.h", "retro_mesh.c"],
            CryptDelveId => ["crypt_delve_main.c", "crypt_delve_engine.h", "retro_gen.h", "retro_gen.c"],
            PongDuelId => ["pong_duel_main.c", "pong_duel_engine.h", "retro_input.h", "retro_input.c", "retro_options.c"],
            MarsId => ["mars_main.c", "mars_engine.h", "mars_ai.h", "mars_flow.h", "mars_view.h", "mars_save.h", "retro_input.h", "retro_input.c"],
            MetroId => ["metro_main.c", "metro_engine.h", "metro_gfx.h"],
            PinballBaseId => ["pinball_main.c", "pinball_engine.h", "pinball.cmdata"],
            HcmId => ["hcm_main.c", "hcm_engine.h", "hcm.cmdata", "hcm_rooms.cmscene",
                .. graphics ? [] : new[] { "hcm_terminal.h", "hcm_art.cmsprites" }],
            LanternId => ["lantern_main.c", "lantern_engine.h", "flight_common.h", "retro_mesh.h", "retro_mesh.c", "retro_input.h", "retro_input.c"],
            ThistleId => ["thistle_main.c", "thistle_engine.h", "flight_common.h", "retro_input.h", "retro_input.c"],
            _ => ["main.c", "puzzle_level.h"],
        };
        // The graphical variant swaps the character backend for retro_gfx_<platform>.c and adds the shared art,
        // the game's presentation header and its sprite dataset (opens in the Sprites editor).
        string[] common = graphics
            ? ["retro_game.h", "retro_gfx.h", "retro_gfx_game.h", "retro_sound.h", backend, .. baseId == HcmId || FlightGameAssets.Handles(baseId) || WorkshopGameAssets.Stem(baseId) is not null ? [] : new[] { "retro_art.h" }, .. GraphicsFiles(baseId)]
            : ["retro_game.h", backend, .. drawing is null ? Array.Empty<string>() : [drawing], .. baseId == HcmId ? new[] { "retro_gfx_game.h" } : []];
        if (backend is "retro_gfx_mac.c" or "retro_gfx_dos.c" or "retro_gfx_amiga.c" or "retro_gfx_apple2.c" or "retro_gfx_atarist.c")
            common = [.. common, "retro_gfx_dirty.h"];
        if (graphics && backend != "retro_gfx_host.c")
            common = [.. common, "retro_gfx_fps.h"];
        if (backend is "retro_gfx_mac.c" or "retro_gfx_dos.c" or "retro_gfx_host.c" ||
            backend == "retro_gfx_atarist.c" && AtariSt.IsMono(hardwareId))
            common = [.. common, "retro_mono_canvas.h"];
        if (backend == "retro_gfx_apple2.c")
            common = [.. common, "retro_hgr_font.h", "retro_lcx.h"];
        if (backend is "retro_game_msx.c" or "retro_gfx_msx.c")
        {
            // The MSX hardware headers shared by the text and graphics backends.
            common = [.. common, "retro_msx.h", "retro_msx_keys.h", "retro_hgr_font.h", .. graphics ? [] : new[] { "retro_msx_text.h" }];
        }

        if (backend == "retro_game_sorcerer.c")
        {
            common = [.. common, "sorcerer_screen.h", RetroMachines.SorcererCharset + CharsetDocument.FileExtension];
        }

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
        if (baseId == "cellar-chase")
        {
            using var levelStream = assembly.GetManifestResourceStream("ClassicMacIde.Games.maze.cmlevel")
                ?? throw new InvalidOperationException("Missing Cellar Chase level.");
            using var levelReader = new StreamReader(levelStream);
            sources["maze.cmlevel"] = levelReader.ReadToEnd();
            var level = LevelDocument.FromJson(sources["maze.cmlevel"]);
            var platform = WorkshopGameAssets.PlatformFor(backend, hardwareId);
            sources["maze_level.h"] = LevelProjectAssets.MazeLevelHeader(level, platform);
            foreach (var name in new[] { "maze2", "maze3" })
            {
                using var nextStream = assembly.GetManifestResourceStream($"ClassicMacIde.Games.{name}.cmlevel")
                    ?? throw new InvalidOperationException("Missing Cellar Chase level.");
                using var nextReader = new StreamReader(nextStream);
                sources[name + ".cmlevel"] = nextReader.ReadToEnd();
                sources[name + "_level.h"] = LevelProjectAssets.MazeLevelHeader(LevelDocument.FromJson(sources[name + ".cmlevel"]), platform);
            }
            if (graphics) sources["maze_art.h"] = LevelProjectAssets.MazeArtHeader(level, SpriteDataset.FromJson(sources["maze.cmsprites"]));
        }
        var dataName = baseId switch
        {
            HarborId => "harbor",
            TouchlineId => "touchline",
            VectorArenaId => "arena",
            _ => null,
        };
        if (dataName is not null)
        {
            sources[dataName + "_data.h"] = DataTableExporters.ToC(DataSet.FromJson(sources[dataName + ".cmdata"]));
        }
        // The second floor of Torchlight Crypt does not fit the Apple IIe: that edition has the first floor's four rooms.
        if (baseId == CryptBaseId && backend == "retro_gfx_apple2.c")
        {
            var crypt = DataSet.FromJson(sources["crypt.cmdata"]);
            var rooms = crypt.FindTable("rooms")!.Rows;
            if (rooms.Count > 80) rooms.RemoveRange(80, rooms.Count - 80);
            sources["crypt.cmdata"] = crypt.ToJson();
            // It has 23 pictures, so the backend's tile tables need not hold 128: that makes room for the room buffers.
            sources[backend] = "#define RETRO_A2_MAX_TILES 32\n" + sources[backend];
        }
        foreach (var realTime in new[] { ArcadeBaseId, LedgeBaseId, CanyonBaseId, CryptBaseId, CometBaseId })
        {
            // The real-time games read their tuning (and terrain, spawns) from <game>.cmdata through <game>_data.h.
            if (baseId == realTime)
            {
                var stem = realTime switch { ArcadeBaseId => "arcade", LedgeBaseId => "ledge", CanyonBaseId => "canyon", CometBaseId => "comet", _ => "crypt" };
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
            if (backend is "retro_gfx_amiga.c" or "retro_gfx_mac.c" or "retro_gfx_atarist.c" or MegaDrive.Backend &&
                !(backend == "retro_gfx_atarist.c" && AtariSt.IsMono(hardwareId))) sources["main.c"] = "#define RACE_REDUCED 1\n" + sources["main.c"];
        }
        if (baseId == FlipId)
        {
            sources["flip_rules.h"] = RulesPack.FromJson(sources["flip.cmrules"]).ToC("mac");
        }
        if (baseId == TwentyOneId)
        {
            sources["twentyone_rules.h"] = RulesPack.FromJson(sources["twentyone.cmrules"]).ToC("mac");
        }
        if (baseId == ReelsId)
        {
            sources["reels_data.h"] = DataTableExporters.ToC(DataSet.FromJson(sources["reels.cmdata"]));
        }
        if (baseId == PinballBaseId)
        {
            // The table (tile map, segments, bumpers, lanes, flippers, tuning, scores, bonus) is one data set.
            sources["pinball_data.h"] = DataTableExporters.ToC(DataSet.FromJson(sources["pinball.cmdata"]));
        }
        if (baseId != MarsId && (graphics || WorkshopGameAssets.IsTextGame(baseId)) && GameSoundLibrary.Games.Contains(baseId))
        {
            // The game's tune and effects: the sound document (opens in the Music designer) and the header exported from it.
            var soundPlatform = WorkshopGameAssets.Stem(baseId) is not null
                ? WorkshopGameAssets.PlatformFor(backend, hardwareId) : PlatformOfBackend(backend, hardwareId);
            var silent = GameSoundLibrary.SilentBecause(baseId, backend);
            // The full music edition (one tune track per voice, effects on reserved voices) for games with headroom.
            var edition = silent is null ? GameSoundLibrary.FullEdition(baseId, backend, hardwareId) : default;
            var sound = edition.Tracks > 1 ? GameSoundLibrary.CreateFull(baseId, soundPlatform, edition.Tracks, edition.Sids) : GameSoundLibrary.Create(baseId, soundPlatform);
            sources[GameSoundLibrary.Stem(baseId) + ".cmsound"] = sound.ToJson();
            sources[GameSoundExporter.FileName] = GameSoundExporter.Header(sound, silent);
            // A silent edition also leaves the tone code out of the backend.
            if (silent is not null) sources[backend] = "#define RETRO_NO_SOUND 1\n" + sources[backend];
        }
        if (baseId == DepotId)
        {
            sources["depot_data.h"] = DepotLevelPack.Export(DataSet.FromJson(sources["depot.cmdata"]));
        }
        if (baseId == WatershedId)
        {
            sources["watershed_map.h"] = HexMapExporters.ToC(HexMap.FromJson(sources["watershed.cmhex"]), "mac");
        }
        if (baseId == CometBaseId && backend == "retro_gfx_c64.c")
        {
            // The C64 backend reserves 51 bytes of BSS per tile it may hold (128 by default); the courier uses 37, and the
            // program, its BSS and the tile tables must all end below the VIC data at $8800.
            sources[backend] = "#define RETRO_C64_MAX_TILES 40\n" + sources[backend];
        }
        if (baseId == HcmId)
        {
            HcmTemplateAssets.Add(sources, backend, graphics, hardwareId);
        }
        if (baseId == MetroId) MetroTemplateAssets.Add(sources, backend);
        if (baseId == MarsId) MarsProjectAssets.Add(sources, backend, hardwareId);
        if (backend == "retro_game_sorcerer.c") RetroMachines.AddSorcererGlyphs(sources);
        EditorGameAssets.Add(sources, baseId, backend, hardwareId);
        MonoGameArt.Add(sources, baseId, backend, hardwareId);
        WorkshopGameAssets.Add(sources, baseId, backend, hardwareId);
        FlightGameAssets.Add(sources, baseId, backend, hardwareId);
        // The full music edition switches the platform backend to its multi-voice tone code (see retro_gfx.h).
        if (graphics && sources.TryGetValue(GameSoundExporter.FileName, out var soundHeader) && GameSoundExporter.MultiSids(soundHeader) is { } sids)
            sources[backend] = GameSoundExporter.BackendPrefix(sids) + sources[backend];
        foreach (var (name, content) in GameStarterAssets.For(templateId))
        {
            // The Atari and Spectrum games keep the sound document their header was made from (with all the effects).
            if (name.EndsWith(".cmsound", StringComparison.Ordinal) && (ClassicGameAssets.Handles(PlatformOfBackend(backend, hardwareId)) || PlatformOfBackend(backend) == MegaDrive.Id)) continue;
            sources[name] = content;
        }

        var classic = PlatformOfBackend(backend, hardwareId);
        if (Sega.Includes(classic)) SegaProject.Add(sources, baseId, classic);
        if (classic == Nes.Id) NesProject.Add(sources, baseId);
        if (classic == Lynx.Id) LynxProject.Add(sources, baseId);
        if (classic == MegaDrive.Id) MegaDriveProject.Add(sources, baseId);
        if (ClassicGameAssets.Handles(classic))
        {
            // The Atari and Spectrum art is reduced to what the screen shows, then the headers made from it are rewritten.
            ClassicGameAssets.Convert(sources, classic);
            if (baseId == "cellar-chase")
                sources["maze_art.h"] = LevelProjectAssets.MazeArtHeader(LevelDocument.FromJson(sources["maze.cmlevel"]), SpriteDataset.FromJson(sources["maze.cmsprites"]));
            if (WorkshopGameAssets.Stem(baseId) is not null)
                foreach (var (name, code) in WorkshopGameAssets.Export(baseId, classic, sources.GetValueOrDefault)) sources[name] = code;
        }
        if (backend.EndsWith("_riscos.c", StringComparison.Ordinal))
        {
            foreach (var (name, content) in AcornComputers.RuntimeFiles(screen: true))
            {
                sources[name] = content;
            }
        }

        return sources;
    }

    private static string PlatformOfBackend(string backend, string? hardwareId = null) => backend switch
    {
        "retro_gfx_sega.c" => hardwareId == Sega.GameGearProfile ? Sega.GameGearId : Sega.SmsId,
        "retro_gfx_mac.c" => "mac",
        "retro_gfx_amiga.c" => "amiga",
        "retro_gfx_riscos.c" => AcornComputers.ArchimedesId,
        "retro_gfx_c64.c" => "c64",
        "retro_gfx_apple2.c" => "apple2",
        "retro_gfx_msx.c" => "msx",
        "retro_gfx_nes.c" => Nes.Id,
        "retro_gfx_lynx.c" => Lynx.Id,
        MegaDrive.Backend => MegaDrive.Id,
        "retro_gfx_dos.c" => "dos-x86",
        "retro_gfx_atarist.c" => "atari-st",
        "retro_gfx_atari.c" => "atari8",
        "retro_gfx_spectrum.c" => "zx-spectrum",
        _ => "",
    };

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
        CometBaseId => ["comet_gfx.h", "comet.cmsprites"],
        RaceBaseId => ["race_gfx.h", "race.cmsprites"],
        VectorArenaId or CryptDelveId or PongDuelId or MetroId or BellrootId or FloodplainId or KilnId or GlassId or MarsId or LanternId or ThistleId => [],
        PinballBaseId => ["pinball_gfx.h", "pinball.cmsprites"],
        HcmId => ["hcm_gfx.h", "hcm_font.h", "hcm_art.cmsprites"],
        FlipId => ["flip_gfx.h", "flip_art.h", "flip.cmsprites"],
        TwentyOneId => ["twentyone_gfx.h", "cards_art.h", "twentyone.cmsprites"],
        ReelsId => ["reels_gfx.h", "reels_art.h", "reels.cmsprites"],
        _ => ["maze_gfx.h", "maze.cmsprites"],
    };
}
