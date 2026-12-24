using ClassicMacIde.Core.Platforms.Toolchains;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class RetroDiskTests
{
    // One segment at $2000 and the run address.
    private static readonly byte[] Xex = [0xFF, 0xFF, 0x00, 0x20, 0x02, 0x20, 1, 2, 3, 0xE0, 0x02, 0xE1, 0x02, 0x00, 0x20];

    private static byte[] Tape(int address, byte[] code)
    {
        static byte[] Block(params byte[] content)
        {
            var checksum = content.Aggregate((byte)0, (a, b) => (byte)(a ^ b));
            return [(byte)(content.Length + 1), (byte)((content.Length + 1) >> 8), .. content, checksum];
        }

        return
        [
            .. Block([0, 3, .. "game      "u8, (byte)code.Length, (byte)(code.Length >> 8), (byte)address, (byte)(address >> 8), 0, 0x80]),
            .. Block([0xFF, .. code]),
        ];
    }

    [Fact]
    public void AnAtariDiskBootsItsOwnLoaderAndHoldsTheProgramFromSectorFour()
    {
        var image = AtariDisk.Create(Xex);

        Assert.Equal(AtariDisk.ImageSize, image.Length);
        Assert.Equal([0x96, 0x02, 0x80, 0x16, 0x80], image[..5]);
        Assert.Equal([0, 3, 0x00, 0x07], image[16..20]);
        Assert.Equal(Xex.Length, image[16 + AtariDisk.LengthOffset] | image[17 + AtariDisk.LengthOffset] << 8);
        Assert.Equal(Xex, image.AsSpan(16 + 3 * 128, Xex.Length).ToArray());
        Assert.Equal(92_160, ProjectDiskImage.Atari.ToFlux(image).Length);
        Assert.Equal(".img", ProjectDiskImage.Atari.FluxExtension);
    }

    [Theory]
    [InlineData(new byte[] { 1, 2, 3 })]
    [InlineData(new byte[] { 0xFF, 0xFF, 0x00, 0x20, 0x00, 0x20, 1 })]                                           // no run address
    [InlineData(new byte[] { 0xFF, 0xFF, 0x00, 0x08, 0x00, 0x08, 1, 0xE0, 0x02, 0xE1, 0x02, 0x00, 0x08 })]       // over the loader
    public void AnAtariDiskRejectsAProgramTheLoaderCannotRun(byte[] program) =>
        Assert.Throws<InvalidDataException>(() => AtariDisk.Create(program));

    [Fact]
    public void TheEmbeddedAtariLoaderIsTheAssembledSource()
    {
        var home = Environment.GetEnvironmentVariable("CC65_HOME");
        if (home is null || !File.Exists(Path.Combine(home, "bin", "ca65.exe")))
        {
            return;
        }

        var work = Directory.CreateTempSubdirectory("cms-boot-");
        try
        {
            var source = Path.Combine(GuestEmulator.RepoRoot(), "src", "ClassicMacIde.Core", "Platforms", "Toolchains", "atari_boot.s");
            var code = Path.Combine(work.FullName, "boot.o");
            var binary = Path.Combine(work.FullName, "boot.bin");
            foreach (var (tool, arguments) in new[] { ("ca65", new[] { "-o", code, source }), ("ld65", ["-t", "none", "-o", binary, code]) })
            {
                using var process = System.Diagnostics.Process.Start(Path.Combine(home, "bin", tool + ".exe"), arguments);
                process.WaitForExit();
                Assert.Equal(0, process.ExitCode);
            }

            Assert.Equal(File.ReadAllBytes(binary), AtariDisk.Loader.ToArray());
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    [Fact]
    public void APlus3DiskHasALoaderCalledDiskAndTheCodeOfTheTape()
    {
        var code = Enumerable.Range(0, 20_000).Select(i => (byte)i).ToArray();

        var image = Plus3Disk.Create(Tape(32768, code));

        Assert.Equal(Plus3Disk.ImageSize, image.Length);
        Assert.StartsWith("MV - CPCEMU", System.Text.Encoding.ASCII.GetString(image, 0, 11));
        var raw = ProjectDiskImage.SpectrumPlus3.ToFlux(image);
        Assert.Equal(184_320, raw.Length);
        var directory = raw.AsSpan(9 * 512, 2048).ToArray();
        string Name(int entry) => System.Text.Encoding.ASCII.GetString(directory, entry * 32 + 1, 8).TrimEnd();
        Assert.Equal("DISK", Name(0));
        Assert.Equal("CODE0", Name(1));
        // 20128 bytes take 20 one-kilobyte blocks, so two extents.
        Assert.Equal("CODE0", Name(2));
        Assert.Equal(1, directory[2 * 32 + 12]);
        var first = directory[32 + 16];
        var file = raw.AsSpan(9 * 512 + first * 1024, 128 + 100).ToArray();
        Assert.Equal("PLUS3DOS", System.Text.Encoding.ASCII.GetString(file, 0, 8));
        Assert.Equal((byte)file.Take(127).Sum(b => b), file[127]);
        Assert.Equal(code.Take(100), file.Skip(128));
    }

    [Fact]
    public void EachNewPlatformHasADiskOfItsOwn()
    {
        Assert.Same(ProjectDiskImage.Atari, ProjectDiskImage.ForPlatform("atari8"));
        Assert.Same(ProjectDiskImage.SpectrumPlus3, ProjectDiskImage.ForPlatform("zx-spectrum"));
        Assert.Same(ProjectDiskImage.Commodore, ProjectDiskImage.ForPlatform("vic20"));
    }
}
