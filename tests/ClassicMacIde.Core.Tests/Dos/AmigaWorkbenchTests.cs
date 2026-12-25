using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Source.Apps;

namespace ClassicMacIde.Core.Tests.Dos;

/// <summary>The Workbench editions of the Amiga projects (retro_wb.h and the two Workbench target profiles).</summary>
public sealed class AmigaWorkbenchTests
{
    private static readonly SourceRetroPlatform Platform = SourceRetroPlatform.CreateAmiga();

    private static MacTemplateOutput Create(string profileId, string templateId) =>
        Platform.CreateProject(templateId, "Demo", Platform.TargetProfiles.Single(item => item.Id == profileId));

    private static IReadOnlyList<string> Offered(string hardwareId)
    {
        var version = Platform.Versions.Single(item => item.Hardware.Any(hardware => hardware.Id == hardwareId));
        var hardware = version.Hardware.Single(item => item.Id == hardwareId);
        return Platform.GetSoftwareTypes(hardware).SelectMany(type => Platform.GetTemplates(version, hardware, type))
            .Select(template => template.Id).ToArray();
    }

    [Theory]
    [InlineData(AmigaWorkbench.A500, "amiga-500")]
    [InlineData(AmigaWorkbench.A1200, "amiga-1200")]
    public void WizardOffersEveryGameAndBothApplicationsAsWindows(string workbench, string fullScreen)
    {
        var window = Offered(workbench);
        var expected = Offered(fullScreen).Where(AmigaWorkbench.Offers).Where(id => !id.StartsWith("basic", StringComparison.Ordinal));
        Assert.Empty(expected.Except(window).Where(id => id != "c-console"));   // the console program belongs to the BASIC templates
        Assert.Contains(WordProcessorTemplate.TemplateId, window);
        Assert.Contains(SpreadsheetApp.TemplateId, window);
        Assert.DoesNotContain("game-loop", window);
        Assert.Contains(AmigaLvglForm.TemplateId, window);   // an LVGL form runs in a Workbench window too
        Assert.DoesNotContain(Core.Sound.ModTrackerProject.TemplateId, window);
    }

    [Theory]
    [InlineData(AmigaWorkbench.A500)]
    [InlineData(AmigaWorkbench.A1200)]
    public void EveryGraphicalGameUsesTheWindowBackend(string profileId)
    {
        foreach (var id in Offered(profileId).Where(id => id.EndsWith("+gfx", StringComparison.Ordinal)))
        {
            var files = Create(profileId, id).SourceFiles;
            Assert.True(files.ContainsKey("retro_gfx_amigawb.c"), id);
            Assert.False(files.ContainsKey("retro_gfx_amiga.c"), id);
            Assert.True(files.ContainsKey("retro_wb.c") && files.ContainsKey("retro_wb.h") && files.ContainsKey("retro_amiga_audio.h"), id);
        }
    }

    [Fact]
    public void WindowBackendKeepsTheSettingsOfTheGame()
    {
        var hcm = Create(AmigaWorkbench.A1200, "hcm+gfx").SourceFiles["retro_gfx_amigawb.c"];
        Assert.Contains("#define RETRO_HCM 1", hcm[..hcm.IndexOf("/* Workbench backend", StringComparison.Ordinal)]);
        var mars = Create(AmigaWorkbench.A500, "mars-conquest+gfx").SourceFiles["retro_gfx_amigawb.c"];
        Assert.Contains("#define RETRO_MARS_POINTER 1", mars[..mars.IndexOf("/* Workbench backend", StringComparison.Ordinal)]);
    }

    [Theory]
    [InlineData(AmigaWorkbench.A500)]
    [InlineData(AmigaWorkbench.A1200)]
    public void ApplicationsAreWorkbenchPrograms(string profileId)
    {
        var words = Create(profileId, WordProcessorTemplate.TemplateId).SourceFiles;
        Assert.Contains("rwb_open", words["main.c"]);
        Assert.Contains("wp_core.c", words.Keys);
        var sheet = Create(profileId, SpreadsheetApp.TemplateId).SourceFiles;
        Assert.Contains("rwb_open", sheet["main.c"]);
        Assert.Contains("retro_wb.c", sheet.Keys);
    }

    [Fact]
    public void FullScreenProjectsAreUnchanged()
    {
        Assert.Contains("retro_gfx_amiga.c", Create("amiga-500", "depot-shift+gfx").SourceFiles.Keys);
        Assert.DoesNotContain("retro_wb.c", Create("amiga-500", SpreadsheetApp.TemplateId).SourceFiles.Keys);
    }

    [Fact]
    public void WorkbenchProfilesRunOnTheMatchingMachines()
    {
        Assert.Equal("a500", AmigaGraphics.MachineForProfile(AmigaWorkbench.A500).Id);
        Assert.Equal("a1200", AmigaGraphics.MachineForProfile(AmigaWorkbench.A1200).Id);
    }
}
