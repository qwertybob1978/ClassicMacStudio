namespace ClassicMacIde.Core.Platforms.Dos;

/// <summary>Where the DOS build tools live on this machine.</summary>
/// <param name="RuntimeDirectory">The shipped runtime (<c>platforms/dos/runtime</c>), or null.</param>
/// <param name="WatcomDirectory">Open Watcom root (contains <c>owsetenv.bat</c>), or null.</param>
/// <param name="KernelDirectory">FreeRTOS-Kernel directory (contains <c>tasks.c</c>), or null.</param>
/// <param name="DosboxPath">DOSBox-X executable, or null.</param>
public sealed record DosToolchain(
    string? RuntimeDirectory,
    string? WatcomDirectory,
    string? KernelDirectory,
    string? DosboxPath)
{
    /// <summary>Gets what is missing for a build (empty when ready).</summary>
    public IReadOnlyList<string> Missing => GetMissing(requiresKernel: true);

    public IReadOnlyList<string> GetMissing(bool requiresKernel)
    {
        var missing = new List<string>();
        if (RuntimeDirectory is null) missing.Add("the DOS runtime (platforms/dos/runtime)");
        if (WatcomDirectory is null) missing.Add("Open Watcom (set WATCOM or install to C:\\WATCOM)");
        if (requiresKernel && KernelDirectory is null) missing.Add("FreeRTOS-LTS (clone into .local-tools/FreeRTOS-LTS or set FREERTOS_KERNEL)");
        return missing;
    }

    /// <summary>Gets whether a build can run (DOSBox-X is only needed to run).</summary>
    public bool CanBuild => Missing.Count == 0;

    /// <summary>
    /// Finds the tools. <paramref name="searchRoots"/> are directories to walk upward from to find
    /// the repository root (the one that holds <c>platforms/dos/runtime/build.bat</c>).
    /// </summary>
    public static DosToolchain Locate(IEnumerable<string> searchRoots, Func<string, string?>? environment = null)
    {
        environment ??= Environment.GetEnvironmentVariable;
        string? runtime = null;
        string? repositoryRoot = null;
        foreach (var start in searchRoots)
        {
            for (var directory = new DirectoryInfo(start); directory is not null; directory = directory.Parent)
            {
                var candidate = Path.Combine(directory.FullName, "platforms", "dos", "runtime");
                if (File.Exists(Path.Combine(candidate, "build.bat")))
                {
                    runtime = candidate;
                    repositoryRoot = directory.FullName;
                    break;
                }
            }

            if (runtime is not null)
            {
                break;
            }
        }

        var watcom = FirstExisting(
            [environment("WATCOM"), @"C:\WATCOM"],
            directory => File.Exists(Path.Combine(directory, "owsetenv.bat")));
        var kernel = FirstExisting(
            [
                environment("FREERTOS_KERNEL"),
                repositoryRoot is null
                    ? null
                    : Path.Combine(repositoryRoot, ".local-tools", "FreeRTOS-LTS", "FreeRTOS", "FreeRTOS-Kernel"),
            ],
            directory => File.Exists(Path.Combine(directory, "tasks.c")));
        var dosbox = environment("DOSBOX_X");
        if (dosbox is null || !File.Exists(dosbox))
        {
            dosbox = repositoryRoot is null
                ? null
                : Path.Combine(repositoryRoot, ".local-tools", "dosbox-x", "dosbox-x.exe");
            if (dosbox is not null && !File.Exists(dosbox))
            {
                dosbox = null;
            }
        }

        return new DosToolchain(runtime, watcom, kernel, dosbox);
    }

    private static string? FirstExisting(IEnumerable<string?> candidates, Func<string, bool> accept) =>
        candidates.FirstOrDefault(path => !string.IsNullOrWhiteSpace(path) && Directory.Exists(path) && accept(path!));
}
