using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Toolchains;
using ClassicMacIde.Core.Platforms.Ultimate;
using Xunit;

namespace ClassicMacIde.Core.Tests.Ultimate;

public sealed class UltimatePlatformTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "c64u-" + Guid.NewGuid().ToString("N"));

    public UltimatePlatformTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private void Touch(params string[] parts)
    {
        var path = Path.Combine([_root, .. parts]);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "x");
    }

    [Fact]
    public void TheCatalogListsThePlatformWithItsThreeHardwareProfiles()
    {
        var platform = RetroPlatformCatalog.CreateDefault().Get("c64u");
        Assert.Equal("Commodore 64 Ultimate", platform.DisplayName);
        Assert.Equal(["c64u-u64", "c64u-elite2", "c64u-stock"],
            platform.Versions.SelectMany(version => version.Hardware).Select(hardware => hardware.Id).ToArray());
        Assert.All(platform.Versions.SelectMany(version => version.Hardware), hardware => Assert.True(hardware.CanBuildAndRun));
        var designer = DesignerPlatforms.For("c64u");
        Assert.All(designer.TargetProfiles, profile => Assert.Equal("c64u", profile.PlatformId));
        Assert.Equal(["c64u-u64", "c64u-elite2", "c64u-stock"], designer.TargetProfiles.Select(profile => profile.Id).ToArray());
        Assert.Contains("c64u", PlatformRelevance.PlatformIds);
        Assert.Contains("c64u", ExampleGames.PlatformIds);
    }

    [Fact]
    public void TheWizardWalksThePlatformToAGameAndCreatesAC64uProject()
    {
        var wizard = new NewProjectWizardModel(RetroPlatformCatalog.CreateDefault());
        wizard.SelectPlatform("c64u");
        wizard.SelectVersion("c64u-firmware");
        wizard.SelectHardware("c64u-elite2");
        wizard.SelectSoftwareType(RetroSoftwareType.Game);
        wizard.SelectTemplate("portable-puzzle");
        var selection = wizard.GetSelection();
        var designer = (IDesignerPlatform)selection.Platform;
        var profile = designer.TargetProfiles.Single(item => item.Id == selection.Hardware.Id);
        var output = designer.CreateProject(selection.Template.Id, "Puzzle", profile);
        Assert.Equal("c64u", output.Project.PlatformId);
        Assert.Equal("c64u-elite2", output.Project.TargetProfileId);
        Assert.Contains("main.c", output.SourceFiles.Keys);
        foreach (var module in UltimateRuntime.Modules)
        {
            Assert.Contains(module + ".h", output.SourceFiles.Keys);
            Assert.Contains(module + ".c", output.SourceFiles.Keys);
        }
    }

    [Fact]
    public void EditorsAndPaletteEqualThoseOfTheC64()
    {
        Assert.Equal(PlatformEditors.For("c64"), PlatformEditors.For("c64u"));
        Assert.Equal(ClassicMacIde.Core.Assets.PaletteCapabilities.For("c64"), ClassicMacIde.Core.Assets.PaletteCapabilities.For("c64u"));
        Assert.Equal(EditorLayouts.Capabilities("c64"), EditorLayouts.Capabilities("c64u"));
        foreach (var hardware in new[] { "c64u-u64", "c64u-elite2", "c64u-stock" })
        {
            foreach (var profile in GameProfile.All)
            {
                Assert.Equal(
                    EditorLayouts.Defaults("c64", ProjectKind.Game, profile, "c64-pal"),
                    EditorLayouts.Defaults("c64u", ProjectKind.Game, profile, hardware));
            }

            Assert.Equal(
                EditorLayouts.Defaults("c64", ProjectKind.Application, null),
                EditorLayouts.Defaults("c64u", ProjectKind.Application, null, hardware));
        }
    }

    [Fact]
    public void MacOnlyItemsAreHiddenAndRunOnHardwareShowsOnlyForTheUltimate()
    {
        foreach (var command in PlatformRelevance.MacOnly)
        {
            Assert.Equal(PlatformCommandState.Hidden, PlatformRelevance.StateOf("c64u", command));
        }

        Assert.Equal(PlatformCommandState.Shown, PlatformRelevance.StateOf("c64u", PlatformCommand.BuildAndRun));
        Assert.Equal(PlatformCommandState.Shown, PlatformRelevance.StateOf("c64u", PlatformCommand.TargetProfile));
        Assert.Equal(PlatformCommandState.Shown, PlatformRelevance.StateOf("c64u", PlatformCommand.RunOnHardware));
        foreach (var id in PlatformRelevance.PlatformIds.Where(id => id != "c64u"))
        {
            Assert.Equal(PlatformCommandState.Hidden, PlatformRelevance.StateOf(id, PlatformCommand.RunOnHardware));
        }

        Assert.Equal(PlatformCommandState.Hidden, PlatformRelevance.StateOf(null, PlatformCommand.RunOnHardware));
    }

    [Fact]
    public void EveryGameOfferedOnTheC64IsOfferedOnTheUltimateProfiles()
    {
        var c64 = ExampleGames.For("c64", "c64-pal").Select(example => example.TemplateId).ToArray();
        Assert.NotEmpty(c64);
        foreach (var hardware in new[] { "c64u-u64", "c64u-elite2", "c64u-stock" })
        {
            Assert.Equal(c64.OrderBy(id => id), ExampleGames.For("c64u", hardware).Select(example => example.TemplateId).OrderBy(id => id));
        }

        var wizard = RetroPlatformCatalog.CreateDefault();
        var c64Platform = wizard.Get("c64");
        var ultimate = wizard.Get("c64u");
        var c64Games = c64Platform.GetTemplates(c64Platform.Versions[0], c64Platform.Versions[0].Hardware[0], RetroSoftwareType.Game).Select(t => t.Id).OrderBy(id => id);
        var u64 = ultimate.Versions[0].Hardware[0];
        // The large tile Mars Conquest is the Ultimate's own edition.
        Assert.Equal(c64Games, ultimate.GetTemplates(ultimate.Versions[0], u64, RetroSoftwareType.Game).Select(t => t.Id)
            .Where(id => id != MarsProjectAssets.LargeTemplateId).OrderBy(id => id));
        var c64Apps = c64Platform.GetTemplates(c64Platform.Versions[0], c64Platform.Versions[0].Hardware[0], RetroSoftwareType.Desktop).Select(t => t.Id).OrderBy(id => id);
        Assert.Equal(c64Apps, ultimate.GetTemplates(ultimate.Versions[0], u64, RetroSoftwareType.Desktop).Select(t => t.Id).OrderBy(id => id));
        Assert.Contains("word-processor", c64Apps);
    }

    [Theory]
    [InlineData("harbor-management+gfx")]
    [InlineData("portable-puzzle")]
    public void FitsFollowsTheC64(string template)
    {
        Assert.Equal(PortableGameTemplate.Fits(template, "c64", "c64-pal"), PortableGameTemplate.Fits(template, "c64u", "c64u-u64"));
        Assert.Equal(PortableGameTemplate.GraphicsBackend("c64"), PortableGameTemplate.GraphicsBackend("c64u"));
    }

    [Fact]
    public void FitsEqualsTheC64ForEveryTemplate()
    {
        foreach (var template in PortableGameTemplate.GraphicsTemplatesFor("c64", "c64-pal").Concat(PortableGameTemplate.GraphicsTemplatesFor("c64u", "c64u-u64")))
        {
            Assert.Equal(PortableGameTemplate.Fits(template.Id, "c64"), PortableGameTemplate.Fits(template.Id, "c64u"));
        }

        Assert.Equal(
            PortableGameTemplate.GraphicsTemplatesFor("c64", "c64-pal").Select(t => t.Id),
            PortableGameTemplate.GraphicsTemplatesFor("c64u", "c64u-u64").Select(t => t.Id));
    }

    [Theory]
    [InlineData("c64u-u64", false)]
    [InlineData("c64u-elite2", true)]
    [InlineData("c64u-stock", false)]
    public void TheBuildReusesTheC64BuilderWithTheUltimateDefines(string profile, bool elite)
    {
        Touch(".local-tools", "cc65", "bin", "cl65.exe");
        Touch("src", "main.c");
        var plan = SourceBuildPlan.Create("c64u", profile, "Game", _root, _root, _ => null);
        Assert.True(plan.CanBuild, string.Join(";", plan.Missing));
        var step = plan.Steps.Single();
        Assert.Equal(["-t", "c64"], step.Arguments.Take(2).ToArray());
        Assert.Contains("-DC64U=1", step.Arguments);
        Assert.Equal(elite, step.Arguments.Contains("-DU64_BOARD_ELITE2=1"));
        Assert.EndsWith("game.prg", plan.ProgramPath);
        Assert.Equal("c64u", plan.RunnerPlatformId);

        var c64 = SourceBuildPlan.Create("c64", "c64-pal", "Game", _root, _root, _ => null);
        Assert.DoesNotContain("-DC64U=1", c64.Steps.Single().Arguments);
    }

    [Fact]
    public void OnlyTheRuntimeModulesTheProgramIncludesAreCompiled()
    {
        Touch(".local-tools", "cc65", "bin", "cl65.exe");
        foreach (var (name, content) in UltimateRuntime.Files())
        {
            Directory.CreateDirectory(Path.Combine(_root, "src"));
            File.WriteAllText(Path.Combine(_root, "src", name), content);
        }

        File.WriteAllText(Path.Combine(_root, "src", "main.c"), "#include \"u64_overlay.h\"\nint main(void){ return overlay_loaded(); }\n");
        var plan = SourceBuildPlan.Create("c64u", "c64u-u64", "Game", _root, _root, _ => null);
        var compiled = plan.Steps.Single().Arguments.Where(arg => arg.EndsWith(".c", StringComparison.Ordinal)).Select(Path.GetFileName).ToArray();
        Assert.Equal(["main.c", "u64_bank.c", "u64_overlay.c", "u64_reu.c"], compiled.OrderBy(name => name, StringComparer.Ordinal));
    }

    [Fact]
    public void AShippedCartridgeBinaryGetsAnEasyFlashImageAndTheEmulatorStartsIt()
    {
        Touch(".local-tools", "cc65", "bin", "cl65.exe");
        Touch("src", "main.c");
        File.WriteAllBytes(Path.Combine(_root, "src", "cartridge.bin"), new byte[40000]);
        var plan = SourceBuildPlan.Create("c64u", "c64u-u64", "Game", _root, _root, _ => null);
        Assert.EndsWith("game.crt", plan.CartridgePath);
        Directory.CreateDirectory(Path.Combine(_root, "build"));
        foreach (var action in plan.PostSteps!)
        {
            action();
        }

        var image = CrtWriter.Read(File.ReadAllBytes(plan.CartridgePath!));
        Assert.Equal(CrtHardwareType.EasyFlash, image.HardwareType);
        Assert.Equal(1, image.SubType);
        Assert.Equal(3 * 2, image.Chips.Count); // 40000 bytes = 3 banks of 16 KB
    }

    [Fact]
    public void TheViceRunnerEmulatesTheReuAndStartsACartridgeWhenBuilt()
    {
        var runner = new ViceRunner("c64u");
        var profile = DesignerPlatforms.For("c64u").TargetProfiles.Single(item => item.Id == "c64u-u64");
        Assert.True(runner.Supports(profile));
        Assert.False(runner.Supports(DesignerPlatforms.For("c64").TargetProfiles[0]));
        Assert.False(new ViceRunner("c64").Supports(profile));
        Assert.Same(runner.GetType(), EmulatorRunners.For(profile)!.GetType());
        Assert.Equal("c64u", EmulatorRunners.For(profile)!.PlatformId);

        var launch = runner.CreateLaunch("x64sc.exe", new EmulatorRunRequest(_root, "game.prg", profile));
        Assert.Equal(["-default", "-reu", "-reusize", "16384", "-autostart", "game.prg"], launch.Arguments.ToArray());

        var crt = Path.Combine(_root, "game.crt");
        File.WriteAllBytes(crt, CrtWriter.SampleEasyFlash());
        var cart = runner.CreateLaunch("x64sc.exe", new EmulatorRunRequest(_root, "game.prg", profile, CartridgePath: crt));
        Assert.Equal(["-default", "-reu", "-reusize", "16384", "-cartcrt", crt], cart.Arguments.ToArray());

        var stock = DesignerPlatforms.For("c64u").TargetProfiles.Single(item => item.Id == "c64u-stock");
        Assert.DoesNotContain("-reu", runner.CreateLaunch("x64sc.exe", new EmulatorRunRequest(_root, "game.prg", stock)).Arguments);
    }

    [Fact]
    public void BoardTablesAndHelpersMatchTheDocumentation()
    {
        Assert.Equal(48, UltimateBoards.Mhz("u64", 15));
        Assert.Equal(64, UltimateBoards.Mhz("elite2", 15));
        Assert.Equal(8, UltimateBoards.Mhz("u64", 6));
        Assert.Equal(6, UltimateBoards.Mhz("elite2", 4));
        Assert.Equal(10, UltimateBoards.IndexFor("u64", 16));
        Assert.Equal(9, UltimateBoards.IndexFor("elite2", 16));
        Assert.Equal(6, UltimateBoards.IndexFor("u64", 9)); // 9 MHz does not exist: the next lower one (8)
        Assert.Equal(0, UltimateBoards.IndexFor("u64", 0));
        Assert.Equal(15, UltimateBoards.IndexFor("u64", 100));
        Assert.Equal("elite2", UltimateBoards.BoardOfProfile("c64u-elite2"));
        Assert.Equal("u64", UltimateBoards.BoardOfProfile("c64u-stock"));
        Assert.Equal(0x12ABCDu, UltimateBoards.ReuAddress24(0x12, 0xABCD));
    }

    [Fact]
    public void TheUltimateSettingsKeepNoPasswordAndAreNormalised()
    {
        var path = Path.Combine(_root, "settings.json");
        var store = new ClassicMacIdeSettingsStore(path);
        store.Save(new ClassicMacIdeSettings { UltimateAddress = " 192.168.1.64 ", UltimateBoard = "elite2", UltimateSpeedIndex = 99 });
        var text = File.ReadAllText(path);
        Assert.DoesNotContain("assword", text);
        var loaded = store.Load();
        Assert.Equal("192.168.1.64", loaded.UltimateAddress);
        Assert.Equal("elite2", loaded.UltimateBoard);
        Assert.Equal(15, loaded.UltimateSpeedIndex);
    }

    [Fact]
    public void TheWordProcessorAndSpreadsheetBuildSourcesAreTheC64Ones()
    {
        var platform = DesignerPlatforms.For("c64u");
        var profile = platform.TargetProfiles[0];
        var c64 = DesignerPlatforms.For("c64");
        foreach (var template in new[] { "word-processor", "spreadsheet" })
        {
            var u = platform.CreateProject(template, "App", profile);
            var c = c64.CreateProject(template, "App", c64.TargetProfiles[0]);
            Assert.Equal("c64u", u.Project.PlatformId);
            foreach (var (name, content) in c.SourceFiles)
            {
                Assert.Equal(content, u.SourceFiles[name]);
            }
        }
    }
}
