using ClassicMacIde.Core;

namespace ClassicMacIde.Core.Tests;

/// <summary>
/// Generates each shipped sample project and compiles it with the Retro68 68k
/// toolchain in WSL. This proves the generated C and Rez actually build, which
/// string-based generator tests cannot.
/// </summary>
public class RetroCompileTests
{
    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ClassicMacIde.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("Repository root not found.");
    }

    public static IEnumerable<object[]> Samples() =>
    [
        ["tutorial/samples/notepad/Notepad.cmideproj"],
        ["tutorial/samples/text-adventure/TextAdventure.cmideproj"],
        ["tutorial/samples/serial-terminal/SerialTerminal.cmideproj"],
        ["feasibility/samples/retroterm/RetroTerm.cmideproj"],
    ];

    /// <summary>Compiles a project's generated and user sources; returns the build output.</summary>
    internal static (bool Success, string Output) Compile(
        ClassicMacProject project, string sampleSourceDirectory, string label)
    {
        var root = RepoRoot();
        var work = Path.Combine(root, ".local-tools", "compile-tests", label);
        if (Directory.Exists(work))
        {
            Directory.Delete(work, recursive: true);
        }

        var source = Path.Combine(work, "src");
        Directory.CreateDirectory(source);
        if (Directory.Exists(sampleSourceDirectory))
        {
            foreach (var file in Directory.GetFiles(sampleSourceDirectory))
            {
                var name = Path.GetFileName(file);
                // Generated files are rewritten by the generator; a stale copy left by an
                // IDE build must not leak into the test.
                if (name.StartsWith("designer_form", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("CMakeLists.txt", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                File.Copy(file, Path.Combine(source, name));
            }
        }

        if (File.Exists(Path.Combine(source, MacProjectSourceWriter.StandaloneGameBackend)))
        {
            // Standalone QuickDraw games carry their own sources; only the build file is generated.
            MacProjectSourceWriter.WriteStandaloneGameBuild(source, "DesignerForm");
        }
        else
        {
            MacProjectSourceWriter.Write(
                project,
                source,
                "DesignerForm",
                ClassicMacWidgetCatalog.CreateRegistry(),
                ClassicMacNonVisualComponentCatalog.CreateRegistry());
        }

        var build = Path.Combine(work, "build");
        var (code, output) = RetroToolchain.Bash(
            "set -e; cmake -S '" + RetroToolchain.ToWslPath(source) + "' -B '" +
            RetroToolchain.ToWslPath(build) +
            "' -DCMAKE_TOOLCHAIN_FILE=$HOME/retro68-build/toolchain/m68k-apple-macos/cmake/retro68.toolchain.cmake" +
            " && cmake --build '" + RetroToolchain.ToWslPath(build) + "' --parallel");
        var artifact = Directory.Exists(build)
            ? Directory.GetFiles(build, "*.APPL").Concat(Directory.GetFiles(build, "*.dsk")).Any()
            : false;
        return (code == 0 && artifact, output);
    }

    [RetroTheory]
    [MemberData(nameof(Samples))]
    public void ShippedSampleCompilesWithRetro68(string relativePath)
    {
        var root = RepoRoot();
        var projectPath = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        var project = ClassicMacProjectSerializer.Load(
            projectPath, ClassicMacWidgetCatalog.CreateRegistry());

        var (success, output) = Compile(
            project,
            Path.Combine(Path.GetDirectoryName(projectPath)!, "src"),
            Path.GetFileNameWithoutExtension(projectPath));

        Assert.True(success, output);
    }

    [RetroFact]
    public void BrokenUserCodeIsReportedAsABuildFailure()
    {
        var root = RepoRoot();
        var broken = Path.Combine(root, ".local-tools", "compile-tests", "broken-src");
        Directory.CreateDirectory(broken);
        File.WriteAllText(
            Path.Combine(broken, "user_events.c"),
            "#include \"designer_form.h\"\nthis is not C;\n");
        var project = ClassicMacProjectSerializer.Load(
            Path.Combine(root, "tutorial", "samples", "notepad", "Notepad.cmideproj"),
            ClassicMacWidgetCatalog.CreateRegistry());

        var (success, output) = Compile(project, broken, "broken");

        Assert.False(success);
        Assert.Contains("user_events.c", output, StringComparison.Ordinal);
    }
}
