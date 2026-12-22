using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Testing;
using ClassicMacIde.Core.Tests.Games;

namespace ClassicMacIde.Core.Tests.Testing;

public sealed class GameTestPanelTests
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "cms-game-tests-" + Environment.ProcessId);

    static GameTestPanelTests() =>
        AppDomain.CurrentDomain.ProcessExit += (_, _) => { try { Directory.Delete(Root, true); } catch (IOException) { } };

    private static HostGameTestDriver Driver(string gameId, string? name = null) =>
        new(GameTestGames.TemplateSources(gameId), Path.Combine(Root, name ?? gameId));

    [Fact]
    public void ScriptsRoundTripThroughJsonAndKeepEveryStepKind()
    {
        var script = new GameTestScript
        {
            Name = "demo-win",
            Game = "depot-shift",
            Ending = new GameEnding { Id = "win", Name = "Win", Kind = EndingKind.Win },
            Steps =
            [
                GameTestStep.Press("dd", "walk"),
                GameTestStep.Idle(12),
                GameTestStep.Stick("left", fire: true),
                GameTestStep.Click(10, 20, "left"),
                GameTestStep.Loop(3, GameTestStep.Press("w"), GameTestStep.Idle(2)),
            ],
            Assertions = [GameTestAssertion.Ends("win"), GameTestAssertion.State("score", ">=", "10", after: 2), GameTestAssertion.ShowsText("GOAL")],
        };
        Assert.Empty(script.Validate());
        var json = script.ToJson();
        Assert.Contains("\"Kind\": \"Joystick\"", json);
        Assert.DoesNotContain("\"X\": null", json);
        var again = GameTestScript.FromJson(json);
        Assert.Equal(json, again.ToJson());
        Assert.Equal(5, again.Steps.Count);
        Assert.Equal(3, again.Assertions.Count);
        Assert.Equal(EndingKind.Win, again.Ending.Kind);
        Assert.Throws<InvalidDataException>(() => GameTestScript.FromJson("{\"Version\": 9}"));
        Assert.Throws<InvalidDataException>(() => GameTestScript.FromJson("not json"));
    }

    [Fact]
    public void StepsBecomeHostKeysAndMouseStepsAreRefused()
    {
        var script = new GameTestScript
        {
            Name = "keys",
            Game = "x",
            Steps =
            [
                GameTestStep.Press("dd"), GameTestStep.Idle(3), GameTestStep.Stick("left", fire: true),
                GameTestStep.Loop(2, GameTestStep.Press("w"), GameTestStep.Idle(1)),
            ],
        };
        Assert.Equal("dd...a w.w.", script.ToHostKeys(script.Steps.Count, out _));
        Assert.Equal("dd...", script.ToHostKeys(2, out _));
        script.Steps.Add(GameTestStep.Click(1, 2));
        Assert.Null(script.ToHostKeys(script.Steps.Count, out var problem));
        Assert.Contains("mouse", problem);
        Assert.NotEmpty(new GameTestScript { Name = "bad name", Game = "x" }.Validate());
    }

    [Fact]
    public void KeyScriptsKeepTheirTextThroughTheCompactForm()
    {
        foreach (var text in new[] { "", "d", "dk " + new string('e', 30), new string('.', 1500) + "d", "aabbbbccccc  ....x" })
        {
            Assert.Equal(text, GameKeyScript.Decode(GameKeyScript.Encode(text)));
        }

        Assert.Equal(".~140~", GameKeyScript.Encode(new string('.', 140)));
    }

    [Fact]
    public void EveryBundledGameHasAScriptForEveryEndingItsCatalogLists()
    {
        foreach (var game in GameTestGames.All)
        {
            var plan = GameTestGenerator.ForTemplate(game.Id);
            Assert.Equal(game.Endings.Select(ending => ending.Id).Order(), plan.Scripts.Select(script => script.Ending.Id).Order());
            foreach (var script in plan.Scripts)
            {
                Assert.Empty(script.Validate());
                Assert.Equal(game.Id, script.Game);
                Assert.Equal(game.Id + "-" + script.Ending.Id, script.Name);
            }
        }

        // The endings cover win, lose, draw and timeout kinds across the games.
        var kinds = GameTestGames.All.SelectMany(game => game.Endings).Select(ending => ending.Kind).ToHashSet();
        Assert.Superset(new HashSet<EndingKind> { EndingKind.Win, EndingKind.Lose, EndingKind.Draw, EndingKind.Timeout }, kinds);
    }

    [GameHostFact]
    public void TheEndingTableOfEveryEngineMatchesTheCatalog()
    {
        foreach (var game in GameTestGames.All)
        {
            var snapshot = Driver(game.Id).Play(new GameTestScript { Name = "idle", Game = game.Id, Steps = [GameTestStep.Idle(1)] }, 1);
            Assert.Equal(game.Endings.Select(ending => ending.Id), snapshot.Endings);
            Assert.Equal("none", snapshot.Ending);
        }
    }

    [GameHostFact]
    public void EveryGeneratedScriptReachesItsEndingHeadless()
    {
        foreach (var game in GameTestGames.All)
        {
            var plan = GameTestGenerator.ForTemplate(game.Id);
            var driver = new HostGameTestDriver(plan.Sources, Path.Combine(Root, "run-" + game.Id));
            var results = GameTestRunner.RunAll(plan.Scripts, driver);
            foreach (var result in results)
            {
                Assert.True(result.Status == GameTestStatus.Passed, $"{result.Script.Name}: {result.Status} {result.Message}");
            }
        }
    }

    [GameHostFact]
    public void HcmDossierRetainsEvidenceAndTheClockChargesOnlyForActions()
    {
        var driver = Driver("hcm", "hcm-dossier");
        GameTestSnapshot Play(string keys) => driver.Play(
            new GameTestScript { Name = "HCM", Game = "hcm", Steps = [GameTestStep.Press(keys)] }, 1);

        var dossier = Play("1e2vn");
        Assert.Equal("12", dossier.State["minutes"]);
        Assert.Equal("9", dossier.State["seen"]);
        Assert.Contains("DOSSIER / FIELD NOTES", dossier.ScreenText.Select(row => row.Trim()));
        Assert.Contains("4  Sam's account", dossier.ScreenText.Select(row => row.Trim()));
        Assert.Contains("SID sound.", string.Join(" ", dossier.ScreenText));

        Assert.Equal("win", Play("2e2va13y").Ending);
        Assert.Equal("win", Play("3e3va54y").Ending);
        Assert.Equal("closed", Play("1eeeeeeeeea42y").Ending);
        foreach (var input in new[] { "1", "1a", "1a4", "1a42", "1a42y", "1e2vn", "1eeeeeeeeee" })
        {
            Assert.All(Play(input).ScreenText, row => Assert.True(row.Length <= 30, row));
        }
    }

    [GameHostFact]
    public void HcmTextWorkspaceRunsItsSavedEndings()
    {
        var project = Path.Combine(Root, "hcm-text");
        ExampleGames.Create("c64", "hcm", project, "c128-native-80");
        var plan = GameTestGenerator.ForProject(project, "src")!;
        Assert.Null(plan.Note);
        Assert.Equal(3, plan.Scripts.Count);
        var scripts = GameTestGenerator.LoadSaved(project);
        Assert.Equal(3, scripts.Count);
        var driver = new HostGameTestDriver(plan.Sources, Path.Combine(project, "build", "host"));
        Assert.All(GameTestRunner.RunAll(scripts, driver), result => Assert.Equal(GameTestStatus.Passed, result.Status));
    }

    [GameHostFact]
    public void AFailingAssertionNamesTheStepItWasCheckedAfter()
    {
        var driver = Driver("touchline-football");
        var script = new GameTestScript
        {
            Name = "wrong",
            Game = "touchline-football",
            Ending = new GameEnding { Id = "win" },
            Steps = [GameTestStep.Press("e", "wait"), GameTestStep.Press("e")],
            Assertions =
            [
                GameTestAssertion.State("elapsed", "==", "1", after: 0),
                GameTestAssertion.State("elapsed", "==", "5", after: 1),
                GameTestAssertion.Ends("win"),
                GameTestAssertion.ShowsText("TOUCHLINE"),
            ],
        };
        var result = GameTestRunner.Run(script, driver);
        Assert.Equal(GameTestStatus.Failed, result.Status);
        Assert.Equal(1, result.FailingStep);
        Assert.Contains("step 2", result.FailingStepText);
        Assert.Equal([true, false, false, true], result.Assertions.Select(assertion => assertion.Passed));
        Assert.Contains("elapsed == 5", result.Message);
    }

    [GameHostFact]
    public void MouseScriptsAreSkippedByTheHostDriver()
    {
        var script = new GameTestScript { Name = "mouse", Game = "depot-shift", Steps = [GameTestStep.Click(5, 5)] };
        var result = GameTestRunner.Run(script, Driver("depot-shift"));
        Assert.Equal(GameTestStatus.Skipped, result.Status);
        Assert.Contains("mouse", result.Message);
    }

    [GameHostFact]
    public void ScriptsExportToTheTestsFolderAndPlayFromTheProjectSources()
    {
        var project = Path.Combine(Root, "project");
        var source = Path.Combine(project, "src");
        Directory.CreateDirectory(source);
        foreach (var (name, content) in ClassicMacIde.Core.Platforms.Source.PortableGameTemplate.ReadSourceFiles("retro_gfx_host.c", "depot-shift+gfx")) File.WriteAllText(Path.Combine(source, name), content);
        Assert.Equal("depot-shift", GameTestGames.Detect(project, "src")!.Id);
        var plan = GameTestGenerator.ForProject(project, "src")!;
        Assert.Null(plan.Note);
        Assert.Contains("retro_gfx.h", plan.Sources.Keys);
        var paths = GameTestGenerator.Export(project, plan.Scripts);
        Assert.All(paths, path => Assert.StartsWith(Path.Combine(project, "assets", "tests"), path));
        var loaded = GameTestGenerator.LoadSaved(project);
        Assert.Equal(plan.Scripts.Select(script => script.Name), loaded.Select(script => script.Name));
        var driver = new HostGameTestDriver(plan.Sources, Path.Combine(Root, "project-build"));
        Assert.All(GameTestRunner.RunAll(loaded, driver), result => Assert.Equal(GameTestStatus.Passed, result.Status));
    }

    [Fact]
    public void ARulesPackGivesOneWinScriptWithTheSolversMoves()
    {
        var pack = RulesPack.SampleSokoban();
        var script = Assert.Single(GameTestGenerator.FromRulesPack(pack));
        Assert.Equal("win", script.Ending.Id);
        Assert.Equal("rules solver", script.Source);
        var solved = RulesChecker.Check(pack);
        var moves = script.Steps.Where(step => step.Note?.StartsWith("Solve", StringComparison.Ordinal) == true).Sum(step => step.Keys!.Length);
        Assert.Equal(solved.Sum(level => level.ShortestMoves!.Value), moves);
        Assert.Single(GameTestGenerator.FromRulesPack(RulesPack.SampleSliding()));
        Assert.Empty(GameTestGenerator.FromRulesPack(RulesPack.SampleCards()));
        Assert.Empty(GameTestGenerator.FromRulesPack(RulesPack.SampleBoard()));
    }

    [Fact]
    public void ASceneGraphGivesOneScriptPerTerminalScene()
    {
        var document = new SceneDocument
        {
            Name = "cave",
            Start = "hall",
            Items = [new InventoryItem { Name = "key" }],
            Scenes =
            [
                new Scene
                {
                    Name = "hall",
                    Hotspots =
                    [
                        new Hotspot { Name = "chest", X = 10, Y = 10, Take = "key" },
                        new Hotspot { Name = "door", X = 100, Y = 10, Needs = "key", Goto = "vault" },
                        new Hotspot { Name = "hole", X = 200, Y = 10, Goto = "pit" },
                    ],
                },
                new Scene { Name = "vault" },
                new Scene { Name = "pit" },
            ],
        };
        var scripts = GameTestGenerator.FromScenes(document);
        Assert.Equal(["scene-pit", "scene-vault"], scripts.Select(script => script.Ending.Id).Order());
        var vault = scripts.Single(script => script.Ending.Id == "scene-vault");
        Assert.Equal(2, vault.Steps.Count);
        Assert.Equal(StepKind.Mouse, vault.Steps[0].Kind);
        Assert.Equal(26, vault.Steps[0].X);
        Assert.Single(scripts.Single(script => script.Ending.Id == "scene-pit").Steps);
        var result = GameTestRunner.Run(vault, new HostGameTestDriver(new Dictionary<string, string>(), Path.Combine(Root, "none")));
        Assert.Equal(GameTestStatus.Skipped, result.Status);
    }

    [Fact]
    public void TestScriptsHaveTheirOwnWorkspaceFolderAndEveryGameShowsTheTestsPane()
    {
        Assert.Equal("assets/tests", GameWorkspace.AssetFolderFor("depot-shift-win.cmtest"));
        Assert.True(GameWorkspace.IsDataFile("x.cmtest"));
        foreach (var platform in new[] { "mac", "dos-x86", "amiga", "c64", "apple2", "cpm-z80" })
        {
            Assert.True(EditorLayouts.Capabilities(platform).Tests);
            Assert.DoesNotContain(EditorIds.Tests, EditorLayouts.Defaults(platform, ProjectKind.Application, null).Ids);
            foreach (var game in GameProfile.All)
            {
                Assert.Contains(EditorIds.Tests, EditorLayouts.Defaults(platform, ProjectKind.Game, game).Ids);
                Assert.Contains("assets/tests", GameWorkspace.AssetFolders(platform, game));
                Assert.DoesNotContain(EditorIds.Tests, EditorLayouts.Resolve(platform, ProjectKind.Game, game, EditorPrefs.Empty.With(EditorIds.Tests, false, true)).Ids);
            }
        }
    }
}
