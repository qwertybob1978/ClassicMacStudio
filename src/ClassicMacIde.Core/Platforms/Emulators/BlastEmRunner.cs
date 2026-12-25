using ClassicMacIde.Core.Platforms.Source;

namespace ClassicMacIde.Core.Platforms.Emulators;

/// <summary>BlastEm (GPL-3.0). Cartridges need no console firmware.</summary>
public sealed class BlastEmRunner : IEmulatorRunner
{
    public string Id => "blastem";

    public string DisplayName => "BlastEm";

    public string PlatformId => MegaDrive.Id;

    public string? Locate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        return new[] { environment("BLASTEM"), Path.Combine(repositoryRoot, ".local-tools", "blastem", "blastem.exe") }
            .FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate));
    }

    public bool Supports(MacTargetProfile profile) => profile.PlatformId == PlatformId;

    // The window size in the arguments keeps the window small; -r picks the console's video standard (U or E).
    public EmulatorLaunch CreateLaunch(string executable, EmulatorRunRequest request) =>
        new(executable, [request.ProgramPath, "640", "480", "-r", MegaDrive.IsPal(request.Profile.Id) ? "E" : "U"], request.ProjectDirectory);
}
