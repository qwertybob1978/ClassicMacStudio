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

    /// <summary>
    /// The steps of an LVGL program: compile the LVGL sources that changed into <paramref name="objectDirectory"/> (one
    /// compiler run), then compile and link the drivers, the project and those objects. The command files the steps read
    /// are returned in <paramref name="files"/>.
    /// </summary>
    public IReadOnlyList<ToolCommand> CreateLvglBuild(
        string lvglDirectory, string driverDirectory, IReadOnlyList<string> lvglSources, IReadOnlyList<string> sources,
        string objectDirectory, string outputPath, string projectDirectory, IReadOnlyList<string> defines, bool gem,
        ICollection<BuildFile> files)
    {
        var libraries = Path.Combine(Home, "m68k-atari-mintelf", "sys-root", "usr");
        var flags = new List<string>
        {
            "-m68000", "-Os", "-fomit-frame-pointer", "-std=gnu99", "-ffunction-sections", "-fdata-sections",
        };
        if (Directory.Exists(libraries))
        {
            flags.AddRange(["-isystem", Path.Combine(libraries, "include"), "-B" + Path.Combine(libraries, "lib") + Path.DirectorySeparatorChar,
                "-L" + Path.Combine(libraries, "lib")]);
        }

        flags.AddRange(["-I" + driverDirectory, "-I" + lvglDirectory, "-I" + Path.Combine(lvglDirectory, "src"),
            "-I" + Path.Combine(projectDirectory, "src"), "-DLV_CONF_INCLUDE_SIMPLE", "-DLV_LVGL_H_INCLUDE_SIMPLE"]);
        flags.AddRange(defines);

        Directory.CreateDirectory(objectDirectory);
        var newestHeader = File.GetLastWriteTimeUtc(Path.Combine(driverDirectory, "lv_conf.h"));
        var objects = new List<string>();
        var stale = new List<string>();
        foreach (var source in lvglSources)
        {
            var target = Path.Combine(objectDirectory, Path.GetFileNameWithoutExtension(source) + ".o");
            objects.Add(target);
            var built = File.Exists(target) ? File.GetLastWriteTimeUtc(target) : DateTime.MinValue;
            if (built <= File.GetLastWriteTimeUtc(source) || built <= newestHeader) stale.Add(source);
        }

        var steps = new List<ToolCommand>();
        if (stale.Count > 0)
        {
            var list = objectDirectory + "-compile.rsp";
            files.Add(new BuildFile(list, ResponseFile(flags.Append("-w").Append("-c").Concat(stale))));
            steps.Add(new ToolCommand(Compiler, ["@" + list], objectDirectory));
        }

        var link = objectDirectory + "-link.rsp";
        var arguments = flags.Append("-Wl,--gc-sections").Append("-s").Append("-o").Append(outputPath)
            .Concat(sources).Concat(objects);
        if (gem) arguments = arguments.Append("-lgem");
        files.Add(new BuildFile(link, ResponseFile(arguments)));
        steps.Add(new ToolCommand(Compiler, ["@" + link], projectDirectory));
        return steps;
    }

    /// <summary>A GCC command file: one quoted argument per line, backslashes and quotes escaped.</summary>
    private static string ResponseFile(IEnumerable<string> arguments) =>
        string.Join('\n', arguments.Select(argument => "\"" + argument.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"")) + "\n";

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
