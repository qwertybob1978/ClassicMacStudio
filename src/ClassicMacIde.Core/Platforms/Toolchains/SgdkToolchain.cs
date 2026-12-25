namespace ClassicMacIde.Core.Platforms.Toolchains;

/// <summary>
/// The m68k GCC that comes with SGDK (Sega Genesis Development Kit). The bundled games use the compiler and <c>libgcc.a</c>
/// only, with ClassicStudio's own start-up code and runtime; programs that include <c>genesis.h</c> also use SGDK's
/// library (see <see cref="Source.MegaDriveSgdk"/>).
/// </summary>
public sealed record SgdkToolchain(string Folder)
{
    public const string EnvironmentVariable = "SGDK_HOME";

    public static SgdkToolchain? Locate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        var folder = new[] { environment(EnvironmentVariable), ToolLookup.LocalTools(repositoryRoot, "sgdk") }
            .FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate) &&
                File.Exists(Path.Combine(candidate, "bin", "gcc.exe")) && File.Exists(Path.Combine(candidate, "lib", "libgcc.a")));
        return folder is null ? null : new SgdkToolchain(folder);
    }

    private string Bin => Path.Combine(Folder, "bin");

    // SDCC, Open Watcom and others leave these set; they must not reach this compiler.
    private static Dictionary<string, string> CleanEnvironment => new() { ["INCLUDE"] = "", ["C_INCLUDE_PATH"] = "" };

    /// <summary>One gcc run over the start-up code, the C library and the project's sources.</summary>
    public ToolCommand CreateCompile(
        IReadOnlyList<string> sources, string runtime, string output, string workingDirectory, bool pal, bool graphics)
    {
        List<string> arguments =
        [
            "-B" + Bin + Path.DirectorySeparatorChar, "-m68000", "-ffreestanding", "-fno-builtin",
            "-fno-tree-loop-distribute-patterns", "-fomit-frame-pointer", "-O2", "-Wall", "-nostdlib", "-n",
            "-D__MEGADRIVE__", "-DRETRO_GFX_VOICES=2", "-I", runtime, "-I", Path.Combine(workingDirectory, "src"),
        ];
        if (pal) arguments.Add("-DMD_PAL=1");
        if (graphics) arguments.Add("-DRETRO_GRAPHICS=1");
        arguments.AddRange(["-T", Path.Combine(runtime, "md.ld"), Path.Combine(runtime, "md_crt0.s")]);
        arguments.AddRange(sources);
        arguments.AddRange([Path.Combine(runtime, "md_libc.c"), Path.Combine(Folder, "lib", "libgcc.a"), "-o", output]);
        return new ToolCommand(Path.Combine(Bin, "gcc.exe"), arguments, workingDirectory, CleanEnvironment);
    }

    /// <summary>True when the parts an SGDK program needs besides the compiler are there.</summary>
    public bool HasLibrary => new[] { "lib/libmd.a", "md.ld", "inc/genesis.h", "src/boot/sega.s", "src/boot/rom_head.c" }
        .All(file => File.Exists(Path.Combine(Folder, file)));

    // The flags of SGDK's makefile.gen (release), without link-time optimisation.
    private string[] LibraryFlags() =>
    [
        "-B" + Bin + Path.DirectorySeparatorChar, "-DSGDK_GCC", "-m68000", "-Wall", "-Wextra", "-Wno-shift-negative-value",
        "-Wno-main", "-Wno-unused-parameter", "-fno-builtin", "-ffunction-sections", "-fdata-sections", "-fms-extensions",
        "-O3", "-fno-web", "-fno-gcse", "-fomit-frame-pointer",
        "-I", Path.Combine(Folder, "inc"), "-I", Path.Combine(Folder, "res"),
    ];

    private ToolCommand Gcc(IEnumerable<string> arguments, string workingDirectory) =>
        new(Path.Combine(Bin, "gcc.exe"), [.. arguments], workingDirectory, CleanEnvironment);

    /// <summary>One C file of an SGDK program to an object.</summary>
    public ToolCommand CreateLibraryObject(string source, string target, string workingDirectory) =>
        Gcc([.. LibraryFlags(), "-c", source, "-o", target], workingDirectory);

    /// <summary>One assembler file (SGDK's start-up code or rescomp's output) to an object.</summary>
    public ToolCommand CreateAssemble(string source, string target, IReadOnlyList<string> includes, string workingDirectory) =>
        Gcc([.. LibraryFlags(), .. includes.SelectMany(folder => new[] { "-I", folder }),
            "-x", "assembler-with-cpp", "-Wa,--register-prefix-optional,--bitwise-or", "-c", source, "-o", target], workingDirectory);

    /// <summary>The project's C sources, the start-up code and the resources linked with SGDK's library.</summary>
    public ToolCommand CreateLibraryLink(
        IReadOnlyList<string> sources, IReadOnlyList<string> objects, IReadOnlyList<string> includes, string output,
        string workingDirectory) =>
        Gcc([.. LibraryFlags(), .. includes.SelectMany(folder => new[] { "-I", folder }), "-nostdlib", "-n",
            "-T", Path.Combine(Folder, "md.ld"), .. sources, .. objects, Path.Combine(Folder, "lib", "libmd.a"),
            Path.Combine(Folder, "lib", "libgcc.a"), "-Wl,--gc-sections", "-o", output], workingDirectory);

    /// <summary>The raw ROM image of a linked program.</summary>
    public ToolCommand CreateImage(string elf, string rom, string workingDirectory) =>
        new(Path.Combine(Bin, "objcopy.exe"), ["-O", "binary", elf, rom], workingDirectory, CleanEnvironment);
}
