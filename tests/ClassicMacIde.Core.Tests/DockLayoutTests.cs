using ClassicMacIde.Core.Platforms;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class DockLayoutTests
{
    private static readonly string[] Platforms = ["mac", "dos-x86", "amiga", "c64", "apple2", "cpm-z80"];

    [Theory]
    [InlineData(DockIds.LevelTiles, EditorIds.Level, DockZone.Left)]
    [InlineData(DockIds.LevelInspector, EditorIds.Level, DockZone.Right)]
    [InlineData(DockIds.MeshParts, EditorIds.Mesh, DockZone.Left)]
    [InlineData(DockIds.MeshInspector, EditorIds.Mesh, DockZone.Right)]
    [InlineData(DockIds.GeneratorSteps, EditorIds.Generator, DockZone.Left)]
    [InlineData(DockIds.GeneratorInspector, EditorIds.Generator, DockZone.Right)]
    [InlineData(DockIds.ConfigInspector, EditorIds.Config, DockZone.Right)]
    public void AssetToolsBelongToTheirOwnEditor(string pane, string editor, DockZone zone)
    {
        Assert.Equal(zone, PanelPlacement.Zone(pane));
        Assert.Equal([editor], EditorIds.All.Where(id => PanelPlacement.Relevant(id, pane)));
        Assert.Contains(IdeWindows.For("mac", true), item => item.Id == pane && item.Enabled && item.Kind == IdeWindowKind.Tool);
        Assert.Contains(IdeWindows.For("mac", true, gameProject: false), item => item.Id == pane && !item.Enabled);
    }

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
        Assert.True(game.Tool(DockIds.Output).Visible);

        // One big central area holds every editor as a tab.
        Assert.Single(game.Documents);
        Assert.Contains(EditorIds.Sprites, game.Documents[0].Editors);
        Assert.Contains(EditorIds.Sound, game.Documents[0].Editors);

        foreach (var platform in Platforms)
        {
            var layout = EditorLayouts.Defaults(platform, ProjectKind.Application, null);
            var plan = DockLayouts.DefaultPlan(ProjectKind.Application, layout);
            Assert.Equal(layout.Designer, plan.Tool(DockIds.Inspector).Visible);
            Assert.Equal(layout.Designer, plan.Tool(DockIds.Components).Visible);
        }
    }

    [Fact]
    public void EveryPaneHasOneZoneAndTheCentreStaysWide()
    {
        foreach (var pane in PanelPlacement.Panes)
        {
            Assert.Equal(pane.Zone, PanelPlacement.Zone(pane.Id));
            Assert.NotEqual(DockZone.Centre, pane.Zone);
            // Content shape decides: logs are wide and short, side panes tall and narrow.
            if (pane.Zone == DockZone.Bottom) Assert.True(pane.Width >= 2 * pane.Height);
            else Assert.True(pane.Height > pane.Width);
        }

        Assert.Equal(DockZone.Left, PanelPlacement.Zone(DockIds.Project));
        Assert.Equal(DockZone.Right, PanelPlacement.Zone(DockIds.Inspector));
        Assert.Equal(DockZone.Bottom, PanelPlacement.Zone(DockIds.Output));
        Assert.Equal(DockZone.Centre, PanelPlacement.Zone(EditorIds.Sprites));
        Assert.Equal(DockZone.Centre, PanelPlacement.Zone(DockIds.Code));

        string[] everything = [DockIds.Project, DockIds.Components, DockIds.Instruments, DockIds.Inspector, DockIds.MusicInspector, DockIds.Output, DockIds.Mixer];
        foreach (var width in new double[] { 1280, 1920 })
        {
            Assert.True(PanelPlacement.CentreShare(width, everything) >= 0.55, $"centre share at {width}");
        }
    }

    [Fact]
    public void SidePanesFollowTheFrontEditorAndEveryPaneIsReachable()
    {
        // (a) every pane is relevant to at least one editor or always visible.
        var editors = EditorIds.All.Append(DockIds.Code).ToArray();
        foreach (var pane in PanelPlacement.Panes)
        {
            Assert.True(PanelPlacement.AlwaysVisible.Contains(pane.Id) ||
                editors.Any(editor => PanelPlacement.Relevant(editor, pane.Id)), pane.Id);
            // (b) every pane is listed in the Window menu model.
            Assert.All(new[] { "mac", "c64", "amiga", "dos-x86" }, platform =>
                Assert.Contains(pane.Id, IdeWindows.For(platform, true).Select(item => item.Id)));
        }

        Assert.All(DockIds.ToolPanes, id => Assert.NotNull(PanelPlacement.Info(id)));
        Assert.All(editors, id => Assert.Contains(id, IdeWindows.For("mac", true).Select(item => item.Id)));

        // (c) filtering: a form shows its toolbox and inspector, music and code do not.
        Assert.Equal([DockIds.Project, DockIds.Components, DockIds.Inspector, DockIds.Output], PanelPlacement.RelevantPanes(EditorIds.Designer));
        Assert.Equal([DockIds.Project, DockIds.Output, DockIds.Instruments, DockIds.MusicInspector, DockIds.Mixer], PanelPlacement.RelevantPanes(EditorIds.Sound));
        Assert.Equal([DockIds.Project, DockIds.Output], PanelPlacement.RelevantPanes(DockIds.Code));
        Assert.Equal([DockIds.Project, DockIds.Output], PanelPlacement.RelevantPanes(EditorIds.Sprites));
        Assert.All(DockIds.MusicPanes, id => Assert.False(PanelPlacement.Relevant(EditorIds.Designer, id)));
        Assert.All(new[] { DockIds.Components, DockIds.Inspector }, id => Assert.False(PanelPlacement.Relevant(EditorIds.Sound, id)));
        Assert.Equal(DockZone.Bottom, PanelPlacement.Zone(DockIds.Mixer));
        Assert.Equal(DockZone.Right, PanelPlacement.Zone(DockIds.MusicInspector));
        Assert.Equal(DockZone.Left, PanelPlacement.Zone(DockIds.Instruments));
        Assert.DoesNotContain(DockIds.Inspector, PanelPlacement.RelevantPanes(null));
    }

    [Fact]
    public void AnOlderSavedLayoutIsNotCurrent()
    {
        var old = DockLayoutFile.FromJson("{\"Name\":\"x\",\"Kind\":\"game\",\"Xml\":\"<LayoutRoot />\"}");
        Assert.NotNull(old);
        Assert.False(old!.IsCurrent);
        var folder = Path.Combine(Path.GetTempPath(), "cms-layver-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            ProjectDockLayout.Save(folder, old);
            Assert.True(ProjectDockLayout.Load(folder)!.IsCurrent);
        }
        finally
        {
            Directory.Delete(folder, true);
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
