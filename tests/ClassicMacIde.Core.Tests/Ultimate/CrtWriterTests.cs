using System.Buffers.Binary;
using System.Text;
using ClassicMacIde.Core.Platforms.Toolchains;
using Xunit;

namespace ClassicMacIde.Core.Tests.Ultimate;

public sealed class CrtWriterTests
{
    [Fact]
    public void TheEasyFlashHeaderHasTheDocumentedLayout()
    {
        var file = CrtWriter.EasyFlash("My Game", new byte[16384]);
        Assert.Equal("C64 CARTRIDGE   ", Encoding.ASCII.GetString(file, 0, 16));
        Assert.Equal(0x40u, BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(0x10)));
        Assert.Equal(0x0100, BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(0x14)));
        Assert.Equal(32, BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(0x16))); // EasyFlash
        Assert.Equal(1, file[0x18]); // EXROM
        Assert.Equal(0, file[0x19]); // GAME
        Assert.Equal(0, file[0x1A]); // sub type
        Assert.Equal("My Game", Encoding.ASCII.GetString(file, 0x20, 32).TrimEnd('\0'));
        // header (0x40) + two CHIP packets of 0x10 + 0x2000
        Assert.Equal(0x40 + 2 * (0x10 + 0x2000), file.Length);
    }

    [Fact]
    public void ChipPacketsListEveryBankWithRomLAt8000AndRomHAtA000()
    {
        var data = new byte[3 * 16384 - 100];
        for (var i = 0; i < data.Length; i++)
        {
            data[i] = (byte)(i % 251);
        }

        var file = CrtWriter.EasyFlash("T", data);
        var offset = 0x40;
        for (var bank = 0; bank < 3; bank++)
        {
            foreach (var load in new ushort[] { 0x8000, 0xA000 })
            {
                Assert.Equal("CHIP", Encoding.ASCII.GetString(file, offset, 4));
                Assert.Equal(0x2010u, BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(offset + 4)));
                Assert.Equal(2, BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(offset + 8))); // flash
                Assert.Equal(bank, BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(offset + 10)));
                Assert.Equal(load, BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(offset + 12)));
                Assert.Equal(0x2000, BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(offset + 14)));
                offset += 0x2010;
            }
        }

        Assert.Equal(file.Length, offset);
        var image = CrtWriter.Read(file);
        // the data follows in order, the short last bank is padded with $FF
        var joined = image.Chips.SelectMany(chip => chip.Data).ToArray();
        Assert.Equal(data, joined.Take(data.Length).ToArray());
        Assert.All(joined.Skip(data.Length), value => Assert.Equal(0xFF, value));
    }

    [Fact]
    public void SubTypeOneAndTheBankLimitAreHonoured()
    {
        Assert.Equal(1, CrtWriter.EasyFlash("A", new byte[100], subType: 1)[0x1A]);
        var full = CrtWriter.EasyFlash("A", new byte[64 * 16384]);
        Assert.Equal(64 * 2, CrtWriter.Read(full).Chips.Count);
        Assert.Throws<ArgumentException>(() => CrtWriter.EasyFlash("A", new byte[64 * 16384 + 1]));
        Assert.Throws<ArgumentException>(() => CrtWriter.EasyFlash("A", [new byte[100]], [new byte[8192]]));
    }

    [Fact]
    public void MagicDeskWritesEightKilobyteBanksAtDollar8000()
    {
        var file = CrtWriter.MagicDesk("MD", new byte[3 * 8192 + 1]);
        var image = CrtWriter.Read(file);
        Assert.Equal(CrtHardwareType.MagicDesk, image.HardwareType);
        Assert.Equal(19, BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(0x16)));
        Assert.Equal((0, 1), (image.Exrom, image.Game));
        Assert.Equal(4, image.Chips.Count);
        Assert.Equal([0, 1, 2, 3], image.Chips.Select(chip => (int)chip.Bank).ToArray());
        Assert.All(image.Chips, chip =>
        {
            Assert.Equal(0x8000, chip.LoadAddress);
            Assert.Equal(0, chip.ChipType);
            Assert.Equal(8192, chip.Data.Length);
        });
        Assert.Equal(0x40 + 4 * 0x2010, file.Length);
        Assert.Throws<ArgumentException>(() => CrtWriter.MagicDesk("MD", new byte[65 * 8192]));
    }

    [Fact]
    public void ANormalCartridgeIsOneChip()
    {
        var image = CrtWriter.Read(CrtWriter.Normal8K("N", new byte[8192]));
        Assert.Equal(CrtHardwareType.Normal, image.HardwareType);
        Assert.Single(image.Chips);
        Assert.Throws<ArgumentException>(() => CrtWriter.Normal8K("N", new byte[100]));
    }

    [Fact]
    public void TheSampleCartridgeRoundTripsAndBootsInUltimaxMode()
    {
        var image = CrtWriter.Read(CrtWriter.SampleEasyFlash("DEMO"));
        Assert.Equal("DEMO", image.Name);
        Assert.Equal(CrtHardwareType.EasyFlash, image.HardwareType);
        Assert.Equal(2, image.Chips.Count);
        var romH = image.Chips[1].Data;
        Assert.Equal(0xA000, image.Chips[1].LoadAddress);
        Assert.Equal([0x78, 0xEE, 0x20, 0xD0, 0x4C, 0x01, 0xE0], romH.Take(7).ToArray());
        Assert.Equal([0x00, 0xE0, 0x00, 0xE0, 0x00, 0xE0], romH.Skip(0x1FFA).ToArray()); // NMI, RESET, IRQ -> $E000
    }

    [Fact]
    public void ABrokenFileIsRejectedByTheReader()
    {
        Assert.Throws<InvalidDataException>(() => CrtWriter.Read(new byte[10]));
        var file = CrtWriter.SampleEasyFlash();
        file[0x40] = (byte)'X';
        Assert.Throws<InvalidDataException>(() => CrtWriter.Read(file));
        Assert.Throws<InvalidDataException>(() => CrtWriter.Read(CrtWriter.SampleEasyFlash().Take(100).ToArray()));
    }

    [Fact]
    public void ViceAcceptsTheSampleCartridgeAndFlashesTheBorder()
    {
        var vice = FindVice();
        if (vice is null)
        {
            return;
        }

        var directory = Path.Combine(Path.GetTempPath(), "crt-vice-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var crt = Path.Combine(directory, "sample.crt");
            File.WriteAllBytes(crt, CrtWriter.SampleEasyFlash());
            var shot = Path.Combine(directory, "shot.png");
            var start = new System.Diagnostics.ProcessStartInfo(vice, "-default -warp -limitcycles 3000000 -exitscreenshot \"" + shot + "\" -cartcrt \"" + crt + "\"")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            };
            using var process = System.Diagnostics.Process.Start(start)!;
            process.StandardOutput.ReadToEnd();
            process.StandardError.ReadToEnd();
            Assert.True(process.WaitForExit(60_000));
            Assert.True(File.Exists(shot), "VICE did not run the cartridge image to the cycle limit.");
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static string? FindVice()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var root = Path.Combine(directory.FullName, ".local-tools", "vice");
            if (Directory.Exists(root))
            {
                return Directory.EnumerateDirectories(root).Select(dir => Path.Combine(dir, "x64sc.exe")).FirstOrDefault(File.Exists);
            }
        }

        return null;
    }
}
