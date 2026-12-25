using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Toolchains;
using Xunit;

namespace ClassicMacIde.Core.Tests;

/// <summary>The LVGL form on the Atari ST / STE and the Acorn machines, and its window and full-screen variants.</summary>
public sealed class LvglFormTests : IDisposable
{
    private readonly string _project = Path.Combine(Path.GetTempPath(), "lvf-" + Guid.NewGuid().ToString("N"));

    public LvglFormTests() => Directory.CreateDirectory(_project);

    public void Dispose() => Directory.Delete(_project, recursive: true);

    private static (IDesignerPlatform Platform, MacTargetProfile Profile) Target(string platformId, string profileId)
    {
        var platform = DesignerPlatforms.For(platformId);
        return (platform, platform.TargetProfiles.Single(item => item.Id == profileId));
    }

    private static IReadOnlyList<string> Templates(IDesignerPlatform platform, string hardwareId, RetroSoftwareType type) =>
        platform.Versions.SelectMany(version => version.Hardware.Where(item => item.Id == hardwareId)
            .SelectMany(item => platform.GetTemplates(version, item, type))).Select(item => item.Id).ToArray();

    [Theory]
    [InlineData("atari-st", "atari-st-color", true)]
    [InlineData("atari-st", "atari-ste-mono", true)]
    [InlineData("archimedes", "arc-a440", true)]
    [InlineData("riscpc", "riscpc-sa", true)]
    [InlineData("archimedes", "arc-a3000", false)]
    public void TheFormIsOfferedWhereLvglFits(string platformId, string hardwareId, bool offered)
    {
        var platform = DesignerPlatforms.For(platformId);
        var desktop = Templates(platform, hardwareId, RetroSoftwareType.Desktop);
        Assert.Equal(offered, desktop.Contains(LvglForms.TemplateId));
        Assert.Equal(offered, desktop.Contains(LvglForms.WindowTemplateId));
        Assert.DoesNotContain(LvglForms.TemplateId, Templates(platform, hardwareId, RetroSoftwareType.Game));
    }

    [Theory]
    [InlineData("atari-st", "atari-st-color", "lvgl-form")]
    [InlineData("atari-st", "atari-st-mono", "lvgl-form+win")]
    [InlineData("archimedes", "arc-a440", "lvgl-form")]
    [InlineData("riscpc", "riscpc-610", "lvgl-form+win")]
    public void TheProjectRoundTripsAndGeneratesTheForm(string platformId, string profileId, string templateId)
    {
        var (platform, profile) = Target(platformId, profileId);
        var file = GameWorkspace.CreateProject(platform, templateId, profile, Path.Combine(_project, "Demo.cmsproj.json"));
        var json = File.ReadAllText(file);
        Assert.True(MacLvglForm.IsLvglProjectJson(json));
        var registry = MacLvglForm.RegistryForProjectJson(json);
        Assert.Contains(registry.Definitions, item => item.Id == "lvgl-slider");
        var project = ClassicMacProjectSerializer.Load(file, registry);
        platform.WriteGeneratedSources(project, _project);
        var source = Path.Combine(_project, "src");
        var form = File.ReadAllText(Path.Combine(source, "form.c"));
        Assert.Contains("void form_create(lv_obj_t * screen)", form);
        Assert.False(File.Exists(Path.Combine(source, "main.c")));
        var window = templateId.EndsWith("+win", StringComparison.Ordinal);
        Assert.Equal(window, Directory.EnumerateFiles(source, "desk_*.c").Any());
        // A 1-bit screen is black on white.
        Assert.Equal(profile.ColorDepthBits == 1, form.Contains("lv_scr_act(), lv_color_white()", StringComparison.Ordinal));
        if (AcornComputers.Includes(platformId))
        {
            // No weak symbols in the APCS-26 compiler: the empty handlers are in their own file.
            Assert.DoesNotContain("__attribute__((weak))", form);
            Assert.Contains("void OnGoClick(void) {}", File.ReadAllText(Path.Combine(source, "form_stubs.c")));
            File.WriteAllText(Path.Combine(source, "events.c"), "void OnGoClick(void)\n{\n}\n");
            platform.WriteGeneratedSources(project, _project);
            Assert.DoesNotContain("OnGoClick", File.ReadAllText(Path.Combine(source, "form_stubs.c")));
        }

        var drivers = LvglForms.DriverSources(platformId, Directory.GetFiles(source, "*.c"), _project).Select(Path.GetFileName).ToArray();
        Assert.Equal(window ? "cs_gui_desk.c" : platformId == "atari-st" ? "cs_gui_st.c" : "cs_gui_riscos.c", drivers[0]);
        Assert.Contains("cs_gui_main.c", drivers);
    }

    [Fact]
    public void AProgramWithItsOwnMainKeepsIt()
    {
        var own = Path.Combine(_project, "main.c");
        File.WriteAllText(own, "int main(void) { return 0; }");
        Assert.DoesNotContain("cs_gui_main.c", LvglForms.DriverSources("atari-st", [own], _project).Select(Path.GetFileName));
    }

    [Fact]
    public void MacOffersAFullScreenForm()
    {
        var platform = DesignerPlatforms.For("mac");
        var profile = MacTargetProfiles.All.Single(item => item.Id == "mac-se-68k");
        var output = platform.CreateProject(MacLvglForm.FullScreenTemplateId, "Demo", profile);
        Assert.False(output.Project.FormProperties.ShowTitleBar);
        MacLvglForm.WriteSources(output.Project, _project);
        Assert.Contains("CS_GUI_FULLSCREEN", File.ReadAllText(Path.Combine(_project, "CMakeLists.txt")));
        Assert.Contains("lv_color_white()", File.ReadAllText(Path.Combine(_project, "form.c")));
    }

    [Fact]
    public void AmigaWorkbenchProfilesGetTheFormInAWindow()
    {
        var (platform, profile) = Target("amiga", AmigaWorkbench.A1200);
        var output = platform.CreateProject(AmigaLvglForm.TemplateId, "Demo", profile);
        Assert.Contains("retro_wb.c", output.SourceFiles.Keys);
        Assert.Contains(AmigaLvglForm.TemplateId, Templates(platform, AmigaWorkbench.A1200, RetroSoftwareType.Desktop));
    }

    [Fact]
    public void TheDriverFilesExist()
    {
        var root = AppContext.BaseDirectory;
        while (root is not null && !Directory.Exists(Path.Combine(root, "platforms", "lvgl")))
            root = Path.GetDirectoryName(root);
        Assert.NotNull(root);
        foreach (var name in new[] { "cs_gui.h", "cs_gui_main.c", "cs_gui_theme.c", "cs_gui_arm.c", "cs_gui_st.c", "cs_gui_riscos.c", "cs_gui_desk.c", "lv_conf.h" })
            Assert.True(File.Exists(Path.Combine(root!, "platforms", "lvgl", name)), name);
        Assert.NotEmpty(LvglForms.LvglSources(root!));
    }
}
