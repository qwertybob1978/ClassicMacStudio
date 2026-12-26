namespace ClassicMacIde.Core.Basic;

/// <summary>How windows are drawn (OPTION WINDOWS).</summary>
public enum WindowStyle
{
    /// <summary>The desktop of the machine where it has one, else text windows.</summary>
    Native,
    Text,
    /// <summary>Drawn widgets on the machine's graphics screen.</summary>
    Graphical,
}

public sealed class BasicOptions
{
    public WindowStyle Windows { get; set; }

    public int Base { get; set; }

    public bool Explicit { get; set; }

    public int StringSize { get; set; } = 80;

    public int GosubDepth { get; set; } = 16;

    /// <summary>Array bounds checks (OPTION CHECKS OFF removes them).</summary>
    public bool Checks { get; set; } = true;

    public HashSet<string> Accepted { get; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>A bound program: what the front end hands to the C emitter and the language service.</summary>
public sealed class BasicProgram
{
    public required BasicTargetProfile Target { get; init; }

    public required ScopeSymbol Main { get; init; }

    public List<ProcedureSymbol> Procedures { get; } = [];

    public BasicOptions Options { get; } = new();

    public List<string> Data { get; } = [];

    /// <summary>The WINDOW blocks, in order; their index is their number.</summary>
    public List<WindowStmt> Windows { get; } = [];

    /// <summary>The event bindings; binding n has handler number n + 1.</summary>
    public List<OnEventStmt> Handlers { get; } = [];

    public bool UsesWindows { get; set; }

    public bool UsesFiles { get; set; }

    /// <summary>Set by the graphics statements and POINT: the program links the graphics library.</summary>
    public SourcePos? GraphicsAt { get; set; }

    /// <summary>The source files, main program first; libraries are named <c>&lt;name.bas&gt;</c>.</summary>
    public List<string> Files { get; } = [];
}
