namespace ClassicMacIde.Core.Platforms.Toolchains;

/// <summary>One process to run during a build: program, arguments, working directory and environment.</summary>
public sealed record ToolCommand(
    string FileName,
    IReadOnlyList<string> Arguments,
    string WorkingDirectory,
    IReadOnlyDictionary<string, string>? Environment = null,
    string? StdinFile = null);

/// <summary>The compiler define that selects the graphical variant of the portable games.</summary>
internal static class GraphicsDefineHelper
{
    public static IReadOnlyList<string> Of(bool graphics) => graphics ? ["-DRETRO_GRAPHICS=1"] : [];
}

/// <summary>Shared lookup helpers for the local tool folders (<c>.local-tools</c> next to the repository).</summary>
internal static class ToolLookup
{
    public static string? FirstExisting(IEnumerable<string?> candidates, Func<string, bool> exists)
    {
        foreach (var candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate) && exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    public static string LocalTools(string repositoryRoot, params string[] parts) =>
        Path.Combine([repositoryRoot, ".local-tools", .. parts]);
}

/// <summary>cc65 (https://cc65.github.io): the C compiler for the 6502 family, used for the Commodore 64/128 and the Apple II.</summary>
public sealed record Cc65Toolchain(string Home)
{
    public static Cc65Toolchain? Locate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        var home = ToolLookup.FirstExisting(
            [environment("CC65_HOME"), ToolLookup.LocalTools(repositoryRoot, "cc65")],
            directory => File.Exists(Path.Combine(directory, "bin", "cl65.exe")) ||
                         File.Exists(Path.Combine(directory, "bin", "cl65")));
        // cl65 finds its own tools from the path it was started with and fails on one that mixes / and \.
        return home is null ? null : new Cc65Toolchain(Path.GetFullPath(home));
    }

    /// <summary>The compiler defines of the Commodore 64 Ultimate: <c>-DC64U=1</c>, plus <c>-DU64_BOARD_ELITE2=1</c> for the Elite-II profile.</summary>
    public static IReadOnlyList<string> UltimateDefines(string profileId) =>
        profileId == PlatformFamily.UltimateElite2 ? ["-DC64U=1", "-DU64_BOARD_ELITE2=1"] : ["-DC64U=1"];

    /// <summary>The cc65 target for a platform id: <c>c64</c>, <c>c128</c>, <c>apple2</c> or <c>apple2enh</c>.</summary>
    public static string TargetFor(string platformId, bool enhanced = false) => platformId switch
    {
        "c64" or "c64u" => "c64",
        "c128" => "c128",
        "apple2" => enhanced ? "apple2enh" : "apple2",
        _ => throw new ArgumentException($"cc65 has no target for platform '{platformId}'.", nameof(platformId)),
    };

    /// <param name="linkerConfig">A linker configuration file to use instead of the target's own (the 128 KB Apple IIe build).</param>
    public ToolCommand CreateBuild(string target, IReadOnlyList<string> sources, string outputPath, string workingDirectory,
        bool graphics = false, string? linkerConfig = null, bool fps = false, bool auxSprites = false, bool c64Spans = false,
        IReadOnlyList<string>? defines = null)
    {
        defines ??= [];
        var compiler = Path.Combine(Home, "bin", OperatingSystem.IsWindows() ? "cl65.exe" : "cl65");
        string[] frameCounter = graphics && fps ? ["-DRETRO_FPS=1"] : [];
        if (linkerConfig is not null)
        {
            // The configuration carries the start address and the stack size; -DRETRO_A2_LCX makes the backend use the Language Card image.
            string[] spriteCache = graphics && auxSprites ? ["-DRETRO_A2_AUX_SPRITES=1"] : [];
            return new ToolCommand(
                compiler,
                ["-t", target, "-C", linkerConfig, "-O", "-DRETRO_A2_LCX=1", .. defines, .. GraphicsDefineHelper.Of(graphics),
                    .. frameCounter, .. spriteCache, "-o", outputPath, .. sources],
                workingDirectory,
                new Dictionary<string, string> { ["CC65_HOME"] = Home });
        }

        // The Apple II graphics backend owns Hi-Res page 1 ($2000-$3FFF), so the program must link above it.
        // The graphical games also run with a 768-byte C stack instead of 2 KB: the memory below HIMEM ($9600, BASIC.SYSTEM
        // sits above) is the limit, and the games are shallow (no recursion).
        IReadOnlyList<string> origin = graphics && target == "apple2"
            ? ["--start-addr", "0x4000", "-Wl", "-D,__STACKSIZE__=0x0300"]
            : [];
        if ((target is "apple2" or "apple2enh") && sources.Any(source => Path.GetFileName(source) == "ss_term_cc65.c"))
        {
            // The spreadsheet wants the 80-column card of the enhanced IIe and a small C stack to fit below HIMEM.
            target = "apple2enh";
            origin = ["-Wl", "-D,__STACKSIZE__=0x0300"];
        }

        string[] spans = graphics && target == "c64" && c64Spans ? ["-DRETRO_C64_SPANS=1"] : [];
        List<string> arguments = ["-t", target, graphics && target == "c64" ? "-Or" : "-O", .. origin, .. defines,
            .. GraphicsDefineHelper.Of(graphics), .. frameCounter, .. spans, "-o", outputPath, .. sources];
        return new ToolCommand(
            compiler,
            arguments,
            workingDirectory,
            new Dictionary<string, string> { ["CC65_HOME"] = Home });
    }
}

/// <summary>Z88DK (https://github.com/z88dk/z88dk): C and assembler for Z80 systems, including CP/M (Commodore 128 Z80 mode).</summary>
public sealed record Z88dkToolchain(string Home)
{
    public static Z88dkToolchain? Locate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        var home = ToolLookup.FirstExisting(
            [environment("Z88DK_HOME"), ToolLookup.LocalTools(repositoryRoot, "z88dk", "z88dk")],
            directory => Directory.Exists(Path.Combine(directory, "lib", "config")) &&
                         Directory.Exists(Path.Combine(directory, "bin")));
        return home is null ? null : new Z88dkToolchain(home);
    }

    public string ZccPath => Path.Combine(Home, "bin", OperatingSystem.IsWindows() ? "zcc.exe" : "zcc");

    /// <summary>The headless Z80 emulator that runs a CP/M <c>.com</c> program for build verification.</summary>
    public string TicksPath => Path.Combine(Home, "bin", OperatingSystem.IsWindows() ? "z88dk-ticks.exe" : "z88dk-ticks");

    public ToolCommand CreateBuild(string target, IReadOnlyList<string> sources, string outputPath, string workingDirectory, bool graphics = false)
    {
        List<string> arguments = [$"+{target}", "-O2", .. GraphicsDefineHelper.Of(graphics), "-o", outputPath, .. sources];
        return new ToolCommand(
            ZccPath,
            arguments,
            workingDirectory,
            new Dictionary<string, string>
            {
                ["ZCCCFG"] = Path.Combine(Home, "lib", "config"),
                ["Z88DK_HOME"] = Home,
                ["PATH"] = Path.Combine(Home, "bin") + Path.PathSeparator +
                           System.Environment.GetEnvironmentVariable("PATH"),
            });
    }

    public ToolCommand CreateHeadlessRun(string comFile, string workingDirectory) =>
        new(TicksPath, ["-mz80", comFile], workingDirectory);
}

/// <summary>AppleCommander: builds and fills Apple II disk images from a bootable ProDOS template.</summary>
public sealed record AppleCommanderTool(string Executable)
{
    public static AppleCommanderTool? Locate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        var path = ToolLookup.FirstExisting(
            [environment("APPLECOMMANDER"), ToolLookup.LocalTools(repositoryRoot, "applecommander", "ac.exe")],
            File.Exists);
        return path is null ? null : new AppleCommanderTool(path);
    }

    /// <summary>The bootable ProDOS template image shipped with AppleWin, when present.</summary>
    public static string? LocateProDosTemplate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        var appleWin = environment("APPLEWIN");
        var directory = File.Exists(appleWin) ? Path.GetDirectoryName(appleWin) : appleWin;
        const string fileName = "ProDOS_2_4_3.po";
        return ToolLookup.FirstExisting(
            [string.IsNullOrWhiteSpace(directory) ? null : Path.Combine(directory, fileName),
                ToolLookup.LocalTools(repositoryRoot, "applewin", fileName)],
            File.Exists);
    }

    /// <summary>
    /// Copies the template to <paramref name="diskPath"/> and returns the AppleCommander steps that put the
    /// cc65 program on it (cc65 writes an AppleSingle file, which carries the load address $0803). Run it with <c>-HELLO</c> from BASIC.SYSTEM.
    /// </summary>
    public IReadOnlyList<ToolCommand> CreateDiskSteps(string diskPath, string programFile, string programName, string workingDirectory) =>
    [
        new ToolCommand(Executable, ["-as", diskPath, programName], workingDirectory, StdinFile: programFile),
    ];

    /// <summary>The step that puts a raw binary file on the disk (the Language Card image of the 128 KB build).</summary>
    public ToolCommand CreateBinaryStep(string diskPath, string file, string diskName, string workingDirectory) =>
        new(Executable, ["-p", diskPath, diskName, "bin", "0x4000"], workingDirectory, StdinFile: file);

    /// <summary>Creates the disk image: copy of the template, then the AppleCommander steps.</summary>
    public static void PrepareDisk(string templatePath, string diskPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(diskPath)!);
        File.Copy(templatePath, diskPath, overwrite: true);
    }
}

/// <summary>The Amiga cross compiler (https://github.com/erique/amiga-gcc), built inside WSL; ROMs and Workbench stay with the Cloanto licence.</summary>
public sealed record AmigaGccToolchain(string WslPrefix)
{
    /// <summary>Default install prefix inside the WSL home folder.</summary>
    public const string DefaultWslPrefix = "~/amiga/opt";

    /// <summary>Returns the toolchain when WSL can run the compiler at the default prefix, otherwise null.</summary>
    public static AmigaGccToolchain? Locate(Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        if (!OperatingSystem.IsWindows() && !File.Exists("/usr/bin/wsl.exe"))
        {
            return null;
        }

        var prefix = environment("AMIGA_GCC_PREFIX") ?? DefaultWslPrefix;
        try
        {
            var start = new System.Diagnostics.ProcessStartInfo("wsl.exe")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            foreach (var argument in new[] { "-e", "bash", "-lc", $"test -x {prefix}/bin/m68k-amigaos-gcc" })
            {
                start.ArgumentList.Add(argument);
            }

            using var process = System.Diagnostics.Process.Start(start);
            if (process is null || !process.WaitForExit(30_000))
            {
                return null;
            }

            return process.ExitCode == 0 ? new AmigaGccToolchain(prefix) : null;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    public string CompilerPath => $"{WslPrefix}/bin/m68k-amigaos-gcc";

    /// <summary>The WSL command line that compiles <paramref name="sources"/> into an Amiga executable.</summary>
    public ToolCommand CreateBuild(IReadOnlyList<string> sources, string outputPath, string workingDirectory,
        bool graphics = false, bool kickstart13 = false, bool fps = false, bool blitterTiles = false)
    {
        // Kickstart 1.3 has no utility.library, which the default libnix startup opens: link the 1.3 runtime instead.
        // The generated 1.3 boot floppy has no mathieeedoubbas.library (floating point), so
        // the spreadsheet core uses its fixed-point numbers.
        // The Workbench spreadsheet (retro_wb.c) is fixed point on every Amiga, so its boot floppy needs no Workbench libraries.
        var workbench = sources.Any(source => Path.GetFileName(source) == "retro_wb.c");
        var fixedPoint = (kickstart13 || workbench) && sources.Any(source => Path.GetFileName(source) == "sheet.c");
        // libm replaces libgcc's software floating point with calls into mathieeedoubbas.library, a disk library that
        // the generated boot floppies do not have (the program then ends with "failed to load"): link it only where needed.
        var math = kickstart13 || workbench ? "" : " -lm";
        var graphicsFlags = graphics
            ? "-m68000 -DRETRO_GRAPHICS=1 -DRETRO_GFX_CELL_DIFF=1 " +
              (fps ? "-DRETRO_FPS=1 " : "") + (blitterTiles ? "-DRETRO_ASM_AMIGA_BLIT=1 " : "")
            : "";
        var script = $"export PATH={WslPrefix}/bin:$PATH && cd \"$(wslpath '{workingDirectory}')\" && " +
                     $"m68k-amigaos-gcc -O2 {(kickstart13 ? "-mcrt=nix13" : "-noixemul")} {(fixedPoint ? "-DSS_FIXED=1 " : "")}{graphicsFlags}-o \"$(wslpath '{outputPath}')\" " +
                     string.Join(' ', sources.Select(source => $"\"$(wslpath '{source}')\"")) + math;
        return new ToolCommand("wsl.exe", ["-e", "bash", "-lc", script], workingDirectory);
    }

    /// <summary>The runtime folder (LVGL display driver, chunky-to-planar code, build script) inside a checkout.</summary>
    public static string LvglRuntimeDirectory(string repositoryRoot) => Path.Combine(repositoryRoot, "platforms", "amiga", "runtime");

    /// <summary>True when a project source includes LVGL, so it is built with the Amiga LVGL runtime.</summary>
    public static bool UsesLvgl(IEnumerable<string> sources) =>
        sources.Any(source => File.Exists(source) && File.ReadAllText(source).Contains("lvgl.h", StringComparison.Ordinal));

    /// <summary>
    /// The WSL command that builds an LVGL project: <c>runtime/build.sh</c> compiles LVGL (cached in the project's
    /// build folder), the runtime and the project's src/*.c into one Amiga executable. <paramref name="cpu"/> is 68000 or 68020.
    /// </summary>
    public ToolCommand CreateLvglBuild(string runtimeDirectory, string projectDirectory, string outputPath, string cpu = "68000", bool kickstart13 = false)
    {
        var script = $"export PATH={WslPrefix}/bin:$PATH && export AMIGA_GCC_PREFIX={WslPrefix} && export CPU={cpu} && " + (kickstart13 ? "export KICK13=1 && " : "") +
                     $"bash \"$(wslpath '{runtimeDirectory}/build.sh')\" \"$(wslpath '{runtimeDirectory}')\" " +
                     $"\"$(wslpath '{projectDirectory}')\" \"$(wslpath '{outputPath}')\"";
        return new ToolCommand("wsl.exe", ["-e", "bash", "-lc", script], projectDirectory);
    }
}
