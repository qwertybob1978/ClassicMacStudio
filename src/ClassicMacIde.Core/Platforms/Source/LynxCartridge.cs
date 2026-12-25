namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The Atari Lynx cartridge image: an <c>.lnx</c> file is a 64-byte header for emulators followed by the ROM. A flash
/// cartridge or an EPROM takes the ROM without the header, padded to the size of the board (256 blocks of the header's
/// block size, 256 KB for the images cc65 makes).
/// </summary>
public static class LynxCartridge
{
    public const int HeaderSize = 64;
    public const int Blocks = 256;

    /// <summary>The header's block size of bank 0 in bytes; throws when the file is not an .lnx image.</summary>
    public static int BlockSize(ReadOnlySpan<byte> image)
    {
        if (image.Length <= HeaderSize || !image[..4].SequenceEqual("LYNX"u8))
        {
            throw new InvalidDataException("Not an Atari Lynx .lnx image.");
        }

        return image[4] | (image[5] << 8);
    }

    /// <summary>The ROM of an .lnx image padded with 0xFF to the whole cartridge.</summary>
    public static byte[] Rom(byte[] image)
    {
        var size = BlockSize(image) * Blocks;
        var length = image.Length - HeaderSize;
        if (size <= 0 || length > size)
        {
            throw new InvalidDataException($"The program ({length} bytes) does not fit the {size / 1024} KB cartridge of the header.");
        }

        var rom = new byte[size];
        Array.Fill(rom, (byte)0xFF);
        Array.Copy(image, HeaderSize, rom, 0, length);
        return rom;
    }

    /// <summary>Writes <c>&lt;name&gt;.lyx</c>, the headerless ROM, into <paramref name="directory"/> and returns its path.</summary>
    public static string WriteRom(string lnxPath, string directory)
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, Path.GetFileNameWithoutExtension(lnxPath) + ".lyx");
        File.WriteAllBytes(path, Rom(File.ReadAllBytes(lnxPath)));
        return path;
    }
}
