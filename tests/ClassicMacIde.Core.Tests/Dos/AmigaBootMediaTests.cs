using System.Buffers.Binary;
using ClassicMacIde.Core.Platforms.Emulators;
using Xunit;

namespace ClassicMacIde.Core.Tests.Dos;

public sealed class AmigaBootMediaTests
{
    private static uint Long(byte[] data, int offset) => BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(offset));

    private static uint BlockSum(byte[] image, int block)
    {
        uint sum = 0;
        for (var offset = 0; offset < 512; offset += 4)
        {
            sum += Long(image, block * 512 + offset);
        }

        return sum;
    }

    private static int Slot(string name)
    {
        uint hash = (uint)name.Length;
        foreach (var character in name)
        {
            hash = (hash * 13 + char.ToUpperInvariant(character)) & 0x7FF;
        }

        return (int)(hash % 72);
    }

    [Fact]
    public void BootDiskIsAValidOfsVolumeHoldingTheStartupScript()
    {
        var script = System.Text.Encoding.Latin1.GetBytes(AmigaBootMedia.StartupSequence("game"));
        var image = AmigaBootMedia.CreateBootDisk("Project", new Dictionary<string, byte[]> { ["s/Startup-Sequence"] = script });

        Assert.Equal(901120, image.Length);
        Assert.Equal("DOS\0", System.Text.Encoding.Latin1.GetString(image, 0, 4));
        Assert.Equal(880u, Long(image, 8));

        ulong total = 0;   // boot block checksum: the carry-wrapped sum of both blocks is all ones
        for (var offset = 0; offset < 1024; offset += 4)
        {
            total += Long(image, offset);
            total = (total & 0xFFFFFFFF) + (total >> 32);
        }

        Assert.Equal(0xFFFFFFFFul, total);

        const int root = 880;
        Assert.Equal(2u, Long(image, root * 512));
        Assert.Equal(1u, Long(image, root * 512 + 508));
        Assert.Equal(0u, BlockSum(image, root));
        Assert.Equal(0u, BlockSum(image, 881));
        Assert.Equal("Project", System.Text.Encoding.Latin1.GetString(image, root * 512 + 433, image[root * 512 + 432]));

        var directory = (int)Long(image, root * 512 + 24 + Slot("s") * 4);
        Assert.NotEqual(0, directory);
        Assert.Equal(0u, BlockSum(image, directory));
        Assert.Equal(2u, Long(image, directory * 512 + 508));
        var file = (int)Long(image, directory * 512 + 24 + Slot("Startup-Sequence") * 4);
        Assert.Equal(0u, BlockSum(image, file));
        Assert.Equal(0xFFFFFFFDu, Long(image, file * 512 + 508));
        Assert.Equal((uint)script.Length, Long(image, file * 512 + 81 * 4));
        var data = (int)Long(image, file * 512 + 16);
        Assert.Equal(8u, Long(image, data * 512));
        Assert.Equal(script, image.AsSpan(data * 512 + 24, script.Length).ToArray());
    }

    [Fact]
    public void ToolIconHasAWorkbenchDiskObjectHeader()
    {
        var icon = AmigaBootMedia.CreateToolIcon();
        Assert.Equal(0xE310, BinaryPrimitives.ReadUInt16BigEndian(icon));
        Assert.Equal(1, BinaryPrimitives.ReadUInt16BigEndian(icon.AsSpan(2)));
        Assert.Equal(3, icon[48]);                                  // do_Type = WBTOOL
        var width = BinaryPrimitives.ReadUInt16BigEndian(icon.AsSpan(12));
        var height = BinaryPrimitives.ReadUInt16BigEndian(icon.AsSpan(14));
        Assert.Equal(78 + 20 + 2 * ((width + 15) / 16 * 2) * height, icon.Length);
        Assert.Contains(icon.Skip(98), value => value != 0);
    }

    [Fact]
    public void KickstartOneThreeMachinesBootTheGeneratedFloppyAndNoOwnerDisksAreReferenced()
    {
        var a500 = WinUaeRunner.CreateConfig("amiga-500", @"C:\Amiga Files", @"C:\p\build", @"C:\p\build\amiga-run-boot.adf");
        Assert.Contains(@"floppy0=C:\p\build\amiga-run-boot.adf", a500);
        Assert.DoesNotContain("workbench", a500, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("DH1:Project:", a500);
        Assert.Contains("cpu_24bit_addressing=true", a500);

        var a1200 = WinUaeRunner.CreateConfig("amiga-1200", @"C:\Amiga Files", @"C:\p\build");
        Assert.DoesNotContain("floppy0", a1200);
    }

    [Theory]
    [InlineData("amiga-1200", "cpu_model=68020")]
    [InlineData("amiga-a3000-lores", "cpu_model=68030")]
    [InlineData("amiga-a4000-lores", "cpu_model=68040")]
    public void FastCpuMachinesUseThirtyTwoBitAddressing(string profile, string cpu)
    {
        var config = WinUaeRunner.CreateConfig(profile, @"C:\Amiga Files", @"C:\p\build");
        Assert.Contains(cpu, config);
        Assert.Contains("cpu_24bit_addressing=false", config);
        Assert.DoesNotContain("cpu_address_space_24", config);
        Assert.Equal(profile.Contains("a3000"), config.Contains("chipset_compatible=A3000"));
    }
}
