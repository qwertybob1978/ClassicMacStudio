using ClassicMacIde.Core.Platforms.Source;

namespace ClassicMacIde.Core.Platforms.Emulators;

/// <summary>Mesen 2 (GPL v3): the NES, Master System and Game Gear emulator. A cartridge needs no firmware.</summary>
public sealed class MesenRunner(string platformId = Nes.Id) : IEmulatorRunner
{
    public string Id => "mesen";

    public string DisplayName => "Mesen";

    public string PlatformId => platformId;

    public string? Locate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        return new[] { environment("MESEN"), Path.Combine(repositoryRoot, ".local-tools", "mesen", "Mesen.exe") }
            .FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate));
    }

    public bool Supports(MacTargetProfile profile) => profile.PlatformId == PlatformId;

    // Mesen takes the cartridge as its only argument; window size and controllers are its own settings.
    public EmulatorLaunch CreateLaunch(string executable, EmulatorRunRequest request) =>
        new(executable, [request.ProgramPath], request.ProjectDirectory);
}
