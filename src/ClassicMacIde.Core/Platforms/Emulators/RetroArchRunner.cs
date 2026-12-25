using ClassicMacIde.Core.Platforms.Source;

namespace ClassicMacIde.Core.Platforms.Emulators;

/// <summary>
/// The Atari Lynx emulator: the Handy core of libretro inside RetroArch (both free software). Handy runs without the
/// console's boot ROM, so no firmware is needed; with <c>lynxboot.img</c> in RetroArch's system folder it uses that.
/// </summary>
public sealed class RetroArchRunner : IEmulatorRunner
{
    public const string CoreFile = "handy_libretro.dll";

    public string Id => "retroarch-handy";

    public string DisplayName => "Handy (RetroArch)";

    public string PlatformId => Lynx.Id;

    /// <summary>The Handy core beside a RetroArch program.</summary>
    public static string CorePath(string executable) => Path.Combine(Path.GetDirectoryName(executable) ?? ".", "cores", CoreFile);

    public string? Locate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        return new[] { environment("RETROARCH"), Path.Combine(repositoryRoot, ".local-tools", "retroarch", "retroarch.exe") }
            .FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate) && File.Exists(CorePath(candidate)));
    }

    public bool Supports(MacTargetProfile profile) => profile.PlatformId == PlatformId;

    public EmulatorLaunch CreateLaunch(string executable, EmulatorRunRequest request) =>
        new(executable, ["-L", CorePath(executable), request.ProgramPath], request.ProjectDirectory);
}
