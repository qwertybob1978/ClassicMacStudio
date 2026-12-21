using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Toolchains;
using Xunit;

namespace ClassicMacIde.Core.Tests.Dos;

public sealed class RetroToolchainTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "rt-" + Guid.NewGuid().ToString("N"));

    public RetroToolchainTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private void Touch(params string[] parts)
    {
        var path = Path.Combine([_root, .. parts]);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "x");
    }

    [Fact]
    public void Cc65IsFoundInLocalToolsAndBuildsAnEnvironment()
    {
        Assert.Null(Cc65Toolchain.Locate(_root, _ => null));
        Touch(".local-tools", "cc65", "bin", "cl65.exe");
        var toolchain = Cc65Toolchain.Locate(_root, _ => null);
        Assert.NotNull(toolchain);
        var command = toolchain!.CreateBuild("c64", ["main.c"], "out.prg", _root);
        Assert.EndsWith("cl65.exe", command.FileName);
        Assert.Equal(["-t", "c64", "-O", "-o", "out.prg", "main.c"], command.Arguments);
        Assert.Equal(toolchain.Home, command.Environment!["CC65_HOME"]);
    }

    [Theory]
    [InlineData("c64", false, "c64")]
    [InlineData("c128", false, "c128")]
    [InlineData("apple2", false, "apple2")]
    [InlineData("apple2", true, "apple2enh")]
    public void Cc65TargetsFollowThePlatform(string platform, bool enhanced, string expected) =>
        Assert.Equal(expected, Cc65Toolchain.TargetFor(platform, enhanced));

    [Fact]
    public void Z88dkNeedsItsConfigAndBuildsCpmPrograms()
    {
        Assert.Null(Z88dkToolchain.Locate(_root, _ => null));
        Touch(".local-tools", "z88dk", "z88dk", "lib", "config", "cpm.cfg");
        Touch(".local-tools", "z88dk", "z88dk", "bin", "zcc.exe");
        var toolchain = Z88dkToolchain.Locate(_root, _ => null)!;
        var command = toolchain.CreateBuild("cpm", ["a.c"], "a.com", _root);
        Assert.Equal(["+cpm", "-O2", "-o", "a.com", "a.c"], command.Arguments);
        Assert.Contains("lib", command.Environment!["ZCCCFG"]);
        Assert.StartsWith(Path.Combine(toolchain.Home, "bin"), command.Environment["PATH"]);
    }

    [Fact]
    public void AppleCommanderPutsTheProgramOnTheDiskAsAnAppleSingleFile()
    {
        Touch(".local-tools", "applecommander", "ac.exe");
        var tool = AppleCommanderTool.Locate(_root, _ => null)!;
        var steps = tool.CreateDiskSteps("d.po", "hello.apple", "HELLO", _root);
        var step = Assert.Single(steps);
        Assert.Equal(["-as", "d.po", "HELLO"], step.Arguments);
        Assert.Equal("hello.apple", step.StdinFile);
    }

    [Fact]
    public void AmigaBuildRunsInsideWsl()
    {
        var command = new AmigaGccToolchain("~/amiga/opt").CreateBuild(["main.c"], "d:/p/out", "d:/p");
        Assert.Equal("wsl.exe", command.FileName);
        Assert.Contains("m68k-amigaos-gcc", command.Arguments[^1]);
    }

    [Fact]
    public void ViceAndAppleWinRunnersAreRegisteredAndLaunchTheProgram()
    {
        Assert.Contains(EmulatorRunners.All, runner => runner is ViceRunner { PlatformId: "c64" });
        Assert.Contains(EmulatorRunners.All, runner => runner is ViceRunner { PlatformId: "c128" });
        Assert.Contains(EmulatorRunners.All, runner => runner is AppleWinRunner);
        var launch = new AppleWinRunner().CreateLaunch("AppleWin.exe", new EmulatorRunRequest(_root, "d.po", TargetProfileCatalog.All[0]));
        Assert.Equal(["-d1", "d.po", "-no-printscreen-dlg"], launch.Arguments);
        Touch(".local-tools", "vice", "SDL2VICE-x", "x64sc.exe");
        Assert.NotNull(new ViceRunner("c64").Locate(_root, _ => null));
        Assert.Null(new ViceRunner("c128").Locate(_root, _ => null));
    }
}

public sealed class WinUaeConfigTests
{
    [Fact]
    public void A1200ConfigUsesAgaKickstart31AndMountsTheProject()
    {
        var config = ClassicMacIde.Core.Platforms.Emulators.WinUaeRunner.CreateConfig("amiga-1200", @"C:\Amiga", @"D:\p\build");
        Assert.Contains("chipset=aga", config);
        Assert.Contains(@"C:\Amiga\Shared\rom\amiga-os-310-a1200.rom", config);
        Assert.Contains(@"filesystem2=rw,DH1:Project:D:\p\build,0", config);
        Assert.Contains("cpu_address_space_24=false", config);
    }

    [Fact]
    public void A500ConfigUsesOcsKickstart13AndAWorkbenchFloppy()
    {
        var config = ClassicMacIde.Core.Platforms.Emulators.WinUaeRunner.CreateConfig("amiga-500", @"C:\Amiga", @"D:\p\build");
        Assert.Contains("chipset=ocs", config);
        Assert.Contains("amiga-os-130.rom", config);
        Assert.Contains("amiga-os-134-workbench.adf", config);
    }
}

public sealed class SourcePlatformTests : IDisposable
{
    private readonly string _project = Path.Combine(Path.GetTempPath(), "sp-" + Guid.NewGuid().ToString("N"));

    public SourcePlatformTests() => Directory.CreateDirectory(Path.Combine(_project, "src"));

    public void Dispose()
    {
        try
        {
            Directory.Delete(_project, recursive: true);
        }
        catch (IOException)
        {
            // WSL keeps the working folder open for a moment after the compiler exits.
        }
    }

    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "platforms")) &&
                File.Exists(Path.Combine(directory.FullName, "ClassicMacIde.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("Repository root not found.");
    }

    [Theory]
    [InlineData("c64", "c64-pal", "text-screen")]
    [InlineData("c64", "c64-pal", "sprite-game")]
    [InlineData("apple2", "apple-iie", "text-app")]
    [InlineData("apple2", "apple-iie", "hires-game")]
    [InlineData("cpm-z80", "c128-cpm", "hello")]
    [InlineData("amiga", "amiga-1200", "hello-window")]
    [InlineData("amiga", "amiga-500", "game-loop")]
    public void TemplatesCreateProjectsThatBuildWithTheInstalledToolchain(string platformId, string profileId, string templateId)
    {
        var platform = DesignerPlatforms.For(platformId);
        var profile = platform.TargetProfiles.Single(p => p.Id == profileId);
        var output = platform.CreateProject(templateId, "Demo", profile);
        Assert.Equal(platformId, output.Project.PlatformId);
        File.WriteAllText(Path.Combine(_project, "src", "main.c"), output.SourceFiles["main.c"]);

        var plan = SourceBuildPlan.Create(platformId, profileId, "Demo", _project, RepositoryRoot());
        if (!plan.CanBuild)
        {
            return; // toolchain not installed on this machine: the plan reports what is missing
        }

        Directory.CreateDirectory(Path.Combine(_project, "build"));
        foreach (var copy in plan.Copies)
        {
            File.Copy(copy.Source, copy.Destination, overwrite: true);
        }

        foreach (var file in plan.Files)
        {
            File.WriteAllText(file.Path, file.Content);
        }

        foreach (var step in plan.Steps)
        {
            var info = new System.Diagnostics.ProcessStartInfo(step.FileName)
            {
                WorkingDirectory = step.WorkingDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = step.StdinFile is not null,
            };
            foreach (var argument in step.Arguments)
            {
                info.ArgumentList.Add(argument);
            }

            foreach (var (key, value) in step.Environment ?? new Dictionary<string, string>())
            {
                info.Environment[key] = value;
            }

            using var process = System.Diagnostics.Process.Start(info)!;
            if (step.StdinFile is not null)
            {
                using var input = File.OpenRead(step.StdinFile);
                input.CopyTo(process.StandardInput.BaseStream);
                process.StandardInput.Close();
            }

            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            Assert.True(process.WaitForExit(60_000), step.FileName);
            Assert.True(process.ExitCode == 0, $"{step.FileName}: {stdout.Result}{stderr.Result}");
        }

        Assert.True(File.Exists(plan.ProgramPath), plan.ProgramPath);
    }

    [Fact]
    public void PlansReportMissingToolsAndSources()
    {
        var empty = Path.Combine(Path.GetTempPath(), "none-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(empty);
        try
        {
            var plan = SourceBuildPlan.Create("c64", "c64-pal", "Demo", _project, empty, _ => null);
            Assert.False(plan.CanBuild);
            Assert.Contains(plan.Missing, item => item.Contains("cc65"));
            Assert.Contains(plan.Missing, item => item.Contains("C source"));
        }
        finally
        {
            Directory.Delete(empty, true);
        }
    }

    [Fact]
    public void SourceProfilesAreInTheTargetCatalog()
    {
        foreach (var id in new[] { "c64-pal", "apple-iie", "amiga-500", "amiga-1200", "c128-cpm" })
        {
            Assert.NotNull(TargetProfileCatalog.Find(id));
        }
    }
}

public sealed class Cpm128DiskImageTests
{
    private static byte[] BlankImage()
    {
        var image = new byte[0x400 + (170 * 2048)];
        for (var entry = 0; entry < 128; entry++)
        {
            image[0x400 + (entry * 32)] = 0xE5;
        }

        return image;
    }

    [Fact]
    public void FilesRoundTripAcrossExtentsAndReplaceCleanly()
    {
        var disk = new Cpm128DiskImage(BlankImage());
        var data = Enumerable.Range(0, 40_000).Select(i => (byte)(i % 251)).ToArray();
        Assert.True(disk.WriteFile("big.com", data));
        Assert.True(disk.WriteFile("PROFILE.SUB", [65, 13, 10]));
        Assert.Equal(["BIG.COM", "PROFILE.SUB"], disk.ListFiles());
        Assert.Equal(data, disk.ReadFile("BIG.COM")![..data.Length]);

        Assert.True(disk.WriteFile("BIG.COM", [1, 2, 3]));
        Assert.Equal([1, 2, 3], disk.ReadFile("BIG.COM")![..3]);
        disk.DeleteFile("BIG.COM");
        Assert.Equal(["PROFILE.SUB"], disk.ListFiles());
    }

    [Fact]
    public void ADiskThatIsFullRefusesTheFile()
    {
        var disk = new Cpm128DiskImage(BlankImage());
        Assert.False(disk.WriteFile("HUGE.COM", new byte[400_000]));
    }

    [Fact]
    public void TheOwnersSystemDiskKeepsItsFilesWhenAProgramIsAdded()
    {
        var folder = Path.Combine(AppContext.BaseDirectory);
        string? disk = null;
        for (var directory = new DirectoryInfo(folder); directory is not null && disk is null; directory = directory.Parent)
        {
            disk = Cpm128DiskImage.LocateSystemDisk(directory.FullName);
        }

        if (disk is null)
        {
            return;
        }

        var image = new Cpm128DiskImage(File.ReadAllBytes(disk));
        var before = image.ListFiles();
        Assert.Contains("CCP.COM", before);
        Assert.True(image.WriteFile("HELLO.COM", [0xC9]));
        Assert.Equal(before.Count + 1, image.ListFiles().Count);
        Assert.Equal(0xC9, image.ReadFile("HELLO.COM")![0]);
    }
}
