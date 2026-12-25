using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Source;
using Xunit;

namespace ClassicMacIde.Core.Tests.Dos;

public sealed class EightBitGraphicsTests
{
    private static string? Tools()
    {
        var root = AppContext.BaseDirectory;
        while (root is not null && !Directory.Exists(Path.Combine(root, ".local-tools"))) root = Path.GetDirectoryName(root);
        return root is null ? null : Path.Combine(root, ".local-tools");
    }

    [Fact]
    public void C64HasEveryVicModelInEveryMode()
    {
        var c64 = TargetProfileCatalog.All.Where(profile => profile.PlatformId == "c64").ToArray();
        Assert.Equal(c64.Length, c64.Select(profile => profile.Id).Distinct().Count());
        Assert.Equal(7 * 5 - 1 + 1 + 2 + 2, c64.Length);  // 7 models x 5 modes, minus the hand-made duplicate, plus c64-pal, two C128 native and two dual screen profiles
        Assert.Contains(c64, profile => profile.Id == "c64-vic8565-mcbitmap" && profile.ScreenWidth == 160);
        Assert.All(c64, profile => Assert.True(profile.BuildSupported));
    }

    [Fact]
    public void ViceModelListMatchesTheInstalledVice()
    {
        var tools = Tools();
        var vice = tools is null || !Directory.Exists(Path.Combine(tools, "vice")) ? null
            : Directory.EnumerateFiles(Path.Combine(tools, "vice"), "x64sc.exe", SearchOption.AllDirectories).FirstOrDefault();
        if (vice is null) return;
        var text = System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(vice));
        foreach (var model in C64Graphics.VicModels) Assert.Contains(model.Id, text);
    }

    [Fact]
    public void ViceRunnerPassesTheVicModel()
    {
        var runner = new ViceRunner("c64");
        var profile = TargetProfileCatalog.Find("c64-vic6567r56a-hiresbitmap")!;
        var launch = runner.CreateLaunch("x64sc.exe", new EmulatorRunRequest(@"C:\p", @"C:\p\a.prg", profile));
        Assert.Equal(["-default", "-VICIImodel", "6567r56a", "-autostart", @"C:\p\a.prg"], launch.Arguments);
        var hand = runner.CreateLaunch("x64sc.exe", new EmulatorRunRequest(@"C:\p", @"C:\p\a.prg", TargetProfileCatalog.Find("c64-pal")!));
        Assert.Contains("6569", hand.Arguments);
    }

    [Fact]
    public void AppleHasEveryMachineAndOnlyModesItCanDo()
    {
        var apple = TargetProfileCatalog.All.Where(profile => profile.PlatformId == "apple2").ToArray();
        Assert.Equal(apple.Length, apple.Select(profile => profile.Id).Distinct().Count());
        Assert.Contains(apple, profile => profile.Id == "apple-iiee-dhires" && profile.ScreenWidth == 560);
        Assert.DoesNotContain(apple, profile => profile.Id == "apple-iiplus-dhires");      // needs a //e
        Assert.Contains(apple, profile => profile.Id == "apple-iiplus-shr");               // VidHD
        Assert.False(apple.Single(profile => profile.Id == "apple-pravets82-hires").BuildSupported);
        Assert.True(apple.Single(profile => profile.Id == "apple-iie-hires").BuildSupported);
    }

    [Fact]
    public void AppleWinModelsMatchTheInstalledEmulatorAndAreLaunched()
    {
        var tools = Tools();
        var exe = tools is null ? null : Path.Combine(tools, "applewin", "AppleWin.exe");
        if (exe is not null && File.Exists(exe))
        {
            var text = System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(exe));
            foreach (var machine in AppleGraphics.Machines.Where(machine => machine.CommandLineModel is not null))
                Assert.Contains(machine.CommandLineModel!, text);
        }

        var runner = new AppleWinRunner();
        var launch = runner.CreateLaunch("AppleWin.exe", new EmulatorRunRequest(@"C:\p", @"C:\p\a.po", TargetProfileCatalog.Find("apple-iiplus-hires")!));
        Assert.Equal(["-model", "apple2p", "-d1", @"C:\p\a.po", "-no-printscreen-dlg"], launch.Arguments);
    }

    [Fact]
    public void WizardOffersEveryVicModelAndAppleMachine()
    {
        var catalog = RetroPlatformCatalog.CreateDefault().All;
        var c64 = catalog.Single(platform => platform.Id == "c64").Versions.Select(version => version.Id).ToArray();
        foreach (var model in C64Graphics.VicModels) Assert.Contains("c64-vic" + model.Id, c64);
        var apple = catalog.Single(platform => platform.Id == "apple2").Versions.Select(version => version.Id).ToArray();
        foreach (var machine in AppleGraphics.Machines) Assert.Contains("apple-" + machine.Id, apple);
    }
}

public sealed class C128GraphicsTests
{
    [Fact]
    public void C128HasVdcAndVicModesPerHardwareAndRegion()
    {
        var cpm = TargetProfileCatalog.All.Where(profile => profile.PlatformId == "cpm-z80").ToArray();
        Assert.Equal(cpm.Length, cpm.Select(profile => profile.Id).Distinct().Count());
        Assert.Contains(cpm, profile => profile.Id == "c128-dcr-ntsc-vdclace" && profile.ScreenHeight == 400);
        Assert.DoesNotContain(cpm, profile => profile.Id == "c128-16k-pal-vdccolor");     // needs 64 KB of VDC memory
        Assert.Contains(cpm, profile => profile.Id == "c128-64k-pal-vdccolor");
        Assert.Contains(cpm, profile => profile.Id == "c128-cpm");
    }

    [Fact]
    public void ViceGetsModelRegionAndVdcMemory()
    {
        Assert.Equal(["-80col"], C128Graphics.OptionsForProfile("c128-cpm"));
        Assert.Equal(["-model", "c128dcr", "-ntsc", "-VDC64KB", "-80col"], C128Graphics.OptionsForProfile("c128-dcr-ntsc-vdclace"));
        Assert.Equal(["-model", "c128", "-pal", "-VDC16KB"], C128Graphics.OptionsForProfile("c128-16k-pal-vicetext"));
        var launch = new ViceRunner("c128").CreateLaunch("x128.exe",
            new EmulatorRunRequest(@"C:\p", @"C:\p\a.d71", TargetProfileCatalog.Find("c128-dcr-pal-vdctext")!));
        Assert.Equal(["-default", "-model", "c128dcr", "-pal", "-VDC64KB", "-80col", "-8"], launch.Arguments.Take(7));
    }

    [Fact]
    public void WizardOffersEveryC128Variant()
    {
        var versions = RetroPlatformCatalog.CreateDefault().All.Single(platform => platform.Id == "cpm-z80").Versions.Select(version => version.Id).ToArray();
        foreach (var hardware in C128Graphics.Hardware) Assert.Contains("cpm-" + hardware.Id, versions);
    }
}
