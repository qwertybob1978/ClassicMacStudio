using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Source.Apps;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests;

/// <summary>The Osborne 1: its floppy layout, applications, editors and emulator command line.</summary>
public sealed class OsborneTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("cms-osborne-");

    public void Dispose() => _root.Delete(recursive: true);

    private static byte[] Program(int length) => Enumerable.Range(0, length).Select(i => (byte)(i * 7 + i / 256)).ToArray();

    /// <summary>Reads the one file back the way CP/M does: directory entries, block numbers, record count, sector skew.</summary>
    private static (string Name, byte[] Data) ReadFile(byte[] image, bool dense)
    {
        var raw = OsborneDisk.Sectors(image);
        var (sectors, size, block) = dense ? (5, 1024, 1024) : (10, 256, 2048);
        int[] skew = dense ? [0, 1, 2, 3, 4] : [0, 2, 4, 6, 8, 1, 3, 5, 7, 9];
        byte[] Block(int number) => Enumerable.Range(number * block / size, block / size).SelectMany(logical =>
            raw.AsSpan(((3 + logical / sectors) * sectors + skew[logical % sectors]) * size, size).ToArray()).ToArray();

        var directory = Enumerable.Range(0, 64 * 32 / block).SelectMany(Block).ToArray();
        var data = new List<byte>();
        var name = "";
        for (var at = 0; at < directory.Length && directory[at] != 0xE5; at += 32)
        {
            name = System.Text.Encoding.ASCII.GetString(directory, at + 1, 8).TrimEnd() + "." +
                System.Text.Encoding.ASCII.GetString(directory, at + 9, 3);
            var records = (directory[at + 12] - data.Count / 16384) * 128 + directory[at + 15];
            var content = directory.Skip(at + 16).Take(16).TakeWhile(number => number != 0).SelectMany(number => Block(number));
            data.AddRange(content.Take(records * 128));
        }

        return (name, data.ToArray());
    }

    [Theory]
    [InlineData(false, 300)]
    [InlineData(false, 46_000)] // more than one 32 KB directory entry
    [InlineData(true, 300)]
    [InlineData(true, 46_000)] // more than one 16 KB directory entry
    public void AProgramReadsBackFromTheDisk(bool dense, int length)
    {
        var program = Program(length);

        var image = OsborneDisk.Create("My Game", program, dense);
        var (name, data) = ReadFile(image, dense);

        Assert.Equal(OsborneDisk.ImageSize(dense), image.Length);
        Assert.Equal("MYGAME.COM", name);
        Assert.Equal((length + 127) / 128 * 128, data.Length);
        Assert.Equal(program, data.Take(length));
        Assert.False(OsborneDisk.IsBootable(image));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheOwnersSystemTracksMakeTheDiskBootAndStartTheProgram(bool dense)
    {
        var tracks = (dense ? 5 * 1024 : 10 * 256) * 3;
        var system = Enumerable.Range(0, tracks).Select(i => (byte)(i % 251)).ToArray();
        var owner = Path.Combine(_root.FullName, "system.imd");
        File.WriteAllBytes(owner, OsborneDisk.Create("X", Program(128), dense, system));

        var read = OsborneDisk.ReadSystemTracks(owner, dense);
        var image = OsborneDisk.Create("Game", Program(500), dense, read);

        Assert.Equal(system, read);
        Assert.Equal(system, OsborneDisk.Sectors(image).Take(tracks));
        Assert.Equal("AUTOST.COM", ReadFile(image, dense).Name);
        Assert.True(OsborneDisk.IsBootable(image));
        Assert.Throws<InvalidDataException>(() => OsborneDisk.ReadSystemTracks(owner, !dense));
        Assert.Null(OsborneDisk.ReadSystemTracks("", dense));
    }

    [Fact]
    public void ARawSystemImageOfTheRightSizeIsAccepted()
    {
        var path = Path.Combine(_root.FullName, "system.img");
        var raw = new byte[OsborneDisk.SingleDensitySize];
        raw[5] = 42;
        File.WriteAllBytes(path, raw);

        Assert.Equal(42, OsborneDisk.ReadSystemTracks(path, doubleDensity: false)![5]);
        Assert.Throws<InvalidDataException>(() => OsborneDisk.ReadSystemTracks(path, doubleDensity: true));
    }

    [Fact]
    public void AProgramThatDoesNotFitIsRefused() =>
        Assert.Throws<InvalidDataException>(() => OsborneDisk.Create("Big", new byte[100_000], doubleDensity: false));

    [Fact]
    public void GreaseweazleGetsBareSectorsInItsOwnOsborneFormats()
    {
        var com = Path.Combine(_root.FullName, "game.com");
        File.WriteAllBytes(com, Program(1000));

        var single = ProjectDiskImage.Create("osborne1", com);
        var dense = ProjectDiskImage.Create("osborne1", com, ProjectDiskImage.OsborneDoubleDensity);

        Assert.Equal("occ1.sd", single.Medium.FluxFormat);
        Assert.Equal(".img", single.Medium.FluxExtension);
        Assert.Equal(OsborneDisk.SingleDensitySize, single.Medium.ToFlux(single.Data).Length);
        Assert.Equal("occ1.dd", dense.Medium.FluxFormat);
        Assert.Equal(OsborneDisk.DoubleDensitySize, dense.Medium.ToFlux(dense.Data).Length);
    }

    [Fact]
    public void BothApplicationsAreOfferedAndUseTheOsborneConsole()
    {
        var platform = DesignerPlatforms.For("osborne1");
        var profile = TargetProfileCatalog.Find(RetroMachines.OsborneSingle)!;

        var sheet = platform.CreateProject(SpreadsheetApp.TemplateId, "Sheet", profile).SourceFiles;
        var words = platform.CreateProject(WordProcessorTemplate.TemplateId, "Words", profile).SourceFiles;

        Assert.Contains("ss_term_osborne.c", sheet.Keys);
        Assert.Contains("#define WP_TERM_OSBORNE", words["wp_config.h"]);
    }

    [Fact]
    public void MameStartsInASmallWindowWithTheBuiltDiskInDriveA()
    {
        var profile = TargetProfileCatalog.Find(RetroMachines.OsborneSingle)!;

        var launch = EmulatorRunners.For(profile).CreateLaunch("mame.exe",
            new EmulatorRunRequest(_root.FullName, "game.imd", profile));

        Assert.Equal("osborne1", launch.Arguments[0]);
        Assert.Contains("-window", launch.Arguments);
        Assert.Contains("-nomaximize", launch.Arguments);
        Assert.Equal("game.imd", launch.Arguments[launch.Arguments.ToList().IndexOf("-flop1") + 1]);
    }
}
