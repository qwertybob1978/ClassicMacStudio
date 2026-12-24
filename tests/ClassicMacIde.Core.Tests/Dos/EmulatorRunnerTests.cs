using ClassicMacIde.Core.Platforms.Emulators;

namespace ClassicMacIde.Core.Tests.Dos;

public sealed class EmulatorRunnerTests
{
    [Fact]
    public void ChoosesRunnerByArchitecture()
    {
        var hercules = TargetProfileCatalog.Find("dos-8088-hercules")!;
        var vga = TargetProfileCatalog.Find("dos-80386-vga")!;

        Assert.IsType<DosboxXRunner>(EmulatorRunners.For(hercules));
        Assert.IsType<PcemRunner>(EmulatorRunners.For(vga));
        Assert.Null(EmulatorRunners.For(TargetProfileCatalog.Find("mac-se-68k")!));
    }

    [Fact]
    public void DosboxConfigPicksMachineAndStartsTheProgram()
    {
        var config = DosboxXRunner.CreateConfig(TargetProfileCatalog.Find("dos-8088-hercules")!, "FRTOSGUI.EXE");

        Assert.Contains("machine = hercules", config);
        Assert.Contains("cputype = 80186", config);   // V20 code is the Hercules standard
        Assert.Contains("cputype = 8086", DosboxXRunner.CreateConfig(TargetProfileCatalog.Find("dos-8088-hercules")!, "X.EXE",
            compiler: new ClassicMacIde.Core.Platforms.Dos.DosCompilerOptions()));
        Assert.Contains("FRTOSGUI.EXE", config);
        Assert.Contains("machine = cga", DosboxXRunner.CreateConfig(TargetProfileCatalog.Find("dos-8088-cga-640")!, "X.EXE"));
    }

    [Fact]
    public void LaunchWritesTheConfigInTheProjectBuildFolder()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cms-emu-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var launch = new DosboxXRunner().CreateLaunch(
                "dosbox-x.exe",
                new EmulatorRunRequest(dir, Path.Combine(dir, "build", "FRTOSGUI.EXE"), TargetProfileCatalog.Find("dos-8088-hercules")!));

            Assert.True(File.Exists(Path.Combine(dir, "build", "dosbox-run.conf")));
            Assert.Contains("-conf", launch.Arguments);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
