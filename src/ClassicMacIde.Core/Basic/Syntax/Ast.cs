namespace ClassicMacIde.Core.Basic;

/// <summary>An expression. The binder fills in <see cref="Type"/>, the constant value and the meaning of names.</summary>
public abstract class Expr(SourcePos pos)
{
    public SourcePos Pos { get; } = pos;

    public BasicType Type { get; set; } = BasicType.Integer;

    /// <summary>The value of a constant integer expression.</summary>
    public int? Constant { get; set; }

    /// <summary>The value of a constant string expression.</summary>
    public string? ConstantText { get; set; }

    /// <summary>The longest string this expression can produce.</summary>
    public int MaxLength { get; set; }

    public bool IsString => Type == BasicType.String;
}

public sealed class NumberExpr(SourcePos pos, long value) : Expr(pos)
{
    public long Value { get; } = value;

    /// <summary>Written as &amp;H or &amp;B: the 16-bit pattern, so values above 32767 are negative.</summary>
    public bool Pattern { get; init; }
}

public sealed class StringExpr(SourcePos pos, string value) : Expr(pos)
{
    public string Value { get; } = value;
}

/// <summary>A name, possibly with arguments: a variable, constant, array element, function call or built-in.</summary>
public sealed class NameExpr(SourcePos pos, string name, char suffix, List<Expr>? args) : Expr(pos)
{
    public string Name { get; } = name;

    public char Suffix { get; } = suffix;

    /// <summary>Null when there were no parentheses.</summary>
    public List<Expr>? Args { get; } = args;

    public VariableSymbol? Variable { get; set; }

    public ProcedureSymbol? Function { get; set; }

    public string? Builtin { get; set; }

    public string Key => Name.ToUpperInvariant();
}

public sealed class UnaryExpr(SourcePos pos, string op, Expr operand) : Expr(pos)
{
    public string Op { get; } = op;

    public Expr Operand { get; } = operand;
}

public sealed class BinaryExpr(SourcePos pos, string op, Expr left, Expr right) : Expr(pos)
{
    public string Op { get; } = op;

    public Expr Left { get; } = left;

    public Expr Right { get; } = right;
}

/// <summary>A parenthesised expression: passed by value even when it is a plain variable.</summary>
public sealed class ParenExpr(SourcePos pos, Expr inner) : Expr(pos)
{
    public Expr Inner { get; } = inner;
}

public abstract class Stmt(SourcePos pos)
{
    public SourcePos Pos { get; } = pos;

    /// <summary>The line number that error messages show: the line's own number, else the source line.</summary>
    public int ReportLine { get; set; }
}

public sealed class LabelStmt(SourcePos pos, string label, bool numbered) : Stmt(pos)
{
    public string Label { get; } = label;

    public bool Numbered { get; } = numbered;
}

public sealed class AssignStmt(SourcePos pos, NameExpr target, Expr value) : Stmt(pos)
{
    public NameExpr Target { get; } = target;

    public Expr Value { get; } = value;
}

public sealed class MidAssignStmt(SourcePos pos, NameExpr target, Expr start, Expr? count, Expr value) : Stmt(pos)
{
    public NameExpr Target { get; } = target;

    public Expr Start { get; } = start;

    public Expr? Count { get; } = count;

    public Expr Value { get; } = value;
}

/// <summary>One PRINT item and the separator after it (';', ',' or '\0').</summary>
public sealed record PrintItem(Expr? Value, char Separator);

public sealed class PrintStmt(SourcePos pos, List<PrintItem> items) : Stmt(pos)
{
    public List<PrintItem> Items { get; } = items;

    /// <summary>The channel of PRINT # and WRITE #; null for the screen.</summary>
    public Expr? Channel { get; init; }

    /// <summary>WRITE #: comma separated, strings in quotes.</summary>
    public bool Write { get; init; }
}

public sealed class InputStmt(SourcePos pos, string prompt, bool question, List<NameExpr> targets, bool line) : Stmt(pos)
{
    public string Prompt { get; } = prompt;

    public bool Question { get; } = question;

    public List<NameExpr> Targets { get; } = targets;

    public bool WholeLine { get; } = line;

    /// <summary>The channel of INPUT # and LINE INPUT #; null for the keyboard.</summary>
    public Expr? Channel { get; init; }
}

public sealed class CallStmt(SourcePos pos, string name, List<Expr> args) : Stmt(pos)
{
    public string Name { get; } = name;

    public List<Expr> Args { get; } = args;

    public ProcedureSymbol? Procedure { get; set; }
}

/// <summary>A label named by GOTO, GOSUB, ON, RETURN or RESTORE.</summary>
public sealed record LabelRef(string Label, SourcePos Pos);

public sealed class JumpStmt(SourcePos pos, LabelRef target, bool gosub) : Stmt(pos)
{
    public LabelRef Target { get; } = target;

    public bool Gosub { get; } = gosub;
}

public sealed class ReturnStmt(SourcePos pos, LabelRef? target) : Stmt(pos)
{
    public LabelRef? Target { get; } = target;
}

public sealed class OnStmt(SourcePos pos, Expr selector, bool gosub, List<LabelRef> targets) : Stmt(pos)
{
    public Expr Selector { get; } = selector;

    public bool Gosub { get; } = gosub;

    public List<LabelRef> Targets { get; } = targets;
}

public sealed record IfBranch(Expr Condition, List<Stmt> Body);

public sealed class IfStmt(SourcePos pos, List<IfBranch> branches, List<Stmt>? elseBody) : Stmt(pos)
{
    public List<IfBranch> Branches { get; } = branches;

    public List<Stmt>? Else { get; } = elseBody;

    /// <summary>Bodies that a constant HAS or PLATFORM test leaves out of the program.</summary>
    public HashSet<List<Stmt>> Dead { get; } = [];
}

public sealed class ForStmt(SourcePos pos, NameExpr variable, Expr from, Expr to, Expr? step, List<Stmt> body) : Stmt(pos)
{
    public NameExpr Variable { get; } = variable;

    public Expr From { get; } = from;

    public Expr To { get; } = to;

    public Expr? Step { get; } = step;

    public List<Stmt> Body { get; } = body;
}

/// <summary>WHILE/WEND and every DO/LOOP form.</summary>
public sealed class LoopStmt(SourcePos pos, bool isWhile, Expr? condition, bool until, bool testAtEnd, List<Stmt> body) : Stmt(pos)
{
    public bool IsWhile { get; } = isWhile;

    public Expr? Condition { get; } = condition;

    public bool Until { get; } = until;

    public bool TestAtEnd { get; } = testAtEnd;

    public List<Stmt> Body { get; } = body;
}

public enum ExitKind
{
    For,
    Do,
    While,
    Sub,
    Function,
}

public sealed class ExitStmt(SourcePos pos, ExitKind kind) : Stmt(pos)
{
    public ExitKind Kind { get; } = kind;
}

public sealed class ContinueStmt(SourcePos pos, ExitKind? kind) : Stmt(pos)
{
    public ExitKind? Kind { get; } = kind;
}

public sealed class EndStmt(SourcePos pos, bool stop) : Stmt(pos)
{
    public bool Stop { get; } = stop;
}

public sealed record Bounds(Expr? Lower, Expr Upper);

public sealed class Declarator(SourcePos pos, string name, char suffix, List<Bounds>? bounds, string? typeName, Expr? capacity)
{
    public SourcePos Pos { get; } = pos;

    public string Name { get; } = name;

    public char Suffix { get; } = suffix;

    public List<Bounds>? Bounds { get; } = bounds;

    public string? TypeName { get; } = typeName;

    public Expr? Capacity { get; } = capacity;

    public VariableSymbol? Variable { get; set; }
}

public sealed class DimStmt(SourcePos pos, bool shared, bool isStatic, List<Declarator> variables) : Stmt(pos)
{
    public bool Shared { get; } = shared;

    public bool Static { get; } = isStatic;

    public List<Declarator> Variables { get; } = variables;
}

public sealed class ConstStmt(SourcePos pos, List<(string Name, char Suffix, SourcePos Pos, Expr Value)> items) : Stmt(pos)
{
    public List<(string Name, char Suffix, SourcePos Pos, Expr Value)> Items { get; } = items;
}

public sealed class SwapStmt(SourcePos pos, NameExpr left, NameExpr right) : Stmt(pos)
{
    public NameExpr Left { get; } = left;

    public NameExpr Right { get; } = right;
}

public sealed class EraseStmt(SourcePos pos, List<NameExpr> arrays) : Stmt(pos)
{
    public List<NameExpr> Arrays { get; } = arrays;
}

public sealed class ReadStmt(SourcePos pos, List<NameExpr> targets) : Stmt(pos)
{
    public List<NameExpr> Targets { get; } = targets;
}

public sealed class DataStmt(SourcePos pos, List<string> items) : Stmt(pos)
{
    public List<string> Items { get; } = items;
}

public sealed class RestoreStmt(SourcePos pos, LabelRef? target) : Stmt(pos)
{
    public LabelRef? Target { get; } = target;
}

/// <summary>CLS, LOCATE, COLOR, BEEP, SLEEP and RANDOMIZE: a keyword with optional arguments.</summary>
public sealed class ConsoleStmt(SourcePos pos, string keyword, List<Expr?> args) : Stmt(pos)
{
    public string Keyword { get; } = keyword;

    public List<Expr?> Args { get; } = args;
}

/// <summary>
/// SCREEN, SPLIT, PSET, PRESET, LINE, CIRCLE and DRAWTEXT: the graphics statements. <see cref="Args"/> holds the
/// numbers in the order they are written (for DRAWTEXT: row, column, text, colour); <see cref="Shape"/> is "", "B" or
/// "BF" for LINE.
/// </summary>
public sealed class GraphicsStmt(SourcePos pos, string keyword, List<Expr?> args, string shape = "") : Stmt(pos)
{
    public string Keyword { get; } = keyword;

    public List<Expr?> Args { get; } = args;

    public string Shape { get; } = shape;
}

public sealed class OptionStmt(SourcePos pos, string name, string value) : Stmt(pos)
{
    public string Name { get; } = name;

    public string Value { get; } = value;
}

public sealed class DefTypeStmt(SourcePos pos, BasicType type, List<(char From, char To)> ranges) : Stmt(pos)
{
    public BasicType Type { get; } = type;

    public List<(char From, char To)> Ranges { get; } = ranges;
}

public sealed record ParameterSyntax(SourcePos Pos, string Name, char Suffix, bool ByVal, bool IsArray, string? TypeName, Expr? Capacity);

/// <summary>A SUB or FUNCTION block. It stands outside the flow of the main program.</summary>
public sealed class ProcedureStmt(SourcePos pos, bool isFunction, string name, char suffix, List<ParameterSyntax> parameters,
    string? returnType, Expr? returnCapacity, List<Stmt> body) : Stmt(pos)
{
    public bool IsFunction { get; } = isFunction;

    public string Name { get; } = name;

    public char Suffix { get; } = suffix;

    public List<ParameterSyntax> Parameters { get; } = parameters;

    public string? ReturnType { get; } = returnType;

    public Expr? ReturnCapacity { get; } = returnCapacity;

    public List<Stmt> Body { get; } = body;
}

/// <summary>One test of a CASE line: a value, a range "a TO b" or a comparison "IS &lt; a".</summary>
public sealed record CaseTest(Expr Value, Expr? Upper, string? Comparison);

public sealed record CaseBranch(List<CaseTest> Tests, List<Stmt> Body);

public sealed class SelectStmt(SourcePos pos, Expr selector, List<CaseBranch> cases, List<Stmt>? elseBody) : Stmt(pos)
{
    public Expr Selector { get; } = selector;

    public List<CaseBranch> Cases { get; } = cases;

    public List<Stmt>? Else { get; } = elseBody;
}

/// <summary>One control of a WINDOW block; a MENU holds the items that follow it.</summary>
public sealed record ControlSyntax(SourcePos Pos, string Kind, string? Name, Expr? Text, Expr? X, Expr? Y, Expr? Width, Expr? Height, Expr? Group)
{
    /// <summary>The number the binder gives the control.</summary>
    public int Id { get; set; }
}

public sealed class WindowStmt(SourcePos pos, string name, Expr? title, List<Expr> frame, List<ControlSyntax> controls) : Stmt(pos)
{
    public string Name { get; } = name;

    public Expr? Title { get; } = title;

    /// <summary>x, y, width, height; fewer when not given.</summary>
    public List<Expr> Frame { get; } = frame;

    public List<ControlSyntax> Controls { get; } = controls;

    public int Id { get; set; }
}

/// <summary>SHOW, HIDE, WAIT EVENTS, DOEVENTS, QUIT and MSGBOX.</summary>
public sealed class GuiStmt(SourcePos pos, string keyword, List<Expr> args) : Stmt(pos)
{
    public string Keyword { get; } = keyword;

    public List<Expr> Args { get; } = args;
}

/// <summary>ON CLICK name CALL Sub, ON TIMER(n) GOSUB label and the other event bindings.</summary>
public sealed class OnEventStmt(SourcePos pos, string eventName, NameExpr? control, Expr? interval, string? sub, LabelRef? label) : Stmt(pos)
{
    public string Event { get; } = eventName;

    public NameExpr? Control { get; } = control;

    public Expr? Interval { get; } = interval;

    public string? Sub { get; } = sub;

    public LabelRef? Label { get; } = label;

    public ProcedureSymbol? Procedure { get; set; }

    /// <summary>The number the runtime reports for this binding.</summary>
    public int Handler { get; set; }
}

/// <summary>control.ADD text and control.CLEAR.</summary>
public sealed class MethodStmt(SourcePos pos, NameExpr control, string method, Expr? argument) : Stmt(pos)
{
    public NameExpr Control { get; } = control;

    public string Method { get; } = method;

    public Expr? Argument { get; } = argument;
}

/// <summary>control.PROPERTY, readable and, for most, assignable.</summary>
public sealed class PropertyExpr(SourcePos pos, NameExpr control, string property, Expr? index) : Expr(pos)
{
    public NameExpr Control { get; } = control;

    public string Property { get; } = property;

    /// <summary>The row of .ITEM(n).</summary>
    public Expr? Index { get; } = index;
}

public sealed class PropertyAssignStmt(SourcePos pos, PropertyExpr target, Expr value) : Stmt(pos)
{
    public PropertyExpr Target { get; } = target;

    public Expr Value { get; } = value;
}

public enum FileMode2
{
    Input,
    Output,
    Append,
}

/// <summary>OPEN name FOR mode AS #n.</summary>
public sealed class OpenStmt(SourcePos pos, Expr name, FileMode2 mode, Expr channel) : Stmt(pos)
{
    public Expr Name { get; } = name;

    public FileMode2 Mode { get; } = mode;

    public Expr Channel { get; } = channel;
}

/// <summary>CLOSE [#n, ...] and KILL name.</summary>
public sealed class FileStmt(SourcePos pos, string keyword, List<Expr> args) : Stmt(pos)
{
    public string Keyword { get; } = keyword;

    public List<Expr> Args { get; } = args;
}
