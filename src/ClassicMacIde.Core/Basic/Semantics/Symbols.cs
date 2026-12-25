namespace ClassicMacIde.Core.Basic;

public enum BasicTypeKind
{
    Byte,
    Integer,
    String,
}

/// <summary>A RetroBASIC type. Strings carry their fixed capacity.</summary>
public readonly record struct BasicType(BasicTypeKind Kind, int Capacity = 0)
{
    public static BasicType Byte { get; } = new(BasicTypeKind.Byte);

    public static BasicType Integer { get; } = new(BasicTypeKind.Integer);

    public static BasicType String { get; } = new(BasicTypeKind.String, 80);

    public static BasicType Text(int capacity) => new(BasicTypeKind.String, capacity);

    public bool IsString => Kind == BasicTypeKind.String;

    public bool Equals(BasicType other) => other.Kind == Kind;

    public override int GetHashCode() => (int)Kind;

    public override string ToString() => Kind switch
    {
        BasicTypeKind.Byte => "BYTE",
        BasicTypeKind.Integer => "INTEGER",
        _ => "STRING",
    };
}

public enum VariableStorage
{
    /// <summary>A variable of the main program (private to it unless shared).</summary>
    Global,
    Local,
    Parameter,
}

public sealed class VariableSymbol(string name, BasicType type, VariableStorage storage, SourcePos declared)
{
    /// <summary>The name as first written, without suffix.</summary>
    public string Name { get; } = name;

    public BasicType Type { get; } = type;

    public VariableStorage Storage { get; } = storage;

    public SourcePos Declared { get; } = declared;

    /// <summary>Visible in procedures (DIM SHARED).</summary>
    public bool Shared { get; set; }

    /// <summary>Keeps its value between calls (STATIC).</summary>
    public bool Static { get; set; }

    /// <summary>A parameter passed by reference.</summary>
    public bool ByReference { get; set; }

    /// <summary>Lower bound and element count of each dimension; null for a scalar.</summary>
    public (int Lower, int Count)[]? Dimensions { get; set; }

    public bool IsArray => Dimensions is not null;

    public int ElementCount => Dimensions?.Aggregate(1, (total, d) => total * d.Count) ?? 1;

    public int Capacity => Type.Capacity;

    /// <summary>The unique C identifier.</summary>
    public string CName { get; set; } = "";
}

public sealed class ConstantSymbol(string name, BasicType type, int number, string? text, SourcePos declared)
{
    public string Name { get; } = name;

    public BasicType Type { get; } = type;

    public int Number { get; } = number;

    public string? Text { get; } = text;

    public SourcePos Declared { get; } = declared;
}

/// <summary>The main program or one procedure: its labels, variables and compiler bookkeeping.</summary>
/// <summary>A window or control of a WINDOW block.</summary>
public sealed record ControlSymbol(string Name, string Kind, int Id);

public sealed class ScopeSymbol
{
    public required ProcedureSymbol? Procedure { get; init; }

    public Dictionary<string, VariableSymbol> Variables { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, ConstantSymbol> Constants { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, LabelInfo> Labels { get; } = new(StringComparer.Ordinal);

    public required List<Stmt> Body { get; init; }

    public bool IsMain => Procedure is null;
}

public sealed class LabelInfo(LabelStmt statement, int[] blocks, int order)
{
    public LabelStmt Statement { get; } = statement;

    /// <summary>The blocks around the label, outermost first; used to refuse jumps into a block.</summary>
    public int[] Blocks { get; } = blocks;

    /// <summary>The position in source order, for RESTORE.</summary>
    public int Order { get; } = order;

    public bool Used { get; set; }

    /// <summary>The index of the first DATA item at or after the label.</summary>
    public int DataIndex { get; set; }
}

public sealed class ProcedureSymbol(ProcedureStmt syntax)
{
    public ProcedureStmt Syntax { get; } = syntax;

    public string Name => Syntax.Name;

    public bool IsFunction => Syntax.IsFunction;

    public BasicType ReturnType { get; set; } = BasicType.Integer;

    public List<VariableSymbol> Parameters { get; } = [];

    public HashSet<ProcedureSymbol> Calls { get; } = [];

    public bool Recursive { get; set; }

    public ScopeSymbol Scope { get; set; } = null!;

    public string CName { get; set; } = "";
}
