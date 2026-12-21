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
        Assert.Equal(7 * 5 - 1 + 1, c64.Length);          // 7 models x 5 modes, minus the hand-made duplicate, plus c64-pal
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
