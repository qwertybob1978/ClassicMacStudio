namespace ClassicMacIde.Core.Platforms.Toolchains;

/// <summary>
/// Writes a CP/M Plus data disk for the Commodore 128 in the 1581 (D81) format that the C128 CP/M BIOS uses:
/// 1 KB records, 5 per CP/M track, 2 KB blocks, 128 directory entries, 8-bit block pointers.
/// The layout was found by letting CP/M write a file onto a blank disk and diffing the image: the CP/M area
/// starts 4 tracks (20,480 bytes) into the image with the directory first, then linear 2 KB blocks.
/// </summary>
public static class Cpm1581DataDisk
{
    public const int ImageSize = 819_200;
    public const int BlockSize = 2048;
    public const int FirstByte = 4 * 5120;
    public const int DirectoryEntries = 128;
    public const int DirectoryBlocks = DirectoryEntries * 32 / BlockSize;

    // CP/M uses 8-bit block pointers while a disk has at most 256 blocks of this size in its first part.
    private const int MaxBlock = 256;
    private const int BlocksPerEntry = 16;

    /// <summary>Creates <paramref name="path"/> as a blank formatted data disk holding <paramref name="files"/> (names as NAME.EXT).</summary>
    public static void Create(string path, IEnumerable<(string Name, byte[] Data)> files)
    {
        File.WriteAllBytes(path, Build(files));
    }

    public static byte[] Build(IEnumerable<(string Name, byte[] Data)> files)
    {
        var image = new byte[ImageSize];
        Array.Fill(image, (byte)0xE5);
        var nextBlock = DirectoryBlocks;
        var entry = 0;
        foreach (var (name, data) in files)
        {
            var (stem, extension) = SplitName(name);
            var records = (data.Length + 127) / 128;
            var blocks = (data.Length + BlockSize - 1) / BlockSize;
            if (nextBlock + blocks > MaxBlock)
            {
                throw new IOException($"{name} does not fit on the CP/M data disk.");
            }

            for (var block = 0; block < blocks; block++)
            {
                var offset = FirstByte + (nextBlock + block) * BlockSize;
                var length = Math.Min(BlockSize, data.Length - block * BlockSize);
                Array.Fill(image, (byte)0, offset, BlockSize);
                Array.Copy(data, block * BlockSize, image, offset, length);
            }

            var remaining = Math.Max(blocks, 1);
            var firstBlock = nextBlock;
            var done = 0;
            do
            {
                if (entry >= DirectoryEntries)
                {
                    throw new IOException("The CP/M data disk directory is full.");
                }

                var span = Math.Min(BlocksPerEntry, remaining);
                var recordsHere = Math.Min(records - done, 256);
                var extent = done / 128;                // logical 16 KB extent number of this entry's first record
                var offset = FirstByte + entry * 32;
                Array.Fill(image, (byte)0, offset, 32);
                image[offset] = 0;
                for (var i = 0; i < 8; i++) image[offset + 1 + i] = (byte)(i < stem.Length ? stem[i] : ' ');
                for (var i = 0; i < 3; i++) image[offset + 9 + i] = (byte)(i < extension.Length ? extension[i] : ' ');
                image[offset + 12] = (byte)(extent & 0x1F);
                image[offset + 14] = (byte)(extent >> 5);
                image[offset + 15] = (byte)(recordsHere > 128 ? 128 : recordsHere);
                // Entries cover 256 records, i.e. two logical extents: the second is signalled through EX and RC.
                if (recordsHere > 128)
                {
                    image[offset + 12] = (byte)((extent + 1) & 0x1F);
                    image[offset + 14] = (byte)((extent + 1) >> 5);
                    image[offset + 15] = (byte)(recordsHere - 128);
                }

                if (data.Length > 0)
                {
                    for (var i = 0; i < span; i++)
                    {
                        image[offset + 16 + i] = (byte)(firstBlock + i);
                    }
                }

                firstBlock += span;
                remaining -= span;
                done += recordsHere;
                entry++;
            }
            while (remaining > 0);

            nextBlock += blocks;
        }

        return image;
    }

    private static (string Stem, string Extension) SplitName(string name)
    {
        var upper = name.ToUpperInvariant();
        var dot = upper.LastIndexOf('.');
        var stem = dot < 0 ? upper : upper[..dot];
        var extension = dot < 0 ? string.Empty : upper[(dot + 1)..];
        if (stem.Length is 0 or > 8 || extension.Length > 3 || stem.Concat(extension).Any(c => c <= ' ' || "<>.,;:=?*[]".Contains(c)))
        {
            throw new ArgumentException($"'{name}' is not a valid CP/M 8.3 file name.", nameof(name));
        }

        return (stem, extension);
    }
}
