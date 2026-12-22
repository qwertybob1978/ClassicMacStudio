using ClassicMacIde.Core.Platforms;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class EditorLayoutTests
{
    private static readonly string[] Platforms = ["mac", "dos-x86", "amiga", "c64", "apple2", "cpm-z80"];

    [Fact]
    public void ALayoutNeverExceedsWhatThePlatformCanDo()
    {
        var everything = new EditorPrefs(EditorIds.All, []);
        foreach (var platform in Platforms)
        {
            var capable = EditorLayouts.Capabilities(platform);
            foreach (var kind in Enum.GetValues<ProjectKind>())
            {
                foreach (var game in GameProfile.All.Cast<GameProfile?>().Append(null))
                {
                    foreach (var prefs in new[] { EditorPrefs.Empty, everything })
                    {
                        var layout = EditorLayouts.Resolve(platform, kind, game, prefs);
                        foreach (var id in layout.Ids)
                        {
                            Assert.True(capable.Has(id), $"{platform}/{kind}/{game?.Id}: {id} is not available on this platform");
                        }
                    }
                }
            }
        }
    }

    [Fact]
    public void GamesDefaultToAssetEditorsAndApplicationsToTheDesigner()
    {
        foreach (var platform in Platforms)
        {
            var capable = EditorLayouts.Capabilities(platform);
            var app = EditorLayouts.Defaults(platform, ProjectKind.Application, null);
            Assert.Equal(capable.Designer, app.Designer);
            Assert.False(app.Sprites || app.Tiles || app.Data || app.Sound || app.Entities || app.Hex, platform);

            foreach (var game in GameProfile.All)
            {
                var layout = EditorLayouts.Defaults(platform, ProjectKind.Game, game);
                Assert.False(layout.Designer || layout.Flow, $"{platform}/{game.Id}");
                Assert.Equal(game.Editors.Contains(EditorIds.Entities) && capable.Entities, layout.Entities);
                Assert.Equal(game.Editors.Contains(EditorIds.Hex) && capable.Hex, layout.Hex);
            }
        }
    }

    [Fact]
    public void OnlyTheRealTimeGameShowsTheEntityEditor()
    {
        foreach (var game in GameProfile.All.Where(profile => profile.Id != GameProfile.RealTime.Id))
        {
            Assert.DoesNotContain(EditorIds.Entities, game.Editors);
            Assert.DoesNotContain(EditorIds.Animation, game.Editors);
        }

        Assert.Contains(EditorIds.Entities, GameProfile.RealTime.Editors);
    }

    [Fact]
    public void AnApplicationCanUseGameAssetsAndAGameCanUseWidgets()
    {
        foreach (var platform in Platforms)
        {
            var capable = EditorLayouts.Capabilities(platform);
            var app = EditorLayouts.Resolve(platform, ProjectKind.Application, null, new EditorPrefs([EditorIds.Sprites, EditorIds.Sound, EditorIds.Data], []));
            Assert.Equal(capable.Sprites, app.Sprites);
            Assert.Equal(capable.Sound, app.Sound);
            Assert.Equal(capable.Data, app.Data);

            var game = EditorLayouts.Resolve(platform, ProjectKind.Game, GameProfile.Puzzle, new EditorPrefs([EditorIds.Designer], []));
            Assert.Equal(capable.Designer, game.Designer);
        }
    }

    [Fact]
    public void PreferencesRoundTripAndOnlyStoreDifferencesFromTheDefaults()
    {
        var folder = Path.Combine(Path.GetTempPath(), "prefs-" + Guid.NewGuid());
        Directory.CreateDirectory(folder);
        try
        {
            var prefs = EditorPrefs.Empty
                .With(EditorIds.Sound, visible: false, visibleByDefault: true)
                .With(EditorIds.Designer, visible: true, visibleByDefault: false)
                .With(EditorIds.Sprites, visible: true, visibleByDefault: true);
            prefs.Save(folder);
            var loaded = EditorPrefs.Load(folder);
            Assert.Equal([EditorIds.Designer], loaded.Show);
            Assert.Equal([EditorIds.Sound], loaded.Hide);
            Assert.Equal(EditorPrefs.Empty, EditorPrefs.Load(Path.Combine(folder, "none")));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void EveryExampleWorkspaceMatchesItsGameProfileAndFolders()
    {
        var root = Path.Combine(Path.GetTempPath(), "layout-" + Guid.NewGuid());
        try
        {
            foreach (var platform in Platforms)
            {
                foreach (var example in ExampleGames.For(platform))
                {
                    var directory = Path.Combine(root, platform, example.TemplateId.Replace('+', '_'));
                    ExampleGames.Create(platform, example.TemplateId, directory);
                    var source = DesignerPlatforms.For(platform).SourceFolderName;
                    var label = platform + "/" + example.TemplateId;
                    var profile = GameProfile.Detect(directory, source);
                    Assert.NotNull(profile);
                    var expected = example.TemplateId.Replace("+gfx", "") switch
                    {
                        "touchline-football" => GameProfile.Sports,
                        "harbor-management" => GameProfile.Management,
                        "watershed-strategy" => GameProfile.Strategy,
                        "cellar-chase" => GameProfile.RealTime,
                        _ => GameProfile.Puzzle,
                    };
                    Assert.Equal(expected.Id, profile!.Id);

                    var layout = EditorLayouts.Resolve(platform, ProjectKind.Game, profile, EditorPrefs.Empty);
                    Assert.False(layout.Designer, label);
                    Assert.Equal(expected.Id == GameProfile.RealTime.Id && EditorLayouts.Capabilities(platform).Entities, layout.Entities);
                    // Every visible asset editor has a folder in the workspace.
                    foreach (var folder in GameWorkspace.AssetFolders(platform, profile))
                    {
                        Assert.True(Directory.Exists(Path.Combine(directory, folder)), label + " " + folder);
                    }

                    if (layout.Sprites)
                    {
                        Assert.True(Directory.Exists(Path.Combine(directory, "assets", "sprites")), label);
                    }

                    if (example.TemplateId.EndsWith("+gfx", StringComparison.Ordinal))
                    {
                        Assert.NotEmpty(Directory.GetFiles(Path.Combine(directory, "assets", "sprites"), "*.cmsprites"));
                    }

                    Assert.Empty(Directory.GetFiles(Path.Combine(directory, source), "*.cm*"));
                }
            }
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void EveryEditorTheLayoutShowsHasADocumentPanel()
    {
        foreach (var platform in Platforms)
        {
            foreach (var kind in Enum.GetValues<ProjectKind>())
            {
                var layout = EditorLayouts.Resolve(platform, kind, GameProfile.RealTime, new EditorPrefs(EditorIds.All, []));
                var plan = DockLayouts.DefaultPlan(kind, layout);
                foreach (var id in layout.Ids)
                {
                    var pane = plan.Documents.Single(candidate => candidate.Editors.Contains(id));
                    Assert.Equal(EditorPanels.PaneOf(EditorPanels.GroupOf(id)), pane.Group);
                }
            }
        }
    }
}
