using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.Core.Testing;

/// <summary>One portable game the Tests pane knows: its template id, the file that identifies it in a project and its endings.</summary>
public sealed record GameTestGame(string Id, string Title, string EngineFile, IReadOnlyList<GameEnding> Endings);

/// <summary>
/// The portable engines and their endings. Every engine exposes the same table (<c>test_endings</c>, built only with
/// <c>-DRETRO_TEST_HOOKS=1</c>), and a Core test checks that this catalog and the C tables agree.
/// </summary>
public static class GameTestGames
{
    private static GameEnding Win(string id = "win", string name = "Win") => new() { Id = id, Name = name, Kind = EndingKind.Win };

    private static GameEnding Lose(string id = "lose", string name = "Lose") => new() { Id = id, Name = name, Kind = EndingKind.Lose };

    private static GameEnding Quit() => new() { Id = "quit", Name = "Quit before the end", Kind = EndingKind.Branch };

    public static IReadOnlyList<GameTestGame> All { get; } =
    [
        new("depot-shift", "Depot Shift", "depot_engine.h", [Win("win", "All levels cleared")]),
        new("touchline-football", "Touchline Cup", "football_engine.h",
        [
            Win("win", "Full time, you win"),
            new GameEnding { Id = "draw", Name = "Full time, draw", Kind = EndingKind.Draw },
            Lose("lose", "Full time, rival wins"),
        ]),
        new("watershed-strategy", "Watershed Councils", "strategy_engine.h",
        [
            Win("conquest", "Rival capital taken"),
            Win("prosperity", "Three towns and all technology"),
            Lose("capital-lost", "Your capital falls"),
            new GameEnding { Id = "year-limit", Name = "Out of years", Kind = EndingKind.Timeout },
        ]),
        new("harbor-management", "Breakwater Ledger", "management_engine.h", [Win("win", "Charter complete"), Lose("deadline", "Deadline missed")]),
        new("cellar-chase", "Cellar Chase", "maze_engine.h", [Win("win", "Every dot eaten"), Lose("lose", "Caught by the ghosts")]),
        new("starfall-guard", "Starfall Guard", "arcade_engine.h", [Win("win", "Last wave cleared"), Lose("lose", "Invaded or out of lives")]),
        new("ember-ledges", "Ember Ledges", "ledge_engine.h", [Win("win", "Last door reached"), Lose("lose", "Out of lives")]),
        new("canyon-strike", "Canyon Strike", "canyon_engine.h", [Win("win", "Boss destroyed"), Lose("lose", "Out of lives")]),
        new("torchlight-crypt", "Torchlight Crypt", "crypt_engine.h", [Win("win", "Vault opened"), Lose("lose", "Out of hit points")]),
        new("comet-courier", "Comet Courier", "comet_engine.h",
            [Win("win", "Exit reached"), Win("perfect", "Exit reached with every gem"), Lose("lose", "Out of lives")]),
        new("sunset-circuit", "Sunset Circuit", "race_engine.h",
        [
            Win("win", "Finished on the podium"),
            new GameEnding { Id = "timeup", Name = "Out of time", Kind = EndingKind.Timeout },
            Lose("place", "Finished outside the podium"),
            Lose("wrecked", "Wrecked too often"),
        ]),
        new("flip-fields", "Flip Fields", "flip_engine.h",
        [
            Win("win", "Dark wins the board"),
            Lose("lose", "Light wins the board"),
            new GameEnding { Id = "draw", Name = "Equal discs", Kind = EndingKind.Draw },
            Quit(),
        ]),
        new("twentyone-table", "Twenty-One Table", "twentyone_engine.h", [Win("win", "Bankroll goal reached"), Lose("lose", "Out of chips"), Quit()]),
        new("lucky-reels", "Lucky Reels", "reels_engine.h", [Win("win", "Jackpot target reached"), Lose("lose", "Out of credits"), Quit()]),
        new(PortableGameTemplate.VectorArenaId, "Vector Arena", "vector_arena_engine.h",
            [Win("win", "Three waves cleared"), Lose("lose", "Ship lost"), Quit()]),
        new(PortableGameTemplate.CryptDelveId, "Crypt Delve", "crypt_delve_engine.h",
            [Win("win", "Fifth floor cleared"), Lose("death", "Out of hit points"), Quit()]),
        new(PortableGameTemplate.PongDuelId, "Pong Duel", "pong_duel_engine.h",
            [Win("player1", "Player 1 wins"), Win("player2", "Player 2 wins"), Quit()]),
        new(PortableGameTemplate.MarsId, "Mars Conquest", "mars_engine.h",
            [Win("win1", "The outpost falls"), Lose("lose1", "The first camp falls"),
             Win("win2", "The valley is cleared"), Lose("lose2", "The valley falls"),
             Win("win3", "The night passes"), Lose("lose3", "The ring is broken"),
             Win("win4", "The holds are full"), Lose("lose4", "The gorge camp falls"),
             Win("win5", "The mast answers"), Lose("lose5", "The relay camp falls"),
             Win("win6", "Roma Nova"), Lose("lose6", "The last camp falls"), Quit()]),
        new(PortableGameTemplate.BellrootId, "Bellroot Caravan", "bellroot_engine.h",
            [Win("win", "Root Warden defeated"), Lose("lose", "Caravan wiped out"), Quit()]),
        new(PortableGameTemplate.FloodplainId, "Floodplain Signals", "floodplain_engine.h",
            [Win("win", "Three signals restored"), Lose("lose", "Command lost"), Quit()]),
        new(PortableGameTemplate.KilnId, "Kiln Circuit", "kiln_circuit_engine.h",
            [Win("win", "Ochre wins two heats"), Lose("lose", "Basalt wins two heats"), Quit()]),
        new(PortableGameTemplate.GlassId, "Glass Archive", "glass_archive_engine.h",
            [Win("win", "Three galleries cleared"), Lose("lose", "Caught by a guard"), Quit()]),
        new(PortableGameTemplate.MetroId, "Metro Planner", "metro_engine.h",
            [Win("win", "Target population reached"), Lose("bankrupt", "Bankrupt"), Lose("dismissed", "Dismissed by the council"), Quit()]),
        new("orbit-pinball", "Orbit Pinball", "pinball_engine.h", [Win("win", "Game over at or above the goal score"), Lose("lose", "Game over below the goal score"), new GameEnding { Id = "quit", Name = "Quit during a ball", Kind = EndingKind.Branch }]),
        new(PortableGameTemplate.LanternId, "Lantern Reach", "lantern_engine.h",
            [Win("win", "Debt paid at a port"), Lose("lose", "Hull gone"), Quit()]),
        new(PortableGameTemplate.ThistleId, "Thistle Raid", "thistle_engine.h",
            [Win("win", "Both valleys cleared and landed"), Lose("lose", "All three aircraft lost"), Quit()]),
        new("hcm", "HCM", "hcm_engine.h",
        [
            Win("win", "Wallet recovered"),
            Lose("wrong-pair", "Neither medium nor computer fits"),
            Lose("wrong-media", "Right computer, wrong medium"),
            Lose("wrong-machine", "Right medium, wrong computer"),
            new GameEnding { Id = "closed", Name = "Museum closed", Kind = EndingKind.Timeout },
        ]),
    ];

    public static GameTestGame? Find(string id) => All.FirstOrDefault(game => game.Id == id);

    /// <summary>Recognises the game of a project by its engine header in the source folder.</summary>
    public static GameTestGame? Detect(string projectDirectory, string sourceFolder)
    {
        var source = GameWorkspace.ResolveSourceFolder(projectDirectory, sourceFolder);
        return All.FirstOrDefault(game => File.Exists(Path.Combine(projectDirectory, source, game.EngineFile)));
    }

    /// <summary>The sources of the game's graphical template (code, data headers, art headers; no backend).</summary>
    public static IReadOnlyDictionary<string, string> TemplateSources(string gameId)
    {
        var files = PortableGameTemplate.ReadSourceFiles("retro_gfx_host.c", gameId + PortableGameTemplate.GraphicsSuffix);
        files.Remove("retro_gfx_host.c");
        return files;
    }

    /// <summary>
    /// The sources to build for a project: its own source folder when it holds a graphical game whose engine has the test
    /// hooks, otherwise the bundled graphical template (<paramref name="note"/> says so).
    /// </summary>
    public static IReadOnlyDictionary<string, string> ProjectSources(string projectDirectory, string sourceFolder, GameTestGame game, out string? note)
    {
        note = null;
        var folder = Path.Combine(projectDirectory, GameWorkspace.ResolveSourceFolder(projectDirectory, sourceFolder));
        var engine = Path.Combine(folder, game.EngineFile);
        var graphical = File.Exists(Path.Combine(folder, "retro_gfx.h"));
        var workshop = WorkshopGameAssets.Stem(game.Id) is not null;
        // A native 1-bit project draws with its own canvas; the tests run the colour build of the same engine.
        if (File.Exists(Path.Combine(folder, "flight_mono.c")))
        {
            note = "The project is a 1-bit edition; the tests ran against the bundled colour build of the same engine.";
            return TemplateSources(game.Id);
        }

        if ((graphical || workshop || game.Id is PortableGameTemplate.HcmId or PortableGameTemplate.CryptDelveId or PortableGameTemplate.PongDuelId) &&
            File.Exists(engine) && File.ReadAllText(engine).Contains("RETRO_TEST_HOOKS", StringComparison.Ordinal))
        {
            var files = new Dictionary<string, string>();
            foreach (var path in Directory.GetFiles(folder).Where(path => Path.GetExtension(path) is ".c" or ".h"))
            {
                files[Path.GetFileName(path)] = File.ReadAllText(path);
            }

            // The data tables the engine's headers were generated from (the level pack the solver reads) live in the assets folder.
            foreach (var data in new[] { folder, Path.Combine(projectDirectory, "assets", "data"), Path.Combine(projectDirectory, "assets", "scenes"),
                         Path.Combine(projectDirectory, "assets", "generators"), Path.Combine(projectDirectory, "assets", "config") }
                     .Where(Directory.Exists).SelectMany(Directory.EnumerateFiles)
                     .Where(path => Path.GetExtension(path) is ".cmdata" or ".cmscene" or ".cmgen" or ".cmcfg"))
            {
                files.TryAdd(Path.GetFileName(data), File.ReadAllText(data));
            }

            if (game.Id == PortableGameTemplate.MarsId)
                foreach (var (name, code) in MarsProjectAssets.ExportProject(projectDirectory, Path.GetFileName(folder)))
                    files[name] = code;
            if (workshop)
            {
                var backend = files.Keys.FirstOrDefault(name => name.EndsWith(".c", StringComparison.Ordinal) &&
                    (name.StartsWith("retro_gfx_", StringComparison.Ordinal) || name.StartsWith("retro_game_", StringComparison.Ordinal)))
                    ?? "";
                var projectFile = Directory.EnumerateFiles(projectDirectory, "*.cmideproj").FirstOrDefault();
                var hardware = projectFile is null ? null : ClassicMacProjectSerializer.Load(projectFile, ClassicMacWidgetCatalog.CreateRegistry()).TargetProfileId;
                foreach (var (name, code) in WorkshopGameAssets.ExportProject(game.Id, projectDirectory, Path.GetFileName(folder),
                             WorkshopGameAssets.PlatformFor(backend, hardware)))
                    files[name] = code;
            }
            foreach (var (name, code) in ClassicMacIde.Core.Assets.LevelProjectAssets.Headers(projectDirectory, Path.GetFileName(folder), "dos-x86"))
                files[name] = code;
            return files;
        }

        note = !graphical
            ? "The project is the text version of the game; the tests ran against the bundled graphical build of the same engine."
            : "The project's engine has no test hooks (it was created by an older IDE); the tests ran against the bundled engine.";
        return TemplateSources(game.Id);
    }
}
