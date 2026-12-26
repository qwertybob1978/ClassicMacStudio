namespace ClassicMacIde.Core.Platforms;

/// <summary>The platform-dependent commands and choices of the IDE shell.</summary>
public enum PlatformCommand
{
    /// <summary>Choosing between the Mac emulators (Mini vMac, Basilisk II) in the Run menu.</summary>
    MacEmulatorChoice,

    /// <summary>Choosing between DOSBox-X and PCem in the Run menu.</summary>
    DosEmulatorChoice,

    /// <summary>Copying the build into an HFS disk image (Mac, BlueSCSI, SCSI2SD).</summary>
    DeployDiskImage,

    /// <summary>The classic Mac C advisor ("Check Code").</summary>
    CheckCode,

    /// <summary>Build and run the automated guest test (a Mac guest agent).</summary>
    BuildAndTest,

    /// <summary>The serial link to the Mac guest agent.</summary>
    SerialAgentConnection,

    /// <summary>The RetroLink window: platforms that have a RetroLink agent (Commodore 64, MS-DOS).</summary>
    RetroLink,

    /// <summary>The native (real renderer) preview of a form.</summary>
    NativePreview,

    /// <summary>The target hardware/profile drop-down.</summary>
    TargetProfile,

    /// <summary>Build and run in the platform's emulator.</summary>
    BuildAndRun,

    /// <summary>Stop the emulator the IDE started.</summary>
    StopEmulator,

    /// <summary>Clean the build output.</summary>
    CleanBuild,

    /// <summary>Deploy the build to a Commodore 64 Ultimate over the network (the Ultimate settings and the run, cartridge and reset commands).</summary>
    RunOnHardware,
}

/// <summary>How the shell treats one command for the active platform.</summary>
public enum PlatformCommandState
{
    Shown,
    Disabled,
    Hidden,
}

/// <summary>
/// The per-platform capability table: which Mac-only (or platform-only) commands the shell shows, disables or
/// hides. A null platform means no project is open, which shows a neutral set (no platform-specific commands).
/// </summary>
public static class PlatformRelevance
{
    public const string MacId = "mac";
    public const string DosId = "dos-x86";

    private const string DosDesktopId = Dos.DosDesktopRetroPlatform.PlatformId;

    /// <summary>The platforms the shell knows.</summary>
    public static IReadOnlyList<string> PlatformIds { get; } = [MacId, DosId, DosDesktopId, "amiga", AmigaPanelsPlatform.PlatformId, "c64", PlatformFamily.UltimateId, "apple2", "cpm-z80",
        Source.ClassicComputers.Atari8Id, Source.ClassicComputers.SpectrumId, Source.ClassicComputers.Vic20Id, Source.AtariSt.Id,
        Source.AcornComputers.ArchimedesId, Source.AcornComputers.RiscPcId, Source.Msx.Id, Source.Nes.Id, Source.Sega.SmsId, Source.Sega.GameGearId, Source.GameBoy.Id, Source.Lynx.Id, Source.MegaDrive.Id,
        .. Source.RetroMachines.All.Select(machine => machine.PlatformId)];

    /// <summary>How the shell treats <paramref name="command"/> when <paramref name="platformId"/> is open.</summary>
    public static PlatformCommandState StateOf(string? platformId, PlatformCommand command)
    {
        if (platformId is null)
        {
            return command switch
            {
                PlatformCommand.BuildAndRun or PlatformCommand.StopEmulator or PlatformCommand.CleanBuild
                    or PlatformCommand.TargetProfile => PlatformCommandState.Disabled,
                _ => PlatformCommandState.Hidden,
            };
        }

        var mac = platformId == MacId;
        return command switch
        {
            PlatformCommand.MacEmulatorChoice or PlatformCommand.DeployDiskImage or PlatformCommand.CheckCode
                or PlatformCommand.BuildAndTest or PlatformCommand.SerialAgentConnection =>
                mac ? PlatformCommandState.Shown : PlatformCommandState.Hidden,
            PlatformCommand.RetroLink =>
                platformId is "c64" or PlatformFamily.UltimateId or DosId ? PlatformCommandState.Shown : PlatformCommandState.Hidden,
            PlatformCommand.DosEmulatorChoice => platformId is DosId or DosDesktopId ? PlatformCommandState.Shown : PlatformCommandState.Hidden,
            PlatformCommand.NativePreview => platformId == DosId ? PlatformCommandState.Shown : PlatformCommandState.Hidden,
            PlatformCommand.RunOnHardware => platformId == PlatformFamily.UltimateId ? PlatformCommandState.Shown : PlatformCommandState.Hidden,
            _ => PlatformCommandState.Shown,
        };
    }

    /// <summary>Whether the command should be visible at all.</summary>
    public static bool IsVisible(string? platformId, PlatformCommand command) =>
        StateOf(platformId, command) != PlatformCommandState.Hidden;

    /// <summary>The tooltip that explains a disabled command, or null.</summary>
    public static string? DisabledReason(string? platformId, PlatformCommand command) =>
        platformId is null && StateOf(null, command) == PlatformCommandState.Disabled
            ? "Open or create a project first."
            : null;

    /// <summary>The commands every platform-specific item is checked against, for tests and menus.</summary>
    public static IEnumerable<PlatformCommand> MacOnly { get; } =
    [
        PlatformCommand.MacEmulatorChoice, PlatformCommand.DeployDiskImage, PlatformCommand.CheckCode,
        PlatformCommand.BuildAndTest, PlatformCommand.SerialAgentConnection,
    ];
}
