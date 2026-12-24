using System.Diagnostics;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests;

/// <summary>The MSX1 and MSX2 platform: profiles, build plan, disk image, emulator launch and editor exports.</summary>
public sealed class MsxPlatformTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("cms-msx-");

    public void Dispose() => _root.Delete(recursive: true);

    public static TheoryData<string> Profiles => new() { "msx1", "msx1-disk", "msx2", "msx2-disk" };

    private static MacTargetProfile Profile(string id) => TargetProfileCatalog.Find(id)!;

    private SourceBuildPlan CreateProject(string profileId, Func<string, string?> environment, string template = "text-screen")
    {
        GameWorkspace.CreateProject(DesignerPlatforms.For("msx"), template, Profile(profileId), Path.Combine(_root.FullName, "Hello.cmideproj"));
        return SourceBuildPlan.Create("msx", profileId, "Hello", _root.FullName, _root.FullName, environment);
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ClassicMacIde.slnx")))
        {
            directory = directory.Parent;
        }

        return directory!.FullName;
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void TheWizardOffersTemplatesForEveryProfile(string profileId)
    {
        var catalog = RetroPlatformCatalog.CreateDefault();
        var wizard = new NewProjectWizardModel(catalog);
        wizard.SelectPlatform("msx");
        wizard.SelectHardware(profileId);

        Assert.NotEmpty(catalog.Get("msx").GetSoftwareTypes(wizard.Hardware!));
        Assert.Equal("msx", Profile(profileId).PlatformId);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void TheBuildPlanReportsAMissingCompiler(string profileId)
    {
        var plan = CreateProject(profileId, _ => null);

        Assert.False(plan.CanBuild);
        Assert.Contains(plan.Missing, item => item.StartsWith("Z88DK", StringComparison.Ordinal));
        Assert.EndsWith(Msx.IsDisk(profileId) ? ".com" : ".rom", plan.ProgramPath);
    }

    [Fact]
    public void TheDiskImageHoldsTheProgramAnAutoexecAndOnlyTheOwnersSystemFiles()
    {
        var image = MsxDisk.Create("my game", [1, 2, 3]);

        Assert.Equal(737280, image.Length);
        Assert.Equal([0xEB, 0xFE, 0x90], image[..3]);
        Assert.Equal(0xC9, image[0x1E]);
        var text = System.Text.Encoding.Latin1.GetString(image);
        Assert.Contains("MYGAME  COM", text);
        Assert.Contains("AUTOEXECBAT", text);
        Assert.DoesNotContain("MSXDOS  SYS", text);
        Assert.Empty(MsxDisk.ReadSystemFiles(_root.FullName));
        Assert.Equal(368640, MsxDisk.Create("x", [1], doubleSided: false).Length);
    }

    [Fact]
    public void TheIdeSettingsHoldTheEmulatorFolderSystemFilesAndMachine()
    {
        var settings = new Dictionary<string, string> { ["openmsx-machine"] = "Philips_NMS_8250" };

        Assert.Equal("Philips_NMS_8250", new ToolDirectoryResolver(settings, _ => null).Environment("OPENMSX_MACHINE"));
        Assert.All(["openmsx", "msxdos", "openmsx-machine"], id => Assert.Equal("MSX", ToolDirectoryCatalog.Find(id)!.Group));
    }

    [Theory]
    [InlineData("msx1", null, "C-BIOS_MSX1_EU")]
    [InlineData("msx2", null, "C-BIOS_MSX2_EU")]
    [InlineData("msx2-disk", "Philips_NMS_8250", "Philips_NMS_8250")]
    public void OpenMsxGetsTheMachineOfTheProfile(string profileId, string? configured, string machine) =>
        Assert.Equal(machine, OpenMsxRunner.MachineFor(profileId, configured));

    [Fact]
    public void OpenMsxRunsACartridgeInAPlainWindow()
    {
        var runner = Assert.IsType<OpenMsxRunner>(EmulatorRunners.For(Profile("msx1")));

        var launch = runner.CreateLaunch("openmsx.exe", new EmulatorRunRequest("p", "a.rom", Profile("msx1")));

        Assert.Equal(["-carta", "a.rom"], launch.Arguments.TakeLast(2));
        Assert.Contains("set fullscreen false; set scale_factor 2", launch.Arguments);
    }

    [Theory]
    [InlineData("msx1")]
    [InlineData("msx2")]
    public void GameProjectsShowTheSpriteAndTileEditorsAndNoPaletteChoice(string profileId)
    {
        var layout = EditorLayouts.Defaults("msx", ProjectKind.Game, GameProfile.Platform, profileId);

        Assert.True(layout.Sprites && layout.Tiles && layout.Tests);
        Assert.False(layout.Designer);
        Assert.Equal(PaletteKind.Fixed, PaletteCapabilities.For("msx").Kind);
        Assert.Empty(EditorLayouts.Resolve("msx", ProjectKind.SourceApplication, null,
            new EditorPrefs([EditorIds.Designer, EditorIds.Flow], []), profileId).Ids);
    }

    [Fact]
    public void TheSpriteExportsFollowTheVdpLimits()
    {
        var sprite = new IndexedBitmap(16, 16, 16);
        sprite.Set(0, 0, 15);
        sprite.Set(15, 1, 8);
        Assert.Throws<ArgumentException>(() => MsxSpriteExporters.Msx1Sprite(sprite));
        var (pattern, lines) = MsxSpriteExporters.Msx2Sprite(sprite);
        Assert.Equal(0x80, pattern[0]);
        Assert.Equal(0x01, pattern[17]);
        Assert.Equal([15, 8], lines[..2]);
        sprite.Set(1, 0, 8);
        Assert.Throws<ArgumentException>(() => MsxSpriteExporters.Msx2Sprite(sprite));
    }

    [Fact]
    public void TheTileExportsFollowTheScreenModes()
    {
        var tile = new IndexedBitmap(8, 8, 16);
        for (var y = 0; y < 8; y++)
        for (var x = 0; x < 8; x++)
        {
            tile.Set(x, y, (byte)(x < 4 ? 4 : 11));
        }

        var (pattern, colours) = MsxSpriteExporters.Screen2Tile(tile);
        Assert.Equal(0x0F, pattern[0]);
        Assert.Equal(0xB4, colours[0]);
        Assert.Equal([0x44, 0x44, 0xBB, 0xBB], MsxSpriteExporters.Screen5Tile(tile)[..4]);
        tile.Set(0, 0, 2);
        Assert.Throws<ArgumentException>(() => MsxSpriteExporters.Screen2Tile(tile));
    }

    /// <summary>Builds every profile with the installed compiler and checks the file format; skips what is not installed.</summary>
    [Theory]
    [MemberData(nameof(Profiles))]
    public void TheTemplateBuildsWithTheRealToolchain(string profileId) => Build(profileId, "text-screen");

    [Theory]
    [InlineData("msx1-disk", "spreadsheet")]
    [InlineData("msx2-disk", "spreadsheet")]
    [InlineData("msx1-disk", "word-processor")]
    [InlineData("msx2-disk", "word-processor")]
    [InlineData("msx1", "cellar-chase+gfx")]
    [InlineData("msx2", "cellar-chase+gfx")]
    [InlineData("msx2", "touchline-football")]
    public void TheGamesAndApplicationsBuildWithTheRealToolchain(string profileId, string templateId) => Build(profileId, templateId);

    private void Build(string profileId, string templateId)
    {
        Func<string, string?> environment = name => Environment.GetEnvironmentVariable(name);
        var plan = CreateProject(profileId, environment, templateId);
        if (!plan.CanBuild)
        {
            plan = SourceBuildPlan.Create("msx", profileId, "Hello", _root.FullName, RepositoryRoot(), environment);
        }

        if (!plan.CanBuild)
        {
            return; // the compiler is not installed on this machine
        }

        Directory.CreateDirectory(Path.Combine(_root.FullName, "build"));
        foreach (var file in plan.Files)
        {
            File.WriteAllText(file.Path, file.Content);
        }

        foreach (var step in plan.Steps)
        {
            var start = new ProcessStartInfo(step.FileName)
            {
                WorkingDirectory = step.WorkingDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            foreach (var argument in step.Arguments) start.ArgumentList.Add(argument);
            foreach (var (key, value) in step.Environment!) start.Environment[key] = value;
            using var process = Process.Start(start)!;
            var errors = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, output + errors.Result);
        }

        foreach (var action in plan.PostSteps ?? [])
        {
            action();
        }

        var data = File.ReadAllBytes(plan.ProgramPath);
        if (Msx.IsDisk(profileId))
        {
            Assert.True(File.Exists(Path.ChangeExtension(plan.ProgramPath, ".dsk")));
        }
        else
        {
            Assert.Equal("AB"u8.ToArray(), data[..2]); // cartridge header
            Assert.True(data.Length is 16384 or 32768, $"{data.Length} bytes");
        }
    }
}
