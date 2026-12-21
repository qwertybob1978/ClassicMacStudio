using System.Text.RegularExpressions;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Dos;
using ClassicMacIde.Core.Platforms.Emulators;
using Xunit;

namespace ClassicMacIde.Core.Tests.Dos;

public sealed class PcemVideoCardTests
{
    [Fact]
    public void EveryCardHasModesAndUniqueId()
    {
        Assert.True(PcemVideoCards.All.Count >= 47);
        Assert.Equal(PcemVideoCards.All.Count, PcemVideoCards.All.Select(card => card.Id).Distinct().Count());
        Assert.All(PcemVideoCards.All, card => Assert.NotEmpty(card.Modes));
    }

    [Fact]
    public void CatalogMatchesPcemsOwnCardListWhenItsSourceIsAvailable()
    {
        var root = AppContext.BaseDirectory;
        while (root is not null && !Directory.Exists(Path.Combine(root, ".local-tools"))) root = Path.GetDirectoryName(root);
        var video = root is null ? null : Path.Combine(root, ".local-tools", "pcem", "src", "video.c");
        if (video is null || !File.Exists(video)) return;
        var ids = Regex.Matches(File.ReadAllText(video), "^\\s*\\{\"[^\"]+\",\\s*\"([^\"]+)\",\\s*&\\w+,\\s*GFX_\\w+,\\s*VIDEO_FLAG_TYPE", RegexOptions.Multiline)
            .Select(match => match.Groups[1].Value).ToHashSet();
        Assert.Equal(ids.OrderBy(id => id), PcemVideoCards.All.Select(card => card.Id).OrderBy(id => id));
    }

    [Fact]
    public void ProfilesCoverEveryCardWithUniqueIdsAndKeepTheHandMadeOnes()
    {
        var hardware = FreeRTOSx86TargetProfiles.Hardware;
        Assert.Equal(hardware.Count, hardware.Select(profile => profile.Id).Distinct().Count());
        Assert.Equal("dos-8088-hercules", hardware[0].Id);
        foreach (var card in PcemVideoCards.All)
        {
            Assert.Contains(hardware, profile => profile.GraphicsBackendId == card.Id);
        }

        Assert.Contains(hardware, profile => profile.Id == "dos-pcem-cl_gd5434-1024x768x16");
        Assert.Contains(hardware, profile => profile.Id == "dos-pcem-compaq_cga-320x200x2-palette1");
        Assert.DoesNotContain(hardware, profile => profile.Id == "dos-pcem-hercules-720x348x1");  // hand-made profile covers it
        Assert.All(hardware.Skip(FreeRTOSx86TargetProfiles.All.Count), profile => Assert.False(profile.BuildSupported));
        Assert.Equal(hardware.Count, TargetProfileCatalog.All.Count(profile => profile.PlatformId == "dos-x86"));
    }

    [Fact]
    public void WizardOffersCardsGroupedByFamily()
    {
        var platform = new DosRetroPlatform();
        var ids = platform.Versions.Select(version => version.Id).ToArray();
        Assert.Contains("dos-pcem-svga", ids);
        Assert.Contains("dos-pcem-threed", ids);
        Assert.Contains(platform.Versions.Single(version => version.Id == "dos-pcem-accelerated").Hardware,
            hardware => hardware.Graphics.ColorDepthBits == 32 && hardware.Graphics.Palette == PaletteModel.Rgb);
    }

    [Fact]
    public void PcemConfigNamesTheCardAndASuitableMachine()
    {
        Assert.Equal("[Machine]\nmodel = ibmxt\ngfxcard = cga\nmem_size = 4096\n", PcemVideoCards.CreateConfig(PcemVideoCards.Find("cga")!));
        Assert.Contains("model = ibmat", PcemVideoCards.CreateConfig(PcemVideoCards.Find("et4000ax")!));
        var pci = PcemVideoCards.CreateConfig(PcemVideoCards.Find("v3_3000")!);
        Assert.Contains("model = 430vx", pci);
        Assert.Contains("gfxcard = v3_3000", pci);
    }

    [Fact]
    public void PcemRunnerWritesAConfigForCardProfiles()
    {
        var dir = Path.Combine(Path.GetTempPath(), "pcemcfg-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var profile = TargetProfileCatalog.Find("dos-pcem-et4000ax-800x600x8")!;
            var runner = new PcemRunner();
            Assert.True(runner.Supports(profile));
            var launch = runner.CreateLaunch("PCem.exe", new EmulatorRunRequest(dir, "x.exe", profile));
            Assert.Equal(Path.Combine(dir, "build", "pcem.cfg"), launch.Arguments.Single());
            Assert.Contains("gfxcard = et4000ax", File.ReadAllText(launch.Arguments.Single()));
        }
        finally { Directory.Delete(dir, true); }
    }
}
