using System.Buffers.Binary;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests;

public sealed class ProjectDiskImageTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("cms-floppy-");

    [Fact]
    public void EveryWizardPlatformHasAnImageFormat()
    {
        // Oric and the Sorcerer have tape only, the CPC build writes its own .dsk and has no physical writer; the NES, Mega Drive, Game Boy and Sega consoles and Lynx take cartridges.
        Assert.All(RetroPlatformCatalog.CreateDefault().All.Where(platform => platform.Id is not ("oric" or "cpc" or "nes" or "megadrive" or "gameboy" or "sorcerer" or "sms" or "gamegear" or "lynx")), platform =>
            Assert.NotNull(ProjectDiskImage.ForPlatform(platform.Id)));
    }

    [Theory]
    [InlineData("mac", "DesignerForm.dsk", 819_200)]
    [InlineData("dos-x86", "FRTOSGUI.EXE", 1_474_560)]
    [InlineData("amiga", "project", 901_120)]
    [InlineData("c64", "project.prg", 174_848)]
    [InlineData("c64u", "project.prg", 174_848)]
    [InlineData("vic20", "project.prg", 174_848)]
    [InlineData("pet", "project.prg", 174_848)]
    [InlineData("plus4", "project.prg", 174_848)]
    [InlineData("bbc", "project.bin", 102_400)]
    [InlineData("trs80", "project.jv3", 193_024)]
    [InlineData("apple2", "project.po", 143_360)]
    [InlineData("cpm-z80", "project.com", 819_200)]
    [InlineData("osborne1", "project.com", 103_455)]
    public void BuildsAnImageFromTheNormalCompilerOutput(string platform, string artifact, int size)
    {
        var project = Path.Combine(_root.FullName, "Project.cmideproj");
        var build = _root.CreateSubdirectory("build");
        var output = Path.Combine(build.FullName, artifact);
        var original = platform switch
        {
            "mac" or "apple2" or "trs80" => new byte[size], // the build writes the whole disk
            // More than one chain of Amiga file block pointers.
            "amiga" => Enumerable.Range(0, 500_000).Select(i => (byte)i).ToArray(),
            _ => Enumerable.Range(0, 600).Select(i => (byte)i).ToArray(),
        };
        if (platform == "mac")
        {
            "BD"u8.CopyTo(original.AsSpan(1024));
        }
        if (platform == "apple2")
        {
            original[1028] = 0xf4;
            "TEST"u8.CopyTo(original.AsSpan(1029));
        }
        File.WriteAllBytes(output, original);

        Assert.Equal(output, ProjectDiskImage.FindBuild(project, platform));
        var image = ProjectDiskImage.Create(platform, output);
        Assert.Equal(size, image.Data.Length);
        var destination = Path.Combine(_root.FullName, "Export" + image.Medium.Extension);
        image.Save(destination);
        Assert.Equal(image.Data, File.ReadAllBytes(destination));

        switch (platform)
        {
            case "mac" or "apple2":
                Assert.Equal(original, image.Data);
                break;
            case "dos-x86":
                AssertFat12Contents(image.Data, original);
                break;
            case "amiga":
                AssertAmigaContents(image.Data, original);
                break;
            case "c64" or "c64u" or "vic20" or "pet" or "plus4":
                AssertD64Contents(image.Data, original);
                break;
            case "cpm-z80":
                Assert.Equal(original, image.Data.AsSpan(Cpm1581DataDisk.FirstByte +
                    Cpm1581DataDisk.DirectoryBlocks * Cpm1581DataDisk.BlockSize, original.Length).ToArray());
                break;
        }
    }

    [Theory]
    [InlineData("mac", 819_200)]
    [InlineData("apple2", 143_360)]
    public void RejectsAnUnformattedImageOfTheExpectedSize(string platform, int size)
    {
        var image = Path.Combine(_root.FullName, "blank");
        File.WriteAllBytes(image, new byte[size]);
        Assert.Throws<InvalidDataException>(() => ProjectDiskImage.Create(platform, image));
    }

    [Theory]
    [InlineData(0, 819_200, "mac.800", 2)]
    [InlineData(1, 409_600, "mac.400", 1)]
    [InlineData(2, 1_474_560, "ibm.1440", 2)]
    public void MacintoshRoutesCheckRawHfsVolumesAndUseTheCorrectGeometry(int index, int size, string fluxFormat, int heads)
    {
        var image = Path.Combine(_root.FullName, "Application.dsk");
        var medium = ProjectDiskImage.ChoicesForPlatform("mac")[index];
        var raw = new byte[size];
        "BD"u8.CopyTo(raw.AsSpan(1024));
        File.WriteAllBytes(image, raw);
        Assert.Equal(size, ProjectDiskImage.Create("mac", image, medium).Data.Length);
        Assert.Equal(fluxFormat, medium.FluxFormat);
        Assert.Equal(heads, medium.Heads);
    }

    [Fact]
    public async Task RepackingMacintoshImagesRequiresTheCompiledMacBinary()
    {
        var image = Path.Combine(_root.FullName, "Application.dsk");
        var error = await Assert.ThrowsAsync<FileNotFoundException>(() =>
            ProjectDiskImage.CreateFromBuildAsync("mac", image, ProjectDiskImage.Macintosh1440));
        Assert.Equal(Path.ChangeExtension(image, ".bin"), error.FileName);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Macintosh400ResizingOnlyDropsFreeBlocks(bool tailContainsData)
    {
        var image = Path.Combine(_root.FullName, "Application.dsk");
        var raw = new byte[819_200];
        "BD"u8.CopyTo(raw.AsSpan(1024));
        BinaryPrimitives.WriteUInt16BigEndian(raw.AsSpan(1024 + 14), 3);
        BinaryPrimitives.WriteUInt16BigEndian(raw.AsSpan(1024 + 16), 1000);
        BinaryPrimitives.WriteUInt16BigEndian(raw.AsSpan(1024 + 18), 1594);
        BinaryPrimitives.WriteInt32BigEndian(raw.AsSpan(1024 + 20), 512);
        BinaryPrimitives.WriteUInt16BigEndian(raw.AsSpan(1024 + 28), 4);
        BinaryPrimitives.WriteUInt16BigEndian(raw.AsSpan(1024 + 34), tailContainsData ? (ushort)1592 : (ushort)1593);
        raw[1536] = 0x80;
        if (tailContainsData) raw[1536 + 1000 / 8] = 0x80;
        File.WriteAllBytes(image, raw);

        if (tailContainsData)
        {
            await Assert.ThrowsAsync<InvalidDataException>(() =>
                ProjectDiskImage.CreateFromBuildAsync("mac", image, ProjectDiskImage.Macintosh400));
            return;
        }

        var disk = await ProjectDiskImage.CreateFromBuildAsync("mac", image, ProjectDiskImage.Macintosh400);
        Assert.Equal(409_600, disk.Data.Length);
        Assert.Equal(794, BinaryPrimitives.ReadUInt16BigEndian(disk.Data.AsSpan(1024 + 18)));
        Assert.Equal(793, BinaryPrimitives.ReadUInt16BigEndian(disk.Data.AsSpan(1024 + 34)));
        Assert.Equal(0, BinaryPrimitives.ReadUInt16BigEndian(disk.Data.AsSpan(1024 + 16)));
        Assert.True(disk.Data.AsSpan(1024, 512).SequenceEqual(disk.Data.AsSpan(disk.Data.Length - 1024, 512)));
    }

    [Theory]
    [InlineData(0, 2880, 1, 224, 9, 18, 0xf0, "ibm.1440")]
    [InlineData(1, 1440, 2, 112, 3, 9, 0xf9, "ibm.720")]
    [InlineData(2, 2400, 1, 224, 7, 15, 0xf9, "ibm.1200")]
    [InlineData(3, 720, 2, 112, 2, 9, 0xfd, "ibm.360")]
    public void DosFormatsHaveTheExpectedGeometryAndKeepTheProgram(int index, int sectors, int sectorsPerCluster,
        int entries, int fatSectors, int sectorsPerTrack, int media, string fluxFormat)
    {
        var output = Path.Combine(_root.FullName, "FRTOSGUI.EXE");
        var program = Enumerable.Range(0, 12345).Select(i => (byte)(i / 9)).ToArray();
        File.WriteAllBytes(output, program);
        var medium = ProjectDiskImage.ChoicesForPlatform("dos-x86")[index];
        var image = ProjectDiskImage.Create("dos-x86", output, medium).Data;
        int Field(int offset) => BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(offset));
        Assert.Equal(sectors * 512, image.Length);
        Assert.Equal(sectors, Field(19));
        Assert.Equal(sectorsPerCluster, image[13]);
        Assert.Equal(entries, Field(17));
        Assert.Equal(fatSectors, Field(22));
        Assert.Equal(sectorsPerTrack, Field(24));
        Assert.Equal(media, image[21]);
        Assert.Equal(media, image[512]);
        Assert.Equal(0xaa55, Field(510));
        Assert.Equal(fluxFormat, medium.FluxFormat);
        var directory = (1 + 2 * fatSectors) * 512;
        Assert.True(image.AsSpan(directory, 11).SequenceEqual("FRTOSGUIEXE"u8));
        Assert.Equal(program, image.AsSpan(directory + entries * 32, program.Length).ToArray());
    }

    [Fact]
    public void SmallDosImageRejectsAProgramThatOverfillsTheDataArea()
    {
        var output = Path.Combine(_root.FullName, "FRTOSGUI.EXE");
        File.WriteAllBytes(output, new byte[ProjectDiskImage.Dos360.Size]);
        Assert.Throws<InvalidOperationException>(() => ProjectDiskImage.Create("dos-x86", output, ProjectDiskImage.Dos360));
    }

    [Theory]
    [InlineData(0, 174_848, 18, 1, 1500)]
    [InlineData(1, 349_696, 18, 1, 190000)]
    [InlineData(2, 819_200, 40, 3, 500000)]
    public void CommodoreFormatsKeepTheLabelAndACompleteFileChain(int format, int size, int directoryTrack,
        int directorySector, int programSize)
    {
        var source = Path.Combine(_root.FullName, "Example.prg");
        var program = Enumerable.Range(0, programSize).Select(i => (byte)(i / 9)).ToArray();
        File.WriteAllBytes(source, program);
        var medium = ProjectDiskImage.ChoicesForPlatform("c64")[format];
        var label = CommodoreDiskLabel.TryCreate("Disk Test", "x1");
        var image = ProjectDiskImage.Create("c64", source, medium, label).Data;
        Assert.Equal(size, image.Length);
        var gcrTracks = new[] { 21, 21, 21, 21, 21, 21, 21, 21, 21, 21, 21, 21, 21, 21, 21, 21, 21,
            19, 19, 19, 19, 19, 19, 19, 18, 18, 18, 18, 18, 18, 17, 17, 17, 17, 17 };
        int Sector(int track, int sector) => (sector + (format == 2 ? 40 * (track - 1) :
            (track > 35 ? 683 : 0) + gcrTracks.Take((track - 1) % 35).Sum())) * 256;
        var header = Sector(directoryTrack, 0);
        Assert.True(image.AsSpan(header + (format == 2 ? 4 : 0x90), 9).SequenceEqual("DISK TEST"u8));
        Assert.True(image.AsSpan(header + (format == 2 ? 0x16 : 0xa2), 2).SequenceEqual("X1"u8));
        var directory = Sector(directoryTrack, directorySector);
        Assert.Equal(0x82, image[directory + 2]);
        var track = image[directory + 3];
        var sector = image[directory + 4];
        using var buffer = new MemoryStream();
        for (var index = 0; index < (programSize + 253) / 254; index++)
        {
            var offset = Sector(track, sector);
            track = image[offset];
            sector = image[offset + 1];
            buffer.Write(image, offset + 2, track == 0 ? sector - 1 : 254);
        }
        Assert.Equal(0, track);
        Assert.Equal(program, buffer.ToArray());
    }

    [Theory]
    [InlineData("Name, with comma", "01")]
    [InlineData("Name", "001")]
    [InlineData("Đisk", "01")]
    public void DiskLabelsRejectCharactersOutsideTheRepresentableSet(string name, string id) =>
        Assert.Null(CommodoreDiskLabel.TryCreate(name, id));

    private static void AssertFat12Contents(byte[] image, byte[] program)
    {
        Assert.Equal("FRTOSGUIEXE"u8.ToArray(), image.AsSpan(19 * 512, 11).ToArray());
        Assert.Equal(program.Length, BinaryPrimitives.ReadInt32LittleEndian(image.AsSpan(19 * 512 + 28)));
        Assert.Equal(program, image.AsSpan(33 * 512, program.Length).ToArray());
        Assert.Equal(image.AsSpan(512, 9 * 512).ToArray(), image.AsSpan(10 * 512, 9 * 512).ToArray());
    }

    private static void AssertAmigaContents(byte[] image, byte[] program)
    {
        int Long(int block, int word) => BinaryPrimitives.ReadInt32BigEndian(image.AsSpan(block * 512 + word * 4));
        var header = Enumerable.Range(6, 72).Select(word => Long(880, word))
            .First(block => block != 0 && image.AsSpan(block * 512 + 433, 7).SequenceEqual("Program"u8));
        Assert.Equal(program.Length, Long(header, 81));
        Assert.Equal(16, Long(Long(header, 126), 0));
        using var buffer = new MemoryStream();
        for (var block = Long(header, 4); block != 0; block = Long(block, 4))
        {
            buffer.Write(image, block * 512 + 24, Long(block, 3));
        }
        Assert.Equal(program, buffer.ToArray());
    }

    private static void AssertD64Contents(byte[] image, byte[] program)
    {
        var directory = (17 * 21 + 1) * 256;
        Assert.Equal(0x82, image[directory + 2]);
        var track = image[directory + 3];
        var sector = image[directory + 4];
        using var buffer = new MemoryStream();
        while (track != 0)
        {
            var offset = ((track - 1) * 21 + sector) * 256;
            track = image[offset];
            sector = image[offset + 1];
            buffer.Write(image, offset + 2, track == 0 ? sector - 1 : 254);
        }
        Assert.Equal(program, buffer.ToArray());
    }

    public void Dispose() => _root.Delete(recursive: true);
}
