using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;
using Xunit;

namespace ClassicMacIde.Core.Tests.Dos;

public sealed class AmigaLvglFormTests : IDisposable
{
    private readonly string _project = Path.Combine(Path.GetTempPath(), "alf-" + Guid.NewGuid().ToString("N"));

    public AmigaLvglFormTests() => Directory.CreateDirectory(_project);

    public void Dispose() => Directory.Delete(_project, recursive: true);

    [Fact]
    public void AmigaOffersTheLvglWidgetCatalogue()
    {
        var registry = DesignerPlatforms.For("amiga").CreateWidgetRegistry();
        foreach (var id in new[] { "button", "static-text", "checkbox", "lvgl-slider", "lvgl-switch", "lvgl-arc", "lvgl-chart", "lvgl-dropdown", "lvgl-tabview" })
        {
            Assert.Contains(registry.Definitions, definition => definition.Id == id);
        }

        // C64 has the PETSCII window toolkit, never the LVGL catalogue; Apple II has no widget designer.
        Assert.DoesNotContain(DesignerPlatforms.For("c64").CreateWidgetRegistry().Definitions, definition => definition.Id.StartsWith("lvgl-", StringComparison.Ordinal));
        Assert.Empty(DesignerPlatforms.For("apple2").CreateWidgetRegistry().Definitions);
    }

    [Fact]
    public void LvglFormTemplateIsOfferedAndCreatesControlsWithoutMainC()
    {
        var platform = DesignerPlatforms.For("amiga");
        var version = platform.Versions[0];
        var hardware = version.Hardware[0];
        Assert.Contains(platform.GetTemplates(version, hardware, RetroSoftwareType.Desktop), template => template.Id == AmigaLvglForm.TemplateId);

        var profile = platform.TargetProfiles.Single(item => item.Id == "amiga-500");
        var output = platform.CreateProject(AmigaLvglForm.TemplateId, "Demo", profile);
        Assert.Empty(output.SourceFiles);
        Assert.Equal(3, output.Project.Controls.Count);
        Assert.Equal("amiga", output.Project.PlatformId);
    }

    [Fact]
    public void GeneratedSourcesContainTheFormAndTheWeakHandlers()
    {
        var platform = DesignerPlatforms.For("amiga");
        var profile = platform.TargetProfiles.Single(item => item.Id == "amiga-500");
        var output = platform.CreateProject(AmigaLvglForm.TemplateId, "Demo", profile);

        var written = platform.WriteGeneratedSources(output.Project, _project);
        Assert.Equal(["form.c"], written);
        Assert.False(File.Exists(Path.Combine(_project, "src", "main.c")));
        var form = File.ReadAllText(Path.Combine(_project, "src", "form.c"));
        Assert.Contains("#include \"lvgl.h\"", form);
        Assert.Contains("void form_create(lv_obj_t * screen)", form);
        Assert.Contains("lv_slider_create", form);
        Assert.Contains("__attribute__((weak)) void OnGoClick(void)", form);
        Assert.DoesNotContain("dos_agent_log", form);
        Assert.DoesNotContain("FreeRTOS", form);

        // Unchanged form: nothing is rewritten.
        Assert.Empty(platform.WriteGeneratedSources(output.Project, _project));
    }

    [Fact]
    public void ControlsOutsideTheScreenAreRejected()
    {
        var platform = DesignerPlatforms.For("amiga");
        var profile = platform.TargetProfiles.Single(item => item.Id == "amiga-500");
        var registry = platform.CreateWidgetRegistry();
        var far = registry.CreateControl("Far", "button", 1000, 10, "X");
        Assert.Throws<ArgumentException>(() => AmigaLvglForm.GenerateForm(profile, [far], registry));
    }

    [Fact]
    public void SourcePlatformWithoutControlsStillCreatesMainC()
    {
        var platform = DesignerPlatforms.For("amiga");
        var profile = platform.TargetProfiles.Single(item => item.Id == "amiga-500");
        var output = platform.CreateProject("hello-window", "Demo", profile);
        Assert.Contains("main.c", output.SourceFiles.Keys);
        Assert.Equal(["main.c"], platform.WriteGeneratedSources(output.Project, _project));
    }
}
