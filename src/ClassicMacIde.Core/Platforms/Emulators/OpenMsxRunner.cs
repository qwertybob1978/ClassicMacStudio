using ClassicMacIde.Core.Platforms.Source;

namespace ClassicMacIde.Core.Platforms.Emulators;

/// <summary>
/// openMSX (GPL v2). Cartridges run on its C-BIOS machines, which are free replacements for the MSX BIOS and need no
/// ROM files of yours. Disk programs need a machine with a disk ROM from your own firmware, named in OPENMSX_MACHINE.
/// </summary>
public sealed class OpenMsxRunner : IEmulatorRunner
{
    public string Id => "openmsx";

    public string DisplayName => "openMSX";

    public string PlatformId => Msx.Id;

    public string? Locate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        return new[] { environment("OPENMSX"), Path.Combine(repositoryRoot, ".local-tools", "openmsx", "openmsx.exe") }
            .FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate));
    }

    public bool Supports(MacTargetProfile profile) => profile.PlatformId == PlatformId;

    /// <summary>The machine an MSX profile runs on: the owner's choice, else the C-BIOS machine of its generation.</summary>
    public static string MachineFor(string profileId, string? configured) =>
        !string.IsNullOrWhiteSpace(configured) ? configured : Msx.IsMsx2(profileId) ? "C-BIOS_MSX2_EU" : "C-BIOS_MSX1_EU";

    public EmulatorLaunch CreateLaunch(string executable, EmulatorRunRequest request)
    {
        var profile = request.Profile.Id;
        var disk = request.ProgramPath.EndsWith(".dsk", StringComparison.OrdinalIgnoreCase);
        return new(executable,
            // A plain window of twice the MSX screen (640 x 480), never full screen.
            ["-machine", MachineFor(profile, ToolDirectories.Environment("OPENMSX_MACHINE")),
                "-command", "set fullscreen false; set scale_factor 2",
                disk ? "-diska" : "-carta", request.ProgramPath],
            request.ProjectDirectory);
    }
}
