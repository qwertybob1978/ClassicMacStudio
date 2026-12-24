using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ClassicMacIde.Core.Platforms.Toolchains;

/// <summary>The cartridge header of a Game Boy ROM.</summary>
public sealed record GameBoyHeader(
    string Title, bool ColorOnly, byte CartridgeType, int RomBytes, int RamBytes, bool HeaderChecksumValid, bool GlobalChecksumValid);

/// <summary>
/// Reads and checks Game Boy ROMs and writes programmer images: one BIN per chip of a board profile, a
/// <c>programming-manifest.json</c> and a burn sheet. Nothing here talks to a programmer.
/// </summary>
public static class GameBoyCartridge
{
    public sealed record Chip(string Name, int Bytes);

    private static readonly Chip RomOnlyChip = new("27C256", 32 * 1024);
    private static readonly Chip[] Mbc5Chips =
        [new("27C010", 128 * 1024), new("27C020", 256 * 1024), new("27C040", 512 * 1024), new("27C080", 1024 * 1024)];

    public static GameBoyHeader ReadHeader(IReadOnlyList<byte> rom)
    {
        if (rom.Count < 0x8000) throw new InvalidDataException("A Game Boy ROM is at least 32 KB.");
        var title = Encoding.ASCII.GetString([.. rom.Skip(0x134).Take((rom[0x143] & 0x80) != 0 ? 11 : 16).TakeWhile(b => b != 0)]);
        byte header = 0;
        for (var i = 0x134; i <= 0x14C; i++) header = (byte)(header - rom[i] - 1);
        var global = 0;
        for (var i = 0; i < rom.Count; i++)
            if (i is not (0x14E or 0x14F)) global = (global + rom[i]) & 0xFFFF;
        var ram = rom[0x149] switch { 2 => 8 * 1024, 3 => 32 * 1024, 4 => 128 * 1024, 5 => 64 * 1024, _ => 0 };
        return new(title, rom[0x143] == 0xC0, rom[0x147], 0x8000 << rom[0x148], ram,
            header == rom[0x14D], global == ((rom[0x14E] << 8) | rom[0x14F]));
    }

    /// <summary>The chip of the board a ROM fits: ROM-only boards hold 32 KB, MBC5 boards a 27C010 to 27C080.</summary>
    public static (string Board, Chip Chip) BoardFor(GameBoyHeader header, int length)
    {
        if (header.CartridgeType == 0x00)
        {
            return length <= RomOnlyChip.Bytes ? ("rom-only-32k", RomOnlyChip)
                : throw new InvalidDataException("A ROM without a mapper holds 32 KB.");
        }

        if (header.CartridgeType is < 0x19 or > 0x1E)
            throw new InvalidDataException($"No board profile for cartridge type 0x{header.CartridgeType:X2}.");
        var chip = Mbc5Chips.FirstOrDefault(c => c.Bytes >= length)
            ?? throw new InvalidDataException($"The ROM ({length} bytes) is larger than the largest chip of the MBC5 profile.");
        return ("mbc5-ram-battery", chip);
    }

    /// <summary>Writes the programmer files of a ROM into <paramref name="directory"/> and returns their paths.</summary>
    public static IReadOnlyList<string> ExportEprom(string romPath, string directory)
    {
        var rom = File.ReadAllBytes(romPath);
        var header = ReadHeader(rom);
        if (!header.HeaderChecksumValid) throw new InvalidDataException("The ROM's header checksum is wrong.");
        var (board, chip) = BoardFor(header, rom.Length);
        var image = new byte[chip.Bytes];
        Array.Fill(image, (byte)0xFF);
        rom.CopyTo(image, 0);
        Directory.CreateDirectory(directory);
        var name = Path.GetFileNameWithoutExtension(romPath) + "." + chip.Name + ".bin";
        var binary = Path.Combine(directory, name);
        File.WriteAllBytes(binary, image);
        var sum = image.Aggregate(0, (total, value) => (total + value) & 0xFFFF);
        var manifest = Path.Combine(directory, "programming-manifest.json");
        File.WriteAllText(manifest, JsonSerializer.Serialize(new
        {
            boardProfile = board,
            chips = new[]
            {
                new
                {
                    file = name, device = chip.Name, capacityBytes = chip.Bytes, dataWidthBits = 8, offset = 0,
                    paddingByte = "0xFF", interleave = "none", bankIndex = 0,
                    sha256 = Convert.ToHexString(SHA256.HashData(image)), checksum16 = "0x" + sum.ToString("X4"),
                },
            },
            romBytes = rom.Length,
            cartridgeType = "0x" + header.CartridgeType.ToString("X2"),
            saveRamBytes = header.RamBytes,
            wiring = "Assumed, not verified on hardware: the board connects the chip as its mapper (or, for ROM only, the cartridge bus) expects. Check the board's schematic and the chip's data sheet, including package and voltages, before programming.",
        }, new JsonSerializerOptions { WriteIndented = true }) + "\n");
        var sheet = Path.Combine(directory, "burn-sheet.txt");
        File.WriteAllText(sheet, $"""
            Game Boy cartridge: {header.Title}
            Board profile:   {board}
            Chip:            {chip.Name} ({chip.Bytes / 1024} KB x 8), 1 piece
            Image:           {name} (ROM {rom.Length} bytes, the rest 0xFF)
            Checksum (16):   0x{sum:X4}
            Save RAM:        {header.RamBytes / 1024} KB{(header.RamBytes > 0 ? " with battery" : "")}

            1. In your programmer software (for example XGecu Xgpro) select the exact device printed on the chip.
            2. Blank check (erase first if needed), load the image, program, then verify.
            3. ClassicStudio does not program chips, and this board profile was not tested on hardware.

            """.ReplaceLineEndings("\r\n"));
        return [binary, manifest, sheet];
    }
}
