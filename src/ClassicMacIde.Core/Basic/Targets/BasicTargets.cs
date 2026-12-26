using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Source.Petwin;

namespace ClassicMacIde.Core.Basic;

/// <summary>What RetroBASIC knows about one hardware profile of a platform.</summary>
/// <param name="PlatformId">The platform of the project.</param>
/// <param name="ProfileId">The hardware profile.</param>
/// <param name="Name">The name diagnostics use.</param>
/// <param name="Backend">The console backend: <c>retro_console_&lt;backend&gt;.c</c>.</param>
/// <param name="Capabilities">The capabilities RetroBASIC can use on this hardware.</param>
/// <param name="PlatformNames">The names <c>PLATFORM("x")</c> answers yes to.</param>
public sealed record BasicTargetProfile(
    string PlatformId,
    string ProfileId,
    string Name,
    string Backend,
    IReadOnlySet<string> Capabilities,
    IReadOnlySet<string> PlatformNames)
{
    /// <summary>Whether the machine has a capability; null for a name RetroBASIC does not know.</summary>
    public bool? Has(string capability) =>
        BasicTargets.CapabilityNames.Contains(capability) ? Capabilities.Contains(capability) : null;

    /// <summary>An 8-bit machine, where the libraries keep smaller tables.</summary>
    public bool SmallMemory => Backend is not ("dos" or "amiga" or "stdio" or "st" or "riscos" or "mac");

    /// <summary>Whether this is the named platform; null for a name RetroBASIC does not know.</summary>
    public bool? IsPlatform(string name) =>
        BasicTargets.KnownPlatformNames.Contains(name) ? PlatformNames.Contains(name) : null;
}

/// <summary>
/// The platforms RetroBASIC builds for. Every platform of the catalog has either a target or an explicit reason why
/// not (a test checks this).
/// </summary>
public static class BasicTargets
{
    private const string Color = "color", Sound = "sound", Timer = "timer", Files = "files", Windows = "windows",
        Graphics = "graphics";

    /// <summary>
    /// The capability names of <c>HAS("x")</c>. Those no platform has yet (joystick, mouse, ...) are known names that
    /// answer no, so that a program written for a later release still compiles with its fallback.
    /// </summary>
    public static IReadOnlySet<string> CapabilityNames { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        Color, Sound, Timer, "graphics", "joystick", "paddle", "mouse", "windows", "files", "float", "ports", "memory",
        "serial", "printer",
    };

    private sealed record Platform(string Backend, string[] Names, string[] Capabilities);

    private static readonly Dictionary<string, Platform> Supported = new(StringComparer.Ordinal)
    {
        ["dos-x86"] = new("dos", ["dos-x86", "dos"], [Color, Sound, Timer, Files]),
        ["amiga"] = new("amiga", ["amiga"], [Sound, Timer, Files]),
        ["c64"] = new("cbm", ["c64"], [Color, Sound, Timer, Files]),
        ["c64u"] = new("cbm", ["c64u", "c64"], [Color, Sound, Timer, Files]),
        ["apple2"] = new("apple", ["apple2", "apple"], [Sound, Files]),
        ["cpm-z80"] = new("cpm", ["cpm-z80", "cpm"], [Sound, Files]),
        ["atari8"] = new("atari", ["atari8", "atari"], [Sound, Timer, Files]),
        ["zx-spectrum"] = new("spectrum", ["zx-spectrum", "spectrum"], [Color, Sound, Timer]),
        ["vic20"] = new("cbm", ["vic20", "vic"], [Color, Timer, Files]),
        ["msx"] = new("msx", ["msx"], [Sound, Timer]),
        ["pet"] = new("cbm", ["pet"], [Timer, Files]),
        ["plus4"] = new("cbm", ["plus4"], [Color, Timer, Files]),
        ["oric"] = new("atmos", ["oric"], [Timer]),
        ["bbc"] = new("bbc", ["bbc"], [Sound]),
        ["cpc"] = new("cpc", ["cpc"], [Sound, Timer]),
        ["osborne1"] = new("osborne", ["osborne1", "osborne", "cpm"], [Sound, Files]),
        ["atari-st"] = new("st", ["atari-st"], [Timer, Files]),
        ["archimedes"] = new("riscos", ["archimedes", "riscos"], [Timer]),
        ["riscpc"] = new("riscos", ["riscpc", "riscos"], [Timer]),
    };

    private static readonly Dictionary<string, string> UnsupportedPlatforms = new(StringComparer.Ordinal)
    {
        ["mac"] = "RetroBASIC has no Macintosh console yet.",
        ["dos-desktop"] = "RetroBASIC programs are not yet programs of the DOS desktop; build them for MS-DOS.",
        ["amiga-desktop"] = "RetroBASIC programs are not yet programs of Amiga Panels; build them for the Amiga.",
        ["trs80"] = "RetroBASIC has no TRS-80 console yet.",
        ["nes"] = "RetroBASIC has no NES console yet, and the NES has no keyboard.",
        ["sorcerer"] = "RetroBASIC has no Exidy Sorcerer console yet.",
        ["sms"] = "RetroBASIC has no Master System console yet, and the Master System has no keyboard.",
        ["gamegear"] = "RetroBASIC has no Game Gear console yet, and the Game Gear has no keyboard.",
        ["megadrive"] = "RetroBASIC has no Mega Drive console yet, and the Mega Drive has no keyboard.",
        ["gameboy"] = "RetroBASIC has no Game Boy console yet, and the Game Boy has no keyboard.",
        ["lynx"] = "RetroBASIC has no Atari Lynx console yet, and the Lynx has no keyboard.",
    };

    public static IReadOnlySet<string> KnownPlatformNames { get; } = new HashSet<string>(
        Supported.Values.SelectMany(platform => platform.Names)
            .Concat(UnsupportedPlatforms.Keys).Concat(["c128"]),
        StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The platforms where <c>OPTION WINDOWS GRAPHICAL</c> draws real widgets (<c>retro_window_lvgl.c</c>). A platform
    /// joins when it has a BASIC target, its LVGL runtime offers <c>lvgl_host.h</c> and its build takes the stage's sources.
    /// </summary>
    public static IReadOnlySet<string> GraphicalWindowPlatforms { get; } =
        new HashSet<string>(StringComparer.Ordinal) { "amiga" };

    public static bool Supports(string platformId) => Supported.ContainsKey(platformId);

    /// <summary>Why a platform or hardware profile cannot build BASIC; null when it can.</summary>
    public static string? Unsupported(string platformId, string? profileId = null)
    {
        if (!Supported.ContainsKey(platformId))
        {
            return UnsupportedPlatforms.GetValueOrDefault(platformId, $"RetroBASIC does not know the platform '{platformId}'.");
        }

        return profileId is ClassicComputers.Vic20Unexpanded or ClassicComputers.Vic20Ram3K
            ? "RetroBASIC needs a VIC-20 with at least 8 KB of extra memory: choose an 8 KB or 32 KB profile."
            : null;
    }

    /// <summary>The target of a supported platform and profile; see <see cref="Unsupported"/>.</summary>
    public static BasicTargetProfile For(string platformId, string profileId)
    {
        if (Unsupported(platformId, profileId) is { } reason) throw new ArgumentException(reason, nameof(platformId));
        var platform = Supported[platformId];
        var names = platform.Names;
        var name = Names.GetValueOrDefault(platformId, platformId);
        if (platformId == "c64" && C128Native.IsNative(profileId))
        {
            names = ["c128"];
            name = "Commodore 128";
        }

        var capabilities = platform.Capabilities.Append(Windows);
        if (HasGraphics(platformId, profileId)) capabilities = capabilities.Append(Graphics);
        return new BasicTargetProfile(
            platformId, profileId, name, platform.Backend,
            // Every machine with a console has windows: graphical where there is a desktop, else drawn with characters.
            new HashSet<string>(capabilities, StringComparer.OrdinalIgnoreCase),
            new HashSet<string>(names, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>
    /// The graphics statements draw on the VIC-II in 40 columns (<c>retro_graphics.c</c>): the C64, the C64 Ultimate
    /// and the C128 in its 40 column profile.
    /// </summary>
    public static bool HasGraphics(string platformId, string profileId) =>
        platformId is "c64" or "c64u" &&
        (SplitScreenProject.Offers(profileId) || profileId.StartsWith("c64-vic", StringComparison.Ordinal));

    private static readonly Dictionary<string, string> Names = new(StringComparer.Ordinal)
    {
        ["dos-x86"] = "MS-DOS", ["amiga"] = "Amiga", ["c64"] = "Commodore 64", ["c64u"] = "Commodore 64 Ultimate",
        ["apple2"] = "Apple II", ["cpm-z80"] = "CP/M", ["atari8"] = "Atari 8-bit", ["zx-spectrum"] = "ZX Spectrum",
        ["vic20"] = "VIC-20", ["msx"] = "MSX", ["pet"] = "Commodore PET", ["plus4"] = "Plus/4 and C16",
        ["atari-st"] = "Atari ST", ["archimedes"] = "Archimedes", ["riscpc"] = "Risc PC",
        ["oric"] = "Oric", ["bbc"] = "BBC Micro", ["cpc"] = "Amstrad CPC", ["osborne1"] = "Osborne 1",
    };

    public static string PlatformsWith(string capability) =>
        string.Join(", ", Supported.Where(pair => pair.Value.Capabilities.Contains(capability)).Select(pair => Names[pair.Key]));

    public static string UnknownCapability(string name) =>
        $"'{name}' is not a capability. Known: {string.Join(", ", CapabilityNames.Order(StringComparer.Ordinal))}.";

    public static string UnknownPlatform(string name) =>
        $"'{name}' is not a platform. Known: {string.Join(", ", KnownPlatformNames.Order(StringComparer.Ordinal))}.";
}
