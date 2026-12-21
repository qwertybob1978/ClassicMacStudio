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
