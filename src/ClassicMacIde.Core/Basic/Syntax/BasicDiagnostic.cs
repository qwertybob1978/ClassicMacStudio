namespace ClassicMacIde.Core.Basic;

public enum BasicSeverity
{
    Error,
    Warning,
}

/// <summary>A problem the RetroBASIC front end found, at the file, line and column the user wrote (all 1-based).</summary>
public sealed record BasicDiagnostic(string File, int Line, int Column, int Length, BasicSeverity Severity, string Message)
{
    public override string ToString() =>
        $"{File}:{Line}:{Column}: {(Severity == BasicSeverity.Error ? "error" : "warning")}: {Message}";

    /// <summary>The same problem in the form the Problems pane lists.</summary>
    public BuildDiagnostic ToBuildDiagnostic() => new(
        File, Line, Column,
        Severity == BasicSeverity.Error ? BuildDiagnosticSeverity.Error : BuildDiagnosticSeverity.Warning,
        Message);
}

/// <summary>Where a token, expression or statement stands in the sources.</summary>
public readonly record struct SourcePos(string File, int Line, int Column, int Length);

/// <summary>Collects diagnostics; the same message at the same place is reported once.</summary>
public sealed class DiagnosticBag
{
    private const int Limit = 200;
    private readonly List<BasicDiagnostic> _items = [];
    private readonly HashSet<(string, int, int, string)> _seen = [];

    public IReadOnlyList<BasicDiagnostic> Items => _items;

    public bool HasErrors { get; private set; }

    public void Error(SourcePos at, string message) => Add(at, BasicSeverity.Error, message);

    public void Warning(SourcePos at, string message) => Add(at, BasicSeverity.Warning, message);

    private void Add(SourcePos at, BasicSeverity severity, string message)
    {
        if (severity == BasicSeverity.Error) HasErrors = true;
        if (_items.Count < Limit && _seen.Add((at.File, at.Line, at.Column, message)))
        {
            _items.Add(new BasicDiagnostic(at.File, at.Line, at.Column, Math.Max(at.Length, 1), severity, message));
        }
    }
}
