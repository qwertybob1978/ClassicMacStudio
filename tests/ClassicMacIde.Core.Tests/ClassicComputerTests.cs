using System.Buffers.Binary;
using System.Diagnostics;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests;

/// <summary>The Atari 8-bit, ZX Spectrum and VIC-20 platforms.</summary>
public sealed class ClassicComputerTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("cms-classic-");

    public void Dispose() => _root.Delete(recursive: true);

    public static TheoryData<string, string> Profiles => new()
    {
        { "atari8", "atari-800xl" }, { "atari8", "atari-800" },
        { "zx-spectrum", "zx-48k" }, { "zx-spectrum", "zx-128k" },
        { "vic20", "vic20-unexpanded" }, { "vic20", "vic20-3k" }, { "vic20", "vic20-8k" }, { "vic20", "vic20-32k" },
    };

    private static MacTargetProfile Profile(string id) => TargetProfileCatalog.Find(id)!;

    private SourceBuildPlan CreateProject(string platformId, string profileId, Func<string, string?> environment)
    {
        var platform = DesignerPlatforms.For(platformId);
        var output = platform.CreateProject("text-screen", "Hello Retro World Program", Profile(profileId));
        var source = _root.CreateSubdirectory("src");
        foreach (var (name, content) in output.SourceFiles)
        {
            File.WriteAllText(Path.Combine(source.FullName, name), content);
        }

        return SourceBuildPlan.Create(platformId, profileId, "Hello", _root.FullName, _root.FullName, environment);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void TheWizardOffersATextScreenProgramFirstForEveryProfile(string platformId, string profileId)
    {
        var platform = RetroPlatformCatalog.CreateDefault().Get(platformId);
        var version = Assert.Single(platform.Versions);
        var wizard = new NewProjectWizardModel(RetroPlatformCatalog.CreateDefault());
        wizard.SelectPlatform(platformId);
        wizard.SelectHardware(profileId);
        Assert.Equal([RetroSoftwareType.Desktop, RetroSoftwareType.Game], platform.GetSoftwareTypes(wizard.Hardware!).Order());
        wizard.SelectSoftwareType(RetroSoftwareType.Desktop);
        Assert.Equal("text-screen", wizard.TemplateOptions[0].Id); // the applications follow: SmallComputerAppTests
        Assert.Equal(platformId, Profile(profileId).PlatformId);
        Assert.Contains(version.Hardware, hardware => hardware.Id == profileId);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void TheBuildPlanMakesALoadableFileAndReportsAMissingCompiler(string platformId, string profileId)
    {
        var plan = CreateProject(platformId, profileId, _ => null);

        Assert.False(plan.CanBuild);
        Assert.Contains(plan.Missing, item => item.StartsWith(platformId == "zx-spectrum" ? "Z88DK" : "cc65", StringComparison.Ordinal));
        Assert.EndsWith(platformId switch { "atari8" => ".xex", "zx-spectrum" => ".tap", _ => ".prg" }, plan.ProgramPath);
        Assert.Equal(platformId, plan.RunnerPlatformId);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void ATextScreenProjectIsASourceProjectWithoutEditors(string platformId, string profileId)
    {
        CreateProject(platformId, profileId, _ => null);

        Assert.Equal(ProjectKind.SourceApplication, EditorLayouts.KindOf(_root.FullName, "src", platformId));
        Assert.Empty(EditorLayouts.Resolve(platformId, ProjectKind.SourceApplication, null,
            new EditorPrefs(EditorIds.All, []), profileId).Ids);
    }

    [Theory]
    [InlineData("vic20-unexpanded", "none")]
    [InlineData("vic20-3k", "3k")]
    [InlineData("vic20-8k", "8k")]
    [InlineData("vic20-32k", "all")]
    public void XvicGetsTheMemoryOfTheProfile(string profileId, string memory)
    {
        var profile = Profile(profileId);
        var runner = Assert.IsType<ViceRunner>(EmulatorRunners.For(profile));

        var launch = runner.CreateLaunch("xvic.exe", new EmulatorRunRequest("p", "a.prg", profile));

        Assert.Equal(["-default", "-memory", memory, "-autostart", "a.prg"], launch.Arguments);
    }

    [Fact]
    public void AltirraAndFuseRunTheirPrograms()
    {
        var atari = EmulatorRunners.For(Profile("atari-800xl"))!;
        var launch = atari.CreateLaunch("Altirra64.exe", new EmulatorRunRequest("p", "a.xex", Profile("atari-800xl")));
        Assert.Equal("altirra", atari.Id);
        Assert.Equal(["/run", "a.xex"], launch.Arguments.TakeLast(2));
        Assert.Contains("/hardware:800xl", launch.Arguments);

        var spectrum = EmulatorRunners.For(Profile("zx-128k"))!;
        Assert.Equal("fuse", spectrum.Id);
        Assert.Equal(["--machine", "128", "--tape", "a.tap"],
            spectrum.CreateLaunch("fuse.exe", new EmulatorRunRequest("p", "a.tap", Profile("zx-128k"))).Arguments);
    }

    /// <summary>Builds every profile with the installed compiler and checks the file format; skips what is not installed.</summary>
    [Theory]
    [MemberData(nameof(Profiles))]
    public void TheTemplateBuildsWithTheRealToolchain(string platformId, string profileId)
    {
        var repository = new DirectoryInfo(AppContext.BaseDirectory);
        while (repository is not null && !File.Exists(Path.Combine(repository.FullName, "ClassicMacIde.slnx")))
        {
            repository = repository.Parent;
        }

        Func<string, string?> environment = name => Environment.GetEnvironmentVariable(name);
        var plan = CreateProject(platformId, profileId, environment);
        if (!plan.CanBuild)
        {
            plan = SourceBuildPlan.Create(platformId, profileId, "Hello", _root.FullName, repository!.FullName, environment);
        }

        if (!plan.CanBuild)
        {
            return; // the compiler is not installed on this machine
        }

        _root.CreateSubdirectory("build");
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

        var data = File.ReadAllBytes(plan.ProgramPath);
        if (platformId == "atari8")
        {
            Assert.Equal([0xFF, 0xFF], data[..2]); // DOS binary file header
        }
        else if (platformId == "zx-spectrum")
        {
            Assert.Equal(19, BinaryPrimitives.ReadUInt16LittleEndian(data)); // first TAP block: a header
            Assert.Equal(0, data[2]);
        }
        else
        {
            var load = BinaryPrimitives.ReadUInt16LittleEndian(data);
            Assert.Equal(profileId switch { "vic20-unexpanded" => 0x1001, "vic20-3k" => 0x0401, _ => 0x1201 }, load);
        }
    }
}
