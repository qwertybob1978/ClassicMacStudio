using ClassicMacIde.Core.Platforms;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class IdeWindowsTests
{
    private static readonly string[] Platforms = ["mac", "dos-x86", "amiga", "c64", "apple2", "cpm-z80"];

    [Fact]
    public void EveryEditorAndToolPaneIsListed()
    {
        var ids = IdeWindows.For("c64", true).Select(item => item.Id).ToArray();
        foreach (var id in EditorIds.All.Append(DockIds.Code).Concat(DockIds.ToolPanes))
        {
            Assert.Contains(id, ids);
        }
    }

    [Fact]
    public void ItemsAreEnabledOnlyWhenThePlatformSupportsThem()
    {
        foreach (var platform in Platforms)
        {
            var capable = EditorLayouts.Capabilities(platform);
            foreach (var item in IdeWindows.For(platform, true))
            {
                var expected = item.Id switch
                {
                    DockIds.Code or DockIds.Project or DockIds.Output => true,
                    DockIds.Components or DockIds.Inspector => capable.Designer,
                    DockIds.MusicInspector or DockIds.Instruments or DockIds.Mixer => capable.Sound,
                    DockIds.MeshParts or DockIds.MeshInspector => capable.Mesh,
                    DockIds.GeneratorSteps or DockIds.GeneratorInspector => capable.Generator,
                    DockIds.ConfigInspector => capable.Config,
                    DockIds.LevelTiles or DockIds.LevelInspector => capable.Level,
                    var id => capable.Has(id),
                };
                Assert.True(expected == item.Enabled, $"{platform}/{item.Id}");
                Assert.Equal(!item.Enabled, item.Reason is not null);
            }
        }
    }

    [Fact]
    public void WithoutAProjectOnlyCodeAndThePanesAreEnabled()
    {
        var enabled = IdeWindows.For("mac", false).Where(item => item.Enabled).Select(item => item.Id).ToArray();
        Assert.Equal([DockIds.Code, DockIds.Project, DockIds.Output], enabled);
    }

    [Fact]
    public void ADesignerlessPlatformDisablesTheDesignerAndItsPanes()
    {
        var items = IdeWindows.For("cpm-z80", true).ToDictionary(item => item.Id);
        Assert.False(items[EditorIds.Designer].Enabled);
        Assert.False(items[DockIds.Components].Enabled);
        Assert.False(items[DockIds.Inspector].Enabled);
        Assert.True(items[DockIds.Output].Enabled);
        Assert.True(IdeWindows.For("mac", true).First(item => item.Id == EditorIds.Designer).Enabled);
    }
}
