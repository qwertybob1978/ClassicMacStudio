namespace ClassicMacIde.Core.Platforms;

/// <summary>The kind of software a project builds; chosen in the New Project wizard.</summary>
public enum RetroSoftwareType
{
    /// <summary>An application with windows and controls (a native toolkit, or a layer such as LVGL).</summary>
    Desktop,

    /// <summary>A game: sprites, tiles, palettes, scrolling and a frame loop.</summary>
    Game,
}

/// <summary>How a platform's colors are defined.</summary>
public enum PaletteModel
{
    /// <summary>A fixed system palette (for example the C64's 16 colors).</summary>
    Fixed,

    /// <summary>A color lookup table with a limited number of entries chosen by the program.</summary>
    Clut,

    /// <summary>Direct RGB color.</summary>
    Rgb,
}

/// <summary>
/// What a platform's display can do. Asset editors (palette, sprite, tile, level, map)
/// take one of these and export data in the platform's native format.
/// </summary>
public sealed record GraphicsProfile(
    int Width,
    int Height,
    int ColorDepthBits,
    PaletteModel Palette,
    bool HardwareSprites = false,
    int? TileWidth = null,
    int? TileHeight = null);

/// <summary>One concrete machine configuration (CPU, memory, graphics) a project can target.</summary>
public sealed record RetroHardwareSpec(
    string Id,
    string DisplayName,
    string Cpu,
    int MemoryKilobytes,
    string GraphicsDescription,
    GraphicsProfile Graphics,
    bool CanBuildAndRun,
    string? Notes = null);

/// <summary>An operating-system or runtime version of a platform, with the hardware it runs on.</summary>
public sealed record RetroPlatformVersion(
    string Id,
    string DisplayName,
    IReadOnlyList<RetroHardwareSpec> Hardware);

/// <summary>A starting project offered by the wizard.</summary>
public sealed record RetroProjectTemplate(
    string Id,
    string DisplayName,
    string Description,
    RetroSoftwareType SoftwareType);

/// <summary>
/// A retro-computing platform module. The wizard, the build and run commands and the
/// asset editors ask the platform catalog instead of hard-coding a machine.
/// </summary>
public interface IRetroPlatform
{
    /// <summary>Gets the stable platform ID stored in project files, such as <c>mac</c>.</summary>
    string Id { get; }

    /// <summary>Gets the name shown in the wizard.</summary>
    string DisplayName { get; }

    /// <summary>Gets a short description for the wizard's first page.</summary>
    string Description { get; }

    /// <summary>Gets the kernel or runtime layer the platform builds on (for example FreeRTOS), if any.</summary>
    string? KernelLayer { get; }

    /// <summary>Gets the OS or runtime versions, newest last.</summary>
    IReadOnlyList<RetroPlatformVersion> Versions { get; }

    /// <summary>Gets the software types the platform can create for a hardware specification.</summary>
    IReadOnlyList<RetroSoftwareType> GetSoftwareTypes(RetroHardwareSpec hardware);

    /// <summary>Gets the starting projects for a selection.</summary>
    IReadOnlyList<RetroProjectTemplate> GetTemplates(
        RetroPlatformVersion version,
        RetroHardwareSpec hardware,
        RetroSoftwareType softwareType);

    /// <summary>Gets the IDs of the asset editors this platform supports (see <see cref="RetroEditorIds"/>).</summary>
    IReadOnlyList<string> SupportedEditors { get; }
}

/// <summary>Well-known asset editor IDs a platform can list in <see cref="IRetroPlatform.SupportedEditors"/>.</summary>
public static class RetroEditorIds
{
    public const string Designer = "designer";
    public const string Palette = "palette";
    public const string Sprite = "sprite";
    public const string Tile = "tile";
    public const string Level = "level";
    public const string Map = "map";
    public const string TextGameGraph = "text-game-graph";
}
