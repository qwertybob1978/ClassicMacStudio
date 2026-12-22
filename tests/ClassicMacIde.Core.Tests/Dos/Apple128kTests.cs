using System.Diagnostics;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Toolchains;
using Xunit;

namespace ClassicMacIde.Core.Tests.Dos;

/// <summary>The Apple IIe (enhanced), 128 KB + Language Card profile: catalog entry, game fit, build plan, link.</summary>
public sealed class Apple128kTests : IDisposable
{
    private const string Profile = AppleGraphics.Enhanced128Id;
    private static readonly string[] LargeGames = [PortableGameTemplate.CanyonBaseId, PortableGameTemplate.CryptBaseId, PortableGameTemplate.WatershedId];
    private readonly string _root = Path.Combine(Path.GetTempPath(), "a128-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void TheAppleIIPlatformListsTheProfileWithBuildAndRunSupport()
    {
        var platform = DesignerPlatforms.For("apple2");
        var profile = platform.TargetProfiles.Single(item => item.Id == Profile);
        Assert.Equal("apple2", profile.PlatformId);
        Assert.Equal(280, profile.ScreenWidth);
        var hardware = SourceRetroPlatform.CreateAppleII().Versions.SelectMany(version => version.Hardware).Single(item => item.Id == Profile);
        Assert.True(hardware.CanBuildAndRun);
        Assert.Equal(128, hardware.MemoryKilobytes);
        Assert.True(AppleGraphics.Is128K(Profile));
        Assert.False(AppleGraphics.Is128K("apple-iie"));
        Assert.False(AppleGraphics.Is128K(null));
    }

    [Fact]
    public void TheProfileRunsAsAnEnhancedIIeInAppleWin()
    {
        Assert.Equal("apple2ee", AppleGraphics.MachineForProfile(Profile).CommandLineModel);
        var runner = new AppleWinRunner();
        var profile = DesignerPlatforms.For("apple2").TargetProfiles.Single(item => item.Id == Profile);
        Assert.True(runner.Supports(profile));
        var launch = runner.CreateLaunch("AppleWin.exe", new EmulatorRunRequest(_root, Path.Combine(_root, "game.po"), profile, null));
        Assert.Equal(["-model", "apple2ee", "-d1", Path.Combine(_root, "game.po"), "-no-printscreen-dlg"], launch.Arguments);
    }

    [Fact]
    public void TheRacingGameIsNotOfferedOnTheAppleII()
    {
        var id = PortableGameTemplate.RaceId;
        Assert.False(PortableGameTemplate.Fits(id, "apple2", Profile));
        Assert.False(PortableGameTemplate.Fits(id, "apple2", "apple-iie"));
        Assert.DoesNotContain(PortableGameTemplate.GraphicsTemplatesFor("apple2", Profile), template => template.Id == id);
        Assert.DoesNotContain(ExampleGames.For("apple2", Profile), example => example.TemplateId == id);
        Assert.True(PortableGameTemplate.Fits(id, "c64"));
    }

    [Theory]
    [InlineData("canyon-strike")]
    [InlineData("torchlight-crypt")]
    [InlineData("watershed-strategy")]
    [InlineData("comet-courier")]
    public void TheLargeGamesAreOfferedOnlyWithTheExtraMemory(string baseId)
    {
        var id = baseId + PortableGameTemplate.GraphicsSuffix;
        Assert.True(PortableGameTemplate.Fits(id, "apple2", Profile));
        Assert.False(PortableGameTemplate.Fits(id, "apple2", "apple-iie"));
        Assert.False(PortableGameTemplate.Fits(id, "apple2"));
        Assert.Contains(PortableGameTemplate.GraphicsTemplatesFor("apple2", Profile), template => template.Id == id);
        Assert.DoesNotContain(PortableGameTemplate.GraphicsTemplatesFor("apple2", "apple-iie"), template => template.Id == id);
        Assert.Contains(ExampleGames.For("apple2", Profile), example => example.TemplateId == id);
        Assert.DoesNotContain(ExampleGames.For("apple2"), example => example.TemplateId == id);
        // other platforms are not affected
        Assert.True(PortableGameTemplate.Fits(id, "c64"));
    }

    [Fact]
    public void TheWizardOffersTheLargeGamesForTheProfileOnly()
    {
        var platform = SourceRetroPlatform.CreateAppleII();
        var version = platform.Versions.First(item => item.Hardware.Any(hardware => hardware.Id == Profile));
        var large = version.Hardware.Single(hardware => hardware.Id == Profile);
        var small = version.Hardware.Single(hardware => hardware.Id == "apple-iie");
        Assert.Contains(platform.GetTemplates(version, large, RetroSoftwareType.Game), template => template.Id == PortableGameTemplate.CryptId);
        Assert.DoesNotContain(platform.GetTemplates(version, small, RetroSoftwareType.Game), template => template.Id == PortableGameTemplate.CryptId);
    }

    [Fact]
    public void TheGraphicalProjectsOfTheProfileCarryTheAuxiliaryMemoryHeader()
    {
        var directory = Path.Combine(_root, "wp");
        ExampleGames.Create("apple2", PortableGameTemplate.CryptId, directory, Profile);
        var header = File.ReadAllText(Path.Combine(directory, "src", "retro_aux.h"));
        Assert.Contains("retro_aux_open", header);
        Assert.Contains("a2e_auxmem_emd", header);
        var plain = Path.Combine(_root, "plain");
        ExampleGames.Create("apple2", PortableGameTemplate.DepotGraphics.Id, plain);
        Assert.False(File.Exists(Path.Combine(plain, "src", "retro_aux.h")));
    }

    [Fact]
    public void TheLinkerConfigurationDefinesTheLanguageCardImageFile()
    {
        Assert.Contains("file = \"%O.lcx\"", Apple128k.LinkerConfig);
        Assert.Contains("start = __LCADDR__", Apple128k.LinkerConfig);
        Assert.Contains("__LCADDR__:    type = weak, value = $D400", Apple128k.LinkerConfig);
        Assert.Contains("LCX:      load = LCX", Apple128k.LinkerConfig);
        Assert.Equal("GAME.LCX", Apple128k.LanguageCardFile);
    }

    [Fact]
    public void ThePlanLinksTheEnhancedTargetWithTheCustomConfigurationAndPutsTheImageOnTheDisk()
    {
        var plan = PlanFor(PortableGameTemplate.CryptId, Profile, out var repository);
        if (!plan.CanBuild)
        {
            return;   // toolchain not installed on this machine
        }

        var compile = plan.Steps[0];
        Assert.Contains("apple2enh", compile.Arguments);
        var config = compile.Arguments[compile.Arguments.ToList().IndexOf("-C") + 1];
        Assert.EndsWith(Apple128k.ConfigFileName, config);
        Assert.Contains("-DRETRO_A2_LCX=1", compile.Arguments);
        Assert.DoesNotContain("--start-addr", compile.Arguments);
        Assert.Contains(plan.Files, file => file.Path == config && file.Content.Contains("%O.lcx"));
        Assert.Contains(plan.Steps, step => step.Arguments.Contains("GAME.LCX") && step.Arguments.Contains("-p") &&
                                            step.StdinFile!.EndsWith(".apple.lcx"));
        _ = repository;
    }

    [Fact]
    public void ThePlainAppleIIPlanIsUnchanged()
    {
        var plan = PlanFor(PortableGameTemplate.DepotGraphics.Id, "apple-iie", out _);
        if (!plan.CanBuild)
        {
            return;
        }

        var compile = plan.Steps[0];
        Assert.Contains("apple2", compile.Arguments);
        Assert.Contains("--start-addr", compile.Arguments);
        Assert.DoesNotContain("-C", compile.Arguments);
        Assert.DoesNotContain(plan.Steps, step => step.Arguments.Contains("GAME.LCX"));
    }

    [Theory]
    [InlineData("canyon-strike")]
    [InlineData("torchlight-crypt")]
    [InlineData("watershed-strategy")]
    public void TheLargeGamesLinkAndTheLanguageCardImageFitsTheCard(string baseId)
    {
        var plan = PlanFor(baseId + PortableGameTemplate.GraphicsSuffix, Profile, out _);
        if (!plan.CanBuild)
        {
            return;   // cc65 / AppleCommander / ProDOS template not installed
        }

        RunSteps(plan);
        var program = plan.ProgramPath[..^".po".Length] + ".apple";
        var size = new FileInfo(program).Length - 0x3A;   // minus the AppleSingle header
        Assert.True(size <= 0x9600 - 0x4000, $"{baseId}: program of {size} bytes does not fit below HIMEM");
        var image = new FileInfo(program + ".lcx");
        Assert.True(image.Exists && image.Length is > 0 and <= 0xC00, $"{baseId}: Language Card image of {image.Length} bytes");
        Assert.True(File.Exists(plan.ProgramPath));
    }

    [Fact]
    public void TheSameGamesDoNotLinkOnTheSixtyFourKilobyteTarget()
    {
        // Without the Language Card image the three games overflow the 21 KB program area (that is why they are hidden there).
        var plan = PlanFor(PortableGameTemplate.WatershedId + PortableGameTemplate.GraphicsSuffix, "apple-iie", out _);
        if (!plan.CanBuild)
        {
            return;
        }

        var failure = RunSteps(plan, expectFailure: true);
        Assert.Contains("overflow", failure, StringComparison.OrdinalIgnoreCase);
    }

    private SourceBuildPlan PlanFor(string templateId, string profileId, out string repository)
    {
        repository = RepositoryRoot();
        var directory = Path.Combine(_root, "proj-" + templateId.Replace("+gfx", "") + "-" + profileId);
        ExampleGames.Create("apple2", templateId, directory, profileId);
        return SourceBuildPlan.Create("apple2", profileId, "Game", directory, repository);
    }

    private static string RunSteps(SourceBuildPlan plan, bool expectFailure = false)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(plan.ProgramPath)!);
        foreach (var copy in plan.Copies) File.Copy(copy.Source, copy.Destination, overwrite: true);
        foreach (var file in plan.Files) File.WriteAllText(file.Path, file.Content);
        foreach (var step in plan.Steps)
        {
            var info = new ProcessStartInfo(step.FileName)
            {
                WorkingDirectory = step.WorkingDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = step.StdinFile is not null,
            };
            foreach (var argument in step.Arguments) info.ArgumentList.Add(argument);
            foreach (var (key, value) in step.Environment ?? new Dictionary<string, string>()) info.Environment[key] = value;
            using var process = Process.Start(info)!;
            if (step.StdinFile is not null)
            {
                using var input = File.OpenRead(step.StdinFile);
                input.CopyTo(process.StandardInput.BaseStream);
                process.StandardInput.Close();
            }

            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            Assert.True(process.WaitForExit(60_000), step.FileName);
            var text = stdout.Result + stderr.Result;
            if (process.ExitCode != 0)
            {
                Assert.True(expectFailure, $"{step.FileName}: {text}");
                return text;
            }
        }

        Assert.False(expectFailure, "the build was expected to fail");
        return "";
    }

    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, ".local-tools", "cc65")) &&
                File.Exists(Path.Combine(directory.FullName, "ClassicMacIde.slnx")))
            {
                return directory.FullName;
            }
        }

        // a worktree has no .local-tools: fall back to the main checkout above .claude/worktrees
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "ClassicMacIde.slnx")) &&
                directory.Parent?.Name == "worktrees" && directory.Parent.Parent?.Name == ".claude")
            {
                return directory.Parent.Parent.Parent!.FullName;
            }
        }

        return AppContext.BaseDirectory;
    }
}
