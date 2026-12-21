using ClassicMacIde.Core.Platforms.Dos;
using Xunit;

namespace ClassicMacIde.Core.Tests.Dos;

public sealed class WidgetShowcaseTests
{
    public static IEnumerable<object[]> Profiles =>
        FreeRTOSx86TargetProfiles.All.Select(p => new object[] { p.Id });

    [Theory]
    [MemberData(nameof(Profiles))]
    public void EveryCatalogWidgetAppearsOnceAndFitsItsPage(string profileId)
    {
        var profile = FreeRTOSx86TargetProfiles.All.Single(p => p.Id == profileId);
        var pages = WidgetShowcaseGenerator.CreatePages(profile);
        var shown = pages.SelectMany(p => p.Widgets).Select(c => c.WidgetTypeId).ToList();
        Assert.Equal(
            FreeRTOSx86WidgetCatalog.Descriptors.Select(d => d.Definition.Id).Order(),
            shown.Order());
        Assert.Equal(shown.Count, shown.Distinct().Count());
        foreach (var page in pages)
        {
            Assert.All(page.AllControls, c => Assert.True(c.FitsWithin(profile.ScreenWidth, profile.ScreenHeight), c.Id));
            Assert.Equal(page.AllControls.Count, page.AllControls.Select(c => c.Id).Distinct().Count());
        }
    }

    [Fact]
    public void SmallerScreensNeedMorePages()
    {
        var hercules = WidgetShowcaseGenerator.CreatePages(FreeRTOSx86TargetProfiles.All.Single(p => p.Id == "dos-8088-hercules"));
        var cga = WidgetShowcaseGenerator.CreatePages(FreeRTOSx86TargetProfiles.All.Single(p => p.Id == "dos-8088-cga-320-palette0"));
        Assert.True(cga.Count > hercules.Count);
    }

    [Fact]
    public void CreateShowcaseProjectWritesOpenableProjectsAndGeneratedCode()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cms-showcase-" + Guid.NewGuid().ToString("N"));
        try
        {
            var files = WidgetShowcaseGenerator.CreateShowcaseProject(dir, "dos-8088-hercules");
            Assert.NotEmpty(files);
            var registry = FreeRTOSx86WidgetCatalog.CreateRegistry();
            foreach (var file in files)
            {
                var project = ClassicMacProjectSerializer.Deserialize(File.ReadAllText(file), registry);
                Assert.Equal(DosRetroPlatform.PlatformId, project.PlatformId);
                Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(file)!, "generated", "gui_task.c")));
            }
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, true);
            }
        }
    }

    [Fact]
    public void CompareImagesHonoursTolerance()
    {
        var a = new NativePreviewImage(2, 2, 8, [0, 10, 20, 30]);
        var b = new NativePreviewImage(2, 2, 8, [0, 12, 20, 60]);
        Assert.Equal(0.0, WidgetShowcaseGenerator.CompareImages(a, a));
        Assert.Equal(0.5, WidgetShowcaseGenerator.CompareImages(a, b));
        Assert.Equal(0.25, WidgetShowcaseGenerator.CompareImages(a, b, 2));
        Assert.Equal(1.0, WidgetShowcaseGenerator.CompareImages(a, new NativePreviewImage(1, 1, 8, [0])));
    }

    [Fact]
    public async Task EveryShowcasePageRendersNonBlankWithRealLvglWhenGccIsAvailable()
    {
        string? root = null;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            if (Directory.Exists(Path.Combine(d.FullName, "platforms", "dos", "runtime")))
            {
                root = d.FullName;
                break;
            }
        }

        var gcc = root is null ? null : DosNativePreview.LocateGcc([root]);
        if (root is null || gcc is null)
        {
            return;
        }

        var dir = Path.Combine(Path.GetTempPath(), "cms-showcase-render-" + Guid.NewGuid().ToString("N"));
        var cache = Path.Combine(Path.GetTempPath(), "cms-native-preview-test");
        try
        {
            var profile = FreeRTOSx86TargetProfiles.All.Single(p => p.Id == "dos-8088-hercules");
            var files = WidgetShowcaseGenerator.CreateShowcaseProject(dir, profile.Id);
            foreach (var file in files)
            {
                var image = await DosNativePreview.RenderAsync(new NativePreviewRequest(
                    Path.GetDirectoryName(file)!,
                    Path.Combine(root, "platforms", "dos", "runtime"),
                    Path.Combine(root, "platforms", "dos", "preview"),
                    cache,
                    profile.ScreenWidth,
                    profile.ScreenHeight,
                    gcc));
                Assert.Contains(image.Pixels, p => p != 0);
                Assert.Contains(image.Pixels, p => p == 0);
            }
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
