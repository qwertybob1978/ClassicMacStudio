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
        new(PortableGameTemplate.VectorArenaId, "Vector Arena", "vector_arena_engine.h",
            [Win("win", "Three waves cleared"), Lose("lose", "Ship lost"), Quit()]),
        new(PortableGameTemplate.CryptDelveId, "Crypt Delve", "crypt_delve_engine.h",
            [Win("win", "Fifth floor cleared"), Lose("death", "Out of hit points"), Quit()]),
        new(PortableGameTemplate.PongDuelId, "Pong Duel", "pong_duel_engine.h",
            [Win("player1", "Player 1 wins"), Win("player2", "Player 2 wins"), Quit()]),
        new(PortableGameTemplate.BellrootId, "Bellroot Caravan", "bellroot_engine.h",
            [Win("win", "Root Warden defeated"), Lose("lose", "Caravan wiped out"), Quit()]),
        new(PortableGameTemplate.FloodplainId, "Floodplain Signals", "floodplain_engine.h",
            [Win("win", "Three signals restored"), Lose("lose", "Command lost"), Quit()]),
        new(PortableGameTemplate.KilnId, "Kiln Circuit", "kiln_circuit_engine.h",
            [Win("win", "Ochre wins two heats"), Lose("lose", "Basalt wins two heats"), Quit()]),
        new(PortableGameTemplate.GlassId, "Glass Archive", "glass_archive_engine.h",
            [Win("win", "Three galleries cleared"), Lose("lose", "Caught by a guard"), Quit()]),
        new("hcm", "HCM", "hcm_engine.h",
        [
            Win("win", "Wallet recovered"),
            Lose("wrong-pair", "Neither medium nor computer fits"),
            Lose("wrong-media", "Right computer, wrong medium"),
            Lose("wrong-machine", "Right medium, wrong computer"),
            new GameEnding { Id = "closed", Name = "Museum closed", Kind = EndingKind.Timeout },
        ]),
    ];

    private static GameEnding Quit() => new() { Id = "quit", Name = "Quit", Kind = EndingKind.Branch };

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

            if (workshop)
            {
                var backend = files.Keys.First(name => name.StartsWith("retro_gfx_") && name.EndsWith(".c") ||
                    name.StartsWith("retro_game_") && name.EndsWith(".c"));
                var projectFile = Directory.EnumerateFiles(projectDirectory, "*.cmideproj").FirstOrDefault();
                var hardware = projectFile is null ? null : ClassicMacProjectSerializer.Load(projectFile, ClassicMacWidgetCatalog.CreateRegistry()).TargetProfileId;
                foreach (var (name, code) in WorkshopGameAssets.ExportProject(game.Id, projectDirectory, Path.GetFileName(folder),
                             WorkshopGameAssets.PlatformFor(backend, hardware)))
                    files[name] = code;
            }
            return files;
        }

        note = !graphical
            ? "The project is the text version of the game; the tests ran against the bundled graphical build of the same engine."
            : "The project's engine has no test hooks (it was created by an older IDE); the tests ran against the bundled engine.";
        return TemplateSources(game.Id);
    }
}
