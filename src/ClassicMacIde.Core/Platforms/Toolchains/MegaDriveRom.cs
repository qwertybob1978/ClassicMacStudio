using System.Buffers.Binary;
using System.Text;

namespace ClassicMacIde.Core.Platforms.Toolchains;

/// <summary>The finishing step of a Mega Drive cartridge image: the header fields the linker cannot know.</summary>
public static class MegaDriveRom
{
    private const int Block = 128 * 1024;

    /// <summary>
    /// Pads the image to a multiple of 128 KB and writes the titles, the ROM end address, the region and the checksum
    /// (the sum of all big-endian words from 0x200) into the header.
    /// </summary>
    public static byte[] Finish(byte[] image, string title, bool pal)
    {
        if (image.Length < 0x200 || Encoding.ASCII.GetString(image, 0x100, 4) != "SEGA")
        {
            throw new InvalidDataException("Not a Mega Drive image: the SEGA header is missing at 0x100.");
        }

        var rom = new byte[(image.Length + Block - 1) / Block * Block];
        image.CopyTo(rom, 0);
        var text = new string(title.ToUpperInvariant().Where(c => char.IsAsciiLetterOrDigit(c) || c is ' ' or '-').ToArray());
        var name = Encoding.ASCII.GetBytes((text.Length == 0 ? "PROGRAM" : text).PadRight(48)[..48]);
        name.CopyTo(rom, 0x120);
        name.CopyTo(rom, 0x150);
        BinaryPrimitives.WriteUInt32BigEndian(rom.AsSpan(0x1A4), (uint)(rom.Length - 1));
        Encoding.ASCII.GetBytes((pal ? "E" : "JU").PadRight(16)).CopyTo(rom, 0x1F0);
        ushort sum = 0;
        for (var at = 0x200; at < rom.Length; at += 2) sum += BinaryPrimitives.ReadUInt16BigEndian(rom.AsSpan(at));
        BinaryPrimitives.WriteUInt16BigEndian(rom.AsSpan(0x18E), sum);
        return rom;
    }

    public static void Finish(string path, string title, bool pal) => File.WriteAllBytes(path, Finish(File.ReadAllBytes(path), title, pal));
}
