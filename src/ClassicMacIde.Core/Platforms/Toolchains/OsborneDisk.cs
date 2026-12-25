namespace ClassicMacIde.Core.Platforms.Toolchains;

/// <summary>
/// The Osborne 1's CP/M 2.2 floppy: 40 tracks, one side, three reserved system tracks and 64 directory entries.
/// Single density (the stock machine) has 10 sectors of 256 bytes, 2 KB blocks and a 2:1 sector skew; the
/// double-density upgrade has 5 sectors of 1024 bytes, 1 KB blocks and no skew. Images are written as ImageDisk
/// (IMD) files for emulators; <see cref="Sectors"/> gives the bare sectors that Greaseweazle writes as
/// <c>occ1.sd</c> or <c>occ1.dd</c>.
/// </summary>
/// <remarks>
/// A disk made here carries no CP/M. To boot from it, the three system tracks are copied from the owner's own CP/M
/// disk image, named by the <see cref="SystemDiskVariable"/> environment variable; none is shipped.
/// </remarks>
public static class OsborneDisk
{
    public const string SystemDiskVariable = "OSBORNE_SYSTEM_DISK";

    private const int Tracks = 40;
    private const int SystemTracks = 3;
    private const int DirectoryEntries = 64;
    private const byte Empty = 0xE5;

    public const int SingleDensitySize = Tracks * 10 * 256;
    public const int DoubleDensitySize = Tracks * 5 * 1024;

    // A fixed comment, so that the same program always makes the same file and the image has one size.
    private static readonly byte[] Header = [.. "IMD 1.18: 01/01/1980 00:00:00\r\nClassicStudio Osborne 1\u001a"u8];

    private static readonly int[] SingleDensitySkew = [0, 2, 4, 6, 8, 1, 3, 5, 7, 9];

    private sealed record Geometry(int Sectors, int SectorSize, byte SizeCode, byte Mode, int BlockSize)
    {
        public int TrackSize => Sectors * SectorSize;
        public int RawSize => Tracks * TrackSize;
        public int ImdSize => Header.Length + Tracks * (5 + Sectors + Sectors * (1 + SectorSize));
        public int Blocks => (Tracks - SystemTracks) * TrackSize / BlockSize;
        public int DirectoryBlocks => DirectoryEntries * 32 / BlockSize;
    }

    // IMD modes: 2 is 250 kbps FM, 5 is 250 kbps MFM.
    private static readonly Geometry Single = new(10, 256, 1, 2, 2048);
    private static readonly Geometry Double = new(5, 1024, 3, 5, 1024);

    private static Geometry Of(bool doubleDensity) => doubleDensity ? Double : Single;

    /// <summary>The size of the IMD file of one density.</summary>
    public static int ImageSize(bool doubleDensity) => Of(doubleDensity).ImdSize;

    /// <summary>
    /// Makes an IMD image. With <paramref name="system"/> (the owner's disk, see <see cref="ReadSystemTracks"/>) the disk
    /// boots, and the program is stored as <c>AUTOST.COM</c>, which Osborne CP/M runs after a cold boot; without it the
    /// program is stored under its own name, to be run from drive B.
    /// </summary>
    public static byte[] Create(string name, byte[] program, bool doubleDensity, byte[]? system = null)
    {
        ArgumentNullException.ThrowIfNull(program);
        var geometry = Of(doubleDensity);
        var raw = new byte[geometry.RawSize];
        Array.Fill(raw, Empty);
        if (system is not null)
        {
            if (system.Length != SystemTracks * geometry.TrackSize)
            {
                throw new ArgumentException($"The system tracks must be {SystemTracks * geometry.TrackSize} bytes.", nameof(system));
            }

            system.CopyTo(raw, 0);
        }

        WriteFile(raw, geometry, system is null ? FileName(name) : "AUTOST", program);
        return ToImd(raw, geometry);
    }

    private static string FileName(string name)
    {
        var letters = new string(name.ToUpperInvariant().Where(char.IsAsciiLetterOrDigit).Take(8).ToArray());
        return letters.Length == 0 ? "PROGRAM" : letters;
    }

    private static void WriteFile(byte[] raw, Geometry geometry, string stem, byte[] data)
    {
        var blocks = (data.Length + geometry.BlockSize - 1) / geometry.BlockSize;
        if (blocks > geometry.Blocks - geometry.DirectoryBlocks)
        {
            throw new InvalidDataException(
                $"The program ({data.Length} bytes) does not fit on the Osborne disk ({(geometry.Blocks - geometry.DirectoryBlocks) * geometry.BlockSize} bytes free).");
        }

        for (var block = 0; block < blocks; block++)
        {
            var bytes = new byte[geometry.BlockSize];
            Array.Copy(data, block * geometry.BlockSize, bytes, 0, Math.Min(geometry.BlockSize, data.Length - block * geometry.BlockSize));
            WriteBlock(raw, geometry, geometry.DirectoryBlocks + block, bytes);
        }

        var records = (data.Length + 127) / 128;
        var recordsPerEntry = 16 * geometry.BlockSize / 128; // 8-bit block numbers, 16 in an entry
        var directory = new byte[DirectoryEntries * 32];
        Array.Fill(directory, Empty);
        for (var (entry, done) = (0, 0); done < records; entry++, done += recordsPerEntry)
        {
            var at = entry * 32;
            var here = Math.Min(recordsPerEntry, records - done);
            var extent = (done + here - 1) / 128; // the last 16 KB extent the entry covers
            Array.Clear(directory, at, 32);
            for (var i = 0; i < 8; i++) directory[at + 1 + i] = (byte)(i < stem.Length ? stem[i] : ' ');
            "COM"u8.CopyTo(directory.AsSpan(at + 9));
            directory[at + 12] = (byte)extent;
            directory[at + 15] = (byte)(here - (extent - done / 128) * 128);
            for (var i = 0; i < (here * 128 + geometry.BlockSize - 1) / geometry.BlockSize; i++)
            {
                directory[at + 16 + i] = (byte)(geometry.DirectoryBlocks + done * 128 / geometry.BlockSize + i);
            }
        }

        for (var block = 0; block < geometry.DirectoryBlocks; block++)
        {
            WriteBlock(raw, geometry, block, directory.AsSpan(block * geometry.BlockSize, geometry.BlockSize));
        }
    }

    private static void WriteBlock(byte[] raw, Geometry geometry, int block, ReadOnlySpan<byte> bytes)
    {
        var sectorsPerBlock = geometry.BlockSize / geometry.SectorSize;
        for (var i = 0; i < sectorsPerBlock; i++)
        {
            var logical = block * sectorsPerBlock + i;
            var track = SystemTracks + logical / geometry.Sectors;
            var sector = logical % geometry.Sectors;
            if (geometry == Single) sector = SingleDensitySkew[sector];
            bytes.Slice(i * geometry.SectorSize, geometry.SectorSize)
                .CopyTo(raw.AsSpan(track * geometry.TrackSize + sector * geometry.SectorSize));
        }
    }

    private static byte[] ToImd(byte[] raw, Geometry geometry)
    {
        var image = new MemoryStream(geometry.ImdSize);
        image.Write(Header);
        for (var track = 0; track < Tracks; track++)
        {
            image.Write([geometry.Mode, (byte)track, 0, (byte)geometry.Sectors, geometry.SizeCode]);
            for (var sector = 1; sector <= geometry.Sectors; sector++) image.WriteByte((byte)sector);
            for (var sector = 0; sector < geometry.Sectors; sector++)
            {
                image.WriteByte(1); // normal data, not compressed
                image.Write(raw, track * geometry.TrackSize + sector * geometry.SectorSize, geometry.SectorSize);
            }
        }

        return image.ToArray();
    }

    /// <summary>Whether an image made by <see cref="Create"/> has system tracks to boot from.</summary>
    public static bool IsBootable(byte[] image) =>
        (image.Length == Single.ImdSize || image.Length == Double.ImdSize) &&
        Sectors(image).AsSpan(0, SystemTracks * (image.Length == Double.ImdSize ? Double : Single).TrackSize)
            .IndexOfAnyExcept(Empty) >= 0;

    /// <summary>The bare sectors of an image made by <see cref="Create"/>, in track and sector-number order.</summary>
    public static byte[] Sectors(byte[] image)
    {
        ArgumentNullException.ThrowIfNull(image);
        var geometry = image.Length == Double.ImdSize ? Double : Single;
        var raw = ReadImd(image, geometry, Tracks);
        return raw ?? throw new InvalidDataException("The file is not an Osborne disk image.");
    }

    /// <summary>
    /// The reserved tracks of a CP/M disk image of the owner (IMD, or bare sectors), or null when none was named. The
    /// image must have the same density as the disk that is made.
    /// </summary>
    public static byte[]? ReadSystemTracks(string? path, bool doubleDensity)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        if (!File.Exists(path))
        {
            throw new InvalidDataException($"{SystemDiskVariable} names a file that does not exist: {path}");
        }

        var geometry = Of(doubleDensity);
        var data = File.ReadAllBytes(path);
        var tracks = data.AsSpan().StartsWith("IMD "u8) ? ReadImd(data, geometry, SystemTracks)
            : data.Length == geometry.RawSize ? data[..(SystemTracks * geometry.TrackSize)]
            : null;
        return tracks ?? throw new InvalidDataException(
            $"{Path.GetFileName(path)} is not a {(doubleDensity ? "double" : "single")}-density Osborne disk (IMD or raw {geometry.RawSize} bytes).");
    }

    /// <summary>The first <paramref name="count"/> tracks of side 0, or null when the image does not have this geometry.</summary>
    private static byte[]? ReadImd(byte[] data, Geometry geometry, int count)
    {
        var at = Array.IndexOf(data, (byte)0x1A) + 1;
        var raw = new byte[count * geometry.TrackSize];
        var found = new bool[count * geometry.Sectors];
        while (at > 0 && at + 5 <= data.Length)
        {
            var (cylinder, flags, sectors, sizeCode) = (data[at + 1], data[at + 2], data[at + 3], data[at + 4]);
            if (sizeCode > 6) return null;
            var size = 128 << sizeCode;
            var map = at + 5;
            at = map + sectors + ((flags & 0x80) != 0 ? sectors : 0) + ((flags & 0x40) != 0 ? sectors : 0);
            for (var i = 0; i < sectors; i++)
            {
                if (at >= data.Length) return null;
                var type = data[at++];
                if (type == 0) continue; // the sector could not be read
                var compressed = (type & 1) == 0;
                if (at + (compressed ? 1 : size) > data.Length) return null;
                var number = data[map + i];
                if ((flags & 0x3F) == 0 && cylinder < count)
                {
                    if (size != geometry.SectorSize || number < 1 || number > geometry.Sectors) return null;
                    var target = raw.AsSpan(cylinder * geometry.TrackSize + (number - 1) * size, size);
                    if (compressed) target.Fill(data[at]);
                    else data.AsSpan(at, size).CopyTo(target);
                    found[cylinder * geometry.Sectors + number - 1] = true;
                }

                at += compressed ? 1 : size;
            }
        }

        return found.All(sector => sector) ? raw : null;
    }
}
