using System.Text.RegularExpressions;

namespace ClassicMacIde.Core;

public enum BuildDiagnosticSeverity
{
    Error,
    Warning,
    Note,
}

/// <summary>One problem found in build output. <see cref="File"/> is a Windows path when known.</summary>
public sealed record BuildDiagnostic(
    string? File,
    int Line,
    int Column,
    BuildDiagnosticSeverity Severity,
    string Message);

/// <summary>
/// Parses Retro68 (GCC, Rez, GNU ld, CMake) build output into diagnostics
/// so the IDE can list them and jump to the source line.
/// </summary>
public static partial class BuildDiagnosticParser
{
    // file:line[:col]: error|warning|note: message   (GCC, Rez, Z88DK's sccz80; cc65 writes "Error:" and zsdcc "error 20:")
    [GeneratedRegex(
        @"^(?<file>(?:[A-Za-z]:)?[^:\r\n]+?):(?<line>\d+):(?:(?<col>\d+):)?\s*(?<sev>fatal error|error|warning|note|Fatal|Error|Warning|Note)(?: \d+)?:\s*(?<msg>.+?)\s*$")]
    private static partial Regex CompilerLine();

    // file(line): Error! E1011: message   (Open Watcom)
    [GeneratedRegex(
        @"^(?<file>(?:[A-Za-z]:)?[^:(\r\n]+?)\((?<line>\d+)\):\s*(?<sev>Error|Warning|Note)!\s*(?<msg>.+?)\s*$")]
    private static partial Regex WatcomLine();

    // file.c:(.text+0x1a): undefined reference to `sym'   or   file.c:123: undefined reference to `sym'
    [GeneratedRegex(
        @"^(?<file>(?:[A-Za-z]:)?[^:\r\n]+?):(?:\((?<sec>[^)]*)\)|(?<line>\d+)):\s*(?<msg>(?:undefined reference to|multiple definition of|cannot find).+?)\s*$")]
    private static partial Regex LinkerLine();

    [GeneratedRegex(@"^(?:collect2|ld|.*\bld\.exe|.*-ld): (?<sev>error|fatal error): (?<msg>.+?)\s*$")]
    private static partial Regex LinkerSummary();

    [GeneratedRegex(@"^CMake (?<sev>Error|Warning)(?: \([^)]*\))? at (?<file>.+?):(?<line>\d+) \([^)]*\):\s*$")]
    private static partial Regex CMakeLine();

    /// <summary>Converts <c>/mnt/d/path</c> to <c>D:\path</c>; other paths are returned unchanged.</summary>
    public static string ToWindowsPath(string path)
    {
        var match = WslPath().Match(path);
        return match.Success
            ? char.ToUpperInvariant(match.Groups[1].Value[0]) + ":\\" +
                match.Groups[2].Value.Replace('/', '\\')
            : path;
    }

    [GeneratedRegex(@"^/mnt/([A-Za-z])/(.*)$")]
    private static partial Regex WslPath();

    /// <summary>Parses build output; duplicates of the same diagnostic are collapsed.</summary>
    public static IReadOnlyList<BuildDiagnostic> Parse(string? output)
    {
        var results = new List<BuildDiagnostic>();
        if (string.IsNullOrEmpty(output))
        {
            return results;
        }

        var lines = output.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].TrimEnd();
            if (line.Length == 0)
            {
                continue;
            }

            var linker = LinkerLine().Match(line);
            if (linker.Success)
            {
                Add(results, new BuildDiagnostic(
                    ToWindowsPath(linker.Groups["file"].Value),
                    linker.Groups["line"].Success ? int.Parse(linker.Groups["line"].Value) : 0,
                    0,
                    BuildDiagnosticSeverity.Error,
                    linker.Groups["msg"].Value));
                continue;
            }

            var compiler = CompilerLine().Match(line);
            if (compiler.Success)
            {
                Add(results, new BuildDiagnostic(
                    ToWindowsPath(compiler.Groups["file"].Value),
                    int.Parse(compiler.Groups["line"].Value),
                    compiler.Groups["col"].Success ? int.Parse(compiler.Groups["col"].Value) : 0,
                    Severity(compiler.Groups["sev"].Value),
                    compiler.Groups["msg"].Value));
                continue;
            }

            var watcom = WatcomLine().Match(line);
            if (watcom.Success)
            {
                Add(results, new BuildDiagnostic(
                    watcom.Groups["file"].Value, int.Parse(watcom.Groups["line"].Value), 0,
                    Severity(watcom.Groups["sev"].Value), watcom.Groups["msg"].Value));
                continue;
            }

            var summary = LinkerSummary().Match(line);
            if (summary.Success)
            {
                Add(results, new BuildDiagnostic(
                    null, 0, 0, Severity(summary.Groups["sev"].Value), summary.Groups["msg"].Value));
                continue;
            }

            var cmake = CMakeLine().Match(line);
            if (cmake.Success)
            {
                var detail = i + 1 < lines.Length ? lines[i + 1].Trim() : string.Empty;
                Add(results, new BuildDiagnostic(
                    ToWindowsPath(cmake.Groups["file"].Value),
                    int.Parse(cmake.Groups["line"].Value),
                    0,
                    Severity(cmake.Groups["sev"].Value),
                    detail.Length == 0 ? "CMake configuration problem" : detail));
            }
        }

        return results;
    }

    private static BuildDiagnosticSeverity Severity(string text) =>
        text.ToLowerInvariant() switch
        {
            "warning" => BuildDiagnosticSeverity.Warning,
            "note" => BuildDiagnosticSeverity.Note,
            _ => BuildDiagnosticSeverity.Error,
        };

    private static void Add(List<BuildDiagnostic> results, BuildDiagnostic diagnostic)
    {
        if (results.Count == 0 || results[^1] != diagnostic)
        {
            results.Add(diagnostic);
        }
    }
}
