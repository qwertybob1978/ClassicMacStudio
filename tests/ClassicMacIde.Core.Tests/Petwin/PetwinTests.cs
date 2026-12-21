using System.Diagnostics;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Source.Petwin;
using ClassicMacIde.Core.Platforms.Toolchains;
using Xunit;

namespace ClassicMacIde.Core.Tests.Petwin;

public sealed class PetwinTests
{
    private static MacTargetProfile Profile(string id) =>
        SourceRetroPlatform.CreateCommodore64().TargetProfiles.Single(item => item.Id == id);

    private static DesignerControl Cell(DesignerWidgetRegistry registry, string id, string type, int x, int y, int w, int h, string? text = null) =>
        registry.CreateControl(id, type, x * 8, y * 8, text).WithGeometry(x * 8, y * 8, w * 8, h * 8);

    // ----------------------------------------------------------------------------------------- catalogue

    [Fact]
    public void EveryWidgetHasAUniqueIdAndFitsTheScreenGrid()
    {
        var descriptors = PetwinWidgetCatalog.Descriptors;
        Assert.Equal(descriptors.Count, descriptors.Select(item => item.Definition.Id).Distinct().Count());
        foreach (var descriptor in descriptors)
        {
            var definition = descriptor.Definition;
            Assert.StartsWith("pw-", definition.Id);
            Assert.Equal(0, definition.DefaultWidth % 8);
            Assert.Equal(0, definition.DefaultHeight % 8);
            Assert.Equal(0, definition.MinimumWidth % 8);
            Assert.Equal(0, definition.MinimumHeight % 8);
            Assert.InRange(definition.DefaultWidth / 8, 1, 40);   // fits both the 40 and the 80 column grid
            Assert.InRange(definition.DefaultHeight / 8, 1, 25);
        }
    }

    [Fact]
    public void WidgetsAreGroupedForTheRibbonByKind()
    {
        var groups = PetwinWidgetCatalog.RibbonGroups("c64");
        Assert.Equal(
            ["Buttons", "Text and input", "Selection", "Values and indicators", "Containers", "Menus and dialogs"],
            groups.Select(group => group.Title).ToArray());
        Assert.All(groups, group => Assert.NotEmpty(group.Ids));
        Assert.Equal(PetwinWidgetCatalog.Descriptors.Count, groups.Sum(group => group.Ids.Count));
        Assert.Empty(PetwinWidgetCatalog.RibbonGroups("amiga"));
    }

    [Fact]
    public void RequiredWidgetKindsExist()
    {
        string[] required =
        [
            "pw-window", "pw-label", "pw-button", "pw-checkbox", "pw-radio", "pw-input", "pw-spin", "pw-list", "pw-dropdown",
            "pw-menubar", "pw-progress", "pw-scrollbar", "pw-tabs", "pw-msgbox", "pw-confirm", "pw-status", "pw-hrule", "pw-vrule",
        ];
        var ids = PetwinWidgetCatalog.Descriptors.Select(item => item.Definition.Id).ToHashSet();
        Assert.All(required, id => Assert.Contains(id, ids));
    }

    [Fact]
    public void TheC64PlatformUsesPetwinAndTheC128NativeProfilesBelongToIt()
    {
        var platform = SourceRetroPlatform.CreateCommodore64();
        Assert.Contains(platform.CreateWidgetRegistry().Definitions, definition => definition.Id == "pw-button");
        Assert.Contains(platform.TargetProfiles, profile => profile.Id == C128Native.Vdc80 && profile.ScreenWidth == 640);
        Assert.Contains(platform.TargetProfiles, profile => profile.Id == C128Native.Vic40 && profile.ScreenWidth == 320);
        Assert.Equal(80, PetwinCodeGenerator.ColumnsOf(Profile(C128Native.Vdc80)));
        Assert.Equal(40, PetwinCodeGenerator.ColumnsOf(Profile("c64-pal")));
        Assert.True(PetwinCodeGenerator.SupportsProfile(Profile("c64-vic6567-text")));
        Assert.False(PetwinCodeGenerator.SupportsProfile(Profile("c64-vic6567-hiresbitmap")));
        Assert.DoesNotContain(platform.GetTemplates(platform.Versions[0], platform.Versions[0].Hardware[0], RetroSoftwareType.Desktop),
            template => template.Id == "none");
    }

    [Fact]
    public void C128NativeProfilesBuildForC128AndRunInX128()
    {
        var root = Path.Combine(Path.GetTempPath(), "pw-plan-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "src"));
        try
        {
            File.WriteAllText(Path.Combine(root, "src", "main.c"), "int main(void){return 0;}");
            var plan = SourceBuildPlan.Create("c64", C128Native.Vdc80, "Demo", root, root, name => name == "CC65_HOME" ? FakeCc65(root) : null);
            Assert.Equal("c128", plan.RunnerPlatformId);
            Assert.Contains("c128", plan.Steps[0].Arguments);
            var c64Plan = SourceBuildPlan.Create("c64", "c64-pal", "Demo", root, root, name => name == "CC65_HOME" ? FakeCc65(root) : null);
            Assert.Equal("c64", c64Plan.RunnerPlatformId);
        }
        finally
        {
            Directory.Delete(root, true);
        }

        var native = Profile(C128Native.Vdc80);
        Assert.True(new ViceRunner("c128").Supports(native));
        Assert.False(new ViceRunner("c64").Supports(native));
        Assert.True(new ViceRunner("c64").Supports(Profile("c64-pal")));
        var launch = new ViceRunner("c128").CreateLaunch("x128.exe", new EmulatorRunRequest(".", "a.prg", native, null));
        Assert.Contains("-80col", launch.Arguments);
        Assert.Contains("a.prg", launch.Arguments);
    }

    private static string FakeCc65(string root)
    {
        var home = Path.Combine(root, "cc65");
        Directory.CreateDirectory(Path.Combine(home, "bin"));
        File.WriteAllText(Path.Combine(home, "bin", "cl65.exe"), "x");
        return home;
    }

    // ----------------------------------------------------------------------------------------- generator

    private static IReadOnlyList<DesignerControl> SmallForm(DesignerWidgetRegistry registry) =>
    [
        Cell(registry, "Menu", "pw-menubar", 0, 0, 40, 1).WithProperty("items", "File=New,Quit").WithEvent("OnSelect", "OnMenu"),
        Cell(registry, "Main", "pw-window", 4, 3, 30, 10, "Hello"),
        Cell(registry, "Name", "pw-input", 8, 5, 12, 1, "Bob").WithProperty("maxLength", "10"),
        Cell(registry, "Go", "pw-button", 8, 8, 8, 1, "Go").WithEvent("OnClick", "OnGo"),
        Cell(registry, "Opt", "pw-checkbox", 20, 8, 10, 1, "Opt").WithProperty("checked", "true"),
    ];

    [Fact]
    public void GeneratorProducesGoldenFormSource()
    {
        var registry = PetwinWidgetCatalog.CreateRegistry();
        var generated = PetwinCodeGenerator.Generate(Profile("c64-pal"), SmallForm(registry), registry);
        var expected = """
            /* Generated by ClassicMacStudio from the form designer. Do not edit; changes are overwritten. */
            #include "petwin.h"
            #include "user_events.h"
            #include "petwin_form.h"

            static const char *const pwf_mi_0_0[] = { "New", "Quit" };
            static const char *const pwf_items_0[] = { "File" };
            static const pw_menu pwf_menus_0[] = { { pwf_mi_0_0, 2 } };
            static char pwf_buf_1[11] = "Bob";
            pw_widget pwf_desktop_w[] =
            {
                PW_W(PW_K_MENUBAR, 0, 0, 40, 1, 0, PW_PAGE_ALL, 0, 0, 0, 0, 0, 0, pwf_items_0, 1, 0, 0, 0, pwf_menus_0, OnMenu)
            };
            pw_win pwf_desktop = { 0, 0, 40, 25, PW_FRAME_NONE, PW_WF_BASE, PW_R_DESKTOP, 0, pwf_desktop_w, 1, 0, 0, 0, 0 };

            pw_widget pwf_Main_w[] =
            {
                PW_W(PW_K_INPUT, 8, 5, 12, 1, 0, PW_PAGE_ALL, 0, 0, 0, 0, 0, 0, 0, 0, 0, pwf_buf_1, 10, 0, 0),
                PW_W(PW_K_BUTTON, 8, 8, 8, 1, 0, PW_PAGE_ALL, 0, 0, "Go", 0, 0, 0, 0, 0, 0, 0, 0, 0, OnGo),
                PW_W(PW_K_CHECK, 20, 8, 10, 1, PW_F_CHECKED, PW_PAGE_ALL, 0, 0, "Opt", 0, 0, 0, 0, 0, 0, 0, 0, 0, 0)
            };
            pw_win pwf_Main = { 4, 3, 30, 10, 1, PW_WF_SHADOW, PW_R_WINDOW, "Hello", pwf_Main_w, 3, 0, 0, 0, 0 };

            void petwin_form_run(void)
            {
                pw_init(PETWIN_MODE, PETWIN_CHARSET);
                pw_win_show(&pwf_desktop);
                pw_win_show(&pwf_Main);
                user_app_init();
                pw_idle = user_app_poll;
                pw_run();
                user_app_shutdown();
                pw_done();
            }

            """.ReplaceLineEndings("\n");
        Assert.Equal(expected, generated.FormSource.ReplaceLineEndings("\n"));
        Assert.Equal(["OnGo", "OnMenu"], generated.Handlers);
        Assert.Contains("#define pwf_Go (pwf_Main_w[1])", generated.FormHeader);
        Assert.Contains("#define PETWIN_MODE PW_MODE_40", generated.FormHeader);
        Assert.Contains("void OnGo(void);", generated.UserEventsHeader);
        Assert.Contains("void OnGo(void)\n{", generated.UserEventsSource.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void EightyColumnProfilesGenerateTheEightyColumnMode()
    {
        var registry = PetwinWidgetCatalog.CreateRegistry();
        var form = new[] { Cell(registry, "Wide", "pw-status", 0, 24, 80, 1, "x") };
        var generated = PetwinCodeGenerator.Generate(Profile(C128Native.Vdc80), form, registry);
        Assert.Contains("#define PETWIN_MODE PW_MODE_80", generated.FormHeader);
        Assert.Throws<ArgumentException>(() => PetwinCodeGenerator.Generate(Profile("c64-pal"), form, registry));
    }

    [Fact]
    public void GeneratorRejectsDuplicateAndInvalidIdsAndAssignsWidgetsToTheTopmostWindow()
    {
        var registry = PetwinWidgetCatalog.CreateRegistry();
        var one = Cell(registry, "A", "pw-button", 1, 1, 4, 1, "a");
        Assert.Throws<ArgumentException>(() => PetwinCodeGenerator.Generate(Profile("c64-pal"), [one, one], registry));
        Assert.Throws<ArgumentException>(() =>
            PetwinCodeGenerator.Generate(Profile("c64-pal"), [Cell(registry, "1bad", "pw-button", 1, 1, 4, 1, "a")], registry));
        var generated = PetwinCodeGenerator.Generate(Profile("c64-pal"),
        [
            Cell(registry, "Low", "pw-window", 2, 2, 30, 15, "Low"),
            Cell(registry, "High", "pw-window", 4, 4, 20, 8, "High"),
            Cell(registry, "Inside", "pw-button", 6, 6, 6, 1, "x"),
            Cell(registry, "Outside", "pw-button", 25, 14, 4, 1, "y"),
        ], registry);
        Assert.Contains("#define pwf_Inside (pwf_High_w[0])", generated.FormHeader);
        Assert.Contains("#define pwf_Outside (pwf_Low_w[0])", generated.FormHeader);
    }

    [Fact]
    public void EveryWidgetGeneratesCodeAndEveryDefaultControlRendersCells()
    {
        var registry = PetwinWidgetCatalog.CreateRegistry();
        foreach (var descriptor in PetwinWidgetCatalog.Descriptors)
        {
            var control = registry.CreateControl("W", descriptor.Definition.Id, 0, 0);
            var generated = PetwinCodeGenerator.Generate(Profile("c64-pal"), [control], registry);
            Assert.Contains("petwin_form_run", generated.FormSource);
            var grid = PetwinCellRenderer.Render(control);
            Assert.Equal((int)(control.Width / 8), grid.Cols);
            Assert.Equal((int)(control.Height / 8), grid.Rows);
            Assert.Contains(grid.Cells, cell => cell.Code != 0 || cell.Colour != 0);
        }
    }

    [Fact]
    public void CellRendererMatchesTheLibraryLayout()
    {
        var registry = PetwinWidgetCatalog.CreateRegistry();
        var window = Cell(registry, "W", "pw-window", 0, 0, 12, 4, "Hi");
        var text = PetwinCellRenderer.Render(window).ToText().Split(Environment.NewLine);
        Assert.StartsWith("## HI #", text[0]);
        var button = Cell(registry, "B", "pw-button", 0, 0, 8, 1, "OK");
        Assert.Equal("   OK   ", PetwinCellRenderer.Render(button).ToText().TrimEnd('\r', '\n'));
        var bar = Cell(registry, "P", "pw-progress", 0, 0, 10, 1).WithProperty("value", "50");
        var grid = PetwinCellRenderer.Render(bar);
        Assert.Equal(0x20, grid[0, 0].Code);
        Assert.Equal(0x66, grid[9, 0].Code);
    }

    // ----------------------------------------------------------------------------------------- sample project and files

    [Fact]
    public void TheFormTemplateCreatesAWorkingProjectAndWritesIdempotentSources()
    {
        var platform = SourceRetroPlatform.CreateCommodore64();
        foreach (var profileId in new[] { "c64-pal", C128Native.Vdc80, C128Native.Vic40 })
        {
            var profile = platform.TargetProfiles.Single(item => item.Id == profileId);
            var output = platform.CreateProject("petwin-form", "Demo", profile);
            Assert.NotEmpty(output.Project.Controls);
            Assert.Contains("petwin_form_run", output.SourceFiles["main.c"]);
            var directory = Path.Combine(Path.GetTempPath(), "pw-proj-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(Path.Combine(directory, "src"));
                foreach (var (fileName, content) in output.SourceFiles) File.WriteAllText(Path.Combine(directory, "src", fileName), content);
                var written = platform.WriteGeneratedSources(output.Project, directory);
                Assert.Contains("petwin_form.c", written);
                Assert.Contains("petwin.c", written);
                Assert.True(File.Exists(Path.Combine(directory, "src", "user_events.c")));
                Assert.Empty(platform.WriteGeneratedSources(output.Project, directory));   // idempotent
                var userEvents = Path.Combine(directory, "src", "user_events.c");
                File.AppendAllText(userEvents, "/* mine */\n");
                platform.WriteGeneratedSources(output.Project, directory);
                Assert.Contains("/* mine */", File.ReadAllText(userEvents));                // never overwritten
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }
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

    private static (int ExitCode, string Output) Run(Cc65Toolchain cc65, string workingDirectory, params string[] arguments)
    {
        var start = new ProcessStartInfo(cc65.CreateBuild("c64", [], "x", workingDirectory).FileName)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.Environment["CC65_HOME"] = cc65.Home;
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output);
    }

    [Theory]
    [InlineData("c64-pal")]
    [InlineData(C128Native.Vdc80)]
    public void EveryWidgetCompilesWithCc65WhenInstalled(string profileId)
    {
        if (FindCc65() is not { } cc65)
        {
            return;
        }

        var target = C128Native.IsNative(profileId) ? "c128" : "c64";
        var registry = PetwinWidgetCatalog.CreateRegistry();
        var directory = Path.Combine(Path.GetTempPath(), "pw-cc-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            foreach (var name in PetwinRuntime.FileNames)
            {
                File.WriteAllText(Path.Combine(directory, name), PetwinRuntime.Read(name));
            }

            var library = Run(cc65, directory, "-t", target, "-O", "-c", "-o", "petwin.o", "petwin.c");
            Assert.True(library.ExitCode == 0, library.Output);
            foreach (var descriptor in PetwinWidgetCatalog.Descriptors)
            {
                var control = registry.CreateControl("W", descriptor.Definition.Id, 0, 0);
                if (descriptor.EventId is { } eventId)
                {
                    control = control.WithEvent(eventId, "OnWidget");
                }

                var generated = PetwinCodeGenerator.Generate(Profile(profileId), [control], registry);
                File.WriteAllText(Path.Combine(directory, "petwin_form.c"), generated.FormSource);
                File.WriteAllText(Path.Combine(directory, "petwin_form.h"), generated.FormHeader);
                File.WriteAllText(Path.Combine(directory, "user_events.h"), generated.UserEventsHeader);
                File.WriteAllText(Path.Combine(directory, "user_events.c"), generated.UserEventsSource);
                var form = Run(cc65, directory, "-t", target, "-O", "-c", "-o", "form.o", "petwin_form.c");
                Assert.True(form.ExitCode == 0, descriptor.Definition.Id + ": " + form.Output);
                Assert.DoesNotContain("Warning", form.Output);
            }
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void TheSampleFormBuildsAndLinksForC64AndC128WhenCc65IsInstalled()
    {
        if (FindCc65() is not { } cc65)
        {
            return;
        }

        var platform = SourceRetroPlatform.CreateCommodore64();
        foreach (var profileId in new[] { "c64-pal", C128Native.Vdc80, C128Native.Vic40 })
        {
            var profile = platform.TargetProfiles.Single(item => item.Id == profileId);
            var output = platform.CreateProject("petwin-form", "Demo", profile);
            var directory = Path.Combine(Path.GetTempPath(), "pw-link-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(directory, "src"));
            try
            {
                File.WriteAllText(Path.Combine(directory, "src", "main.c"), output.SourceFiles["main.c"]);
                platform.WriteGeneratedSources(output.Project, directory);
                var plan = SourceBuildPlan.Create("c64", profileId, "Demo", directory, directory, name => name == "CC65_HOME" ? cc65.Home : null);
                Assert.True(plan.CanBuild, string.Join(";", plan.Missing));
                Directory.CreateDirectory(Path.Combine(directory, "build"));
                var step = plan.Steps[0];
                var result = Run(cc65, directory, step.Arguments.ToArray());
                Assert.True(result.ExitCode == 0, result.Output);
                Assert.True(File.Exists(plan.ProgramPath));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }
    }
}
