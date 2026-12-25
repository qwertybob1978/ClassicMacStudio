namespace ClassicMacIde.Core.Platforms.Toolchains;

/// <summary>
/// The m68k GCC that comes with SGDK (Sega Genesis Development Kit). ClassicStudio uses the compiler and <c>libgcc.a</c>
/// only, with its own start-up code and runtime, so no Java tools are needed.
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

    /// <summary>The raw ROM image of a linked program.</summary>
    public ToolCommand CreateImage(string elf, string rom, string workingDirectory) =>
        new(Path.Combine(Bin, "objcopy.exe"), ["-O", "binary", elf, rom], workingDirectory, CleanEnvironment);
}
