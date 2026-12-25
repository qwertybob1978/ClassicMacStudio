using System.Diagnostics;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests;

/// <summary>The Sega Master System and Game Gear: templates, build plan, cartridge and EPROM files, editors and runner.</summary>
public sealed class SegaPlatformTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("cms-sega-");

    public void Dispose() => _root.Delete(recursive: true);

    public static TheoryData<string, string> Templates
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var (platform, games) in new[] { (Sega.SmsId, Sega.SmsGames), (Sega.GameGearId, Sega.GameGearGames) })
            {
                data.Add(platform, Sega.TextTemplateId);
                foreach (var game in games) data.Add(platform, game + "+gfx");
            }

            return data;
        }
    }

    private static string ProfileId(string platform) => platform == Sega.SmsId ? Sega.SmsNtsc : Sega.GameGearProfile;

    private static MacTargetProfile Profile(string id) => TargetProfileCatalog.Find(id)!;

    private string CreateProject(string platform, string template)
    {
        var directory = Path.Combine(_root.FullName, platform + "-" + template.Replace('+', '-'));
        GameWorkspace.CreateProject(DesignerPlatforms.For(platform), template, Profile(ProfileId(platform)), Path.Combine(directory, "Hello.cmideproj"));
        return directory;
    }

    [Theory]
    [InlineData(Sega.SmsId)]
    [InlineData(Sega.GameGearId)]
    public void TheWizardOffersTheTextProgramAndOnlyTheGamesThatFit(string platform)
    {
        var catalog = RetroPlatformCatalog.CreateDefault();
        var wizard = new NewProjectWizardModel(catalog);
        wizard.SelectPlatform(platform);
        wizard.SelectHardware(ProfileId(platform));

        Assert.NotEmpty(catalog.Get(platform).GetSoftwareTypes(wizard.Hardware!));
        Assert.True(Sega.Offers(platform, Sega.TextTemplateId));
        Assert.False(Sega.Offers(platform, "spreadsheet"));
        Assert.DoesNotContain("cellar-chase", Sega.GameGearGames);
    }

    [Theory]
    [MemberData(nameof(Templates))]
    public void AProjectHasAnEditablePalette(string platform, string template)
    {
        var directory = CreateProject(platform, template);
        var source = GameWorkspace.ResolveSourceFolder(directory, "src");
        if (template == Sega.TextTemplateId) return;

        Assert.True(File.Exists(Path.Combine(directory, source, "retro_gfx_sega.c")));
        Assert.NotNull(GameWorkspace.FindData(directory, source, SegaArt.PaletteFile));
        Assert.Contains(EditorIds.Palette, ClassicGameAssets.CompiledEditors(directory, source)!);
        ClassicGameAssets.Refresh(directory, source, platform);
        Assert.Contains("sega_game_palette", File.ReadAllText(Path.Combine(directory, source, SegaArt.HeaderFile)), StringComparison.Ordinal);
    }

    [Fact]
    public void TheBuildPlanReportsAMissingCompiler()
    {
        var directory = CreateProject(Sega.SmsId, Sega.TextTemplateId);

        var plan = SourceBuildPlan.Create(Sega.SmsId, Sega.SmsNtsc, "Hello", directory, directory, _ => null);

        Assert.False(plan.CanBuild);
        Assert.EndsWith(".sms", plan.ProgramPath);
    }

    [Fact]
    public void TheEditorExportIsFourBitPlanesPerTile()
    {
        var tile = new IndexedBitmap(8, 8, 16);
        tile.Set(0, 0, 5);
        tile.Set(7, 1, 15);

        var pattern = SegaTileExporters.Tile(tile);

        Assert.Equal(32, pattern.Length);
        Assert.Equal([0x80, 0, 0x80, 0], pattern[..4]);
        Assert.Equal([1, 1, 1, 1], pattern[4..8]);
        Assert.Contains("x_tiles", SegaTileExporters.TilesC("x", [new IndexedBitmap(16, 16, 16)]), StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => SegaTileExporters.TilesC("x", [new IndexedBitmap(12, 8, 16)]));
    }

    [Theory]
    [InlineData(Sega.SmsId)]
    [InlineData(Sega.GameGearId)]
    public void MesenRunsTheCartridge(string platform)
    {
        var runner = Assert.IsType<MesenRunner>(EmulatorRunners.For(Profile(ProfileId(platform))));

        var launch = runner.CreateLaunch("Mesen.exe", new EmulatorRunRequest("p", "a.sms", Profile(ProfileId(platform))));

        Assert.Equal(["a.sms"], launch.Arguments);
        Assert.True(Core.Sound.SoundEditorAvailability.IsVisible(platform));
        Assert.Equal("sn76489", Assert.Single(Core.Sound.SoundChips.For(platform)).Id);
    }

    /// <summary>
    /// Builds with the installed Z88DK and checks the cartridge image; skips when it is not installed. Only a few
    /// templates: the optimising compiler takes about half a minute a game.
    /// </summary>
    [Theory]
    [InlineData(Sega.SmsId, Sega.TextTemplateId)]
    [InlineData(Sega.GameGearId, Sega.TextTemplateId)]
    [InlineData(Sega.SmsId, "cellar-chase+gfx")]
    [InlineData(Sega.GameGearId, "depot-shift+gfx")]
    public void RepresentativeTemplatesBuildWithTheRealToolchain(string platform, string template)
    {
        var directory = CreateProject(platform, template);
        var plan = SourceBuildPlan.Create(platform, ProfileId(platform), "Hello", directory, directory,
            name => Environment.GetEnvironmentVariable(name));
        if (!plan.CanBuild)
        {
            return; // Z88DK is not installed on this machine
        }

        Directory.CreateDirectory(Path.Combine(directory, "build"));
        foreach (var file in plan.Files) File.WriteAllText(file.Path, file.Content);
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
            var output = process.StandardOutput.ReadToEndAsync();
            Assert.True(process.WaitForExit(TimeSpan.FromMinutes(4)), "The compiler did not finish.");
            Assert.True(process.ExitCode == 0, output.Result + errors.Result);
        }

        foreach (var action in plan.PostSteps ?? []) action();

        var rom = File.ReadAllBytes(plan.ProgramPath);
        Assert.Equal(template == Sega.TextTemplateId ? 49152 : 32768, rom.Length);
        Assert.Equal("TMR SEGA"u8.ToArray(), rom[0x7FF0..0x7FF8]);
        Assert.Equal(platform == Sega.SmsId ? 0x4C : 0x6C, rom[0x7FFF]);
        Assert.True(File.Exists(Path.Combine(directory, "build", "eprom", "programming-manifest.json")));
    }
}
