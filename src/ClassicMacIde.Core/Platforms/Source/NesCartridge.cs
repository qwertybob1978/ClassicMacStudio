using System.Security.Cryptography;
using System.Text.Json;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>The parts of an iNES / NES 2.0 image.</summary>
public sealed record NesImage(int Mapper, byte[] Prg, byte[] Chr, int PrgRamBytes, int ChrRamBytes, bool Pal);

/// <summary>
/// Reads the cartridge image the build makes and writes what an EPROM programmer needs: the raw PRG chip image without
/// the 16-byte header, a manifest and a burn sheet. Nothing is programmed by ClassicStudio.
/// </summary>
public static class NesCartridge
{
    public const string PrgFile = "prg.bin";
    public const string ManifestFile = "programming-manifest.json";
    public const string SheetFile = "burn-sheet.txt";

    public static NesImage Read(byte[] image)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (image.Length < 16 || image[0] != 'N' || image[1] != 'E' || image[2] != 'S' || image[3] != 0x1A)
        {
            throw new InvalidDataException("Not an iNES image.");
        }

        var nes2 = (image[7] & 0x0C) == 0x08;
        var prg = image[4] * 16384;
        var chr = image[5] * 8192;
        if (image.Length != 16 + prg + chr)
        {
            throw new InvalidDataException($"The image is {image.Length} bytes; the header promises {16 + prg + chr}.");
        }

        static int Ram(int shift) => shift == 0 ? 0 : 64 << shift;
        return new NesImage(
            (image[6] >> 4) | (image[7] & 0xF0), image.AsSpan(16, prg).ToArray(), image.AsSpan(16 + prg, chr).ToArray(),
            nes2 ? Ram(image[10] & 15) : 0, nes2 ? Ram(image[11] & 15) : 0, nes2 && (image[12] & 3) == 1);
    }

    public static void WriteEprom(string nesFile, string directory)
    {
        var cartridge = Read(File.ReadAllBytes(nesFile));
        if (cartridge.Mapper != 1 || cartridge.Prg.Length != 32768 || cartridge.Chr.Length != 0)
        {
            throw new InvalidDataException("The EPROM export is written for ClassicStudio's board profile: mapper 1, 32 KB PRG-ROM, CHR-RAM.");
        }

        Directory.CreateDirectory(directory);
        File.WriteAllBytes(Path.Combine(directory, PrgFile), cartridge.Prg);
        var checksum = cartridge.Prg.Aggregate(0, (sum, value) => (sum + value) & 0xFFFF);
        var sha = Convert.ToHexStringLower(SHA256.HashData(cartridge.Prg));
        var manifest = new
        {
            board = "NES MMC1 SNROM-style: 32 KB PRG-ROM, 8 KB CHR-RAM, 8 KB PRG-RAM",
            mapper = cartridge.Mapper,
            chips = new[]
            {
                new
                {
                    file = PrgFile, role = "PRG-ROM", device = "27C256 or compatible (32 K x 8)", capacityBytes = 32768,
                    dataWidth = 8, offset = 0, lengthBytes = cartridge.Prg.Length, padding = "0x00 (already in the image)",
                    interleave = "none", bank = 0, checksum16 = $"0x{checksum:X4}", sha256 = sha,
                },
            },
            timing = cartridge.Pal ? "PAL" : "NTSC",
            boardWiring = "Cartridge boards do not use the 27C256 pinout for PRG-ROM: an adapter or rewiring is needed. Check your board's own documentation; ClassicStudio does not give pin numbers.",
            verified = "Not tried on physical hardware.",
        };
        File.WriteAllText(Path.Combine(directory, ManifestFile), JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
        File.WriteAllText(Path.Combine(directory, SheetFile),
            $"""
            Burn sheet: {Path.GetFileName(nesFile)}

            Chip      27C256 or compatible, 32768 x 8, one device
            File      {PrgFile} ({cartridge.Prg.Length} bytes, no iNES header)
            Checksum  0x{checksum:X4} (16-bit sum)
            SHA-256   {sha}
            Board     mapper 1 (MMC1), 8 KB CHR-RAM, 8 KB PRG-RAM; {(cartridge.Pal ? "PAL" : "NTSC")} console

            1. Choose the exact chip in your programmer's software; check its programming voltage.
            2. Blank check, load {PrgFile}, program, then verify by reading back.
            3. Cartridge boards do not use the EPROM's pinout for PRG-ROM: use an adapter made for your board.

            The image has not been tried on physical hardware.
            """.ReplaceLineEndings("\r\n"));
    }
}
