using ClassicMacIde.Core.Platforms.Source;

namespace ClassicMacIde.Core.Platforms.Toolchains;

/// <summary>
/// The GCCSDK APCS-26 compiler (gcc 3.4.6 and drlink) inside WSL. The same compiler builds the 26-bit programs of the
/// Archimedes and the 32-bit programs of the Risc PC. No library of the compiler is linked: the runtime in the project
/// is the whole C library.
/// </summary>
public sealed class AcornToolchain
{
    public const string PrefixVariable = "RISCOS_GCC";
    public const string DefaultPrefix = "~/riscos-apcs26";

    private readonly string _prefix;

    private AcornToolchain(string prefix) => _prefix = prefix;

    /// <summary>The toolchain at the configured prefix (a WSL or Windows path), or null when WSL is missing.</summary>
    public static AcornToolchain? Locate(Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        var configured = environment(PrefixVariable);
        var wsl = Path.Combine(Environment.SystemDirectory, "wsl.exe");
        if (!File.Exists(wsl))
        {
            return null;
        }

        return new AcornToolchain(string.IsNullOrWhiteSpace(configured) ? DefaultPrefix : configured.Trim());
    }

    /// <summary>
    /// One WSL step: compile every source and the start-up code into <paramref name="objectDirectory"/> and link them
    /// into a flat absolute image at &amp;8000.
    /// </summary>
    public ToolCommand CreateBuild(
        string platformId, string profileId, IReadOnlyList<string> sources, string startup, string objectDirectory,
        string output, string projectDirectory, bool graphics)
    {
        var processor = platformId == AcornComputers.ArchimedesId
            ? (profileId is AcornComputers.A440 or AcornComputers.A440Vga ? "-mcpu=arm3 -mapcs-26" : "-mcpu=arm2 -mapcs-26")
            : "-mcpu=arm610 -mapcs-32";
        var flags = processor + " -O2 -mno-apcs-stack-check -msoft-float -ffreestanding -fomit-frame-pointer -nostdinc " +
                    "-D__riscos__ -DRETRO_GFX_VOICES=2 -Dmain=cms_main" + (graphics ? " -DRETRO_GRAPHICS=1" : "");
        var source = Path.Combine(projectDirectory, "src");
        var script = new System.Text.StringBuilder()
            .Append("set -e; P=").Append(PrefixExpression()).Append("; ")
            .Append("[ -x \"$P/bin/gcc\" ] || { echo \"RISC OS compiler not found at $P (set RISCOS_GCC)\"; exit 2; }; ")
            .Append("I=\"$(ls -d \"$P\"/lib/gcc-lib/arm-riscos-aof/*/include | head -n 1)\"; ")
            .Append("rm -rf ").Append(Wsl(objectDirectory)).Append("; mkdir -p ").Append(Wsl(objectDirectory)).Append("; ")
            .Append("cd ").Append(Wsl(objectDirectory)).Append("; ")
            .Append("\"$P/bin/gcc\" -c ").Append(flags).Append(' ').Append(Wsl(startup)).Append(" -o crt0.o; ");
        var objects = new List<string> { "crt0.o" };
        foreach (var file in sources)
        {
            var name = Path.GetFileNameWithoutExtension(file) + ".o";
            objects.Add(name);
            script.Append("\"$P/bin/gcc\" -c ").Append(flags).Append(" -I ").Append(Wsl(source)).Append(" -isystem \"$I\" ")
                .Append(Wsl(file)).Append(" -o ").Append(Quote(name)).Append("; ");
        }

        script.Append("\"$P/bin/drlink\" -bin -base 0x8000 -o ").Append(Wsl(output)).Append(' ')
            .Append(string.Join(' ', objects.Select(Quote)));
        return new ToolCommand("wsl.exe", ["-e", "bash", "-lc", script.ToString()], projectDirectory);
    }

    /// <summary>
    /// The build of an LVGL program: LVGL is compiled once into <paramref name="objectDirectory"/>-lvgl (kept), then the
    /// drivers, the project and the start-up code, and everything is linked. There is no dead-code removal (drlink), so
    /// the whole library is in the program.
    /// </summary>
    public ToolCommand CreateLvglBuild(
        string platformId, string profileId, string lvglDirectory, string driverDirectory, IReadOnlyList<string> lvglSources,
        IReadOnlyList<string> sources, string startup, string objectDirectory, string output, string projectDirectory,
        IReadOnlyList<string> defines, ICollection<BuildFile> files)
    {
        var processor = platformId == AcornComputers.ArchimedesId
            ? (profileId is AcornComputers.A440 or AcornComputers.A440Vga ? "-mcpu=arm3 -mapcs-26" : "-mcpu=arm2 -mapcs-26")
            : "-mcpu=arm610 -mapcs-32";
        var flags = processor + " -O2 -std=gnu99 -mno-apcs-stack-check -msoft-float -ffreestanding -fomit-frame-pointer -nostdinc " +
                    "-D__riscos__ -Dmain=cms_main " +
                    // the old ARM ABI rounds structures and unions up to four bytes; LVGL needs a one-byte lv_color_t
                    "-mstructure-size-boundary=8 -DLV_CONF_INCLUDE_SIMPLE -DLV_LVGL_H_INCLUDE_SIMPLE -DLV_COLOR_DEPTH=8" +
                    string.Concat(defines.Select(define => " " + define));   // plain -DNAME=VALUE words, expanded from a shell variable
        var source = Path.Combine(projectDirectory, "src");
        var cache = objectDirectory + "-lvgl-" + (platformId == AcornComputers.ArchimedesId ? profileId : "arm32");
        var script = new System.Text.StringBuilder()
            .Append("set -e; P=").Append(PrefixExpression()).Append("; ")
            .Append("[ -x \"$P/bin/gcc\" ] || { echo \"RISC OS compiler not found at $P (set RISCOS_GCC)\"; exit 2; }; ")
            .Append("I=\"$(ls -d \"$P\"/lib/gcc-lib/arm-riscos-aof/*/include | head -n 1)\"; ")
            .Append("LVGL=").Append(Wsl(lvglDirectory)).Append("; RT=").Append(Wsl(driverDirectory)).Append("; SRC=").Append(Wsl(source)).Append("; ")
            .Append("F=\"").Append(flags.Replace("\"", "\\\"")).Append(" -I$RT -I$LVGL -I$LVGL/src -I$SRC\"; ")
            .Append("mkdir -p ").Append(Wsl(cache)).Append("; C=").Append(Wsl(cache)).Append("; ")
            // Objects built with other switches must not be reused.
            .Append("[ \"$(cat \"$C/flags\" 2>/dev/null)\" = \"$F\" ] || { rm -f \"$C\"/*.o; printf '%s\\n' \"$F\" > \"$C/flags\"; }; ")
            // LVGL: compiled once, eight files at a time, into objects named after their sources.
            .Append("for f in ");
        foreach (var file in lvglSources)
        {
            script.Append("\"$LVGL/").Append(Path.GetRelativePath(lvglDirectory, file).Replace('\\', '/')).Append("\" ");
        }

        script.Append("; do o=\"$C/$(basename \"${f%.c}\").o\"; if [ ! -f \"$o\" ] || [ \"$f\" -nt \"$o\" ] || [ \"$RT/lv_conf.h\" -nt \"$o\" ]; then ")
            .Append("(\"$P/bin/gcc\" -c $F -w -isystem \"$I\" \"$f\" -o \"$o.part\" 2>\"$o.log\" && mv \"$o.part\" \"$o\") & fi; ")
            .Append("while [ \"$(jobs -r | wc -l)\" -ge 8 ]; do sleep 0.1; done; done; wait; ")
            // A file that did not compile has no object: show its messages and stop.
            .Append("for f in \"$C\"/*.log; do [ -e \"${f%.log}\" ] || { grep -v 'note: future' \"$f\"; exit 1; }; done; ")
            .Append("rm -rf ").Append(Wsl(objectDirectory)).Append("; mkdir -p ").Append(Wsl(objectDirectory)).Append("; ")
            .Append("cd ").Append(Wsl(objectDirectory)).Append("; ")
            .Append("\"$P/bin/gcc\" -c $F ").Append(Wsl(startup)).Append(" -o crt0.o; ");
        var objects = new List<string> { "crt0.o" };
        foreach (var file in sources)
        {
            var name = Path.GetFileNameWithoutExtension(file) + ".o";
            objects.Add(name);
            script.Append("\"$P/bin/gcc\" -c $F -isystem \"$I\" ").Append(Wsl(file)).Append(" -o ").Append(Quote(name)).Append("; ");
        }

        // drlink takes the objects from a "via" file: hundreds of names do not fit on every command line.
        script.Append("\"$P/bin/drlink\" -bin -base 0x8000 -o ").Append(Wsl(output)).Append(' ')
            .Append(string.Join(' ', objects.Select(Quote))).Append(" \"$C\"/*.o");
        var scriptPath = objectDirectory + "-build.sh";
        files.Add(new BuildFile(scriptPath, script.Append('\n').ToString()));
        return new ToolCommand("wsl.exe", ["-e", "bash", "-lc", "bash " + Wsl(scriptPath)], projectDirectory);
    }

    private string PrefixExpression() =>
        _prefix.Length > 2 && _prefix[1] == ':' ? Wsl(_prefix)
        : _prefix.StartsWith("~/", StringComparison.Ordinal) ? "\"$HOME\"/" + Quote(_prefix[2..])
        : Quote(_prefix);

    private static string Wsl(string windowsPath) => "\"$(wslpath -a " + Quote(windowsPath.Replace('\\', '/')) + ")\"";

    private static string Quote(string text) => "'" + text.Replace("'", "'\\''", StringComparison.Ordinal) + "'";
}
