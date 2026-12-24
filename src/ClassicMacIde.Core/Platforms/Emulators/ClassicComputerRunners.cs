using ClassicMacIde.Core.Platforms.Source;

namespace ClassicMacIde.Core.Platforms.Emulators;

/// <summary>
/// Altirra (GPL v2): Atari 8-bit emulation. It contains its own replacement OS and BASIC, so no Atari ROMs are needed.
/// </summary>
public sealed class AltirraRunner : IEmulatorRunner
{
    public string Id => "altirra";

    public string DisplayName => "Altirra";

    public string PlatformId => ClassicComputers.Atari8Id;

    public string? Locate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        var folder = Path.Combine(repositoryRoot, ".local-tools", "altirra");
        return new[]
        {
            environment("ALTIRRA"),
            Path.Combine(folder, "Altirra64.exe"),
            Path.Combine(folder, "Altirra.exe"),
        }.FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate));
    }

    public bool Supports(MacTargetProfile profile) => profile.PlatformId == PlatformId;

    public EmulatorLaunch CreateLaunch(string executable, EmulatorRunRequest request)
    {
        var xl = request.Profile.Id != ClassicComputers.Atari800;
        // The H: device: programs run without a DOS, so this is where their files go (H:NAME, the build folder).
        var files = Path.Combine(request.ProjectDirectory, "build");
        return new(executable,
            // /portable keeps the emulator's settings beside it (not in the registry); BASIC must be off for a binary program.
            ["/portable", "/skipsetup", xl ? "/hardware:800xl" : "/hardware:800", xl ? "/memsize:64K" : "/memsize:48K",
                xl ? "/pal" : "/ntsc", "/nobasic", "/hdpathrw:" + files, "/run", request.ProgramPath],
            request.ProjectDirectory);
    }
}

/// <summary>
/// Fuse, the Free Unix Spectrum Emulator (GPL), in its Windows build. The IDE's tool installer downloads it from the
/// project's own release; that package includes the Spectrum ROMs (redistributed with Amstrad's permission), which are
/// never part of ClassicStudio.
/// </summary>
public sealed class FuseRunner : IEmulatorRunner
{
    public string Id => "fuse";

    public string DisplayName => "Fuse";

    public string PlatformId => ClassicComputers.SpectrumId;

    public string? Locate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        return new[] { environment("FUSE"), Path.Combine(repositoryRoot, ".local-tools", "fuse", "fuse.exe") }
            .FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate));
    }

    public bool Supports(MacTargetProfile profile) => profile.PlatformId == PlatformId;

    public EmulatorLaunch CreateLaunch(string executable, EmulatorRunRequest request) =>
        new(executable,
            ["--machine", request.Profile.Id == ClassicComputers.Spectrum128 ? "128" : "48", "--tape", request.ProgramPath],
            request.ProjectDirectory);
}
