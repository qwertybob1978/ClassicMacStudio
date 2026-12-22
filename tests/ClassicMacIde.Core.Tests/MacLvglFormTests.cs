using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class MacLvglFormTests
{
    private static MacTargetProfile Profile(string id) => MacTargetProfiles.All.Single(item => item.Id == id);

    [Fact]
    public void TheMacPlatformOffersTheLvglFormAsADesktopTemplate()
    {
        var platform = DesignerPlatforms.For("mac");
        var version = platform.Versions[^1];
        var hardware = version.Hardware.First(item => item.Id == "mac-se-68k");
        Assert.Contains(platform.GetTemplates(version, hardware, RetroSoftwareType.Desktop), t => t.Id == MacLvglForm.TemplateId);
        Assert.DoesNotContain(platform.GetTemplates(version, hardware, RetroSoftwareType.Game), t => t.Id == MacLvglForm.TemplateId);
    }

    [Theory]
    [InlineData("mac-se-68k", 1)]
    [InlineData("mac-plus-68k", 1)]
    [InlineData("mac-color-classic-68k", 8)]
    public void TheProjectRoundTripsAndGeneratesTheSharedLvglForm(string profileId, int depth)
    {
        var platform = DesignerPlatforms.For("mac");
        var output = platform.CreateProject(MacLvglForm.TemplateId, "Demo", Profile(profileId));
        Assert.True(MacLvglForm.IsLvglProject(output.Project));
        var directory = Path.Combine(Path.GetTempPath(), "mac-lvgl-form-test-" + profileId);
        if (Directory.Exists(directory)) Directory.Delete(directory, true);
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, "Demo.cmideproj");
        MacProjectTemplates.WriteProject(output, file);

        var source = Path.Combine(directory, "src");
        Assert.Contains("form_create", File.ReadAllText(Path.Combine(source, "form.c")));
        Assert.Contains($"LV_COLOR_DEPTH={depth}", File.ReadAllText(Path.Combine(source, "CMakeLists.txt")));
        // The LVGL runtime supplies main(): the System 7 form files must not exist.
        Assert.False(File.Exists(Path.Combine(source, "main.c")));
        Assert.False(File.Exists(Path.Combine(source, "user_events.c")));

        var json = File.ReadAllText(file);
        Assert.True(MacLvglForm.IsLvglProjectJson(json));
        var loaded = ClassicMacProjectSerializer.Load(file, MacLvglForm.RegistryForProjectJson(json));
        Assert.Equal(output.Project.Controls.Count, loaded.Controls.Count);
        Assert.Contains(loaded.Controls, control => control.WidgetTypeId == "lvgl-slider");
        Assert.Empty(MacLvglForm.WriteSources(loaded, source));   // regenerating writes nothing new
    }

    [Fact]
    public void ASystem7ProjectIsNotAnLvglProject()
    {
        var output = DesignerPlatforms.For("mac").CreateProject("blank", "Plain", Profile("mac-se-68k"));
        Assert.False(MacLvglForm.IsLvglProject(output.Project));
    }

    [Fact]
    public void TheRuntimeFilesExist()
    {
        var root = AppContext.BaseDirectory;
        while (root is not null && !Directory.Exists(Path.Combine(root, "platforms", "mac", "runtime")))
            root = Path.GetDirectoryName(root);
        Assert.NotNull(root);
        foreach (var name in new[] { "mac_gui.c", "lv_conf.h", "lvgl_mac.cmake", "lvgl_size.r" })
            Assert.True(File.Exists(Path.Combine(root!, "platforms", "mac", "runtime", name)), name);
    }
}
