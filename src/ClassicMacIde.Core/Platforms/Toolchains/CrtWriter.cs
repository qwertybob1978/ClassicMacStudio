using System.Buffers.Binary;
using System.Text;

namespace ClassicMacIde.Core.Platforms.Toolchains;

/// <summary>The cartridge hardware types of the VICE <c>.crt</c> format the IDE writes.</summary>
public enum CrtHardwareType : ushort
{
    /// <summary>Normal cartridge: 8 KB, 16 KB or Ultimax.</summary>
    Normal = 0,

    /// <summary>Magic Desk, Domark, HES Australia: 8 KB banks at $8000.</summary>
    MagicDesk = 19,

    /// <summary>EasyFlash: banked ROML ($8000) and ROMH ($A000 or, in Ultimax, $E000), 16 KB per bank.</summary>
    EasyFlash = 32,
}

/// <summary>One CHIP packet of a <c>.crt</c> file.</summary>
public sealed record CrtChip(ushort ChipType, ushort Bank, ushort LoadAddress, byte[] Data);

/// <summary>A decoded <c>.crt</c> file (for tests and for checking an image).</summary>
public sealed record CrtImage(
    ushort Version, CrtHardwareType HardwareType, byte Exrom, byte Game, byte SubType, string Name, IReadOnlyList<CrtChip> Chips);

/// <summary>
/// Writes cartridge images in the VICE <c>.crt</c> format: a 64-byte header (signature <c>C64 CARTRIDGE   </c>, header
/// length, version, hardware type, EXROM and GAME lines, sub type, 32-byte name) followed by one CHIP packet per 8 KB or
/// 16 KB bank part (signature <c>CHIP</c>, packet length, chip type, bank, load address, size, data). Everything is big endian.
/// The Commodore 64 Ultimate runs these files (Run Cartridge, or the REST route run_crt), including EasyFlash and Magic Desk.
/// </summary>
public static class CrtWriter
{
    public const string Signature = "C64 CARTRIDGE   ";

    /// <summary>The signature of a Commodore 128 cartridge file (VICE, format version 2).</summary>
    public const string C128Signature = "C128 CARTRIDGE  ";
    public const int C128BankSize = 0x4000;
    public const int HeaderLength = 0x40;
    public const int ChipHeaderLength = 0x10;
    public const int BankSize = 0x2000;
    public const int EasyFlashMaxBanks = 64;
    public const int MagicDeskMaxBanks = 64;
    public const ushort CurrentVersion = 0x0100;

    /// <summary>
    /// An EasyFlash image from a binary: each 16 KB of <paramref name="data"/> is one bank, the first 8 KB of it ROML
    /// ($8000) and the second ROMH ($A000); a short last bank is padded with $FF. EasyFlash starts in Ultimax mode, so
    /// the reset vectors have to be at the end of bank 0's ROMH part. <paramref name="subType"/> 1 keeps the I/O 2
    /// area ($DF00-$DF1F) free for the REU.
    /// </summary>
    public static byte[] EasyFlash(string name, byte[] data, byte subType = 0)
    {
        ArgumentNullException.ThrowIfNull(data);
        var banks = Math.Max(1, (data.Length + 2 * BankSize - 1) / (2 * BankSize));
        var low = new List<byte[]>();
        var high = new List<byte[]>();
        for (var bank = 0; bank < banks; bank++)
        {
            low.Add(Slice(data, bank * 2 * BankSize, BankSize));
            high.Add(Slice(data, (bank * 2 + 1) * BankSize, BankSize));
        }

        return EasyFlash(name, low, high, subType);
    }

    /// <summary>An EasyFlash image from explicit 8 KB ROML and ROMH parts of every bank (both lists have one entry per bank).</summary>
    public static byte[] EasyFlash(string name, IReadOnlyList<byte[]> romL, IReadOnlyList<byte[]> romH, byte subType = 0)
    {
        ArgumentNullException.ThrowIfNull(romL);
        ArgumentNullException.ThrowIfNull(romH);
        if (romL.Count == 0 || romL.Count != romH.Count)
        {
            throw new ArgumentException("EasyFlash needs the same, non-zero number of ROML and ROMH parts.");
        }

        if (romL.Count > EasyFlashMaxBanks)
        {
            throw new ArgumentException($"EasyFlash has at most {EasyFlashMaxBanks} banks (1 MB); got {romL.Count}.");
        }

        if (romL.Concat(romH).Any(part => part.Length != BankSize))
        {
            throw new ArgumentException($"Every EasyFlash bank part must be exactly {BankSize} bytes.");
        }

        using var stream = new MemoryStream();
        // EasyFlash starts in Ultimax mode: EXROM high (1), GAME low (0).
        WriteHeader(stream, CrtHardwareType.EasyFlash, exrom: 1, game: 0, subType, name);
        for (var bank = 0; bank < romL.Count; bank++)
        {
            WriteChip(stream, 2, (ushort)bank, 0x8000, romL[bank]);
            WriteChip(stream, 2, (ushort)bank, 0xA000, romH[bank]);
        }

        return stream.ToArray();
    }

    /// <summary>A Magic Desk image: 8 KB banks at $8000 (1 to 64 banks), 8 KB mode (EXROM low, GAME high).</summary>
    public static byte[] MagicDesk(string name, IReadOnlyList<byte[]> banks)
    {
        ArgumentNullException.ThrowIfNull(banks);
        if (banks.Count is 0 or > MagicDeskMaxBanks)
        {
            throw new ArgumentException($"Magic Desk has 1 to {MagicDeskMaxBanks} banks; got {banks.Count}.");
        }

        if (banks.Any(part => part.Length != BankSize))
        {
            throw new ArgumentException($"Every Magic Desk bank must be exactly {BankSize} bytes.");
        }

        using var stream = new MemoryStream();
        WriteHeader(stream, CrtHardwareType.MagicDesk, exrom: 0, game: 1, subType: 0, name);
        for (var bank = 0; bank < banks.Count; bank++)
        {
            WriteChip(stream, 0, (ushort)bank, 0x8000, banks[bank]);
        }

        return stream.ToArray();
    }

    /// <summary>
    /// A Commodore 128 Magic Desk 128 image (hardware type 4 of the C128 cartridge types): 16 KB external function ROM banks
    /// at $8000, selected through $DE00.
    /// </summary>
    public static byte[] C128MagicDesk(string name, IReadOnlyList<byte[]> banks)
    {
        ArgumentNullException.ThrowIfNull(banks);
        if (banks.Count is 0 or > MagicDeskMaxBanks)
        {
            throw new ArgumentException($"Magic Desk 128 has 1 to {MagicDeskMaxBanks} banks; got {banks.Count}.");
        }

        if (banks.Any(part => part.Length != C128BankSize))
        {
            throw new ArgumentException($"Every Magic Desk 128 bank must be exactly {C128BankSize} bytes.");
        }

        using var stream = new MemoryStream();
        WriteHeader(stream, (CrtHardwareType)4, exrom: 0, game: 0, subType: 0, name, C128Signature, 0x0200);
        for (var bank = 0; bank < banks.Count; bank++)
        {
            WriteChip(stream, 0, (ushort)bank, 0x8000, banks[bank]);
        }

        return stream.ToArray();
    }

    /// <summary>A Magic Desk image from a binary: each 8 KB is one bank, the last padded with $FF.</summary>
    public static byte[] MagicDesk(string name, byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var count = Math.Max(1, (data.Length + BankSize - 1) / BankSize);
        return MagicDesk(name, Enumerable.Range(0, count).Select(i => Slice(data, i * BankSize, BankSize)).ToArray());
    }

    /// <summary>A normal 8 KB cartridge (ROML at $8000, EXROM low, GAME high).</summary>
    public static byte[] Normal8K(string name, byte[] rom)
    {
        ArgumentNullException.ThrowIfNull(rom);
        if (rom.Length != BankSize)
        {
            throw new ArgumentException($"A normal 8 KB cartridge image is exactly {BankSize} bytes.");
        }

        using var stream = new MemoryStream();
        WriteHeader(stream, CrtHardwareType.Normal, exrom: 0, game: 1, subType: 0, name);
        WriteChip(stream, 0, 0, 0x8000, rom);
        return stream.ToArray();
    }

    /// <summary>
    /// A tiny EasyFlash cartridge for tests and for checking the deployment path: it boots in Ultimax mode and cycles
    /// the border colour forever. The code sits at $E000 of bank 0's ROMH part with the reset vectors at its end.
    /// </summary>
    public static byte[] SampleEasyFlash(string name = "SAMPLE", byte subType = 0)
    {
        var romL = new byte[BankSize];
        Array.Fill(romL, (byte)0xFF);
        var romH = new byte[BankSize];
        Array.Fill(romH, (byte)0xFF);
        byte[] code =
        [
            0x78,             // E000  SEI
            0xEE, 0x20, 0xD0, // E001  INC $D020
            0x4C, 0x01, 0xE0, // E004  JMP $E001
        ];
        code.CopyTo(romH, 0);
        // NMI, RESET and IRQ vectors at $FFFA..$FFFF = offset $1FFA.. in the ROMH image: all start at $E000.
        romH[0x1FFA] = 0x00;
        romH[0x1FFB] = 0xE0;
        romH[0x1FFC] = 0x00;
        romH[0x1FFD] = 0xE0;
        romH[0x1FFE] = 0x00;
        romH[0x1FFF] = 0xE0;
        return EasyFlash(name, [romL], [romH], subType);
    }

    /// <summary>Reads back a <c>.crt</c> file; throws <see cref="InvalidDataException"/> when it is not well formed.</summary>
    public static CrtImage Read(byte[] file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (file.Length < HeaderLength || Encoding.ASCII.GetString(file, 0, 16) is not (Signature or C128Signature))
        {
            throw new InvalidDataException("Not a C64 cartridge file.");
        }

        var headerLength = BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(0x10));
        if (headerLength < HeaderLength || headerLength > file.Length)
        {
            throw new InvalidDataException("Bad cartridge header length.");
        }

        var version = BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(0x14));
        var type = (CrtHardwareType)BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(0x16));
        var name = Encoding.ASCII.GetString(file, 0x20, 32).TrimEnd('\0');
        var chips = new List<CrtChip>();
        var position = (int)headerLength;
        while (position < file.Length)
        {
            if (position + ChipHeaderLength > file.Length || Encoding.ASCII.GetString(file, position, 4) != "CHIP")
            {
                throw new InvalidDataException($"Expected a CHIP packet at offset {position}.");
            }

            var packet = (int)BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(position + 4));
            var chipType = BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(position + 8));
            var bank = BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(position + 10));
            var load = BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(position + 12));
            var size = BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(position + 14));
            if (packet != ChipHeaderLength + size || position + packet > file.Length)
            {
                throw new InvalidDataException($"The CHIP packet at offset {position} has an inconsistent length.");
            }

            chips.Add(new CrtChip(chipType, bank, load, file.AsSpan(position + ChipHeaderLength, size).ToArray()));
            position += packet;
        }

        return new CrtImage(version, type, file[0x18], file[0x19], file[0x1A], name, chips);
    }

    private static byte[] Slice(byte[] data, int offset, int length)
    {
        var part = new byte[length];
        Array.Fill(part, (byte)0xFF);
        if (offset < data.Length)
        {
            Array.Copy(data, offset, part, 0, Math.Min(length, data.Length - offset));
        }

        return part;
    }

    private static void WriteHeader(Stream stream, CrtHardwareType type, byte exrom, byte game, byte subType, string name,
        string signature = Signature, ushort version = CurrentVersion)
    {
        var header = new byte[HeaderLength];
        Encoding.ASCII.GetBytes(signature).CopyTo(header, 0);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(0x10), HeaderLength);
        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(0x14), version);
        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(0x16), (ushort)type);
        header[0x18] = exrom;
        header[0x19] = game;
        header[0x1A] = subType;
        var ascii = Encoding.ASCII.GetBytes(new string((name ?? string.Empty).Where(c => c is >= ' ' and <= '~').ToArray()));
        Array.Copy(ascii, 0, header, 0x20, Math.Min(32, ascii.Length));
        stream.Write(header);
    }

    private static void WriteChip(Stream stream, ushort chipType, ushort bank, ushort loadAddress, byte[] data)
    {
        var header = new byte[ChipHeaderLength];
        Encoding.ASCII.GetBytes("CHIP").CopyTo(header, 0);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), (uint)(ChipHeaderLength + data.Length));
        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(8), chipType);
        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(10), bank);
        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(12), loadAddress);
        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(14), (ushort)data.Length);
        stream.Write(header);
        stream.Write(data);
    }
}
