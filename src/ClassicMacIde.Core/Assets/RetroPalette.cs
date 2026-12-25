namespace ClassicMacIde.Core.Assets;

/// <summary>A palette of RGB colors, limited by what the platform's display can show.</summary>
public sealed class RetroPalette
{
    public RetroPalette(IReadOnlyList<ClassicMacRgbColor> colors, bool isFixed)
    {
        ArgumentNullException.ThrowIfNull(colors);
        if (colors.Count is < 2 or > 256)
        {
            throw new ArgumentException("A palette has 2 to 256 colors.", nameof(colors));
        }

        Colors = colors;
        IsFixed = isFixed;
    }

    public IReadOnlyList<ClassicMacRgbColor> Colors { get; }

    /// <summary>Whether the machine defines the colors (they cannot be edited).</summary>
    public bool IsFixed { get; }

    /// <summary>The 16 colors of the C64's VIC-II (the common "Pepto" values).</summary>
    public static RetroPalette Commodore64 { get; } = new(
        new[]
        {
            0x000000, 0xFFFFFF, 0x68372B, 0x70A4B2, 0x6F3D86, 0x588D43, 0x352879, 0xB8C76F,
            0x6F4F25, 0x433900, 0x9A6759, 0x444444, 0x6C6C6C, 0x9AD284, 0x6C5EB5, 0x959595,
        }.Select(FromRgb).ToArray(),
        isFixed: true);

    /// <summary>The 16 colours of the TMS9918A (MSX1); index 0 is transparent.</summary>
    public static RetroPalette Tms9918 { get; } = new(
        new[]
        {
            0x000000, 0x000000, 0x21C842, 0x5EDC78, 0x5455ED, 0x7D76FC, 0xD4524D, 0x42EBF5,
            0xFC5554, 0xFF7978, 0xD4C154, 0xE6CE80, 0x21B03B, 0xC95BBA, 0xCCCCCC, 0xFFFFFF,
        }.Select(FromRgb).ToArray(),
        isFixed: true);

    /// <summary>The palette the MSX2 runtime sets for screen 5 (3 bits per channel): the 16 logical game colours.</summary>
    public static RetroPalette Msx2Game { get; } = new(
        new[]
        {
            0x000000, 0xFFFFFF, 0xB64949, 0x92DBDB, 0x9249B6, 0x6DB649, 0x4924B6, 0xDBFF6D,
            0xB66D24, 0x6D4900, 0xDB9292, 0x494949, 0x929292, 0xB6FF92, 0x926DDB, 0xB6B6B6,
        }.Select(FromRgb).ToArray(),
        isFixed: true);

    /// <summary>The 16 logical colours of the Mega Drive games as the console shows them by default.</summary>
    public static RetroPalette MegaDrive { get; } = new(Platforms.Source.MegaDrivePalette.DefaultColors.ToArray(), isFixed: true);

    /// <summary>The 16 logical colours of the NES games as the console shows them by default (see NesArt).</summary>
    public static RetroPalette NesGame { get; } = new(
        Platforms.Source.NesArt.Shown(Platforms.Source.NesArt.Parse(Platforms.Source.NesArt.DefaultData(string.Empty)).Colours).ToArray(),
        isFixed: true);

    /// <summary>The 16 logical colours of the Sega games as a new project's palette shows them (see SegaArt).</summary>
    public static RetroPalette MasterSystemGame { get; } = new(Platforms.Source.SegaArt.DefaultColors(Platforms.Source.Sega.SmsId).ToArray(), isFixed: false);

    public static RetroPalette GameGearGame { get; } = new(Platforms.Source.SegaArt.DefaultColors(Platforms.Source.Sega.GameGearId).ToArray(), isFixed: false);
    /// <summary>The four greens of the Game Boy screen, lightest first (the order of the hardware shades).</summary>
    public static RetroPalette GameBoy { get; } = new(
        new[] { 0xE0F8D0, 0x88C070, 0x346856, 0x081820 }.Select(FromRgb).ToArray(),
        isFixed: true);

    /// <summary>The 16 logical colours of the Lynx games by default (see LynxArt).</summary>
    public static RetroPalette LynxGame { get; } = new(Platforms.Source.LynxArt.DefaultColors.ToArray(), isFixed: false);

    /// <summary>A starting palette for a CLUT machine: an evenly spaced gray ramp the user then edits.</summary>
    public static RetroPalette GrayRamp(int count) => new(
        Enumerable.Range(0, count)
            .Select(index => (byte)(index * 255 / Math.Max(1, count - 1)))
            .Select(level => new ClassicMacRgbColor(level, level, level))
            .ToArray(),
        isFixed: false);

    /// <summary>The palette to start from for a graphics profile.</summary>
    public static RetroPalette For(Platforms.GraphicsProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var colors = 1 << profile.ColorDepthBits;
        return profile.Palette == Platforms.PaletteModel.Fixed && colors == 16
            ? Commodore64
            : GrayRamp(Math.Clamp(colors, 2, 256));
    }

    private static ClassicMacRgbColor FromRgb(int rgb) =>
        new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
}
