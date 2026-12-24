using System.Buffers.Binary;
using System.Text;

namespace ClassicMacIde.Core.Platforms.Toolchains;

public sealed record CommodoreDiskLabel
{
    private CommodoreDiskLabel(string name, string id) => (Name, Id) = (name, id);

    public string Name { get; }
    public string Id { get; }

    public static CommodoreDiskLabel DefaultFor(string project)
    {
        var name = SourceBuildPlan.ProgramNameFor(project).ToUpperInvariant();
        return new(name[..Math.Min(name.Length, 16)], "01");
    }

    public static CommodoreDiskLabel? TryCreate(string name, string id)
    {
        name = name.Trim().ToUpperInvariant();
        id = id.Trim().ToUpperInvariant();
        return name.Length is > 0 and <= 16 && name.All(c => char.IsAsciiLetterOrDigit(c) || c is ' ' or '-' or '.') &&
            id.Length == 2 && id.All(char.IsAsciiLetterOrDigit) ? new(name, id) : null;
    }
}

internal static class CommodoreFloppy
{
    private const int SectorBytes = 256;
    private const int Payload = SectorBytes - 2;
    private static readonly int[] GcrSectors = [.. Enumerable.Repeat(21, 17), .. Enumerable.Repeat(19, 7),
        .. Enumerable.Repeat(18, 6), .. Enumerable.Repeat(17, 5)];

    public static byte[] Create(FloppyMedium medium, CommodoreDiskLabel label, string programName, byte[] program)
    {
        var mfm = medium.Extension == ".d81";
        var twoSidedGcr = medium.Extension == ".d71";
        int[] sectors = mfm ? [.. Enumerable.Repeat(40, 80)] : twoSidedGcr ? [.. GcrSectors, .. GcrSectors] : GcrSectors;
        var directoryTrack = mfm ? 40 : 18;
        var directorySector = mfm ? 3 : 1;
        var secondGcrMap = twoSidedGcr ? 53 : 0;
        var image = new byte[medium.Size];
        var offsets = new int[sectors.Length + 1];
        var available = new List<(int Track, int Sector)>();
        for (var track = 1; track <= sectors.Length; track++)
        {
            offsets[track] = offsets[track - 1] + (track == 1 ? 0 : sectors[track - 2] * SectorBytes);
            if (track == directoryTrack || track == secondGcrMap) continue;
            for (var sector = 0; sector < sectors[track - 1]; sector++)
            {
                available.Add((track, sector));
            }
        }

        Span<byte> Block(int track, int sector) => image.AsSpan(offsets[track] + sector * SectorBytes, SectorBytes);
        var blocks = (program.Length + Payload - 1) / Payload;
        if (blocks > available.Count)
            throw new InvalidDataException($"The program is too large for {medium.Name}.");

        var head = Block(directoryTrack, 0);
        head[0] = (byte)directoryTrack;
        head[1] = (byte)directorySector;
        if (mfm)
        {
            head[2] = 0x44;
            WriteLabel(head, label, 0x04, "3D"u8, 0x19);
            for (var sector = 1; sector <= 2; sector++)
            {
                var map = Block(directoryTrack, sector);
                map[0] = sector == 1 ? (byte)40 : (byte)0;
                map[1] = sector == 1 ? (byte)2 : (byte)0xff;
                map[2] = 0x44;
                map[3] = 0xbb;
                Encoding.ASCII.GetBytes(label.Id, map[4..]);
                map[6] = 0xc0;
            }
        }
        else
        {
            head[2] = 0x41;
            head[3] = twoSidedGcr ? (byte)0x80 : (byte)0x00;
            WriteLabel(head, label, 0x90, "2A"u8, 0xa5);
            head.Slice(0xa7, 4).Fill(0xa0);
        }

        var used = available.Take(blocks).ToHashSet();
        Span<byte> bitmap = stackalloc byte[5];
        for (var track = 1; track <= sectors.Length; track++)
        {
            bitmap.Clear();
            byte free = 0;
            for (var sector = 0; sector < sectors[track - 1]; sector++)
            {
                if ((track == directoryTrack && sector <= directorySector) || track == secondGcrMap ||
                    used.Contains((track, sector)))
                    continue;
                free++;
                bitmap[sector / 8] |= (byte)(1 << (sector % 8));
            }
            if (mfm)
            {
                var entry = Block(directoryTrack, track <= 40 ? 1 : 2).Slice(16 + (track - 1) % 40 * 6, 6);
                entry[0] = free;
                bitmap.CopyTo(entry[1..]);
            }
            else if (track <= 35)
            {
                var entry = head.Slice(track * 4, 4);
                entry[0] = free;
                bitmap[..3].CopyTo(entry[1..]);
            }
            else
            {
                head[0xdd + track - 36] = free;
                bitmap[..3].CopyTo(Block(secondGcrMap, 0)[((track - 36) * 3)..]);
            }
        }

        for (var index = 0; index < blocks; index++)
        {
            var (track, sector) = available[index];
            var block = Block(track, sector);
            var payload = program.AsSpan(index * Payload, Math.Min(Payload, program.Length - index * Payload));
            if (index + 1 == blocks)
            {
                block[1] = (byte)(payload.Length + 1);
            }
            else
            {
                block[0] = (byte)available[index + 1].Track;
                block[1] = (byte)available[index + 1].Sector;
            }
            payload.CopyTo(block[2..]);
        }

        var directory = Block(directoryTrack, directorySector);
        directory[1] = 0xff;
        directory[2] = 0x82;
        directory[3] = (byte)available[0].Track;
        directory[4] = (byte)available[0].Sector;
        directory.Slice(5, 16).Fill(0xa0);
        Encoding.ASCII.GetBytes(programName.AsSpan(0, Math.Min(programName.Length, 16)), directory[5..]);
        BinaryPrimitives.WriteUInt16LittleEndian(directory[30..], (ushort)blocks);
        return image;
    }

    private static void WriteLabel(Span<byte> header, CommodoreDiskLabel label, int start, ReadOnlySpan<byte> version, int offset)
    {
        header.Slice(start, offset + 4 - start).Fill(0xa0);
        Encoding.ASCII.GetBytes(label.Name, header[start..]);
        Encoding.ASCII.GetBytes(label.Id, header[(offset - 3)..]);
        version.CopyTo(header[offset..]);
    }
}
