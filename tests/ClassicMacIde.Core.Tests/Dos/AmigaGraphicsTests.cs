using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Source;
using Xunit;

namespace ClassicMacIde.Core.Tests.Dos;

public sealed class AmigaGraphicsTests
{
    [Fact]
    public void ProfilesAreUniqueAndCoverEveryMachineChipsetAndBoard()
    {
        var amiga = TargetProfileCatalog.All.Where(profile => profile.PlatformId == "amiga").ToArray();
        Assert.Equal(amiga.Length, amiga.Select(profile => profile.Id).Distinct().Count());
        Assert.Contains(amiga, profile => profile.Id == "amiga-500" && profile.BuildSupported);
        Assert.Contains(amiga, profile => profile.Id == "amiga-a4000-lores-ham8" && profile.ColorDepthBits == 18);
        Assert.DoesNotContain(amiga, profile => profile.Id == "amiga-a500-superhires");        // OCS has no Super-Hires
        Assert.Contains(amiga, profile => profile.Id == "amiga-a600-superhires");
        foreach (var board in AmigaGraphics.RtgBoards)
        {
            Assert.Contains(amiga, profile => profile.Id.StartsWith("amiga-rtg-" + AmigaGraphics.ProfileKey(board) + "-", StringComparison.Ordinal) && !profile.BuildSupported);
        }
    }

    [Fact]
    public void RtgBoardListMatchesWinUaeWhenInstalled()
    {
        var exe = @"C:\Program Files (x86)\Cloanto\Amiga Forever\WinUAE\WinUAE64.exe";
        if (!File.Exists(exe)) return;
        var text = System.Text.Encoding.Unicode.GetString(File.ReadAllBytes(exe));
        foreach (var board in AmigaGraphics.RtgBoards)
        {
            Assert.Contains(board.ConfigId, text);
        }
    }

    [Fact]
    public void WinUaeConfigFollowsMachineAndBoard()
    {
        var a3000 = WinUaeRunner.CreateConfig("amiga-a3000-productivity", @"C:\Files", @"C:\proj\build");
        Assert.Contains("amiga-os-310-a3000.rom", a3000);
        Assert.Contains("cpu_model=68030", a3000);
        Assert.Contains("chipset=ecs", a3000);
        Assert.Contains("z3mem_size=16", a3000);
        var rtg = WinUaeRunner.CreateConfig("amiga-rtg-picassoivz3-1024x768x16", @"C:\Files", @"C:\proj\build");
        Assert.Contains("gfxcard_type=PicassoIV_Z3", rtg);
        Assert.Contains("chipset=aga", rtg);
        var a500 = WinUaeRunner.CreateConfig("amiga-500", @"C:\Files", @"C:\proj\build", @"C:\proj\build\boot.adf");
        Assert.Contains("floppy0=", a500);
        Assert.DoesNotContain("floppy0=", WinUaeRunner.CreateConfig("amiga-a600-hires", @"C:\Files", @"C:\proj\build"));
    }

    [Fact]
    public void WizardOffersEveryMachineAndRtgBus()
    {
        var ids = RetroPlatformCatalog.CreateDefault().All.Single(platform => platform.Id == "amiga").Versions.Select(version => version.Id).ToArray();
        foreach (var machine in AmigaGraphics.Machines) Assert.Contains("amiga-" + machine.Id, ids);
        Assert.Contains("amiga-rtg-zorroiii", ids);
        Assert.Contains("amiga-rtg-pci", ids);
    }
}
