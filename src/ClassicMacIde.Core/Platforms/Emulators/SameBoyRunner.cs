using ClassicMacIde.Core.Platforms.Source;

namespace ClassicMacIde.Core.Platforms.Emulators;

/// <summary>
/// SameBoy (MIT). It comes with its own free boot ROMs, so no Nintendo files are needed. On its first start it asks
/// whether to take over the .gb file association; answer as you like, it asks once.
/// </summary>
public sealed class SameBoyRunner : IEmulatorRunner
{
    public string Id => "sameboy";

    public string DisplayName => "SameBoy";

    public string PlatformId => GameBoy.Id;

    public string? Locate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        return new[] { environment("SAMEBOY"), Path.Combine(repositoryRoot, ".local-tools", "sameboy", "sameboy.exe") }
            .FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate));
    }

    public bool Supports(MacTargetProfile profile) => profile.PlatformId == PlatformId;

    public EmulatorLaunch CreateLaunch(string executable, EmulatorRunRequest request) =>
        new(executable, ["--model", GameBoy.IsColor(request.Profile.Id) ? "cgb" : "dmg", request.ProgramPath], request.ProjectDirectory);
}
