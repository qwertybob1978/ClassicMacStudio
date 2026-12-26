using System.Text;
using System.Text.RegularExpressions;
using ClassicMacIde.Core.Platforms.Dos;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Basic;

/// <summary>A checked and staged BASIC program: what to run to build it, or why it cannot be built.</summary>
/// <param name="Diagnostics">The problems of the BASIC sources.</param>
/// <param name="Plan">The build steps; null when there is an error or the platform is not supported.</param>
/// <param name="Problem">Why there is no plan, when the reason is not a diagnostic.</param>
public sealed record BasicBuildResult(IReadOnlyList<BasicDiagnostic> Diagnostics, SourceBuildPlan? Plan, string? Problem)
{
    public bool Succeeded => Plan is not null;
}

/// <summary>
/// Builds a RetroBASIC project: the sources are translated to C in <c>build/basic/stage/src</c> together with the
/// runtime files they use, the stage is built like any C project, and the program is copied to <c>build/</c>.
/// </summary>
public static class BasicBuild
{
    private static readonly UTF8Encoding Utf8NoBom = new(false);
    private const string RuntimePrefix = "ClassicMacIde.Basic.Runtime.";

    public static string StageDirectory(string projectDirectory) =>
        Path.Combine(Path.GetFullPath(projectDirectory), "build", "basic", "stage");

    /// <summary>Every file of the runtime and of the console library.</summary>
    public static IReadOnlyList<string> RuntimeFileNames { get; } = typeof(BasicBuild).Assembly.GetManifestResourceNames()
        .Where(name => name.StartsWith(RuntimePrefix, StringComparison.Ordinal)).Select(name => name[RuntimePrefix.Length..])
        .Order(StringComparer.Ordinal).ToArray();

    public static string ReadRuntimeFile(string name)
    {
        using var stream = typeof(BasicBuild).Assembly.GetManifestResourceStream(RuntimePrefix + name)
            ?? throw new FileNotFoundException($"The runtime has no file '{name}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>
    /// The files of a program's stage: the generated <c>main.c</c> and the runtime files its modules need, for one
    /// console backend.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Translate(BasicProgram program, string backend)
    {
        var emitted = CEmitter.Emit(program, path => path.StartsWith('<') ? path : path.Replace('\\', '/'));
        var modules = new HashSet<string>(emitted.Modules, StringComparer.Ordinal);
        if (modules.Contains("input") || modules.Contains("data")) modules.Add("str");

        var units = new List<string> { "rb_core", "retro_console" };
        if (modules.Contains("str")) units.Add("rb_str");
        if (modules.Contains("print")) units.Add("rb_print");
        if (modules.Contains("input")) units.Add("rb_input");
        if (modules.Contains("data")) units.Add("rb_data");
        if (modules.Contains("random")) units.Add("retro_random");
        if (modules.Contains("math")) units.AddRange(["rb_math", "retro_math"]);
        var time = modules.Contains("time") || modules.Contains("random");
        if (time) units.Add("retro_console_time");
        if (time || modules.Contains("input") || modules.Contains("keys") || backend is "stdio" or "st" or "riscos")
        {
            units.Add("retro_console_input");
        }

        units.Add("retro_console_" + ConsoleBackend(backend));

        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["main.c"] = emitted.Source };
        if (modules.Contains("file")) units.AddRange(["rb_file", "retro_file"]);
        if (modules.Contains("window"))
        {
            // Windows read keys and the clock.
            units.AddRange(["rb_window", "retro_window", "retro_console_input", "retro_console_time"]);
            files["retro_window_priv.h"] = ReadRuntimeFile("retro_window_priv.h");
            if (program.Options.Windows == WindowStyle.Graphical)
            {
                // The LVGL runtime of the platform owns main(); the widgets' form_create() calls the program.
                units.Add("retro_window_lvgl");
                files["main.c"] = files["main.c"].Replace("\nint main(void)\n", "\nint rwin_main(void)\n", StringComparison.Ordinal);
            }
            else
            {
                units.AddRange(["retro_window_cells", program.Options.Windows == WindowStyle.Text ? TextSurface(backend) : WindowSurface(backend)]);
                files["retro_window_surface.h"] = ReadRuntimeFile("retro_window_surface.h");
            }
        }
        foreach (var unit in units.Distinct())
        {
            files[unit + ".c"] = ReadRuntimeFile(unit + ".c");
            if (RuntimeFileNames.Contains(unit + ".h")) files[unit + ".h"] = ReadRuntimeFile(unit + ".h");
        }

        if (emitted.Modules.Contains("graphics"))
        {
            // retro_graphics maps the statements onto the C graphics library and the raster split under it.
            files["retro_graphics.c"] = ReadRuntimeFile("retro_graphics.c");
            files["retro_graphics.h"] = ReadRuntimeFile("retro_graphics.h");
            foreach (var (name, content) in C64BitmapLibrary.Files()) files[name] = content;
        }

        files["retro_console_hw.h"] = ReadRuntimeFile("retro_console_hw.h");
        foreach (var (name, content) in BackendFiles(backend)) files[name] = content;
        foreach (var (name, content) in DesktopFiles(backend)) files[name] = content;
        if (modules.Contains("window") && backend == "amiga" && program.Options.Windows == WindowStyle.Native)
        {
            foreach (var (name, content) in AmigaWorkbench.Library()) files[name] = content;
        }
        return files;
    }

    /// <summary>The surface that draws the windows of a program built with a console backend.</summary>
    private static string WindowSurface(string backend) => backend switch
    {
        "stdio" => "retro_window_host",
        "st" or "riscos" => "retro_window_desk",
        "amiga" => "retro_window_wb",
        _ => "retro_window_console",
    };

    private static string TextSurface(string backend) => backend == "stdio" ? "retro_window_host" : "retro_window_console";

    /// <summary>GEM and the Wimp share one console: a desktop window (<c>retro_console_desk.c</c>).</summary>
    internal static string ConsoleBackend(string backend) => backend is "st" or "riscos" ? "desk" : backend;

    /// <summary>The desk library of the machines whose console and windows are desktop windows.</summary>
    internal static IEnumerable<KeyValuePair<string, string>> DesktopFiles(string backend)
    {
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (backend is "st" or "riscos") DesktopEditions.AddLibrary(backend == "st" ? AtariSt.Id : AcornComputers.ArchimedesId, files);
        return files;
    }

    /// <summary>The files outside the runtime folder that a console backend needs (the MSX screen and key headers).</summary>
    internal static IEnumerable<KeyValuePair<string, string>> BackendFiles(string backend) => backend == "msx"
        ? PortableGameTemplate.MsxTextRuntime().Where(file => file.Key is "retro_msx.h" or "retro_msx_keys.h" or "retro_msx_text.h" or "retro_hgr_font.h")
        : [];

    /// <summary>Writes a stage's sources, replacing what an earlier build left.</summary>
    public static void WriteStage(string stageDirectory, IReadOnlyDictionary<string, string> files)
    {
        if (Directory.Exists(stageDirectory))
        {
            // The compiled LVGL library (build/lvgl-obj-*) is kept: compiling it takes minutes.
            var build = Path.Combine(stageDirectory, "build");
            foreach (var entry in Directory.EnumerateFileSystemEntries(stageDirectory).ToList())
            {
                if (string.Equals(entry, build, StringComparison.OrdinalIgnoreCase)) continue;
                if (Directory.Exists(entry)) Directory.Delete(entry, recursive: true);
                else File.Delete(entry);
            }

            if (Directory.Exists(build))
            {
                foreach (var entry in Directory.EnumerateFileSystemEntries(build).ToList())
                {
                    if (File.Exists(entry)) File.Delete(entry);
                    else if (!Path.GetFileName(entry).StartsWith("lvgl-obj", StringComparison.Ordinal)) Directory.Delete(entry, recursive: true);
                }
            }
        }

        var source = Directory.CreateDirectory(Path.Combine(stageDirectory, "src")).FullName;
        Directory.CreateDirectory(Path.Combine(stageDirectory, "build"));
        foreach (var (name, content) in files) File.WriteAllText(Path.Combine(source, name), content, Utf8NoBom);
    }

    /// <summary>Checks, translates and stages the project and plans its build.</summary>
    public static BasicBuildResult Create(
        string platformId,
        string profileId,
        string projectName,
        string projectDirectory,
        string repositoryRoot,
        Func<string, string?>? environment = null,
        IBasicFiles? sources = null)
    {
        if (BasicTargets.Unsupported(platformId, profileId) is { } reason)
        {
            return new BasicBuildResult([], null, reason);
        }

        projectDirectory = Path.GetFullPath(projectDirectory);
        var target = BasicTargets.For(platformId, profileId);
        var analysis = BasicFrontEnd.Analyze(projectDirectory, target, sources);
        if (analysis.Program is null) return new BasicBuildResult(analysis.Diagnostics, null, null);

        var stage = StageDirectory(projectDirectory);
        WriteStage(stage, Translate(analysis.Program, target.Backend));
        var plan = platformId == "dos-x86"
            ? DosPlan(projectName, stage, DosOptions(projectDirectory, profileId), environment ?? ToolDirectories.Environment)
            : SourceBuildPlan.Create(platformId, profileId, projectName, stage, repositoryRoot, environment);
        return new BasicBuildResult(analysis.Diagnostics, Publish(plan, stage, projectDirectory), null);
    }

    /// <summary>The project's processor and coprocessor; a Hercules profile defaults to a V20 with an 8087.</summary>
    private static DosCompilerOptions DosOptions(string projectDirectory, string profileId)
    {
        var profile = FreeRTOSx86TargetProfiles.Hardware.FirstOrDefault(item => item.Id == profileId);
        return DosCompilerOptions.Load(projectDirectory, profile is null ? null : PcemInstall.DisplayBackendFor(profile));
    }

    /// <summary>The <c>wcl</c> switches of the choice, as in <c>platforms/dos/runtime/build.bat</c>.</summary>
    private static IEnumerable<string> DosSwitches(DosCompilerOptions options)
    {
        yield return options.Processor switch { DosProcessor.NecV20 => "-1", DosProcessor.Intel80286 => "-2", _ => "-0" };
        if (options.Coprocessor == DosCoprocessor.Auto) yield break;
        yield return options.Coprocessor == DosCoprocessor.None ? "-fpc" : "-fpi87";
        if (options.Coprocessor == DosCoprocessor.Intel80287) yield return "-fp2";
        if (options.Coprocessor == DosCoprocessor.Intel80387) yield return "-fp3";
    }

    /// <summary>Open Watcom, large memory model: the whole program in one call.</summary>
    private static SourceBuildPlan DosPlan(string projectName, string stage, DosCompilerOptions options, Func<string, string?> environment)
    {
        var name = SourceBuildPlan.ProgramNameFor(projectName).ToUpperInvariant();
        name = name.Length > 8 ? name[..8] : name;
        var program = Path.Combine(stage, "build", name + ".EXE");
        var configured = environment("WATCOM");
        var home = string.IsNullOrWhiteSpace(configured) ? @"C:\WATCOM" : configured;
        var compiler = new[] { "binnt64", "binnt" }.Select(folder => Path.Combine(home, folder, "wcl.exe")).FirstOrDefault(File.Exists);
        var steps = new List<ToolCommand>();
        var missing = new List<string>();
        if (compiler is null)
        {
            missing.Add("Open Watcom (set WATCOM to its folder)");
        }
        else
        {
            var sources = Directory.GetFiles(Path.Combine(stage, "src"), "*.c").Order(StringComparer.OrdinalIgnoreCase);
            steps.Add(new ToolCommand(
                compiler,
                ["-q", "-bt=dos", .. DosSwitches(options), "-ml", "-ox", "-k8192", "-fe=" + program, .. sources],
                Path.Combine(stage, "build"),
                new Dictionary<string, string>
                {
                    ["WATCOM"] = home,
                    ["INCLUDE"] = Path.Combine(home, "h"),
                    ["PATH"] = Path.GetDirectoryName(compiler) + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"),
                }));
        }

        return new SourceBuildPlan([], [], steps, program, "dos-x86", missing);
    }

    /// <summary>Makes the plan leave its results in the project's <c>build</c> folder.</summary>
    private static SourceBuildPlan Publish(SourceBuildPlan plan, string stage, string projectDirectory)
    {
        var staged = Path.Combine(stage, "build");
        var published = Path.Combine(projectDirectory, "build");
        string? Moved(string? path) =>
            path is not null && path.StartsWith(staged + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                ? Path.Combine(published, Path.GetRelativePath(staged, path))
                : path;

        void Copy()
        {
            Directory.CreateDirectory(published);
            // RISC OS puts the program in an application folder; object files stay in the stage.
            foreach (var file in Directory.EnumerateFiles(staged, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(staged, file);
                if (relative.StartsWith("obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                    relative.StartsWith("lvgl-obj", StringComparison.Ordinal)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(published, relative))!);
                File.Copy(file, Path.Combine(published, relative), overwrite: true);
            }
        }

        return plan with
        {
            PostSteps = [.. plan.PostSteps ?? [], Copy],
            ProgramPath = Moved(plan.ProgramPath)!,
            RunPath = Moved(plan.RunPath),
            CartridgePath = Moved(plan.CartridgePath),
        };
    }

    private static readonly Regex TooLarge = new(
        @"overflows memory area|exceeds .*memory|DGROUP.*exceeds|segment too large|code segment .*too big|ran out of memory|Section .* overflows|will not fit",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>A plain explanation of a compiler or linker message a BASIC user can act on, or null.</summary>
    public static string? Explain(string toolOutput) =>
        TooLarge.IsMatch(toolOutput)
            ? "The program is too large for this machine. Choose a profile with more memory, make arrays and strings " +
              "smaller (OPTION STRINGSIZE, DIM s$ AS STRING * n) or remove code."
            : null;
}
