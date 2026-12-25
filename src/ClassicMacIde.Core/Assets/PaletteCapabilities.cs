using System.Text;
using System.Text.Json;

namespace ClassicMacIde.Core.Assets;

/// <summary>How much control the program has over a display mode's colours.</summary>
public enum PaletteKind
{
    /// <summary>No colour (monochrome adapters).</summary>
    None,

    /// <summary>The machine defines every colour.</summary>
    Fixed,

    /// <summary>The program only picks among built-in palettes (for example CGA palette select).</summary>
    SelectableOnly,

    /// <summary>The program chooses entries from a larger master palette (for example EGA: 16 of 64).</summary>
    SelectableSubset,

    /// <summary>The program writes arbitrary colours into a lookup table (VGA DAC, Amiga COLOUR registers, Mac CLUT).</summary>
    CustomClut,
}

/// <summary>What the palette hardware of one platform/mode can do, and how colours quantise to it.</summary>
public sealed record PaletteCapabilities(
    string ModeId,
    string DisplayName,
    PaletteKind Kind,
    int BitsPerChannel,
    int EntryCount,
    int MasterColors,
    bool PerScanline,
    string Notes)
{
    /// <summary>True when the user can define colours, so a palette editor makes sense.</summary>
    public bool CanEditColors => Kind is PaletteKind.CustomClut or PaletteKind.SelectableSubset;

    public static IReadOnlyList<PaletteCapabilities> All { get; } =
    [
        new("c64", "C64 VIC-II", PaletteKind.Fixed, 8, 16, 16, false, "Fixed 16 colours."),
        new("apple2", "Apple II", PaletteKind.Fixed, 8, 16, 16, false, "Fixed colours (Hi-Res 6 + black/white, Lo-Res/Double Hi-Res 16)."),
        new("vidc", "Acorn VIDC", PaletteKind.Fixed, 8, 16, 16, false, "The games draw with 16 logical colours, shown as the nearest colours of the VIDC default 256-colour palette."),
        new("msx", "MSX1 / MSX2", PaletteKind.Fixed, 3, 16, 16, false, "The runtime uses the fixed TMS9918A colours (MSX1) or its own 16-colour screen 5 palette (MSX2)."),
        new("megadrive", "Sega Mega Drive (VDP)", PaletteKind.Fixed, 4, 16, 512, false, "Four palettes of 16 colours from 512; the games use one, chosen in md.cmdata (Data editor) with red, green and blue levels of 0 to 7."),
        new("nes", "Nintendo NES (2C02)", PaletteKind.Fixed, 2, 16, 64, false, "A fixed set of 64 colours; four palettes of three colours plus black are chosen per game in nes.cmdata (Data editor), and every 8 x 8 tile takes one of them."),
        new("sms", "Sega Master System", PaletteKind.SelectableSubset, 2, 16, 64, false, "16 colours of 64 (2 bits per channel) for the background and the sprites; colour 0 is clear in a sprite."),
        new("gamegear", "Sega Game Gear", PaletteKind.CustomClut, 4, 16, 4096, false, "16 colours of 4096 (4 bits per channel) for the background and the sprites; colour 0 is clear in a sprite."),
        new("lynx", "Atari Lynx (Mikey)", PaletteKind.CustomClut, 4, 16, 4096, true, "16 of 4096 colours (4 bits per channel); the games' 16 logical colours, kept in palette.cmspal."),
        new("mda", "MDA", PaletteKind.None, 1, 2, 2, false, "Monochrome text, no colour."),
        new("hercules", "Hercules", PaletteKind.None, 1, 2, 2, false, "Monochrome graphics, no colour."),
        new("cga", "CGA", PaletteKind.SelectableOnly, 1, 4, 16, false, "Palette select only: two fixed palettes with intensity, background picks one of 16."),
        new("ega", "EGA", PaletteKind.SelectableSubset, 2, 16, 64, false, "16 entries chosen from a 64-colour master palette (2 bits per channel)."),
        new("vga", "VGA", PaletteKind.CustomClut, 6, 256, 262144, false, "18-bit DAC: 256 entries, 6 bits per channel."),
        new("amiga-ocs", "Amiga OCS/ECS", PaletteKind.CustomClut, 4, 32, 4096, true, "12-bit COLOUR registers, 32 entries; the Copper can reload them per scanline. EHB adds 32 half-bright colours, HAM modifies one channel per pixel to reach 4096 colours."),
        new("amiga-aga", "Amiga AGA", PaletteKind.CustomClut, 8, 256, 16777216, true, "24-bit palette, 256 entries; per-scanline changes via the Copper. HAM8 reaches 262144 colours."),
        new("atari-st", "Atari ST", PaletteKind.CustomClut, 3, 16, 512, true, "16 of 512 colours (3 bits per gun) in low resolution; the registers can be reloaded per scanline."),
        new("atari-ste", "Atari STE", PaletteKind.CustomClut, 4, 16, 4096, true, "16 of 4096 colours (4 bits per gun) in low resolution."),
        new("gbc", "Game Boy Color", PaletteKind.CustomClut, 5, 32, 32768, false, "15-bit palettes of four colours: the build groups each tile's colours into up to 7 background and 8 sprite palettes."),
        new("mac", "Macintosh Color QuickDraw", PaletteKind.CustomClut, 8, 256, 16777216, false, "CLUT with 8-bit-per-channel entries (stored as 16-bit in a clut resource)."),
    ];

    /// <summary>Capabilities for a project platform id, optionally refined by a mode id.</summary>
    public static PaletteCapabilities For(string platformId, string? modeId = null)
    {
        if (modeId is not null && All.FirstOrDefault(c => c.ModeId.Equals(modeId, StringComparison.OrdinalIgnoreCase)) is { } direct)
        {
            return direct;
        }

        var defaultMode = Platforms.PlatformFamily.Base(platformId.ToLowerInvariant()) switch
        {
            "c64" or "c128" => "c64",
            "apple2" => "apple2",
            "amiga" => "amiga-ocs",
            "atari-st" => "atari-st",
            "archimedes" => "vidc",
            "dos-x86" => "vga",
            "msx" => "msx",
            "nes" => "nes",
            "sms" => "sms",
            "gamegear" => "gamegear",
            "lynx" => "lynx",
            "megadrive" => "megadrive",
            "mac" => "mac",
            _ => null,
        };
        return defaultMode is null
            ? new PaletteCapabilities(platformId, platformId, PaletteKind.None, 1, 2, 2, false, "No palette model for this platform.")
            : All.First(c => c.ModeId == defaultMode);
    }

    /// <summary>Largest value of one channel at the hardware depth.</summary>
    public int MaxLevel => (1 << BitsPerChannel) - 1;

    /// <summary>Reduces an 8-bit channel to the hardware level (rounded).</summary>
    public int Quantize(byte value) => (int)Math.Round(value * (double)MaxLevel / 255.0);

    /// <summary>Expands a hardware level back to 8 bits (0..MaxLevel maps onto 0..255 exactly at the ends).</summary>
    public byte Expand(int level) => (byte)Math.Round(Math.Clamp(level, 0, MaxLevel) * 255.0 / MaxLevel);

    /// <summary>The colour the hardware would actually show for an 8-bit colour.</summary>
    public ClassicMacRgbColor Snap(ClassicMacRgbColor color) =>
        new(Expand(Quantize(color.Red)), Expand(Quantize(color.Green)), Expand(Quantize(color.Blue)));

    /// <summary>Amiga COLOUR register words 0x0RGB, big-endian, 4 bits per channel.</summary>
    public static byte[] ToAmigaColorBytes(IEnumerable<ClassicMacRgbColor> colors)
    {
        var amiga = All.First(c => c.ModeId == "amiga-ocs");
        var bytes = new List<byte>();
        foreach (var color in colors)
        {
            var word = (amiga.Quantize(color.Red) << 8) | (amiga.Quantize(color.Green) << 4) | amiga.Quantize(color.Blue);
            bytes.Add((byte)(word >> 8));
            bytes.Add((byte)word);
        }

        return bytes.ToArray();
    }

    public static IReadOnlyList<ClassicMacRgbColor> FromAmigaColorBytes(byte[] bytes)
    {
        var amiga = All.First(c => c.ModeId == "amiga-ocs");
        if (bytes.Length % 2 != 0)
        {
            throw new InvalidDataException("Amiga colour data must be whole 16-bit words.");
        }

        var colors = new List<ClassicMacRgbColor>();
        for (var i = 0; i < bytes.Length; i += 2)
        {
            var word = (bytes[i] << 8) | bytes[i + 1];
            colors.Add(new(amiga.Expand((word >> 8) & 15), amiga.Expand((word >> 4) & 15), amiga.Expand(word & 15)));
        }

        return colors;
    }

    /// <summary>Sega colour memory: one byte 00BBGGRR per entry (Master System), or two bytes little-endian 0x0BGR
    /// per entry (Game Gear).</summary>
    public static byte[] ToSegaCramBytes(IEnumerable<ClassicMacRgbColor> colors, string modeId)
    {
        var mode = For(modeId, modeId);
        var bits = mode.BitsPerChannel;
        var bytes = new List<byte>();
        foreach (var color in colors)
        {
            var word = mode.Quantize(color.Red) | (mode.Quantize(color.Green) << bits) | (mode.Quantize(color.Blue) << (2 * bits));
            bytes.Add((byte)word);
            if (bits == 4) bytes.Add((byte)(word >> 8));
        }

        return bytes.ToArray();
    }

    public static IReadOnlyList<ClassicMacRgbColor> FromSegaCramBytes(byte[] bytes, string modeId)
    {
        var mode = For(modeId, modeId);
        var (bits, size) = (mode.BitsPerChannel, mode.BitsPerChannel == 4 ? 2 : 1);
        if (bytes.Length % size != 0)
        {
            throw new InvalidDataException("Sega colour data must be whole entries.");
        }

        return Enumerable.Range(0, bytes.Length / size).Select(i =>
        {
            var word = size == 2 ? bytes[2 * i] | (bytes[(2 * i) + 1] << 8) : bytes[i];
            return new ClassicMacRgbColor(mode.Expand(word & mode.MaxLevel), mode.Expand((word >> bits) & mode.MaxLevel), mode.Expand((word >> (2 * bits)) & mode.MaxLevel));
        }).ToArray();
    }

    /// <summary>Game Boy Color palette words: 0BBBBBGGGGGRRRRR, little-endian.</summary>
    public static byte[] ToGbcColorBytes(IEnumerable<ClassicMacRgbColor> colors)
    {
        var gbc = All.First(c => c.ModeId == "gbc");
        return colors.Select(c => gbc.Quantize(c.Red) | (gbc.Quantize(c.Green) << 5) | (gbc.Quantize(c.Blue) << 10))
            .SelectMany(word => new[] { (byte)word, (byte)(word >> 8) }).ToArray();
    }

    public static IReadOnlyList<ClassicMacRgbColor> FromGbcColorBytes(byte[] bytes)
    {
        var gbc = All.First(c => c.ModeId == "gbc");
        if (bytes.Length % 2 != 0) throw new InvalidDataException("Game Boy Color palette data must be whole 16-bit words.");
        return Enumerable.Range(0, bytes.Length / 2)
            .Select(i => bytes[i * 2] | (bytes[(i * 2) + 1] << 8))
            .Select(word => new ClassicMacRgbColor(gbc.Expand(word & 31), gbc.Expand((word >> 5) & 31), gbc.Expand((word >> 10) & 31)))
            .ToArray();
    }

    /// <summary>VGA DAC bytes: R,G,B per entry, 6 bits each (0..63).</summary>
    public static byte[] ToVgaDacBytes(IEnumerable<ClassicMacRgbColor> colors)
    {
        var vga = All.First(c => c.ModeId == "vga");
        return colors.SelectMany(c => new[] { (byte)vga.Quantize(c.Red), (byte)vga.Quantize(c.Green), (byte)vga.Quantize(c.Blue) }).ToArray();
    }

    public static IReadOnlyList<ClassicMacRgbColor> FromVgaDacBytes(byte[] bytes)
    {
        var vga = All.First(c => c.ModeId == "vga");
        if (bytes.Length % 3 != 0 || bytes.Any(b => b > 63))
        {
            throw new InvalidDataException("VGA DAC data must be R,G,B triples of 6-bit values.");
        }

        return Enumerable.Range(0, bytes.Length / 3)
            .Select(i => new ClassicMacRgbColor(vga.Expand(bytes[i * 3]), vga.Expand(bytes[(i * 3) + 1]), vga.Expand(bytes[(i * 3) + 2])))
            .ToArray();
    }

    /// <summary>A Macintosh 'clut' resource body: seed, flags, size-1, then (index, R16, G16, B16) per entry.</summary>
    public static byte[] ToMacClut(IReadOnlyList<ClassicMacRgbColor> colors)
    {
        var bytes = new List<byte>();
        void Word(int value) { bytes.Add((byte)(value >> 8)); bytes.Add((byte)value); }
        Word(0); Word(0);               // seed
        Word(0);                        // flags (colour table, not device)
        Word(colors.Count - 1);
        for (var i = 0; i < colors.Count; i++)
        {
            Word(i);
            Word(colors[i].Red * 257);
            Word(colors[i].Green * 257);
            Word(colors[i].Blue * 257);
        }

        return bytes.ToArray();
    }

    public static IReadOnlyList<ClassicMacRgbColor> FromMacClut(byte[] bytes)
    {
        if (bytes.Length < 8)
        {
            throw new InvalidDataException("clut resource too short.");
        }

        int Word(int at) => (bytes[at] << 8) | bytes[at + 1];
        var count = Word(6) + 1;
        if (count < 1 || bytes.Length < 8 + (count * 8))
        {
            throw new InvalidDataException("clut resource is truncated.");
        }

        return Enumerable.Range(0, count)
            .Select(i => new ClassicMacRgbColor((byte)(Word(8 + (i * 8) + 2) >> 8), (byte)(Word(8 + (i * 8) + 4) >> 8), (byte)(Word(8 + (i * 8) + 6) >> 8)))
            .ToArray();
    }
}

/// <summary>A palette document (<c>.cmspal</c>, JSON) quantised to a mode's hardware depth.</summary>
public sealed class PaletteDocument
{
    public const int CurrentVersion = 1;
    public const string FileExtension = ".cmspal";

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public PaletteDocument(string platformId, string modeId, IEnumerable<ClassicMacRgbColor> colors)
    {
        PlatformId = platformId;
        ModeId = modeId;
        Colors = colors.ToList();
    }

    public string PlatformId { get; }

    public string ModeId { get; }

    public List<ClassicMacRgbColor> Colors { get; }

    public string ToJson()
    {
        var caps = PaletteCapabilities.For(PlatformId, ModeId);
        var entries = Colors.Select(c => caps.Snap(c)).Select(c => $"#{c.Red:X2}{c.Green:X2}{c.Blue:X2}").ToList();
        return JsonSerializer.Serialize(new Dto(CurrentVersion, PlatformId, ModeId, entries), Options);
    }

    public static PaletteDocument FromJson(string json)
    {
        Dto dto;
        try
        {
            dto = JsonSerializer.Deserialize<Dto>(json, Options) ?? throw new InvalidDataException("Empty palette.");
        }
        catch (JsonException error)
        {
            throw new InvalidDataException("Not a palette file: " + error.Message, error);
        }

        if (dto.Version < 1 || dto.Version > CurrentVersion)
        {
            throw new InvalidDataException($"Unsupported palette version {dto.Version}.");
        }

        var colors = new List<ClassicMacRgbColor>();
        foreach (var text in dto.Colors ?? [])
        {
            colors.Add(ClassicMacRgbColor.TryParse(text, out var color) ? color : throw new InvalidDataException($"Bad colour '{text}'."));
        }

        var caps = PaletteCapabilities.For(dto.PlatformId ?? "", dto.ModeId);
        if (colors.Count == 0 || colors.Count > Math.Max(caps.EntryCount, 256))
        {
            throw new InvalidDataException("Palette entry count is out of range.");
        }

        return new PaletteDocument(dto.PlatformId ?? "", dto.ModeId ?? caps.ModeId, colors);
    }

    private sealed record Dto(int Version, string? PlatformId, string? ModeId, List<string>? Colors);
}
