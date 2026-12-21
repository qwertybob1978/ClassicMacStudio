using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class WidgetKindTests
{
    public static IEnumerable<object[]> DesignerPlatformIds() =>
        RetroPlatformCatalog.CreateDefault().All.OfType<IDesignerPlatform>().Select(p => new object[] { p.Id });

    [Theory]
    [MemberData(nameof(DesignerPlatformIds))]
    public void EveryRegisteredWidgetHasADefinedKind(string platformId)
    {
        var registry = DesignerPlatforms.For(platformId).CreateWidgetRegistry();
        foreach (var definition in registry.Definitions)
        {
            Assert.Contains(definition.Kind, WidgetKinds.Order);
        }
    }

    [Theory]
    [InlineData("mac")]
    [InlineData("dos-x86")]
    public void MacAndDosWidgetsAreClassifiedWithoutFallback(string platformId)
    {
        var registry = DesignerPlatforms.For(platformId).CreateWidgetRegistry();
        Assert.NotEmpty(registry.Definitions);
        Assert.DoesNotContain(registry.Definitions, d => d.Kind == WidgetKind.PlatformSpecific);
    }

    [Fact]
    public void GroupingFollowsFixedOrderAndHidesEmptyKinds()
    {
        var groups = WidgetKinds.Group(DesignerPlatforms.For("dos-x86").CreateWidgetRegistry().Definitions);
        var kinds = groups.Select(g => g.Kind).ToArray();
        Assert.Equal(kinds.OrderBy(k => (int)k), kinds);
        Assert.All(groups, g => Assert.NotEmpty(g.Widgets));
        Assert.Equal(WidgetKinds.Order, Enum.GetValues<WidgetKind>());
    }

    [Fact]
    public void ExplicitKindOverridesInference()
    {
        var button = DesignerPlatforms.For("mac").CreateWidgetRegistry().GetRequired("button");
        Assert.Equal(WidgetKind.ButtonsAndToggles, button.Kind);
        Assert.Equal(WidgetKind.Selection, (button with { Kind = WidgetKind.Selection }).Kind);
    }

    [Fact]
    public void PlatformsShowDifferentGalleries()
    {
        var mac = DesignerPlatforms.For("mac").CreateWidgetRegistry().Definitions.Select(d => d.Id);
        var dos = DesignerPlatforms.For("dos-x86").CreateWidgetRegistry().Definitions.Select(d => d.Id);
        Assert.NotEqual(mac.Order(), dos.Order());
    }
}