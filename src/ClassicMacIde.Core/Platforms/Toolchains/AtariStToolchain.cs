namespace ClassicMacIde.Core.Platforms.Toolchains;

/// <summary>
/// The m68k-atari-mintelf GCC (Thorsten Otto's MiNT toolchain) with MiNTLib and GEMlib. <see cref="Home"/> is the
/// folder that holds <c>bin/m68k-atari-mintelf-gcc.exe</c>; the libraries are in <c>m68k-atari-mintelf/sys-root/usr</c>.
/// </summary>
public sealed record AtariStToolchain(string Home)
{
    public const string EnvironmentVariable = "ATARI_GCC_HOME";

    private const string CompilerName = "m68k-atari-mintelf-gcc";

    public static AtariStToolchain? Locate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        var home = ToolLookup.FirstExisting(
            [environment(EnvironmentVariable), ToolLookup.LocalTools(repositoryRoot, "atari-gcc")],
            directory => File.Exists(Path.Combine(directory, "bin", CompilerName + ".exe")) ||
                         File.Exists(Path.Combine(directory, "bin", CompilerName)));
        return home is null ? null : new AtariStToolchain(home);
    }

    public string Compiler => Path.Combine(Home, "bin", OperatingSystem.IsWindows() ? CompilerName + ".exe" : CompilerName);

    /// <param name="gem">Link GEMlib (the GEM applications).</param>
    public ToolCommand CreateBuild(IReadOnlyList<string> sources, string outputPath, string workingDirectory,
        bool graphics, IReadOnlyList<string> defines, bool gem = false, bool fps = false)
    {
        // The packaged GCC does not search the library folder by itself, so the headers and libraries are named.
        var libraries = Path.Combine(Home, "m68k-atari-mintelf", "sys-root", "usr");
        string[] sysroot = Directory.Exists(libraries)
            ? ["-isystem", Path.Combine(libraries, "include"), "-B" + Path.Combine(libraries, "lib") + Path.DirectorySeparatorChar,
                "-L" + Path.Combine(libraries, "lib")]
            : [];
        string[] frameCounter = graphics && fps ? ["-DRETRO_FPS=1"] : [];
        return new ToolCommand(
            Compiler,
            ["-m68000", "-O2", "-fomit-frame-pointer", "-std=gnu99", "-s", .. sysroot, .. defines,
                .. GraphicsDefineHelper.Of(graphics), .. frameCounter, "-o", outputPath, .. sources, .. gem ? new[] { "-lgem" } : []],
            workingDirectory);
    }
}
