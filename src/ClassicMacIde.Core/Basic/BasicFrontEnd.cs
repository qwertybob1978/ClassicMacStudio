namespace ClassicMacIde.Core.Basic;

/// <summary>The result of checking a program: the bound program when there is no error, and every diagnostic.</summary>
public sealed record BasicAnalysis(BasicProgram? Program, IReadOnlyList<BasicDiagnostic> Diagnostics, IReadOnlyList<string> Files)
{
    public bool HasErrors => Diagnostics.Any(item => item.Severity == BasicSeverity.Error);
}

/// <summary>Preprocesses, parses and binds a RetroBASIC program. The editor, the CLI and the build use this.</summary>
public static class BasicFrontEnd
{
    /// <summary>The main program of a BASIC project, relative to the project folder.</summary>
    public const string MainFile = "src/main.bas";

    public static string MainPath(string projectDirectory) => Path.Combine(Path.GetFullPath(projectDirectory), "src", "main.bas");

    public static BasicAnalysis Analyze(
        string projectDirectory, BasicTargetProfile target, IBasicFiles? files = null, string? mainFile = null)
    {
        var diagnostics = new DiagnosticBag();
        var source = Preprocessor.Run(
            files ?? new DiskBasicFiles(), mainFile ?? MainPath(projectDirectory), projectDirectory, target, diagnostics);
        var statements = Parser.Parse(source.Tokens, diagnostics);
        var program = Binder.Bind(statements, target, diagnostics);
        program.Files.AddRange(source.Files);
        return new BasicAnalysis(diagnostics.HasErrors ? null : program, diagnostics.Items, source.Files);
    }
}
