using System.Buffers.Binary;
using System.Text;
using ClassicMacIde.Core.Platforms.Dos;
using ClassicMacIde.Core.Platforms.Emulators;

namespace ClassicMacIde.Core.Platforms.Toolchains;

public sealed record FloppyMedium(string Name, string Extension, int Size, string FluxFormat, int Cylinders,
    int Heads = 2, int IecBlocks = 0)
{
    public bool SupportsXum1541 => IecBlocks > 0;
}

public sealed record ProjectDiskImage(FloppyMedium Medium, byte[] Data, string ProgramName)
{
    public static readonly FloppyMedium Macintosh = new("Macintosh 800 KB", ".dsk", 819_200, "mac.800", 80);
    public static readonly FloppyMedium Dos = new("DOS 1.44 MB FAT12", ".img", 1_474_560, "ibm.1440", 80);
    public static readonly FloppyMedium Dos720 = new("DOS 720 KB FAT12", ".img", 737_280, "ibm.720", 80);
    public static readonly FloppyMedium Dos1200 = new("DOS 1.2 MB FAT12", ".img", 1_228_800, "ibm.1200", 80);
    public static readonly FloppyMedium Dos360 = new("DOS 360 KB FAT12", ".img", 368_640, "ibm.360", 40);
    public static readonly FloppyMedium Amiga = new("Amiga 880 KB DD", ".adf", 901_120, "amiga.amigados", 80);
    public static readonly FloppyMedium Commodore = new("Commodore 1541", ".d64", 174_848, "commodore.1541", 35, 1, 683);
    public static readonly FloppyMedium Apple = new("Apple II 140 KB ProDOS", ".po", 143_360, "apple2.prodos.140", 35, 1);
    public static readonly FloppyMedium Cpm = new("C128 CP/M 1581 data disk", ".d81", 819_200, "commodore.1581", 80, IecBlocks: 3200);

    public static FloppyMedium? ForPlatform(string platformId) => platformId switch
    {
        "mac" => Macintosh,
        "dos-x86" => Dos,
        "amiga" => Amiga,
        "c64" or "c64u" => Commodore,
        "apple2" => Apple,
        "cpm-z80" => Cpm,
        _ => null,
    };

    public static IReadOnlyList<FloppyMedium> ChoicesForPlatform(string platformId) =>
        platformId == "dos-x86" ? [Dos, Dos720, Dos1200, Dos360] :
        ForPlatform(platformId) is { } medium ? [medium] : [];

    public static string? FindBuild(string projectFile, string platformId)
    {
        var root = Path.GetDirectoryName(Path.GetFullPath(projectFile))!;
        var output = Path.Combine(root, "build");
        var name = SourceBuildPlan.ProgramNameFor(Path.GetFileNameWithoutExtension(projectFile)).ToLowerInvariant();
        var program = platformId switch
        {
            "mac" => Path.Combine(output, "DesignerForm.dsk"),
            "dos-x86" => Path.Combine(output, "FRTOSGUI.EXE"),
            "amiga" => Path.Combine(output, name),
            "c64" or "c64u" => Path.Combine(output, name + ".prg"),
            "apple2" => Path.Combine(output, name + ".po"),
            "cpm-z80" => Path.Combine(output, name + ".com"),
            _ => null,
        };
        if (File.Exists(program))
        {
            return program;
        }

        var legacyMac = Path.Combine(root, ".build", "DesignerForm.dsk");
        return platformId == "mac" && File.Exists(legacyMac) ? legacyMac : null;
    }

    public static ProjectDiskImage Create(string platformId, string compiledPath, FloppyMedium? format = null)
    {
        var medium = format ?? ForPlatform(platformId);
        if (medium is null || !ChoicesForPlatform(platformId).Contains(medium))
        {
            throw new ArgumentException($"The requested floppy format is unavailable for {platformId}.", nameof(format));
        }
        if (new FileInfo(compiledPath).Length > medium.Size)
        {
            throw new InvalidDataException($"The compiled output is too large for {medium.Name} ({medium.Size} bytes).");
        }
        var data = File.ReadAllBytes(compiledPath);
        if (data.Length == 0)
        {
            throw new InvalidDataException("The compiled file is empty.");
        }

        var name = SourceBuildPlan.ProgramNameFor(Path.GetFileNameWithoutExtension(compiledPath)).ToUpperInvariant();
        var image = platformId switch
        {
            "dos-x86" => Fat12Floppy.Create("CLASSICSTUD", new Dictionary<string, byte[]> { ["FRTOSGUI.EXE"] = data },
                medium == Dos360 ? Fat12Geometry.K360 :
                medium == Dos720 ? Fat12Geometry.K720 :
                medium == Dos1200 ? Fat12Geometry.K1200 : Fat12Geometry.K1440),
            "amiga" => AmigaBootMedia.CreateBootDisk("ClassicStudio", new Dictionary<string, byte[]>
            {
                ["Program"] = data,
                ["s/Startup-Sequence"] = Encoding.ASCII.GetBytes(AmigaBootMedia.StartupSequence("Program", "SYS")),
            }),
            "c64" or "c64u" => D64(name, data),
            "cpm-z80" => Cpm1581DataDisk.Build([(name[..Math.Min(name.Length, 8)] + ".COM", data)]),
            _ => data,
        };
        if (image.Length != medium.Size ||
            medium == Macintosh && !image.AsSpan(1024, 2).SequenceEqual("BD"u8) ||
            medium == Apple && (image[1028] >> 4 != 0xf || (image[1028] & 0xf) == 0))
        {
            throw new InvalidDataException($"The build is not a {medium.Name} disk image ({medium.Size} bytes).");
        }

        return new ProjectDiskImage(medium, image, name);
    }

    public void Save(string path)
    {
        var target = Path.GetFullPath(path);
        var temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, Data);
            File.Move(temporary, target, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    private static byte[] D64(string name, byte[] program)
    {
        var image = new byte[Commodore.Size];
        int[] sectors = [0, .. Enumerable.Repeat(21, 17), .. Enumerable.Repeat(19, 7),
            .. Enumerable.Repeat(18, 6), .. Enumerable.Repeat(17, 5)];
        var offsets = new int[36];
        var available = new List<(int Track, int Sector)>();
        for (var track = 1; track < sectors.Length; track++)
        {
            offsets[track] = offsets[track - 1] + sectors[track - 1] * 256;
            if (track != 18)
            {
                for (var sector = 0; sector < sectors[track]; sector++)
                {
                    available.Add((track, sector));
                }
            }
        }

        var blocks = (program.Length + 253) / 254;
        if (blocks > available.Count)
        {
            throw new InvalidDataException("The Commodore program is too large for a 1541 disk.");
        }

        var bam = image.AsSpan(offsets[18], 256);
        bam[0] = 18;
        bam[1] = 1;
        bam[2] = 0x41;
        bam.Slice(0x90, 0x1b).Fill(0xa0);
        "CLASSICSTUDIO"u8.CopyTo(bam[0x90..]);
        "01"u8.CopyTo(bam[0xa2..]);
        "2A"u8.CopyTo(bam[0xa5..]);

        var used = available.Take(blocks).ToHashSet();
        used.Add((18, 0));
        used.Add((18, 1));
        for (var track = 1; track < sectors.Length; track++)
        {
            for (var sector = 0; sector < sectors[track]; sector++)
            {
                if (!used.Contains((track, sector)))
                {
                    bam[track * 4]++;
                    bam[track * 4 + 1 + sector / 8] |= (byte)(1 << (sector % 8));
                }
            }
        }

        for (var index = 0; index < blocks; index++)
        {
            var (track, sector) = available[index];
            var block = image.AsSpan(offsets[track] + sector * 256, 256);
            var payload = program.AsSpan(index * 254, Math.Min(254, program.Length - index * 254));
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

        var directory = image.AsSpan(offsets[18] + 256, 32);
        directory[1] = 0xff;
        directory[2] = 0x82;
        directory[3] = (byte)available[0].Track;
        directory[4] = (byte)available[0].Sector;
        directory.Slice(5, 16).Fill(0xa0);
        Encoding.ASCII.GetBytes(name.AsSpan(0, Math.Min(name.Length, 16)), directory[5..]);
        BinaryPrimitives.WriteUInt16LittleEndian(directory[30..], (ushort)blocks);
        return image;
    }
}
