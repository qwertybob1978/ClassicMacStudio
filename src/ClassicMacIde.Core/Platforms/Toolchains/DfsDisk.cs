using System.Text;

namespace ClassicMacIde.Core.Platforms.Toolchains;

/// <summary>
/// Writes a BBC Micro Acorn DFS single-sided 40-track disk image (<c>.ssd</c>, 100 KB): a two-sector catalogue
/// followed by the files. The disk boots with <c>*EXEC !BOOT</c>, which runs the program.
/// </summary>
public static class DfsDisk
{
    public const int Size = 40 * 10 * 256;
    private const int SectorBytes = 256;

    /// <summary>A bootable disk with <paramref name="program"/> as <c>$.PROG</c>, loaded and started at <paramref name="address"/>.</summary>
    public static byte[] CreateBootDisk(string title, byte[] program, int address)
    {
        ArgumentNullException.ThrowIfNull(program);
        var boot = Encoding.ASCII.GetBytes("*RUN PROG\r");
        // DFS lists files by descending start sector: PROG follows !BOOT on the disk and comes first in the catalogue.
        return Create(title, [("!BOOT", boot, 0, 0), ("PROG", program, address, address)], bootOption: 3);
    }

    private static byte[] Create(string title, (string Name, byte[] Data, int Load, int Exec)[] files, int bootOption)
    {
        var image = new byte[Size];
        var sector = 2;
        var placed = new List<((string Name, byte[] Data, int Load, int Exec) File, int Sector)>();
        foreach (var file in files)
        {
            var sectors = Math.Max(1, (file.Data.Length + SectorBytes - 1) / SectorBytes);
            if (sector + sectors > Size / SectorBytes)
                throw new InvalidDataException("The program is too large for a 100 KB DFS disk.");
            file.Data.CopyTo(image, sector * SectorBytes);
            placed.Add((file, sector));
            sector += sectors;
        }

        var name = title.ToUpperInvariant().PadRight(12);
        Encoding.ASCII.GetBytes(name[..8]).CopyTo(image, 0);
        Encoding.ASCII.GetBytes(name[8..12]).CopyTo(image, SectorBytes);
        image[SectorBytes + 5] = (byte)(files.Length * 8);
        image[SectorBytes + 6] = (byte)((bootOption << 4) | ((Size / SectorBytes) >> 8));
        image[SectorBytes + 7] = unchecked((byte)(Size / SectorBytes));

        placed.Reverse();
        for (var index = 0; index < placed.Count; index++)
        {
            var (file, start) = placed[index];
            var at = 8 + index * 8;
            Encoding.ASCII.GetBytes(file.Name.PadRight(7)).CopyTo(image, at);
            image[at + 7] = (byte)'$';
            // Addresses are 18 bits; both top bits set mean the I/O processor (not a second processor).
            var load = file.Load | 0x30000;
            var exec = file.Exec | 0x30000;
            var entry = SectorBytes + at;
            image[entry] = (byte)load;
            image[entry + 1] = (byte)(load >> 8);
            image[entry + 2] = (byte)exec;
            image[entry + 3] = (byte)(exec >> 8);
            image[entry + 4] = (byte)file.Data.Length;
            image[entry + 5] = (byte)(file.Data.Length >> 8);
            image[entry + 6] = (byte)(((exec >> 16) << 6) | (((file.Data.Length >> 16) & 3) << 4) | (((load >> 16) & 3) << 2) | (start >> 8));
            image[entry + 7] = (byte)start;
        }

        return image;
    }
}
