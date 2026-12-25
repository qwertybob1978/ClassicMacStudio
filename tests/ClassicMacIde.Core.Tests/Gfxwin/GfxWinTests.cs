using System.Diagnostics;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Source.Gfxwin;
using ClassicMacIde.Core.Platforms.Source.Petwin;
using ClassicMacIde.Core.Platforms.Toolchains;
using Xunit;

namespace ClassicMacIde.Core.Tests.Gfxwin;

public sealed class GfxWinTests
{
    private static readonly SourceRetroPlatform Platform = SourceRetroPlatform.CreateCommodore64();

    private static MacTargetProfile Profile(string id) => Platform.TargetProfiles.Single(item => item.Id == id);

    private static DesignerControl Box(DesignerWidgetRegistry registry, string id, string type, int x, int y, int w, int h, string? text = null) =>
        registry.CreateControl(id, type, x, y, text).WithGeometry(x, y, w, h);

    // ----------------------------------------------------------------------------------------- catalogue and font

    [Fact]
    public void EveryWidgetHasAUniqueIdAndSitsOnThePixelGrid()
    {
        var descriptors = GfxWinWidgetCatalog.Descriptors;
        Assert.Equal(descriptors.Count, descriptors.Select(item => item.Definition.Id).Distinct().Count());
        foreach (var descriptor in descriptors)
        {
            var definition = descriptor.Definition;
            Assert.StartsWith("gw-", definition.Id);
            Assert.StartsWith("gfxwin:", definition.PreviewRendererId);
            Assert.Equal(0, definition.DefaultWidth % 8);
            Assert.Equal(0, definition.DefaultHeight % 8);
            Assert.Equal(0, definition.MinimumWidth % 8);
            Assert.Equal(0, definition.MinimumHeight % 8);
            Assert.InRange(definition.DefaultWidth, 8, 320);
            Assert.InRange(definition.DefaultHeight, 8, 200);
        }

        var ids = descriptors.Select(item => item.Definition.Id).ToHashSet();
        foreach (var required in new[]
                 {
                     "gw-window", "gw-button", "gw-label", "gw-checkbox", "gw-radio", "gw-input", "gw-list", "gw-slider",
                     "gw-progress", "gw-menubar", "gw-dropdown", "gw-icon", "gw-status",
                 })
        {
            Assert.Contains(required, ids);
        }
    }

    [Fact]
    public void WidgetsAreGroupedForTheRibbonLikeOnOtherPlatforms()
    {
        var groups = WidgetKinds.Group(GfxWinWidgetCatalog.CreateRegistry().Definitions);
        Assert.True(groups.Count >= 6);
        Assert.Equal(GfxWinWidgetCatalog.Descriptors.Count, groups.Sum(group => group.Widgets.Count));
        Assert.DoesNotContain(groups, group => group.Kind == WidgetKind.PlatformSpecific);
    }

    [Fact]
    public void TheFontAndIconsAreReadFromTheRuntimeHeaders()
    {
        Assert.Equal(95, GfxWinAssets.Font.Count);
        Assert.Equal(GfxWinAssets.IconCount, GfxWinAssets.Icons.Count);
        Assert.All(GfxWinAssets.Icons, icon => Assert.All(icon, row => Assert.Equal(16, row.Length)));
        Assert.Equal(3, GfxWinAssets.GlyphExtent(' ').Width);
        Assert.Equal(5, GfxWinAssets.GlyphExtent('M').Width);
        Assert.Equal(3, GfxWinAssets.GlyphExtent('l').Width);
        Assert.Equal(0, GfxWinAssets.TextWidth(string.Empty));
        Assert.Equal(GfxWinAssets.GlyphExtent('O').Width + 1 + GfxWinAssets.GlyphExtent('K').Width, GfxWinAssets.TextWidth("OK"));
        Assert.True(GfxWinAssets.TextWidth("Settings") < GfxWinAssets.TextWidth("Settings saved"));
    }

    // ----------------------------------------------------------------------------------------- text fits the widget

    [Fact]
    public void ALabelThatDoesNotFitItsButtonIsWidenedByTheGenerator()
    {
        var registry = GfxWinWidgetCatalog.CreateRegistry();
        var narrow = Box(registry, "Go", GfxWinWidgetCatalog.Button, 8, 8, 24, 16, "A long caption");
        Assert.False(GfxWinLayout.Fits(narrow));
        var width = GfxWinLayout.FittedWidth(narrow);
        Assert.Equal(0, width % 8);
        Assert.True(width >= GfxWinAssets.TextWidth("A long caption") + 12);
        var generated = GfxWinCodeGenerator.Generate(Profile("c64-pal"), [narrow], registry);
        Assert.Contains($"GW_W(GW_K_BUTTON, 8, 8, {width}, 16,", generated.FormSource);
        Assert.True(GfxWinLayout.Fits(narrow.WithGeometry(8, 8, width, 16)));
    }

    [Fact]
    public void EveryWidgetOfTheSampleFormFitsItsText()
    {
        foreach (var profileId in new[] { "c64-pal", C128Native.Vdc80 })
        {
            foreach (var control in GfxWinForm.CreateSampleControls(Profile(profileId)))
            {
                Assert.True(GfxWinLayout.Fits(control),
                    $"{control.Id} ({control.WidgetTypeId}) is {control.Width} wide but needs {GfxWinLayout.RequiredWidth(control)} for '{control.Text}'");
            }
        }
    }

    [Fact]
    public void EveryCatalogueWidgetFitsItsDefaultText()
    {
        var registry = GfxWinWidgetCatalog.CreateRegistry();
        foreach (var definition in registry.Definitions)
        {
            var control = registry.CreateControl("W", definition.Id, 8, 8);
            Assert.True(GfxWinLayout.Fits(control), $"{definition.Id}: default text '{control.Text}' does not fit {control.Width}");
        }
    }

    [Fact]
    public void RenderedTextStaysInsideTheWidgetBounds()
    {
        var registry = GfxWinWidgetCatalog.CreateRegistry();
        foreach (var control in GfxWinForm.CreateSampleControls(Profile("c64-pal")))
        {
            var image = GfxWinRenderer.Render(control);
            Assert.Equal((int)control.Width, image.Width);
            Assert.Equal((int)control.Height, image.Height);
        }

        // the last glyph of a button caption is drawn completely: the widest column of ink stays left of the border
        var button = Box(registry, "B", GfxWinWidgetCatalog.Button, 0, 0, 72, 16, "Quit");
        var picture = GfxWinRenderer.Render(button);
        var textEnd = (72 - GfxWinAssets.TextWidth("Quit")) / 2 + GfxWinAssets.TextWidth("Quit");
        for (var y = 3; y < 13; y++)
        {
            for (var x = textEnd + 1; x < 70; x++)
            {
                Assert.Equal(0, picture[x, y]);
            }
        }

        var window = GfxWinRenderer.Render(Box(registry, "W", GfxWinWidgetCatalog.Window, 0, 0, 192, 128, "Settings"));
        Assert.Equal(1, window[5, 5]);   // title bar is ink
        Assert.Equal(0, window[96, 60]); // paper inside
        var icon = GfxWinRenderer.Render(Box(registry, "I", GfxWinWidgetCatalog.Icon, 0, 0, 40, 32, "Disk"));
        Assert.Contains(icon.Pixels, pixel => pixel == 1);
    }

    // ----------------------------------------------------------------------------------------- generator

    [Fact]
    public void GeneratorBindsWindowsHandlersAndTables()
    {
        var registry = GfxWinWidgetCatalog.CreateRegistry();
        var controls = GfxWinForm.CreateSampleControls(Profile("c64-pal"));
        var generated = GfxWinCodeGenerator.Generate(Profile("c64-pal"), controls, registry);
        Assert.Contains("gw_widget gwf_Main_w[] =", generated.FormSource);
        Assert.Contains("gw_win gwf_Main = { 56, 24, 256, 168, GW_WF_SHADOW, \"Settings\"", generated.FormSource);
        Assert.Contains("gw_win gwf_desktop = { 0, 0, 320, 200, GW_WF_BASE", generated.FormSource);
        Assert.Contains("#define gwf_OkButton (gwf_Main_w[", generated.FormHeader);
        Assert.Contains("#define gwf_DiskIcon (gwf_desktop_w[", generated.FormHeader);
        Assert.Contains("static const gw_menu gwf_menus_", generated.FormSource);
        Assert.Contains("gw_init()", generated.FormSource);
        Assert.Contains("#define GW_VDC 0", generated.ConfigHeader);
        Assert.Contains("#define GW_SCREEN_W 320", generated.ConfigHeader);
        Assert.Equal(["OnDiskClick", "OnMenuSelect", "OnOkClick", "OnQuitClick", "OnVolumeChange"], generated.Handlers);
        Assert.All(generated.Handlers, handler => Assert.Contains($"void {handler}(void);", generated.UserEventsHeader));

        var vdc = GfxWinCodeGenerator.Generate(Profile(C128Native.Vdc80), GfxWinForm.CreateSampleControls(Profile(C128Native.Vdc80)), registry);
        Assert.Contains("#define GW_VDC 1", vdc.ConfigHeader);
        Assert.Contains("#define GW_SCREEN_W 640", vdc.ConfigHeader);
        Assert.Contains("gw_win gwf_desktop = { 0, 0, 640, 200", vdc.FormSource);
    }

    [Fact]
    public void GeneratorRejectsControlsOutsideTheScreenAndDuplicateIds()
    {
        var registry = GfxWinWidgetCatalog.CreateRegistry();
        var outside = Box(registry, "Far", GfxWinWidgetCatalog.Button, 296, 8, 72, 16, "OK");
        Assert.Throws<ArgumentException>(() => GfxWinCodeGenerator.Generate(Profile("c64-pal"), [outside], registry));
        Assert.NotNull(GfxWinCodeGenerator.Generate(Profile(C128Native.Vdc80), [outside], registry));
        var one = Box(registry, "Dup", GfxWinWidgetCatalog.Button, 0, 0, 72, 16, "A");
        Assert.Throws<ArgumentException>(() => GfxWinCodeGenerator.Generate(Profile("c64-pal"), [one, one], registry));
    }

    // ----------------------------------------------------------------------------------------- template, platform, editors

    [Fact]
    public void TheTemplateIsOfferedOnEveryC64AndC128ProfileAndTheTextFormOnlyOnTextProfiles()
    {
        var offered = 0;
        foreach (var version in Platform.Versions)
        {
            // The dual screen editions offer only their own templates.
            foreach (var hardware in version.Hardware.Where(item => !DualScreenEditions.IsDual(item.Id)))
            {
                var templates = Platform.GetTemplates(version, hardware, RetroSoftwareType.Desktop);
                Assert.Contains(templates, template => template.Id == GfxWinForm.TemplateId);
                offered++;
                var petwin = templates.Any(template => template.Id == PetwinFormSupport.FormTemplateId);
                Assert.Equal(PetwinCodeGenerator.SupportsProfile(Profile(hardware.Id)), petwin);
            }
        }

        Assert.True(offered > 30);
    }

    [Fact]
    public void TheTemplateCreatesAWorkingProjectOnEveryProfileAndWritesIdempotentSources()
    {
        foreach (var profile in Platform.TargetProfiles)
        {
            var output = Platform.CreateProject(GfxWinForm.TemplateId, "Demo", profile);
            Assert.True(GfxWinForm.IsGfxWinProject(output.Project));
            Assert.NotEmpty(output.Project.Controls);
            Assert.Contains("gfxwin_form_run", output.SourceFiles["main.c"]);
            var directory = Path.Combine(Path.GetTempPath(), "gw-proj-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(Path.Combine(directory, "src"));
                foreach (var (fileName, content) in output.SourceFiles) File.WriteAllText(Path.Combine(directory, "src", fileName), content);
                var written = Platform.WriteGeneratedSources(output.Project, directory);
                Assert.Contains("gfxwin_form.c", written);
                Assert.Contains("gfxwin.c", written);
                Assert.Contains("gfxwin_hw.c", written);
                Assert.True(File.Exists(Path.Combine(directory, "src", "gfxwin_cfg.h")));
                Assert.Empty(Platform.WriteGeneratedSources(output.Project, directory));
                var userEvents = Path.Combine(directory, "src", "user_events.c");
                File.AppendAllText(userEvents, "/* mine */\n");
                Platform.WriteGeneratedSources(output.Project, directory);
                Assert.Contains("/* mine */", File.ReadAllText(userEvents));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }
    }

    [Fact]
    public void ThePetwinTextFormKeepsWorkingAndIsNotMistakenForAGraphicalForm()
    {
        var output = Platform.CreateProject("petwin-form", "Demo", Profile("c64-pal"));
        Assert.False(GfxWinForm.IsGfxWinProject(output.Project));
        Assert.Contains(Platform.CreateWidgetRegistry().Definitions, definition => definition.Id == "pw-button");
    }

    [Fact]
    public void AGraphicalFormProjectRoundTripsAndPicksTheGraphicalRegistry()
    {
        var output = Platform.CreateProject(GfxWinForm.TemplateId, "Demo", Profile("c64-pal"));
        var json = ClassicMacProjectSerializer.Serialize(output.Project);
        Assert.True(GfxWinForm.IsGfxWinProjectJson(json));
        var registry = MacLvglForm.RegistryForProjectJson(json);
        Assert.Contains(registry.Definitions, definition => definition.Id == "gw-button");
        var loaded = ClassicMacProjectSerializer.Deserialize(json, registry);
        Assert.Equal(output.Project.Controls.Count, loaded.Controls.Count);
        Assert.False(GfxWinForm.IsGfxWinProjectJson(ClassicMacProjectSerializer.Serialize(
            Platform.CreateProject("petwin-form", "Demo", Profile("c64-pal")).Project)));
    }

    [Fact]
    public void GraphicalFormProjectsShowTheDesignerAndFlowLikeOtherApplications()
    {
        var directory = Path.Combine(Path.GetTempPath(), "gw-editors-" + Guid.NewGuid().ToString("N"));
        try
        {
            var output = Platform.CreateProject(GfxWinForm.TemplateId, "Demo", Profile("c64-vic6569-mcbitmap"));
            Directory.CreateDirectory(Path.Combine(directory, "src"));
            foreach (var (fileName, content) in output.SourceFiles) File.WriteAllText(Path.Combine(directory, "src", fileName), content);
            Platform.WriteGeneratedSources(output.Project, directory);
            GameWorkspace.Scaffold(directory, Platform.Id, Platform.SourceFolderName, "Demo");
            var kind = EditorLayouts.KindOf(directory, Platform.SourceFolderName);
            Assert.Equal(ProjectKind.Application, kind);
            var layout = EditorLayouts.Resolve("c64", kind, null, EditorPrefs.Empty);
            Assert.True(layout.Designer);
            Assert.True(layout.Flow);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void TheC128VicProfileRunsInX128With40Columns()
    {
        var launch = new ViceRunner("c128").CreateLaunch("x128.exe", new EmulatorRunRequest(".", "a.prg", Profile(C128Native.Vic40), null));
        Assert.Contains("-40col", launch.Arguments);
        Assert.DoesNotContain("+80col", launch.Arguments);
    }

    // ----------------------------------------------------------------------------------------- cc65 compile tests

    private static Cc65Toolchain? FindCc65()
    {
        var root = AppContext.BaseDirectory;
        while (root is not null && !Directory.Exists(Path.Combine(root, ".local-tools")))
        {
            root = Path.GetDirectoryName(root);
        }

        return root is null ? Cc65Toolchain.Locate(AppContext.BaseDirectory) : Cc65Toolchain.Locate(root);
    }

    [Fact]
    public void TheSampleFormBuildsAndLinksForC64AndBothC128DisplaysWhenCc65IsInstalled()
    {
        if (FindCc65() is not { } cc65)
        {
            return;
        }

        foreach (var profileId in new[] { "c64-pal", "c64-vic6569-hiresbitmap", C128Native.Vic40, C128Native.Vdc80 })
        {
            var profile = Profile(profileId);
            var output = Platform.CreateProject(GfxWinForm.TemplateId, "Demo", profile);
            var directory = Path.Combine(Path.GetTempPath(), "gw-link-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(directory, "src"));
            try
            {
                foreach (var (fileName, content) in output.SourceFiles) File.WriteAllText(Path.Combine(directory, "src", fileName), content);
                Platform.WriteGeneratedSources(output.Project, directory);
                var plan = SourceBuildPlan.Create("c64", profileId, "Demo", directory, directory, name => name == "CC65_HOME" ? cc65.Home : null);
                Assert.True(plan.CanBuild, string.Join(";", plan.Missing));
                Directory.CreateDirectory(Path.Combine(directory, "build"));
                var step = plan.Steps[0];
                var start = new ProcessStartInfo(step.FileName)
                {
                    WorkingDirectory = directory,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };
                start.Environment["CC65_HOME"] = cc65.Home;
                foreach (var argument in step.Arguments) start.ArgumentList.Add(argument);
                using var process = Process.Start(start)!;
                var log = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
                process.WaitForExit();
                Assert.True(process.ExitCode == 0, profileId + ": " + log);
                Assert.DoesNotContain("Warning", log);
                Assert.True(File.Exists(plan.ProgramPath), profileId);
                Assert.InRange(new FileInfo(plan.ProgramPath).Length, 4000, 30000);
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }
    }

    /// <summary>
    /// Live helper: with GFXWIN_LIVE_DIR set, creates the sample project for GFXWIN_LIVE_PROFILE there, builds it through the
    /// IDE build plan and writes the emulator command line to <c>launch.txt</c> (the run itself is done by hand or a script).
    /// </summary>
    [Fact]
    public void LiveBuildThroughTheIdePipeline()
    {
        var target = Environment.GetEnvironmentVariable("GFXWIN_LIVE_DIR");
        if (string.IsNullOrEmpty(target) || FindCc65() is not { } cc65)
        {
            return;
        }

        var profileId = Environment.GetEnvironmentVariable("GFXWIN_LIVE_PROFILE") ?? "c64-pal";
        var profile = Profile(profileId);
        var output = Platform.CreateProject(GfxWinForm.TemplateId, "Demo", profile);
        Directory.CreateDirectory(Path.Combine(target, "src"));
        foreach (var (fileName, content) in output.SourceFiles) File.WriteAllText(Path.Combine(target, "src", fileName), content);
        Platform.WriteGeneratedSources(output.Project, target);
        var plan = SourceBuildPlan.Create("c64", profileId, "Demo", target, target, name => name == "CC65_HOME" ? cc65.Home : null);
        Directory.CreateDirectory(Path.Combine(target, "build"));
        var step = plan.Steps[0];
        var start = new ProcessStartInfo(step.FileName) { WorkingDirectory = target, RedirectStandardError = true, RedirectStandardOutput = true };
        start.Environment["CC65_HOME"] = cc65.Home;
        foreach (var argument in step.Arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
        var runner = new ViceRunner(plan.RunnerPlatformId ?? "c64");
        var launch = runner.CreateLaunch("VICE", new EmulatorRunRequest(target, plan.ProgramPath, profile, null));
        File.WriteAllText(Path.Combine(target, "launch.txt"), string.Join(' ', launch.Arguments.Select(a => a.Contains(' ') ? '"' + a + '"' : a)));
    }
}
