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
    public void AppleCommanderPutsTheProgramOnTheDiskAtTheCc65LoadAddress()
    {
        Touch(".local-tools", "applecommander", "ac.exe");
        var tool = AppleCommanderTool.Locate(_root, _ => null)!;
        var steps = tool.CreateDiskSteps("d.po", "hello.apple", "HELLO", _root);
        var step = Assert.Single(steps);
        Assert.Equal(["-p", "d.po", "HELLO", "bin", "0x803"], step.Arguments);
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
