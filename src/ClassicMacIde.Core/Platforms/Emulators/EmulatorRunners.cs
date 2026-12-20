namespace ClassicMacIde.Core.Platforms.Emulators;

/// <summary>How to start an emulator for a project.</summary>
public sealed record EmulatorLaunch(
    string FileName,
    IReadOnlyList<string> Arguments,
    string WorkingDirectory);

/// <summary>What to run: the built program, and the hardware profile it targets.</summary>
public sealed record EmulatorRunRequest(
    string ProjectDirectory,
    string ProgramPath,
    MacTargetProfile Profile);

/// <summary>An emulator that can run programs built for one platform (T0 runner abstraction).</summary>
public interface IEmulatorRunner
{
    string Id { get; }

    string DisplayName { get; }

    string PlatformId { get; }

    /// <summary>The emulator executable, or null when it is not installed.</summary>
    string? Locate(string repositoryRoot, Func<string, string?>? environment = null);

    /// <summary>Whether this emulator can run the given hardware profile.</summary>
    bool Supports(MacTargetProfile profile);

    EmulatorLaunch CreateLaunch(string executable, EmulatorRunRequest request);
}

/// <summary>DOSBox-X: runs the DOS 8088 builds (Hercules machine, slow 8086 core).</summary>
public sealed class DosboxXRunner : IEmulatorRunner
{
    public string Id => "dosbox-x";

    public string DisplayName => "DOSBox-X";

    public string PlatformId => "dos-x86";

    public string? Locate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= Environment.GetEnvironmentVariable;
        foreach (var candidate in new[]
        {
            environment("DOSBOX_X"),
            Path.Combine(repositoryRoot, ".local-tools", "dosbox-x", "dosbox-x.exe"),
        })
        {
            if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    public bool Supports(MacTargetProfile profile) =>
        profile.PlatformId == PlatformId && profile.Architecture == MacArchitecture.Intel8088;

    public EmulatorLaunch CreateLaunch(string executable, EmulatorRunRequest request)
    {
        var configPath = Path.Combine(request.ProjectDirectory, "build", "dosbox-run.conf");
        Directory.CreateDirectory(Path.GetDirectoryName(configPath)!);
        File.WriteAllText(configPath, CreateConfig(request.Profile, Path.GetFileName(request.ProgramPath)));
        return new EmulatorLaunch(
            executable,
            ["-nopromptfolder", "-conf", configPath, "-fastlaunch", "-exit"],
            request.ProjectDirectory);
    }

    /// <summary>The DOSBox-X configuration for a profile (machine type, slow 8086, program autostart).</summary>
    public static string CreateConfig(MacTargetProfile profile, string programName)
    {
        var machine = profile.Id.Contains("cga", StringComparison.Ordinal) ? "cga" : "hercules";
        return string.Join(
            "\r\n",
            "[sdl]",
            "fullscreen = false",
            "",
            "[dosbox]",
            $"machine = {machine}",
            "memsize = 1",
            "memsizekb = 640",
            "working directory option = noprompt",
            "startbanner = false",
            "",
            "[cpu]",
            "core = normal",
            "cputype = 8086",
            "cycles = 3000",
            "",
            "[dos]",
            "xms = false",
            "ems = false",
            "umb = false",
            "",
            "[autoexec]",
            "mount c .",
            "c:",
            "cd BUILD",
            programName,
            "exit",
            "");
    }
}

/// <summary>PCem: cycle-accurate PC emulation for 80386+ DOS targets (configuration is supplied by the user).</summary>
public sealed class PcemRunner : IEmulatorRunner
{
    public string Id => "pcem";

    public string DisplayName => "PCem";

    public string PlatformId => "dos-x86";

    public string? Locate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= Environment.GetEnvironmentVariable;
        foreach (var candidate in new[]
        {
            environment("PCEM"),
            Path.Combine(repositoryRoot, ".local-tools", "pcem", "PCem.exe"),
        })
        {
            if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    public bool Supports(MacTargetProfile profile) =>
        profile.PlatformId == PlatformId && profile.Architecture == MacArchitecture.Intel80386;

    /// <summary>
    /// Starts PCem with the machine configuration at <c>pcem.cfg</c> in the project directory when it
    /// exists (create one in PCem's own configuration dialog); otherwise PCem opens its chooser.
    /// </summary>
    public EmulatorLaunch CreateLaunch(string executable, EmulatorRunRequest request)
    {
        var config = Path.Combine(request.ProjectDirectory, "pcem.cfg");
        return new EmulatorLaunch(
            executable,
            File.Exists(config) ? [config] : [],
            Path.GetDirectoryName(executable)!);
    }
}

/// <summary>All known runners.</summary>
public static class EmulatorRunners
{
    public static IReadOnlyList<IEmulatorRunner> All { get; } = [new DosboxXRunner(), new PcemRunner()];

    public static IEmulatorRunner? For(MacTargetProfile profile) => All.FirstOrDefault(runner => runner.Supports(profile));
}
