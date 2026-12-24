namespace ClassicMacIde.Core.Platforms.Toolchains;

/// <summary>
/// A bootable Atari 8-bit single-density disk (<c>.atr</c>, 40 tracks of 18 sectors of 128 bytes) holding one program.
/// Sectors 1-3 are ClassicStudio's own loader (<c>atari_boot.s</c>); the XEX file follows from sector 4. The disk has no
/// DOS and no directory, so nothing from Atari DOS is needed or copied.
/// </summary>
public static class AtariDisk
{
    public const int SectorSize = 128;
    public const int Sectors = 720;
    public const int HeaderSize = 16;
    public const int ImageSize = HeaderSize + Sectors * SectorSize;
    public const int FirstProgramSector = 4;
    public const int Capacity = (Sectors - FirstProgramSector + 1) * SectorSize;

    /// <summary>Where the loader and its sector buffer are; a program segment there would overwrite them while loading.</summary>
    public const int LoaderStart = 0x0700;
    public const int LoaderEnd = 0x097F;

    /// <summary>Offset in the loader of the 16-bit count of XEX bytes to read.</summary>
    internal const int LengthOffset = 0x18;

    // atari_boot.s assembled with ca65 and ld65 -t none; AtariDiskTests reassembles it when cc65 is available.
    internal static ReadOnlySpan<byte> Loader => Convert.FromHexString(
        "000300071707A91A850AA907850BA917850CA907850D18600000A9048DE307A9008DE407A9808DE507A9008DE0028DE1" +
        "02AD18070D1907F051208D07A5432544C9FFF0EDA54348A54448208D07A5438545A5448546688544688543A9178DE202" +
        "A9078DE302209A07A0009143A543C545D006A544C546F009E643D0E9E6444C65072087074C31076CE2026CE002209A07" +
        "48209A07854468854360AD1807D003CE1907CE1807AEE507E080D02FA9018D0103A9528D0203A9008D0403A9098D0503" +
        "ADE3078D0A03ADE4078D0B032053E430DBEEE307D003EEE407A200BD0009E88EE50760000000");

    public static byte[] Create(byte[] program)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (program.Length > Capacity || program.Length > ushort.MaxValue)
        {
            throw new InvalidDataException($"The program does not fit on a single-density Atari disk ({Math.Min(Capacity, ushort.MaxValue)} bytes).");
        }

        CheckSegments(program);
        var image = new byte[ImageSize];
        const int paragraphs = Sectors * SectorSize / 16;
        image[0] = 0x96;    // ATR signature $0296
        image[1] = 0x02;
        image[2] = paragraphs & 0xFF;
        image[3] = paragraphs >> 8;
        image[4] = SectorSize;
        var boot = image.AsSpan(HeaderSize);
        Loader.CopyTo(boot);
        boot[LengthOffset] = (byte)program.Length;
        boot[LengthOffset + 1] = (byte)(program.Length >> 8);
        program.CopyTo(boot[((FirstProgramSector - 1) * SectorSize)..]);
        return image;
    }

    /// <summary>Checks that the file is a well-formed XEX with a run address and nothing that would overwrite the loader.</summary>
    private static void CheckSegments(byte[] program)
    {
        var invalid = new InvalidDataException("The compiled file is not an Atari XEX program.");
        var position = 0;
        var runs = false;
        int Word()
        {
            if (position + 2 > program.Length)
            {
                throw invalid;
            }

            position += 2;
            return program[position - 2] | program[position - 1] << 8;
        }

        if (program.Length < 2 || program[0] != 0xFF || program[1] != 0xFF)
        {
            throw invalid;
        }

        while (position < program.Length)
        {
            var start = Word();
            if (start == 0xFFFF)
            {
                start = Word();
            }

            var end = Word();
            if (end < start || position + end - start + 1 > program.Length)
            {
                throw invalid;
            }

            if (start <= LoaderEnd && end >= LoaderStart)
            {
                throw new InvalidDataException(
                    $"The program loads at ${start:X4}-${end:X4}, over the boot loader at ${LoaderStart:X4}-${LoaderEnd:X4}.");
            }

            runs |= start <= 0x02E1 && end >= 0x02E0;
            position += end - start + 1;
        }

        if (!runs)
        {
            throw new InvalidDataException("The Atari program has no run address.");
        }
    }
}
