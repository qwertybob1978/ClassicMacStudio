using System.Globalization;

namespace ClassicMacIde.Core.Platforms.Toolchains;

/// <summary>
/// The files of a TRS-80 Model 4 build: a self-booting JV3 disk image (40 tracks of 18 double-density 256-byte
/// sectors, one side) and a /CMD file for people who run programs from their own DOS. No DOS is on the disk.
/// </summary>
public static class Trs80Disk
{
    public const int LoadAddress = 0x3000;

    /// <summary>Highest address static data may reach: the C stack grows down from the keyboard at $F400.</summary>
    public const int MemoryTop = 0xF000;

    public const int Tracks = 40;
    public const int SectorsPerTrack = 18;
    public const int SectorSize = 256;
    public const int RawSize = Tracks * SectorsPerTrack * SectorSize;

    /// <summary>The JV3 sector directory: 2901 entries of three bytes and the write-protect byte.</summary>
    public const int HeaderSize = 2901 * 3 + 1;

    public const int ImageSize = HeaderSize + RawSize;

    /// <summary>The track of the sheet directory of the spreadsheet; slots follow up to track 35.</summary>
    public const int SaveTrack = 19;

    private const int SaveTracks = 17;
    private const int TrackSize = SectorsPerTrack * SectorSize;
    private static readonly byte[] SaveMark = "CSTUDIO SHEETS 1"u8.ToArray();

    /// <summary>The largest program: the tracks before the save area, without the two boot sectors.</summary>
    public const int ProgramCapacity = SaveTrack * TrackSize - 2 * SectorSize;

    /// <summary>
    /// Builds the disk: <paramref name="boot"/> in track 0 sectors 0 (read by the 4P) and 1 (read by the Model 4),
    /// the program from sector 2 on, and an empty sheet directory. A sheet area in <paramref name="previous"/>, the
    /// image of an earlier build that the emulator saved into, is kept.
    /// </summary>
    public static byte[] Create(byte[] boot, byte[] program, byte[]? previous = null)
    {
        if (boot.Length is 0 or > SectorSize)
        {
            throw new InvalidDataException("The boot code must fit in one 256-byte sector.");
        }

        if (program.Length == 0 || program.Length > ProgramCapacity)
        {
            throw new InvalidDataException(string.Create(CultureInfo.InvariantCulture,
                $"The program is {program.Length} bytes; the disk holds {ProgramCapacity}."));
        }

        var image = new byte[ImageSize];
        var header = image.AsSpan(0, HeaderSize);
        header.Fill(0xFF);
        for (var i = 0; i < Tracks * SectorsPerTrack; ++i)
        {
            header[i * 3] = (byte)(i / SectorsPerTrack);
            header[i * 3 + 1] = (byte)(i % SectorsPerTrack);
            header[i * 3 + 2] = 0x80; // double density, side 0, 256 bytes
        }

        var data = image.AsSpan(HeaderSize);
        data.Fill(0xE5);
        var sectors = (program.Length + SectorSize - 1) / SectorSize;
        data[..(2 * SectorSize + sectors * SectorSize)].Clear();
        boot.CopyTo(data);
        data[5] = (byte)sectors;
        data[6] = (byte)(sectors >> 8);
        data[..SectorSize].CopyTo(data[SectorSize..]);
        program.CopyTo(data[(2 * SectorSize)..]);

        var save = data.Slice(SaveTrack * TrackSize, SaveTracks * TrackSize);
        if (previous is { Length: ImageSize } &&
            previous.AsSpan(HeaderSize + SaveTrack * TrackSize, SaveMark.Length).SequenceEqual(SaveMark))
        {
            previous.AsSpan(HeaderSize + SaveTrack * TrackSize, save.Length).CopyTo(save);
        }
        else
        {
            save[..SectorSize].Clear();
            SaveMark.CopyTo(save);
        }

        return image;
    }

    /// <summary>A /CMD load module: data records and the transfer address.</summary>
    public static byte[] CommandFile(byte[] program, int address = LoadAddress)
    {
        const int chunk = 128;
        var file = new List<byte>(program.Length + program.Length / chunk * 4 + 8);
        for (var at = 0; at < program.Length; at += chunk)
        {
            var count = Math.Min(chunk, program.Length - at);
            var target = address + at;
            file.AddRange([0x01, (byte)(count + 2), (byte)target, (byte)(target >> 8)]);
            file.AddRange(program.AsSpan(at, count));
        }

        file.AddRange([0x02, 0x02, (byte)address, (byte)(address >> 8)]);
        return [.. file];
    }

    /// <summary>Fails when the linker map shows static data above <see cref="MemoryTop"/>.</summary>
    public static void CheckSize(string mapFile)
    {
        foreach (var line in File.ReadLines(mapFile))
        {
            if (!line.StartsWith("__BSS_END_tail ", StringComparison.Ordinal))
            {
                continue;
            }

            var end = Convert.ToInt32(line.Split('$')[1].Split(' ', ';')[0], 16);
            if (end > MemoryTop)
            {
                throw new InvalidDataException(string.Create(CultureInfo.InvariantCulture,
                    $"The program needs {end - MemoryTop} bytes more than a TRS-80 Model 4 has free."));
            }

            return;
        }
    }
}
