using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;

namespace ClassicMacIde.Core.Testing;

/// <summary>The scripts generated for one project, the sources the host driver builds and a note when they differ from the project's.</summary>
public sealed record GameTestPlan(
    string GameId,
    string Title,
    IReadOnlyList<GameTestScript> Scripts,
    IReadOnlyDictionary<string, string> Sources,
    string? Note);

/// <summary>
/// Derives control scripts from what the project knows: the engine's ending table and its known play-throughs (a script
/// per ending), the solver of the level pack (the win script of a puzzle), and the scene graph of an adventure (one
/// script per terminal scene).
/// </summary>
public static class GameTestGenerator
{
    public const string TestsFolder = GameWorkspace.TestsFolder;

    /// <summary>Scripts for the portable game of a project folder plus the scripts its rules packs and scenes give; null when the folder holds no known game and no such assets.</summary>
    public static GameTestPlan? ForProject(string projectDirectory, string sourceFolder)
    {
        var scripts = new List<GameTestScript>();
        var sources = (IReadOnlyDictionary<string, string>)new Dictionary<string, string>();
        string? note = null;
        var title = Path.GetFileName(projectDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var gameId = string.Empty;
        if (GameTestGames.Detect(projectDirectory, sourceFolder) is { } game)
        {
            sources = GameTestGames.ProjectSources(projectDirectory, sourceFolder, game, out note);
            scripts.AddRange(ForGame(game, sources));
            title = game.Title;
            gameId = game.Id;
        }

        foreach (var file in Directory.Exists(Path.Combine(projectDirectory, "assets")) ? Directory.EnumerateFiles(Path.Combine(projectDirectory, "assets"), "*", SearchOption.AllDirectories) : [])
        {
            try
            {
                if (file.EndsWith(RulesPack.FileExtension, StringComparison.OrdinalIgnoreCase)) scripts.AddRange(FromRulesPack(RulesPack.Load(file)));
                else if (file.EndsWith(SceneDocument.FileExtension, StringComparison.OrdinalIgnoreCase)) scripts.AddRange(FromScenes(SceneDocument.Load(file)));
            }
            catch (InvalidDataException)
            {
                // A broken asset has no scripts; its own editor reports the problem.
            }
        }

        return scripts.Count == 0 ? null : new GameTestPlan(gameId, title, scripts, sources, note);
    }

    /// <summary>The scripts of a bundled game, built from its template sources (what the tests and the CLI use).</summary>
    public static GameTestPlan ForTemplate(string gameId)
    {
        var game = GameTestGames.Find(gameId) ?? throw new ArgumentException($"Unknown game '{gameId}'.", nameof(gameId));
        var sources = GameTestGames.TemplateSources(gameId);
        return new GameTestPlan(game.Id, game.Title, ForGame(game, sources), sources, null);
    }

    /// <summary>One script per ending in the game's table.</summary>
    public static IReadOnlyList<GameTestScript> ForGame(GameTestGame game, IReadOnlyDictionary<string, string> sources)
    {
        var scripts = new List<GameTestScript>();
        // HCM has one play-through per ending and per case (the case is the seed of the investigation).
        var variants = game.Id == "hcm" && sources.ContainsKey("hcm.cmdata") ? HcmScripts.CaseCount(sources) : 1;
        for (var variant = 0; variant < variants; variant++)
        foreach (var ending in game.Endings)
        {
            var (steps, origin) = StepsFor(game, ending, sources, variant);
            if (steps is null) continue;
            var suffix = variant > 0 ? "-" + (variant + 1) : string.Empty;
            scripts.Add(new GameTestScript
            {
                Name = $"{game.Id}-{ending.Id}{suffix}",
                Game = game.Id,
                Ending = ending,
                Description = $"{game.Title}: play to the ending \"{ending.Name}\"." + (variants > 1 ? $" Case {variant + 1}." : string.Empty),
                Source = origin,
                Steps = steps,
                Assertions = [GameTestAssertion.Ends(ending.Id), .. ExtraAssertions(game.Id, ending)],
            });
        }

        return scripts;
    }

    private static (List<GameTestStep>? Steps, string Origin) StepsFor(GameTestGame game, GameEnding ending, IReadOnlyDictionary<string, string> sources, int variant)
    {
        if (game.Id == "depot-shift")
        {
            // The solver of the level pack gives the shortest solution of every level; 'n' walks on to the next one.
            if (!sources.TryGetValue("depot.cmdata", out var data)) return (null, string.Empty);
            var solutions = DepotLevelPack.Solutions(DataSet.FromJson(data));
            if (solutions.Any(solution => solution is null)) return (null, string.Empty);
            var steps = new List<GameTestStep>();
            for (var i = 0; i < solutions.Count; i++)
            {
                steps.Add(GameTestStep.Press(solutions[i]!, $"Solve level {i + 1}"));
                if (i + 1 < solutions.Count) steps.Add(GameTestStep.Press("n", "Next level"));
            }

            return (steps, "level pack solver");
        }

        if (game.Id == "hcm")
        {
            return HcmScripts.Keys(sources, variant, ending.Id) is { } hcm ? (GameTestStep.FromKeyScript(hcm), "case investigation") : (null, string.Empty);
        }
        if (EditorGameScripts.Keys(game.Id, ending.Id, sources) is { } editorKeys)
            return (GameTestStep.FromKeyScript(editorKeys), "engine play-through");

        return GameScriptCatalog.Find(game.Id, ending.Id) is { } keys ? (GameTestStep.FromKeyScript(keys), "engine play-through") : (null, string.Empty);
    }

    private static IEnumerable<GameTestAssertion> ExtraAssertions(string game, GameEnding ending)
    {
        var win = ending.Kind == EndingKind.Win;
        switch (game)
        {
            case PortableGameTemplate.MarsId:
                if (ending.Id != "quit")
                {
                    yield return GameTestAssertion.State("mission", "==", ending.Id.EndsWith('1') ? "1" : "2");
                    yield return GameTestAssertion.State("ticks", ">", "0");
                }
                break;
            case PortableGameTemplate.BellrootId:
                if (win) yield return GameTestAssertion.State("level", ">=", "2");
                if (ending.Id == "lose") yield return GameTestAssertion.State("hp", "==", "0");
                break;
            case PortableGameTemplate.FloodplainId:
                if (win) yield return GameTestAssertion.State("scenario", ">=", "3");
                break;
            case PortableGameTemplate.KilnId:
                if (ending.Id != "quit") yield return GameTestAssertion.State(win ? "ochre" : "basalt", "==", "2");
                break;
            case PortableGameTemplate.GlassId:
                if (win) yield return GameTestAssertion.State("floor", ">=", "3");
                break;
            case PortableGameTemplate.VectorArenaId:
                if (win) yield return GameTestAssertion.State("score", "==", "900");
                if (ending.Id == "lose") yield return GameTestAssertion.State("lives", "==", "0");
                break;
            case PortableGameTemplate.CryptDelveId:
                if (win) yield return GameTestAssertion.State("floor", "==", "5");
                if (ending.Id == "death") yield return GameTestAssertion.State("hp", "==", "0");
                break;
            case PortableGameTemplate.PongDuelId:
                if (win) yield return GameTestAssertion.State(ending.Id, ">=", "1");
                break;
            case PortableGameTemplate.LanternId:
                if (win) yield return GameTestAssertion.State("credits", ">=", "1600");
                if (ending.Id == "lose") yield return GameTestAssertion.State("hull", "==", "0");
                break;
            case PortableGameTemplate.ThistleId:
                if (win) yield return GameTestAssertion.State("mission", "==", "3");
                if (ending.Id == "lose") yield return GameTestAssertion.State("lives", "==", "0");
                break;
            case PortableGameTemplate.MetroId:
                if (win) yield return GameTestAssertion.State("pop", ">=", "400");
                if (ending.Id == "bankrupt") yield return GameTestAssertion.State("funds", "<", "0");
                if (ending.Id == "dismissed") yield return GameTestAssertion.State("approval", "<", "25");
                break;
            case "hcm":
                yield return GameTestAssertion.State("minutes", ending.Id == "closed" ? "==" : ">", "0");
                if (win) yield return GameTestAssertion.State("clues", ">=", "6");
                break;
            case "depot-shift":
                yield return GameTestAssertion.State("solved", "==", "1");
                break;
            case "touchline-football":
                yield return GameTestAssertion.State("elapsed", ">=", "24");
                yield return ending.Id == "win" ? GameTestAssertion.State("home", ">", "0") : ending.Id == "lose" ? GameTestAssertion.State("away", ">", "0") : GameTestAssertion.State("home", "==", "0");
                break;
            case "watershed-strategy":
                yield return GameTestAssertion.State("outcome", win ? ">" : "<", "0");
                if (ending.Id == "year-limit") yield return GameTestAssertion.State("year", ">", "30");
                break;
            case "flip-fields":
                if (ending.Id != "quit") yield return GameTestAssertion.State("finished", "==", "1");
                if (ending.Id == "win") yield return GameTestAssertion.State("dark", ">", "32");
                if (ending.Id == "lose") yield return GameTestAssertion.State("light", ">", "32");
                if (ending.Id == "draw") yield return GameTestAssertion.State("dark", "==", "32");
                break;
            case "twentyone-table":
                yield return GameTestAssertion.State("chips", ending.Id == "win" ? ">=" : ending.Id == "lose" ? "<" : ">", ending.Id == "win" ? "250" : ending.Id == "lose" ? "5" : "0");
                yield return GameTestAssertion.State("rounds", ">=", ending.Id == "quit" ? "0" : "1");
                break;
            case "lucky-reels":
                yield return GameTestAssertion.State("credits", ending.Id == "win" ? ">=" : ending.Id == "lose" ? "<" : ">", ending.Id == "win" ? "300" : ending.Id == "lose" ? "1" : "0");
                yield return GameTestAssertion.State("spins", ">", "0");
                break;
            case "harbor-management":
                yield return GameTestAssertion.State("delivered", win ? ">" : "==", win ? "0" : "0");
                break;
            case "orbit-pinball":
                yield return GameTestAssertion.State("outcome", ending.Id == "win" ? ">" : ending.Id == "lose" ? "<" : "==", "0");
                if (ending.Id != "quit") yield return GameTestAssertion.State("score", ">", "0");
                break;
            case "torchlight-crypt":
                yield return GameTestAssertion.State("outcome", win ? ">" : "<", "0");
                yield return GameTestAssertion.State("hp", win ? ">" : "==", "0");
                break;
            case "sunset-circuit":
                yield return GameTestAssertion.State("outcome", win ? ">" : "<", "0");
                if (win) yield return GameTestAssertion.State("rank", "<=", "3");
                if (ending.Id == "place") yield return GameTestAssertion.State("rank", ">", "3");
                if (ending.Id == "wrecked") yield return GameTestAssertion.State("crashes", ">=", "4");
                break;
            default:
                yield return GameTestAssertion.State("outcome", win ? ">" : "<", "0");
                yield return GameTestAssertion.State("lives", win ? ">" : "==", "0");
                break;
        }
    }

    /// <summary>
    /// A win script for a Sokoban or sliding-tile pack: the solver's moves for every level in order ('n' for the next level).
    /// Packs of other kinds (board, cards) have no solver and give no script.
    /// </summary>
    public static IReadOnlyList<GameTestScript> FromRulesPack(RulesPack pack)
    {
        var solutions = RulesSolutions.Solve(pack);
        if (solutions is null || solutions.Any(solution => solution is null))
        {
            return [];
        }

        var steps = new List<GameTestStep>();
        for (var i = 0; i < solutions.Count; i++)
        {
            steps.Add(GameTestStep.Press(solutions[i]!, $"Solve {pack.Levels[i].Name}"));
            if (i + 1 < solutions.Count) steps.Add(GameTestStep.Press("n", "Next level"));
        }

        if (steps.Count == 0) return [];
        return
        [
            new GameTestScript
            {
                Name = $"rules-{pack.Name}-win",
                Game = "rules:" + pack.Kind.ToString().ToLowerInvariant(),
                Ending = new GameEnding { Id = "win", Name = "Every level solved", Kind = EndingKind.Win },
                Description = $"Rules pack '{pack.Name}': the solver's shortest solution of every level.",
                Source = "rules solver",
                Steps = steps,
                Assertions = [GameTestAssertion.Ends("win"), GameTestAssertion.State("level", "==", (pack.Levels.Count - 1).ToString())],
            },
        ];
    }

    /// <summary>
    /// One script per terminal scene (a room without an exit): the clicks that walk the shortest way there, picking up what
    /// the way needs. The scene graph is the adventure's set of endings.
    /// </summary>
    public static IReadOnlyList<GameTestScript> FromScenes(SceneDocument document)
    {
        if (document.Validate().Count > 0) return [];
        var itemIndex = document.Items.Select((item, index) => (item.Name, index)).ToDictionary(pair => pair.Name, pair => pair.index);
        var byName = document.Scenes.ToDictionary(scene => scene.Name);
        var previous = new Dictionary<(string Scene, uint Items), ((string Scene, uint Items) From, Hotspot Spot)?>();
        var start = (document.Start, 0u);
        var queue = new Queue<(string Scene, uint Items)>();
        queue.Enqueue(start);
        previous[start] = null;
        while (queue.TryDequeue(out var state))
        {
            foreach (var spot in byName[state.Scene].Hotspots)
            {
                if (spot.Needs.Length > 0 && (state.Items & (1u << itemIndex[spot.Needs])) == 0) continue;
                var items = state.Items | (spot.Take.Length > 0 ? 1u << itemIndex[spot.Take] : 0);
                var scene = spot.Goto.Length > 0 ? spot.Goto : state.Scene;
                if (items == state.Items && scene == state.Scene) continue;
                if (previous.TryAdd((scene, items), (state, spot))) queue.Enqueue((scene, items));
            }
        }

        var scripts = new List<GameTestScript>();
        foreach (var terminal in document.Scenes.Where(scene => scene.Hotspots.All(spot => spot.Goto.Length == 0) && scene.Name != document.Start))
        {
            var reached = previous.Keys.Where(key => key.Scene == terminal.Name).OrderBy(key => PathLength(previous, key)).Cast<(string Scene, uint Items)?>().FirstOrDefault();
            if (reached is null) continue;
            var clicks = new List<GameTestStep>();
            for (var at = reached.Value; previous[at] is { } link; at = link.From)
            {
                var spot = link.Spot;
                clicks.Add(GameTestStep.Click(spot.X + spot.Width / 2, spot.Y + spot.Height / 2, "left", $"{(spot.Take.Length > 0 ? "Take " + spot.Take + " at " : "Use ")}{spot.Name}"));
            }

            clicks.Reverse();
            if (clicks.Count == 0) continue;
            scripts.Add(new GameTestScript
            {
                Name = $"scene-{document.Name}-{terminal.Name}",
                Game = "scene:" + document.Name,
                Ending = new GameEnding { Id = "scene-" + terminal.Name, Name = $"Ends in {terminal.Name}", Kind = EndingKind.Branch },
                Description = $"Adventure '{document.Name}': click through the shortest way to the room '{terminal.Name}', which has no exit.",
                Source = "scene graph",
                Steps = clicks,
                Assertions = [GameTestAssertion.State("scene", "==", terminal.Name), GameTestAssertion.Ends("scene-" + terminal.Name)],
            });
        }

        return scripts;

        static int PathLength(Dictionary<(string Scene, uint Items), ((string Scene, uint Items) From, Hotspot Spot)?> links, (string Scene, uint Items) key)
        {
            var length = 0;
            while (links[key] is { } link)
            {
                key = link.From;
                length++;
            }

            return length;
        }
    }

    /// <summary>Writes the scripts as <c>.cmtest</c> files into the project's tests folder and returns their paths.</summary>
    public static IReadOnlyList<string> Export(string projectDirectory, IEnumerable<GameTestScript> scripts)
    {
        var folder = Path.Combine(projectDirectory, TestsFolder.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(folder);
        var paths = new List<string>();
        foreach (var script in scripts)
        {
            var path = Path.Combine(folder, script.Name + GameTestScript.FileExtension);
            script.Save(path);
            paths.Add(path);
        }

        return paths;
    }

    /// <summary>Loads the project's saved scripts (assets/tests/*.cmtest); unreadable files are skipped.</summary>
    public static IReadOnlyList<GameTestScript> LoadSaved(string projectDirectory)
    {
        var folder = Path.Combine(projectDirectory, TestsFolder.Replace('/', Path.DirectorySeparatorChar));
        var scripts = new List<GameTestScript>();
        foreach (var file in Directory.Exists(folder) ? Directory.GetFiles(folder, "*" + GameTestScript.FileExtension).Order().ToArray() : Array.Empty<string>())
        {
            try
            {
                scripts.Add(GameTestScript.Load(file));
            }
            catch (InvalidDataException)
            {
            }
        }

        return scripts;
    }
}
