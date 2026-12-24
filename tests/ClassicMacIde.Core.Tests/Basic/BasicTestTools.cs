using System.Text;
using ClassicMacIde.Core.Basic;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests.Basic;

/// <summary>The compilers the conformance programs run on, and a helper that builds and runs a program on one.</summary>
public enum BasicHost
{
    /// <summary>The PC's GCC in strict C89.</summary>
    Gcc,

    /// <summary>cc65 for the 6502 simulator sim65.</summary>
    Sim65,

    /// <summary>Z88DK for CP/M, run in z88dk-ticks.</summary>
    Z88dk,
}

public sealed record BasicRun(int ExitCode, string Output);

public static class BasicTestTools
{
    private static readonly Lazy<string> Root = new(() =>
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "ClassicMacIde.slnx"))) return directory.FullName;
        }

        return AppContext.BaseDirectory;
    });

    public static string RepositoryRoot => Root.Value;

    public static string? Gcc { get; } = ((string?[])
        [
            Environment.GetEnvironmentVariable("CMS_HOST_GCC"),
            .. (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)
                .Where(folder => folder.Length > 0).Select(folder => Path.Combine(folder, "gcc.exe")),
            @"C:\msys64\mingw64\bin\gcc.exe",
        ]).FirstOrDefault(path => !string.IsNullOrWhiteSpace(path) && File.Exists(path));

    public static Cc65Toolchain? Cc65 => Cc65Toolchain.Locate(RepositoryRoot);

    public static Z88dkToolchain? Z88dk => Z88dkToolchain.Locate(RepositoryRoot);

    /// <summary>Why a host cannot be used, or null. CMS_REQUIRE_BASIC_TOOLS=1 makes a missing tool a failure.</summary>
    public static string? SkipReason(BasicHost host)
    {
        var available = host switch
        {
            BasicHost.Gcc => Gcc is not null,
            BasicHost.Sim65 => Cc65 is not null,
            _ => Z88dk is not null,
        };
        if (available || Environment.GetEnvironmentVariable("CMS_REQUIRE_BASIC_TOOLS") == "1") return null;
        return $"{host} is not installed (CMS_HOST_GCC, CC65_HOME, Z88DK_HOME).";
    }

    public static string NewProject(string program, IReadOnlyDictionary<string, string>? others = null)
    {
        var directory = Directory.CreateTempSubdirectory("retrobasic-").FullName;
        Directory.CreateDirectory(Path.Combine(directory, "src"));
        File.WriteAllText(Path.Combine(directory, "src", "main.bas"), program);
        foreach (var (name, content) in others ?? new Dictionary<string, string>())
        {
            var path = Path.Combine(directory, "src", name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
        }

        return directory;
    }

    /// <summary>Deletes a test's project folder when disposed.</summary>
    public static IDisposable Cleanup(string directory) => new ProjectFolder(directory);

    private sealed class ProjectFolder(string directory) : IDisposable
    {
        public void Dispose()
        {
            // A virus scanner or a compiler that has just ended can hold a file or folder for a moment.
            for (var attempt = 0; attempt < 10 && Directory.Exists(directory); attempt++)
            {
                try
                {
                    Directory.Delete(directory, recursive: true);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    Thread.Sleep(200);
                }
            }
        }
    }

    public static BasicAnalysis Analyze(string program, string platform = "dos-x86", string profile = "")
    {
        var directory = NewProject(program);
        using var cleanup = Cleanup(directory);
        return BasicFrontEnd.Analyze(directory, BasicTargets.For(platform, profile));
    }

    private static string CString(string text)
    {
        var result = new StringBuilder("\"");
        foreach (var c in text.Replace("\r", ""))
        {
            result.Append(c switch { '\n' => "\\n", '"' => "\\\"", '\\' => "\\\\", _ => c.ToString() });
        }

        return result.Append('"').ToString();
    }

    /// <summary>Translates the project with the stream backend, compiles it for a host and runs it with scripted keys.</summary>
    public static BasicRun Run(BasicHost host, string projectDirectory, string input = "", bool trace = false)
    {
        var analysis = BasicFrontEnd.Analyze(projectDirectory, BasicTargets.For("dos-x86", ""));
        Assert.True(analysis.Program is not null, string.Join("\n", analysis.Diagnostics));
        var files = new Dictionary<string, string>(BasicBuild.Translate(analysis.Program, "stdio"))
        {
            ["rcon_script.h"] = $"static const char rcon_script[] = {CString(input)};\n",
        };
        var stage = BasicBuild.StageDirectory(projectDirectory);
        BasicBuild.WriteStage(stage, files);
        var source = Path.Combine(stage, "src");
        var output = Path.Combine(stage, "build");
        var sources = Directory.GetFiles(source, "*.c").Order(StringComparer.Ordinal).ToArray();
        string[] defines = trace ? ["-DRCON_SCRIPT=1", "-DRCON_TRACE=1"] : ["-DRCON_SCRIPT=1"];

        ToolCommand compile;
        ToolCommand run;
        switch (host)
        {
            case BasicHost.Gcc:
            {
                var program = Path.Combine(output, "program.exe");
                var path = Path.GetDirectoryName(Gcc) + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH");
                var environment = new Dictionary<string, string> { ["PATH"] = path };
                compile = new ToolCommand(
                    Gcc!,
                    ["-std=c89", "-pedantic", "-Wall", "-Wextra", "-Werror", "-fwrapv", "-Wno-unused-label", "-Wno-unused-variable",
                        "-Wno-unused-but-set-variable", "-Wno-unused-but-set-parameter", "-Wno-unused-function", "-Wno-unused-parameter", "-Wno-overlength-strings",
                        "-Wno-type-limits", "-O1", .. defines, "-o", program, .. sources],
                    output, environment);
                run = new ToolCommand(program, [], output, environment);
                break;
            }

            case BasicHost.Sim65:
            {
                var program = Path.Combine(output, "program.sim");
                var build = Cc65!.CreateBuild("sim6502", sources, program, projectDirectory, defines: defines);
                compile = build;
                run = new ToolCommand(Path.Combine(Cc65!.Home, "bin", "sim65.exe"), [program], output);
                break;
            }

            default:
            {
                var program = Path.Combine(output, "program.com");
                var build = Z88dk!.CreateBuild("cpm", sources, program, output);
                compile = build with { Arguments = [.. build.Arguments.Take(2), .. defines, .. build.Arguments.Skip(2)] };
                // The name without its folder: ticks looks for the extension after the first dot of the path.
                run = Z88dk!.CreateHeadlessRun(Path.GetFileName(program), output);
                break;
            }
        }

        var (code, text) = BasicBuildRunner.Run(compile, TimeSpan.FromMinutes(3));
        Assert.True(code == 0, $"{host} did not compile the program:\n{text}");
        var (exit, result) = BasicBuildRunner.Run(run, TimeSpan.FromSeconds(120));
        result = result.Replace("\r\n", "\n").Replace("\r", "");
        if (host == BasicHost.Z88dk)
        {
            // z88dk-ticks prints the number of cycles on its own last line.
            var lines = result.TrimEnd('\n').Split('\n').ToList();
            if (lines.Count > 0 && lines[^1].Length > 0 && lines[^1].All(char.IsAsciiDigit)) lines.RemoveAt(lines.Count - 1);
            result = lines.Count == 0 ? "" : string.Join('\n', lines) + "\n";
        }

        return new BasicRun(exit, result);
    }
}
