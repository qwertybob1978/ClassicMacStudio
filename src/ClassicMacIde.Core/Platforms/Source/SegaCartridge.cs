using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The Sega cartridge image: checks its header, marks a Game Gear image as one, and writes what an EPROM programmer
/// needs (the image padded to the chip size, a manifest and a burn sheet). Nothing is programmed by ClassicStudio.
/// </summary>
public static class SegaCartridge
{
    public const string RomFile = "rom.bin";
    public const string ManifestFile = "programming-manifest.json";
    public const string SheetFile = "burn-sheet.txt";

    /// <summary>The "TMR SEGA" header at the end of the first 32 KB; export Master Systems check it.</summary>
    public const int HeaderOffset = 0x7FF0;

    /// <summary>Region 4: Master System export; region 6: Game Gear export. Size code C: the checksum covers 32 KB.</summary>
    private const byte SmsRegion = 0x4C;
    private const byte GameGearRegion = 0x6C;

    public static void Check(byte[] rom)
    {
        ArgumentNullException.ThrowIfNull(rom);
        if (rom.Length < 0x8000 || rom.Length % 0x4000 != 0)
        {
            throw new InvalidDataException($"A Sega ROM is whole 16 KB banks, at least two; this one is {rom.Length} bytes.");
        }

        if (!rom.AsSpan(HeaderOffset, 8).SequenceEqual("TMR SEGA"u8))
        {
            throw new InvalidDataException("The ROM has no TMR SEGA header.");
        }
    }

    /// <summary>Checks the image the build made and sets its region byte (appmake always writes the Master System one).</summary>
    public static void Finish(string romFile, bool gameGear)
    {
        var rom = File.ReadAllBytes(romFile);
        Check(rom);
        rom[HeaderOffset + 15] = gameGear ? GameGearRegion : SmsRegion;
        File.WriteAllBytes(romFile, rom);
    }

    /// <summary>The EPROM that holds a ROM of this size.</summary>
    public static (string Device, int Capacity) Chip(int length) => length switch
    {
        <= 0x8000 => ("27C256 (32 K x 8)", 0x8000),
        <= 0x10000 => ("27C512 (64 K x 8)", 0x10000),
        <= 0x20000 => ("27C010 (128 K x 8)", 0x20000),
        <= 0x40000 => ("27C020 (256 K x 8)", 0x40000),
        <= 0x80000 => ("27C040 (512 K x 8)", 0x80000),
        _ => throw new InvalidDataException($"The ROM is {length} bytes; the EPROM export goes up to 512 KB."),
    };

    public static void WriteEprom(string romFile, string directory)
    {
        var rom = File.ReadAllBytes(romFile);
        Check(rom);
        var (device, capacity) = Chip(rom.Length);
        var image = new byte[capacity];
        Array.Fill(image, (byte)0xFF);
        rom.CopyTo(image, 0);
        Directory.CreateDirectory(directory);
        File.WriteAllBytes(Path.Combine(directory, RomFile), image);
        var checksum = image.Aggregate(0, (sum, value) => (sum + value) & 0xFFFF);
        var sha = Convert.ToHexStringLower(SHA256.HashData(image));
        var gameGear = (rom[HeaderOffset + 15] & 0xF0) == (GameGearRegion & 0xF0);
        var board = gameGear ? "Game Gear" : "Master System";
        var mapper = rom.Length > 0xC000 ? "Sega mapper required (the ROM is larger than 48 KB)" : "up to 48 KB: no bank switching needed beyond bank 2";
        var manifest = new
        {
            board = $"{board} cartridge, {mapper}",
            chips = new[]
            {
                new
                {
                    file = RomFile, role = "program and data ROM", device, capacityBytes = capacity, dataWidth = 8, offset = 0,
                    lengthBytes = rom.Length, padding = "0xFF", interleave = "none", banks = rom.Length / 0x4000,
                    checksum16 = $"0x{checksum:X4}", sha256 = sha,
                },
            },
            boardWiring = "Depends on the cartridge board: check its documentation. ClassicStudio does not give pin numbers.",
            verified = "Not tried on physical hardware.",
        };
        File.WriteAllText(Path.Combine(directory, ManifestFile), JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
        var sheet = new StringBuilder()
            .AppendLine($"Burn sheet: {Path.GetFileName(romFile)}")
            .AppendLine()
            .AppendLine($"Chip      {device}, one device")
            .AppendLine($"File      {RomFile} ({capacity} bytes; {rom.Length} bytes of ROM, padded with FF)")
            .AppendLine($"Checksum  0x{checksum:X4} (16-bit sum)")
            .AppendLine($"SHA-256   {sha}")
            .AppendLine($"Board     {board}; {mapper}")
            .AppendLine()
            .AppendLine("1. Choose the exact chip in your programmer's software; check its programming voltage.")
            .AppendLine($"2. Blank check, load {RomFile}, program, then verify by reading back.")
            .AppendLine("3. Check the chip's pinout against your cartridge board; rewire or use an adapter where they differ.")
            .AppendLine()
            .AppendLine("The image has not been tried on physical hardware.");
        File.WriteAllText(Path.Combine(directory, SheetFile), sheet.ToString().ReplaceLineEndings("\r\n"));
    }
}
