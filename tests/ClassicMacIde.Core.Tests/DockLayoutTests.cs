using ClassicMacIde.Core.Platforms;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class DockLayoutTests
{
    private static readonly string[] Platforms = ["mac", "dos-x86", "amiga", "c64", "apple2", "cpm-z80"];

    [Fact]
    public void EveryEditorBelongsToExactlyOnePanelGroup()
    {
        // The Tests pane is a tool pane of the bottom area, not a document editor.
        foreach (var id in EditorIds.All.Where(id => id != EditorIds.Tests))
        {
            var group = EditorPanels.GroupOf(id);
            Assert.Contains(id, EditorPanels.Editors(group));
            Assert.Equal(1, EditorPanels.Groups.Count(candidate => EditorPanels.Editors(candidate).Contains(id)));
        }

        Assert.Equal(PanelGroup.Source, EditorPanels.GroupOf(DockIds.Code));
        Assert.Equal(PanelGroup.Design, EditorPanels.GroupOf(EditorIds.Designer));
        Assert.Equal(PanelGroup.Design, EditorPanels.GroupOf(EditorIds.Flow));
        Assert.Equal(PanelGroup.Art, EditorPanels.GroupOf(EditorIds.Sprites));
        Assert.Equal(PanelGroup.Art, EditorPanels.GroupOf(EditorIds.Tiles));
        Assert.Equal(PanelGroup.Art, EditorPanels.GroupOf(EditorIds.Palette));
        Assert.Equal(PanelGroup.World, EditorPanels.GroupOf(EditorIds.Entities));
        Assert.Equal(PanelGroup.Behaviour, EditorPanels.GroupOf(EditorIds.Animation));
        Assert.Equal(PanelGroup.Behaviour, EditorPanels.GroupOf(EditorIds.Sound));
        Assert.Equal(PanelGroup.Behaviour, EditorPanels.GroupOf(EditorIds.Data));
        Assert.Equal(PanelGroup.Behaviour, EditorPanels.GroupOf(EditorIds.Hex));
        Assert.Throws<ArgumentException>(() => EditorPanels.GroupOf("nope"));
    }

    [Fact]
    public void ThePlanOnlyHoldsEditorsTheLayoutShows()
    {
        foreach (var platform in Platforms)
        {
            foreach (var kind in Enum.GetValues<ProjectKind>())
            {
                foreach (var game in GameProfile.All.Cast<GameProfile?>().Append(null))
                {
                    var layout = EditorLayouts.Defaults(platform, kind, game);
                    var plan = DockLayouts.DefaultPlan(kind, layout);
                    var ids = plan.VisibleEditors.ToArray();
                    Assert.Contains(DockIds.Code, ids);
                    Assert.Equal(ids.Length, ids.Distinct().Count());
                    foreach (var id in EditorIds.All.Where(id => id != EditorIds.Tests))
                    {
                        Assert.Equal(layout.Has(id), ids.Contains(id));
                    }

                    // The first pane is the main one, every other pane holds one group's editors.
                    Assert.Equal(PanelGroup.Source, plan.Documents[0].Group);
                    Assert.All(plan.Documents.Skip(1), pane =>
                        Assert.All(pane.Editors, id => Assert.Equal(pane.Group, EditorPanels.GroupOf(id))));
                    Assert.All(plan.Documents, pane => Assert.NotEmpty(pane.Editors));
                }
            }
        }
    }

    [Fact]
    public void ToolPanesFollowTheProjectKind()
    {
        var app = DockLayouts.DefaultPlan(ProjectKind.Application, EditorLayouts.Defaults("mac", ProjectKind.Application, null));
        Assert.True(app.Tool(DockIds.Project).Visible);
        Assert.True(app.Tool(DockIds.Components).Visible);
        Assert.True(app.Tool(DockIds.Inspector).Visible);
        Assert.False(app.Tool(DockIds.Output).Visible);
        Assert.Equal(EditorIds.Designer, app.Documents[0].Editors[0]);

        var game = DockLayouts.DefaultPlan(ProjectKind.Game, EditorLayouts.Defaults("mac", ProjectKind.Game, GameProfile.RealTime));
        Assert.True(game.Tool(DockIds.Project).Visible);
        Assert.False(game.Tool(DockIds.Components).Visible);
        Assert.False(game.Tool(DockIds.Inspector).Visible);
        Assert.Equal(DockIds.Code, game.Documents[0].Editors[0]);
        Assert.Contains(game.Documents, pane => pane.Group == PanelGroup.Art);
        Assert.Contains(game.Documents, pane => pane.Group == PanelGroup.World);
        Assert.Contains(game.Documents, pane => pane.Group == PanelGroup.Behaviour);

        foreach (var platform in Platforms)
        {
            var layout = EditorLayouts.Defaults(platform, ProjectKind.Application, null);
            var plan = DockLayouts.DefaultPlan(ProjectKind.Application, layout);
            Assert.Equal(layout.Designer, plan.Tool(DockIds.Inspector).Visible);
            Assert.Equal(layout.Designer, plan.Tool(DockIds.Components).Visible);
        }
    }

    [Fact]
    public void NamedLayoutsRoundTripThroughTheSettingsFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "cms-layouts-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new DockLayoutStore(folder);
            Assert.Empty(store.List());
            const string xml = "<LayoutRoot><RootPanel Orientation=\"Horizontal\" /></LayoutRoot>";
            store.Save("Wide art", "game", xml);
            store.Save("Designer focus", "application", xml + "<!-- 2 -->");
            Assert.Equal(["Designer focus", "Wide art"], store.List());
            var loaded = store.Load("Wide art");
            Assert.NotNull(loaded);
            Assert.Equal("Wide art", loaded!.Name);
            Assert.Equal("game", loaded.Kind);
            Assert.Equal(xml, loaded.Xml);
            Assert.Null(store.Load("missing"));
            Assert.True(store.Delete("Wide art"));
            Assert.False(store.Delete("Wide art"));
            Assert.Equal(["Designer focus"], store.List());
            Assert.DoesNotContain(Path.GetInvalidFileNameChars(), DockLayoutStore.SafeName("a/b:c*"));
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void AProjectRemembersItsLayoutNextToTheEditorPrefs()
    {
        var folder = Path.Combine(Path.GetTempPath(), "cms-projlayout-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            Assert.Null(ProjectDockLayout.Load(folder));
            ProjectDockLayout.Save(folder, new DockLayoutFile("project", "game", "<LayoutRoot />"));
            EditorPrefs.Empty.With(EditorIds.Sound, true, false).Save(folder);
            Assert.True(File.Exists(Path.Combine(folder, EditorPrefs.FileName)));
            Assert.True(File.Exists(Path.Combine(folder, ProjectDockLayout.FileName)));
            Assert.Equal("<LayoutRoot />", ProjectDockLayout.Load(folder)!.Xml);
            File.WriteAllText(Path.Combine(folder, ProjectDockLayout.FileName), "{ broken");
            Assert.Null(ProjectDockLayout.Load(folder));
            ProjectDockLayout.Delete(folder);
            Assert.False(File.Exists(Path.Combine(folder, ProjectDockLayout.FileName)));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
