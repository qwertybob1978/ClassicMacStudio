using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests;

/// <summary>The TRS-80 Model 4 and 4P: its self-booting disk, /CMD file, runtime and runner.</summary>
public sealed class Trs80Tests
{
    private static byte[] Boot => [0x00, 0xFE, 0x13, 0x18, 0x02, 0x00, 0x00, 0xF3];

    private static ReadOnlySpan<byte> Sector(byte[] image, int track, int sector) =>
        image.AsSpan(Trs80Disk.HeaderSize + (track * 18 + sector) * 256, 256);

    [Fact]
    public void TheDiskHasTheBootCodeForBothModelsAndTheProgramFromSectorTwo()
    {
        var program = Enumerable.Range(0, 700).Select(i => (byte)i).ToArray();

        var image = Trs80Disk.Create(Boot, program);

        Assert.Equal(Trs80Disk.ImageSize, image.Length);
        Assert.Equal([0, 0, 0x80, 0, 1, 0x80], image[..6]);             // JV3: double density, sectors from 0
        Assert.Equal(0xFF, image[Trs80Disk.HeaderSize - 1]);            // not write protected
        Assert.Equal(3, Sector(image, 0, 0)[5]);                        // the patched sector count
        Assert.True(Sector(image, 0, 0).SequenceEqual(Sector(image, 0, 1)));
        Assert.True(Sector(image, 0, 2).SequenceEqual(program.AsSpan(0, 256)));
        Assert.True("CSTUDIO SHEETS 1"u8.SequenceEqual(Sector(image, Trs80Disk.SaveTrack, 0)[..16]));
    }

    [Fact]
    public void SavedSheetsSurviveARebuildAndOversizedProgramsAreRefused()
    {
        var first = Trs80Disk.Create(Boot, [1]);
        var slot = Trs80Disk.HeaderSize + 20 * 18 * 256;
        first[slot] = 42;

        var second = Trs80Disk.Create(Boot, [2], first);

        Assert.Equal(42, second[slot]);
        Assert.Equal(2, Sector(second, 0, 2)[0]);
        Assert.Throws<InvalidDataException>(() => Trs80Disk.Create(Boot, new byte[Trs80Disk.ProgramCapacity + 1]));
    }

    [Fact]
    public void TheCommandFileHoldsLoadRecordsAndTheTransferAddress()
    {
        var file = Trs80Disk.CommandFile([.. Enumerable.Repeat((byte)7, 200)]);

        Assert.Equal([0x01, 130, 0x00, 0x30], file[..4]);
        Assert.Equal([0x01, 74, 0x80, 0x30], file[132..136]);
        Assert.Equal([0x02, 0x02, 0x00, 0x30], file[^4..]);
    }

    [Fact]
    public void TheProjectCarriesTheRuntimeAndTheBuildAssemblesTheBootSector()
    {
        var files = DesignerPlatforms.For("trs80").CreateProject("text-screen", "Probe", TargetProfileCatalog.Find("trs80-model4p")!).SourceFiles;

        Assert.Contains("trs80m4.h", files.Keys);
        Assert.Contains("trs80m4.c", files.Keys);
        var boot = RetroMachines.Runtime("trs80");
        Assert.Contains("trs80m4_disk.c", boot.Keys);
    }

    [Fact]
    public void TheRunnerSelectsTheModelAndStartsTheDisk()
    {
        var profile = TargetProfileCatalog.Find("trs80-model4p")!;
        var launch = EmulatorRunners.For(profile)!.CreateLaunch("trs80gp.exe", new EmulatorRunRequest("p", "a.jv3", profile));

        Assert.Equal(["-m4p", "a.jv3"], launch.Arguments);
    }

    [Fact]
    public void TheFluxWriterGetsTheSectorsWithoutTheJv3Directory()
    {
        var image = Trs80Disk.Create(Boot, [1]);

        Assert.Equal(Trs80Disk.RawSize, ProjectDiskImage.Trs80.ToFlux(image).Length);
        Assert.Equal(".img", ProjectDiskImage.Trs80.FluxExtension);
        Assert.Same(ProjectDiskImage.Trs80, ProjectDiskImage.ForPlatform("trs80"));
    }
}
