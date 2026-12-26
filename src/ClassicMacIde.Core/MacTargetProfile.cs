namespace ClassicMacIde.Core;

public enum MacArchitecture
{
    M68k,
    PowerPC,
    /// <summary>16-bit x86 (8088/8086) for the MS-DOS platform.</summary>
    Intel8088,
    /// <summary>32-bit x86 (80386) for the MS-DOS platform.</summary>
    Intel80386,
    /// <summary>MOS 6502 family (Commodore 64, Apple II) built with cc65.</summary>
    Mos6502,
    /// <summary>Zilog Z80 (CP/M, Commodore 128 Z80 mode) built with Z88DK.</summary>
    Z80,
    /// <summary>26-bit ARM (ARM2, ARM3): the Acorn Archimedes.</summary>
    Arm26,
    /// <summary>32-bit ARM (ARM6 and later): the Acorn Risc PC and A7000.</summary>
    Arm32,
    /// <summary>Sharp SM83 (Game Boy, Game Boy Color) built with GBDK-2020.</summary>
    Sm83,
}

public enum DisplayColorMode
{
    Monochrome,
    Grayscale,
    Color,
}

public enum TargetVerificationState
{
    Candidate,
    GuestBootVerified,
    ApplicationLaunchVerified,
}

public sealed record MacTargetProfile
{
    public MacTargetProfile(
        string id,
        string displayName,
        MacArchitecture architecture,
        int screenWidth,
        int screenHeight,
        DisplayColorMode colorMode,
        int colorDepthBits,
        TargetVerificationState verificationState,
        IEnumerable<MacEmulator>? supportedEmulators = null,
        bool supportsBuildAndTest = false,
        string graphicsBackendId = "quickdraw",
        bool isFullScreen = false,
        bool buildSupported = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(graphicsBackendId);
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        if (screenWidth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(screenWidth));
        }

        if (screenHeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(screenHeight));
        }

        if (colorDepthBits <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(colorDepthBits));
        }

        if (colorMode == DisplayColorMode.Monochrome && colorDepthBits != 1)
        {
            throw new ArgumentException(
                "Monochrome profiles must use a one-bit display depth.",
                nameof(colorDepthBits));
        }

        if (colorMode != DisplayColorMode.Monochrome && colorDepthBits < 2)
        {
            throw new ArgumentException(
                "Grayscale and color profiles must use at least two bits per pixel.",
                nameof(colorDepthBits));
        }

        Id = id;
        DisplayName = displayName;
        Architecture = architecture;
        ScreenWidth = screenWidth;
        ScreenHeight = screenHeight;
        ColorMode = colorMode;
        ColorDepthBits = colorDepthBits;
        VerificationState = verificationState;
        SupportedEmulators = Array.AsReadOnly(
            (supportedEmulators ?? []).Distinct().ToArray());
        if (supportsBuildAndTest &&
            !SupportedEmulators.Contains(MacEmulator.MiniVmac))
        {
            throw new ArgumentException(
                "Build & Test requires a supported emulator with a test mailbox.",
                nameof(supportsBuildAndTest));
        }

        SupportsBuildAndTest = supportsBuildAndTest;
        GraphicsBackendId = graphicsBackendId;
        IsFullScreen = isFullScreen;
        BuildSupported = buildSupported;
    }

    public string Id { get; }
    public string DisplayName { get; }

    /// <summary>The platform module this profile belongs to (see <c>RetroPlatformCatalog</c>).</summary>
    public string PlatformId { get; init; } = ClassicMacProject.DefaultPlatformId;
    public MacArchitecture Architecture { get; }
    public int ScreenWidth { get; }
    public int ScreenHeight { get; }
    public DisplayColorMode ColorMode { get; }
    public int ColorDepthBits { get; }
    public TargetVerificationState VerificationState { get; }

    /// <summary>Emulators that Build &amp; Run is configured for on this profile.</summary>
    public IReadOnlyList<MacEmulator> SupportedEmulators { get; }

    /// <summary>Whether Build &amp; Test (guest telemetry mailbox) works on this profile.</summary>
    public bool SupportsBuildAndTest { get; }

    /// <summary>Which graphics backend the generated code draws with (<c>quickdraw</c>, <c>hercules</c>, <c>cga</c>, <c>vga</c>).</summary>
    public string GraphicsBackendId { get; }

    /// <summary>True for targets whose application owns the whole screen (no window frame or menu bar).</summary>
    public bool IsFullScreen { get; }

    /// <summary>False for profiles that exist for design and code generation only.</summary>
    public bool BuildSupported { get; }

    public bool IsColor => ColorMode == DisplayColorMode.Color;

    /// <summary>Whether the Retro68 build in this IDE can produce this architecture.</summary>
    public bool CanBuild => BuildSupported && Architecture is not MacArchitecture.PowerPC;

    public bool CanClaimApplicationCompatibility =>
        VerificationState == TargetVerificationState.ApplicationLaunchVerified;

    /// <summary>Returns whether Build &amp; Run is configured for the emulator.</summary>
    public bool Supports(MacEmulator emulator) => SupportedEmulators.Contains(emulator);

    /// <summary>One-line statement of what has been verified for this profile.</summary>
    public string VerificationDescription => VerificationState switch
    {
        TargetVerificationState.GuestBootVerified =>
            "System 7.5.5 guest boot observed; application launch is not verified.",
        TargetVerificationState.ApplicationLaunchVerified =>
            "Application launch verified.",
        _ => "Candidate profile; hardware and application compatibility are unverified.",
    };

    /// <summary>Short mode text such as <c>Color (8-bit), M68k</c>.</summary>
    public string ModeDescription => $"{ColorMode} ({ColorDepthBits}-bit), {Architecture}";
}

public static class MacTargetProfiles
{
    public static IReadOnlyList<MacTargetProfile> All { get; } =
        Array.AsReadOnly(
        new MacTargetProfile[]
        {
            new(
                "mac-se-68k",
                "Macintosh SE",
                MacArchitecture.M68k,
                512,
                342,
                DisplayColorMode.Monochrome,
                1,
                TargetVerificationState.GuestBootVerified,
                [MacEmulator.MiniVmac],
                supportsBuildAndTest: true),
            new(
                "mac-plus-68k",
                "Macintosh Plus",
                MacArchitecture.M68k,
                512,
                342,
                DisplayColorMode.Monochrome,
                1,
                TargetVerificationState.GuestBootVerified,
                [MacEmulator.MiniVmac],
                supportsBuildAndTest: true),
            new(
                "mac-ii-68k",
                "Macintosh II, 13-inch display (candidate)",
                MacArchitecture.M68k,
                640,
                480,
                DisplayColorMode.Color,
                8,
                TargetVerificationState.Candidate),
            new(
                "mac-ii-16in-68k",
                "Macintosh II, 16-inch display (candidate)",
                MacArchitecture.M68k,
                832,
                624,
                DisplayColorMode.Color,
                8,
                TargetVerificationState.Candidate),
            new(
                "mac-lc-iii-68k",
                "Macintosh LC III (candidate)",
                MacArchitecture.M68k,
                640,
                480,
                DisplayColorMode.Color,
                8,
                TargetVerificationState.Candidate,
                [MacEmulator.BasiliskII]),
            new(
                "power-mac-6100-ppc",
                "Power Macintosh 6100 (candidate)",
                MacArchitecture.PowerPC,
                640,
                480,
                DisplayColorMode.Color,
                8,
                TargetVerificationState.Candidate),
            new(
                "mac-color-classic-68k",
                "Macintosh Color Classic (candidate)",
                MacArchitecture.M68k,
                512,
                384,
                DisplayColorMode.Color,
                8,
                TargetVerificationState.Candidate,
                [MacEmulator.BasiliskII]),
            new(
                "mac-powerbook-165c-68k",
                "PowerBook 165c (candidate)",
                MacArchitecture.M68k,
                640,
                400,
                DisplayColorMode.Color,
                8,
                TargetVerificationState.Candidate,
                [MacEmulator.BasiliskII]),
        });
}
