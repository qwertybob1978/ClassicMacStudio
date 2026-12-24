using ClassicMacIde.Core.Platforms.Source;

namespace ClassicMacIde.Core.Platforms.Emulators;

/// <summary>
/// Hatari (GPL v2): Atari ST and STE emulation. Its Windows build includes EmuTOS (GPL), so no Atari TOS ROM is needed;
/// another EmuTOS or your own TOS dump is used when ATARI_TOS names it. The build folder is the emulated drive C: and
/// Hatari starts the program from it. The window is small (never full screen).
/// </summary>
public sealed class HatariRunner : IEmulatorRunner
{
    public const string TosVariable = "ATARI_TOS";

    public string Id => "hatari";

    public string DisplayName => "Hatari";

    public string PlatformId => AtariSt.Id;

    public string? Locate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        return new[] { environment("HATARI"), Path.Combine(repositoryRoot, ".local-tools", "hatari", "hatari.exe") }
            .FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate));
    }

    public bool Supports(MacTargetProfile profile) => profile.PlatformId == PlatformId;

    public EmulatorLaunch CreateLaunch(string executable, EmulatorRunRequest request) =>
        CreateLaunch(executable, request, ToolDirectories.Environment);

    public EmulatorLaunch CreateLaunch(string executable, EmulatorRunRequest request, Func<string, string?> environment)
    {
        var id = request.Profile.Id;
        // Hatari resolves relative paths against its own working directory and then stops at a console prompt, so every
        // path on the command line is absolute and is checked first.
        var project = Path.GetFullPath(request.ProjectDirectory);
        var program = Path.GetFullPath(request.ProgramPath, project);
        if (!File.Exists(program))
        {
            throw new FileNotFoundException($"Hatari: the program to run does not exist: {program}. Build the project first.", program);
        }

        var arguments = new List<string>
        {
            "--machine", AtariSt.IsSte(id) ? "ste" : "st",
            "--monitor", AtariSt.IsMono(id) ? "mono" : "rgb",
            "--memsize", "1",
            "--window", "--zoom", "1", "--statusbar", "off", "--confirm-quit", "off",
        };
        if (environment(TosVariable) is { Length: > 0 } tos && File.Exists(tos))
        {
            arguments.AddRange(["--tos", Path.GetFullPath(tos)]);
        }

        arguments.AddRange(["--harddrive", Path.GetDirectoryName(program)!, "--auto", "C:\\" + Path.GetFileName(program).ToUpperInvariant()]);
        return new(executable, arguments, project);
    }
}
