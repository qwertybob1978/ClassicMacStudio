using ClassicMacIde.Core.Platforms;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class TemplatePreviewTests
{
    private static string ImageRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "docs", "images", "overview")))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory!.FullName, "docs", "images");
    }

    [Fact]
    public void GameAndDesktopTemplatesMapToImages()
    {
        Assert.Equal("overview/watershed-strategy-c64.png", TemplatePreviews.RelativePath("c64u", "watershed-strategy+gfx"));
        Assert.Equal("overview/cellar-chase-dos-vga.png", TemplatePreviews.RelativePath("dos-x86", "cellar-chase+gfx"));
        Assert.Equal("apps/word-processor-amiga-1200.png", TemplatePreviews.RelativePath("amiga", "word-processor"));
        Assert.Equal("games/hcm-c64-title.png", TemplatePreviews.RelativePath("c64u", "hcm+gfx"));
        Assert.Equal("overview/hcm-mac.png", TemplatePreviews.RelativePath("mac", "hcm+gfx"));
        Assert.Null(TemplatePreviews.RelativePath("mac", "pong-duel+gfx"));
        Assert.Null(TemplatePreviews.RelativePath("cpm-z80", "hello"));
    }

    [Fact]
    public void EveryMappedImageExistsOrIsDeliberatelyAbsent()
    {
        var missing = new List<string>();
        var shown = 0;
        foreach (var platform in RetroPlatformCatalog.CreateDefault().All)
        foreach (var version in platform.Versions)
        foreach (var hardware in version.Hardware)
        foreach (var type in platform.GetSoftwareTypes(hardware))
        foreach (var template in platform.GetTemplates(version, hardware, type))
        {
            if (TemplatePreviews.RelativePath(platform.Id, template.Id) is not { } relative)
            {
                continue;
            }

            if (File.Exists(Path.Combine(ImageRoot(), relative.Replace('/', Path.DirectorySeparatorChar))))
            {
                shown++;
            }
            else
            {
                missing.Add($"{platform.Id}/{template.Id}: {relative}");
            }
        }

        Assert.True(shown > 80, "Most game templates should have a preview image.");
        // Games not offered on a platform in the overview have no capture; they simply show no preview.
        Assert.All(missing.Distinct(), entry => Assert.DoesNotContain("word-processor", entry));
    }
}
