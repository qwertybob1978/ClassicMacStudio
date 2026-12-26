namespace ClassicMacIde.Core.Basic;

/// <summary>Resolves names, checks types, labels and capabilities, and folds constants.</summary>
public sealed partial class Binder
{
    private readonly DiagnosticBag _diagnostics;
    private readonly BasicProgram _program;
    private readonly Dictionary<string, ProcedureSymbol> _procedures = new(StringComparer.Ordinal);
    private readonly Dictionary<char, BasicTypeKind> _defaultTypes = [];
    private readonly HashSet<string> _cNames = new(StringComparer.Ordinal);
    private ScopeSymbol _scope;
    private readonly List<ExitKind> _loops = [];
    private readonly List<(LabelRef Ref, int[] Blocks)> _references = [];
    private readonly List<int> _blocks = [];
    private int _nextBlock;
    private int _depth;

    private Binder(BasicProgram program, DiagnosticBag diagnostics)
    {
        _program = program;
        _diagnostics = diagnostics;
        _scope = program.Main;
    }

    public static BasicProgram Bind(List<Stmt> statements, BasicTargetProfile target, DiagnosticBag diagnostics)
    {
        var program = new BasicProgram
        {
            Target = target,
            Main = new ScopeSymbol { Procedure = null, Body = statements },
        };
        new Binder(program, diagnostics).Run(statements);
        return program;
    }

    private BasicOptions Options => _program.Options;

    private void Error(SourcePos at, string message) => _diagnostics.Error(at, message);

    private void Run(List<Stmt> statements)
    {
        CollectDeclarations(statements);
        // Constants of the main program first: string sizes of parameters may use them.
        foreach (var constants in statements.OfType<ConstStmt>())
        {
            BindConst(constants);
            _boundConstants.Add(constants);
        }

        DeclareWindows(statements);

        foreach (var procedure in _program.Procedures) DeclareParameters(procedure);
        CollectData(statements);

        BindScope(_program.Main);
        foreach (var procedure in _program.Procedures) BindScope(procedure.Scope);
        CheckWaiting();
        FindRecursion();
        if (_program.GraphicsAt is { } graphics && _program.UsesWindows)
        {
            Error(graphics, "A program uses either windows or graphics, not both.");
        }
    }

    // ---- declarations that apply to the whole program ----

    private void CollectDeclarations(List<Stmt> statements)
    {
        foreach (var statement in statements)
        {
            switch (statement)
            {
                case OptionStmt option:
                    BindOption(option);
                    break;
                case DefTypeStmt def:
                    foreach (var (from, to) in def.Ranges)
                    {
                        for (var c = from; c <= to; c++) _defaultTypes[c] = def.Type.Kind;
                    }

                    break;
                case ProcedureStmt syntax:
                {
                    var procedure = new ProcedureSymbol(syntax);
                    var key = syntax.Name.ToUpperInvariant();
                    if (Builtins.IsReserved(key)) Error(syntax.Pos, $"{syntax.Name} is a built-in name.");
                    if (!_procedures.TryAdd(key, procedure)) Error(syntax.Pos, $"{syntax.Name} is defined twice.");
                    procedure.CName = Unique((syntax.IsFunction ? "f_" : "s_") + syntax.Name.ToLowerInvariant());
                    procedure.Scope = new ScopeSymbol { Procedure = procedure, Body = syntax.Body };
                    _program.Procedures.Add(procedure);
                    break;
                }
            }
        }
    }

    private void BindOption(OptionStmt option)
    {
        switch (option.Name)
        {
            case "BASE" when option.Value is "0" or "1":
                Options.Base = option.Value == "1" ? 1 : 0;
                break;
            case "EXPLICIT" when option.Value == "":
                Options.Explicit = true;
                break;
            case "STRINGSIZE" when int.TryParse(option.Value, out var size) && size is >= 1 and <= 255:
                Options.StringSize = size;
                break;
            case "GOSUBDEPTH" when int.TryParse(option.Value, out var depth) && depth is >= 1 and <= 255:
                Options.GosubDepth = depth;
                break;
            case "CHECKS" when option.Value is "ON" or "OFF":
                Options.Checks = option.Value == "ON";
                break;
            case "WINDOWS" when option.Value is "NATIVE" or "TEXT":
                Options.Windows = option.Value == "TEXT" ? WindowStyle.Text : WindowStyle.Native;
                break;
            case "WINDOWS" when option.Value == "GRAPHICAL":
                if (BasicTargets.GraphicalWindowPlatforms.Contains(_program.Target.PlatformId)) Options.Windows = WindowStyle.Graphical;
                else
                {
                    Error(option.Pos, $"Graphical windows are not available on {_program.Target.Name}; they are on: " +
                                      $"{string.Join(", ", BasicTargets.GraphicalWindowPlatforms)}.");
                }

                break;
            case "ACCEPT" when option.Value.Length > 0:
                Options.Accepted.Add(option.Value.ToLowerInvariant());
                break;
            default:
                Error(option.Pos, "Options are BASE 0|1, EXPLICIT, STRINGSIZE n (1 to 255), GOSUBDEPTH n, CHECKS ON|OFF, WINDOWS NATIVE|TEXT|GRAPHICAL and ACCEPT \"colors\".");
                break;
        }
    }

    private void DeclareParameters(ProcedureSymbol procedure)
    {
        var syntax = procedure.Syntax;
        _scope = procedure.Scope;
        if (procedure.IsFunction)
        {
            var type = DeclaredType(syntax.Name, syntax.Suffix, syntax.ReturnType, syntax.ReturnCapacity, syntax.Pos);
            procedure.ReturnType = type;
            var result = new VariableSymbol(syntax.Name, type, VariableStorage.Local, syntax.Pos) { CName = "rb_result" };
            procedure.Scope.Variables[Slot(syntax.Name, type)] = result;
        }
        else if (syntax.Suffix != '\0')
        {
            Error(syntax.Pos, "A SUB has no type suffix.");
        }

        foreach (var parameter in syntax.Parameters)
        {
            var type = DeclaredType(parameter.Name, parameter.Suffix, parameter.TypeName, parameter.Capacity, parameter.Pos);
            if (parameter.IsArray) Error(parameter.Pos, "Array parameters are not available yet: declare the array with DIM SHARED.");
            var variable = new VariableSymbol(parameter.Name, type, VariableStorage.Parameter, parameter.Pos)
            {
                ByReference = !parameter.ByVal,
                CName = Unique("p_" + Mangle(parameter.Name, type)),
            };
            CheckName(parameter.Name, parameter.Pos);
            if (!procedure.Scope.Variables.TryAdd(Slot(parameter.Name, type), variable))
            {
                Error(parameter.Pos, $"{parameter.Name} is declared twice.");
            }

            procedure.Parameters.Add(variable);
        }

        _scope = _program.Main;
    }

    private void CollectData(List<Stmt> statements)
    {
        foreach (var statement in statements)
        {
            switch (statement)
            {
                case DataStmt data:
                    _program.Data.AddRange(data.Items);
                    break;
                case LabelStmt label:
                    _dataAt[label] = _program.Data.Count;
                    break;
                case ProcedureStmt procedure:
                    CollectData(procedure.Body);
                    break;
                case IfStmt conditional:
                    foreach (var branch in conditional.Branches) CollectData(branch.Body);
                    if (conditional.Else is not null) CollectData(conditional.Else);
                    break;
                case ForStmt loop:
                    CollectData(loop.Body);
                    break;
                case LoopStmt loop:
                    CollectData(loop.Body);
                    break;
                case SelectStmt select:
                    foreach (var branch in select.Cases) CollectData(branch.Body);
                    if (select.Else is not null) CollectData(select.Else);
                    break;
            }
        }
    }

    private readonly Dictionary<LabelStmt, int> _dataAt = [];
    private readonly HashSet<ConstStmt> _boundConstants = [];

    // ---- scopes and labels ----

    private void BindScope(ScopeSymbol scope)
    {
        _scope = scope;
        _references.Clear();
        _blocks.Clear();
        _loops.Clear();
        var order = 0;
        var last = -1L;
        CollectLabels(scope.Body, [], ref order, ref last);
        _nextBlock = 0;
        BindStatements(scope.Body);
        foreach (var (reference, blocks) in _references)
        {
            if (!scope.Labels.TryGetValue(reference.Label, out var label))
            {
                Error(reference.Pos, $"There is no line or label {reference.Label} in this {(scope.IsMain ? "main program" : "procedure")}.");
                continue;
            }

            label.Used = true;
            if (label.Blocks.Length > blocks.Length || !label.Blocks.SequenceEqual(blocks.Take(label.Blocks.Length)))
            {
                Error(reference.Pos, $"{reference.Label} is inside a block (IF, FOR, DO or WHILE) that this jump is not in.");
            }
        }
    }

    /// <summary>Blocks are numbered in the same order as <see cref="BindStatements"/> visits them.</summary>
    private void CollectLabels(List<Stmt> statements, int[] blocks, ref int order, ref long last)
    {
        foreach (var statement in statements)
        {
            switch (statement)
            {
                case LabelStmt label:
                {
                    var info = new LabelInfo(label, blocks, order++) { DataIndex = _dataAt.GetValueOrDefault(label) };
                    if (!_scope.Labels.TryAdd(label.Label, info))
                    {
                        var other = _scope.Labels[label.Label].Statement.Pos;
                        Error(label.Pos, $"{label.Label} is already used in {Path.GetFileName(other.File)} line {other.Line}.");
                    }

                    if (label.Numbered && long.TryParse(label.Label, out var number))
                    {
                        if (number < last) _diagnostics.Warning(label.Pos, $"Line number {number} is lower than {last}: lines run in the order they are written.");
                        last = number;
                    }

                    break;
                }

                case IfStmt conditional:
                    foreach (var branch in conditional.Branches) Block(branch.Body, ref order, ref last);
                    if (conditional.Else is not null) Block(conditional.Else, ref order, ref last);
                    break;
                case ForStmt loop:
                    Block(loop.Body, ref order, ref last);
                    break;
                case LoopStmt loop:
                    Block(loop.Body, ref order, ref last);
                    break;
                case SelectStmt select:
                    foreach (var branch in select.Cases) Block(branch.Body, ref order, ref last);
                    if (select.Else is not null) Block(select.Else, ref order, ref last);
                    break;
            }
        }

        void Block(List<Stmt> body, ref int blockOrder, ref long blockLast)
        {
            var id = ++_nextBlock;
            _bodyIds[body] = id;
            CollectLabels(body, [.. blocks, id], ref blockOrder, ref blockLast);
        }
    }

    private readonly Dictionary<List<Stmt>, int> _bodyIds = [];

    private void BindBody(List<Stmt> body)
    {
        _blocks.Add(_bodyIds.GetValueOrDefault(body));
        BindStatements(body);
        _blocks.RemoveAt(_blocks.Count - 1);
    }

    private void Jump(LabelRef reference) => _references.Add((reference, _blocks.ToArray()));

    // ---- statements ----

    private void BindStatements(List<Stmt> statements)
    {
        var report = 0;
        SourcePos reportAt = default;
        foreach (var statement in statements)
        {
            if (statement is LabelStmt { Numbered: true } numbered && int.TryParse(numbered.Label, out var number))
            {
                report = number;
                reportAt = numbered.Pos;
            }

            statement.ReportLine = report != 0 && statement.Pos.File == reportAt.File && statement.Pos.Line == reportAt.Line
                ? report
                : statement.Pos.Line;
            BindStatement(statement);
        }
    }

    private void BindStatement(Stmt statement)
    {
        switch (statement)
        {
            case AssignStmt assign:
            {
                var value = Bind(assign.Value);
                if (BindTarget(assign.Target, value) is { } target) CheckAssign(target, assign.Value, assign.Pos);
                break;
            }

            case MidAssignStmt mid:
            {
                Numeric(mid.Start);
                if (mid.Count is not null) Numeric(mid.Count);
                Text(mid.Value);
                if (BindTarget(mid.Target, null) is { } target && !target.IsString) Error(mid.Pos, "MID$ changes a string variable.");
                break;
            }

            case SelectStmt select:
                BindSelect(select);
                break;
            case GuiStmt gui:
                BindGui(gui);
                break;
            case OnEventStmt on:
                BindOnEvent(on);
                break;
            case MethodStmt method:
                BindMethod(method);
                break;
            case PropertyAssignStmt property:
            {
                var value = Bind(property.Value);
                BindProperty(property.Target, assigned: true);
                if (property.Target.IsString != value.IsString) Error(property.Value.Pos, $"Type mismatch: {(property.Target.IsString ? "a string" : "a number")} is needed.");
                break;
            }

            case OpenStmt open:
                BindOpen(open);
                break;
            case FileStmt file:
                BindFile(file);
                break;
            case PrintStmt print:
                if (print.Channel is not null) Channel(print.Channel);
                foreach (var item in print.Items)
                {
                    if (item.Value is null) continue;
                    if (item.Value is NameExpr { Suffix: '\0', Args.Count: 1 } call && call.Key is "TAB" or "SPC")
                    {
                        call.Builtin = call.Key;
                        Numeric(call.Args[0]);
                        if (print.Channel is not null) Error(call.Pos, $"{call.Key} is only for the screen.");
                    }
                    else
                    {
                        Bind(item.Value);
                    }
                }

                break;
            case InputStmt input:
                if (input.Channel is not null) Channel(input.Channel);
                foreach (var target in input.Targets)
                {
                    var type = BindTarget(target, null);
                    if (input.WholeLine && type is { IsString: false }) Error(target.Pos, "LINE INPUT reads into a string variable.");
                }

                break;
            case CallStmt call:
                BindCall(call);
                break;
            case JumpStmt jump:
                Jump(jump.Target);
                break;
            case ReturnStmt returns:
                if (returns.Target is not null) Jump(returns.Target);
                break;
            case OnStmt on:
                Numeric(on.Selector);
                foreach (var target in on.Targets) Jump(target);
                break;
            case IfStmt conditional:
                BindIf(conditional);
                break;
            case ForStmt loop:
                BindFor(loop);
                break;
            case LoopStmt loop:
                if (loop.Condition is not null) Numeric(loop.Condition);
                _loops.Add(loop.IsWhile ? ExitKind.While : ExitKind.Do);
                BindBody(loop.Body);
                _loops.RemoveAt(_loops.Count - 1);
                break;
            case ExitStmt exit:
                if (exit.Kind is ExitKind.Sub or ExitKind.Function)
                {
                    if (_scope.Procedure is null || _scope.Procedure.IsFunction != (exit.Kind == ExitKind.Function))
                    {
                        Error(exit.Pos, $"EXIT {exit.Kind.ToString().ToUpperInvariant()} is outside a {exit.Kind.ToString().ToUpperInvariant()}.");
                    }
                }
                else if (!_loops.Contains(exit.Kind))
                {
                    Error(exit.Pos, $"EXIT {exit.Kind.ToString().ToUpperInvariant()} is outside such a loop.");
                }

                break;
            case ContinueStmt next:
                if (next.Kind is ExitKind.Sub or ExitKind.Function || (next.Kind is { } kind ? !_loops.Contains(kind) : _loops.Count == 0))
                {
                    Error(next.Pos, "CONTINUE belongs inside a loop.");
                }

                break;
            case DimStmt dim:
                BindDim(dim);
                break;
            case ConstStmt constants:
                if (!_boundConstants.Contains(constants)) BindConst(constants);
                break;
            case SwapStmt swap:
            {
                var left = BindTarget(swap.Left, null);
                var right = BindTarget(swap.Right, null);
                if (left is { } a && right is { } b && a != b) Error(swap.Pos, "SWAP needs two variables of the same type.");
                break;
            }

            case EraseStmt erase:
                foreach (var array in erase.Arrays)
                {
                    var variable = Lookup(array.Name, array.Suffix);
                    if (variable is not { IsArray: true }) Error(array.Pos, $"{array.Name} is not an array.");
                    array.Variable = variable;
                }

                break;
            case ReadStmt read:
                if (_program.Data.Count == 0) Error(read.Pos, "The program has no DATA to READ.");
                foreach (var target in read.Targets) BindTarget(target, null);
                break;
            case RestoreStmt restore:
                if (restore.Target is not null) _references.Add((restore.Target, _scope.Labels.TryGetValue(restore.Target.Label, out var info) ? info.Blocks : []));
                break;
            case ConsoleStmt console:
                BindConsole(console);
                break;
            case GraphicsStmt graphics:
                BindGraphics(graphics);
                break;
            case DefTypeStmt or OptionStmt:
                if (!_scope.IsMain) Error(statement.Pos, "OPTION and DEFtype belong in the main program.");
                break;
        }
    }

    private void BindIf(IfStmt conditional)
    {
        var settled = false;
        foreach (var branch in conditional.Branches)
        {
            if (settled)
            {
                conditional.Dead.Add(branch.Body);
                continue;
            }

            Numeric(branch.Condition);
            var constant = IsCapabilityTest(branch.Condition) ? branch.Condition.Constant : null;
            if (constant == 0) conditional.Dead.Add(branch.Body);
            else BindBody(branch.Body);
            settled = constant is not null and not 0;
        }

        if (conditional.Else is null) return;
        if (settled) conditional.Dead.Add(conditional.Else);
        else BindBody(conditional.Else);
    }

    private static bool IsCapabilityTest(Expr expression) => expression switch
    {
        NameExpr name => name.Builtin is "HAS" or "PLATFORM",
        UnaryExpr unary => IsCapabilityTest(unary.Operand),
        BinaryExpr binary => IsCapabilityTest(binary.Left) || IsCapabilityTest(binary.Right),
        ParenExpr paren => IsCapabilityTest(paren.Inner),
        _ => false,
    };

    private void BindFor(ForStmt loop)
    {
        var type = BindTarget(loop.Variable, null);
        if (type is { IsString: true } || loop.Variable.Args is not null) Error(loop.Pos, "The FOR variable is a numeric variable.");
        Numeric(loop.From);
        Numeric(loop.To);
        if (loop.Step is not null)
        {
            Numeric(loop.Step);
            if (loop.Step.Constant == 0) Error(loop.Step.Pos, "STEP 0 never ends.");
        }

        if (type is { Kind: BasicTypeKind.Byte })
        {
            foreach (var limit in new[] { loop.From, loop.To })
            {
                if (limit.Constant is < 0 or > 255) Error(limit.Pos, "A BYTE holds 0 to 255.");
            }

            // With a negative step a BYTE counter would pass 0 and start again at 255.
            if (loop.Step is { Constant: not > 0 }) Error(loop.Step.Pos, "A FOR loop over a BYTE counts upwards: use an INTEGER to count down.");
        }

        _loops.Add(ExitKind.For);
        BindBody(loop.Body);
        _loops.RemoveAt(_loops.Count - 1);
    }

    private void BindConsole(ConsoleStmt console)
    {
        foreach (var argument in console.Args)
        {
            if (argument is null) continue;
            if (console.Keyword == "RANDOMIZE" && argument is NameExpr { Args: null, Suffix: '\0', Key: "TIMER" } timer)
            {
                // RANDOMIZE TIMER seeds from whatever the machine has, so it works without a clock too.
                timer.Builtin = "TIMER";
                continue;
            }

            Numeric(argument);
        }

        if (console.Keyword == "COLOR" && !_program.Target.Has("color")!.Value && !Options.Accepted.Contains("colors"))
        {
            _diagnostics.Warning(console.Pos, $"{_program.Target.Name} shows text in one colour; OPTION ACCEPT \"colors\" silences this.");
        }

        if (console.Keyword == "SLEEP" && console.Args.Count > 0 && !_program.Target.Has("timer")!.Value)
        {
            Error(console.Pos, $"{_program.Target.Name} has no clock: SLEEP without a number waits for a key, or count in a loop.");
        }
    }

    private void BindGraphics(GraphicsStmt graphics)
    {
        NeedGraphics(graphics.Pos, graphics.Keyword);
        for (var i = 0; i < graphics.Args.Count; i++)
        {
            if (graphics.Args[i] is not { } argument) continue;
            if (graphics.Keyword == "DRAWTEXT" && i == 2)
            {
                Bind(argument);
                if (!argument.IsString) Error(argument.Pos, "DRAWTEXT writes a string.");
                continue;
            }

            Numeric(argument);
        }
    }

    /// <summary>Graphics statements exist where the runtime has a graphics library.</summary>
    private void NeedGraphics(SourcePos pos, string word)
    {
        if (!_program.Target.Has("graphics")!.Value)
        {
            Error(pos, $"{word}: {_program.Target.Name} has no graphics in RetroBASIC; the Commodore 64, the C64 Ultimate " +
                       "and the Commodore 128 in 40 columns do.");
        }
        else
        {
            _program.GraphicsAt ??= pos;
        }
    }

    private void BindDim(DimStmt dim)
    {
        if (dim.Shared && !_scope.IsMain) Error(dim.Pos, "DIM SHARED belongs in the main program.");
        foreach (var item in dim.Variables)
        {
            var type = DeclaredType(item.Name, item.Suffix, item.TypeName, item.Capacity, item.Pos);
            CheckName(item.Name, item.Pos);
            var storage = _scope.IsMain ? VariableStorage.Global : VariableStorage.Local;
            var variable = new VariableSymbol(item.Name, type, storage, item.Pos) { Shared = dim.Shared, Static = dim.Static };
            if (item.Bounds is { } bounds)
            {
                if (bounds.Count is < 1 or > 3) Error(item.Pos, "An array has one to three dimensions.");
                var dimensions = new List<(int, int)>();
                long total = 1;
                foreach (var bound in bounds)
                {
                    var lower = bound.Lower is null ? Options.Base : ConstantNumber(bound.Lower, "Array bounds are constants.");
                    var upper = ConstantNumber(bound.Upper, "Array bounds are constants.");
                    var count = upper - (long)lower + 1;
                    if (count < 1)
                    {
                        Error(bound.Upper.Pos, "The upper bound is below the lower bound.");
                        count = 1;
                    }

                    total = Math.Min(total * count, 1_000_000);
                    dimensions.Add((lower, (int)Math.Min(count, 32767)));
                }

                var bytes = total * (type.IsString ? type.Capacity + 1 : type.Kind == BasicTypeKind.Byte ? 1 : 2);
                if (total > 32767 || bytes > 32767)
                {
                    Error(item.Pos, $"{item.Name} would take {bytes} bytes; one array is limited to 32767.");
                    dimensions = [(Options.Base, 1)];
                }

                variable.Dimensions = [.. dimensions];
            }

            var slot = Slot(item.Name, type) + (variable.IsArray ? "()" : "");
            if (_scope.Constants.ContainsKey(slot) || !_scope.Variables.TryAdd(slot, variable))
            {
                Error(item.Pos, $"{item.Name} is already in use; DIM comes before the first use, once.");
                continue;
            }

            variable.CName = Unique((variable.IsArray ? "a_" : "v_") + Mangle(item.Name, type) + (_scope.IsMain ? "" : "_" + _scope.Procedure!.Name.ToLowerInvariant()));
            item.Variable = variable;
        }
    }

    private void BindConst(ConstStmt constants)
    {
        foreach (var (name, suffix, pos, value) in constants.Items)
        {
            var type = Bind(value);
            CheckName(name, pos);
            if (type.IsString != (suffix == '$') && suffix != '\0') Error(pos, "The type of the constant does not match its suffix.");
            if (type.IsString ? value.ConstantText is null : value.Constant is null)
            {
                Error(value.Pos, "A constant needs a constant value.");
            }

            var symbol = new ConstantSymbol(name, type.IsString ? BasicType.Text((value.ConstantText ?? "").Length) : BasicType.Integer,
                value.Constant ?? 0, type.IsString ? value.ConstantText ?? "" : null, pos);
            var slot = Slot(name, type);
            if (_scope.Variables.ContainsKey(slot) || !_scope.Constants.TryAdd(slot, symbol)) Error(pos, $"{name} is already in use.");
        }
    }

    // ---- names ----

    private static string Slot(string name, BasicType type) => name.ToUpperInvariant() + (type.IsString ? "$" : "");

    private static string Mangle(string name, BasicType type) => name.ToLowerInvariant() + (type.IsString ? "_s" : "");

    private string Unique(string name)
    {
        var result = name;
        for (var i = 2; !_cNames.Add(result); i++) result = name + "_" + i;
        return result;
    }

    private void CheckName(string name, SourcePos pos)
    {
        if (Builtins.IsReserved(name)) Error(pos, $"{name} is a built-in name.");
        else if (_procedures.ContainsKey(name.ToUpperInvariant())) Error(pos, $"{name} is the name of a SUB or FUNCTION.");
    }

    private BasicType DeclaredType(string name, char suffix, string? typeName, Expr? capacity, SourcePos pos)
    {
        if (suffix is '&' or '!' or '#') Error(pos, "LONG and floating point variables are not available yet: use INTEGER (no suffix or %).");
        var size = Options.StringSize;
        if (capacity is not null)
        {
            size = ConstantNumber(capacity, "A string size is a constant.");
            if (size is < 1 or > 255)
            {
                Error(capacity.Pos, "A string holds 1 to 255 characters.");
                size = Options.StringSize;
            }
        }

        var kind = typeName switch
        {
            "BYTE" => BasicTypeKind.Byte,
            "INTEGER" => BasicTypeKind.Integer,
            "STRING" => BasicTypeKind.String,
            _ => suffix switch
            {
                '$' => BasicTypeKind.String,
                '%' => BasicTypeKind.Integer,
                _ => _defaultTypes.GetValueOrDefault(char.ToUpperInvariant(name[0]), BasicTypeKind.Integer),
            },
        };
        if (suffix == '$' && kind != BasicTypeKind.String || suffix == '%' && kind == BasicTypeKind.String)
        {
            Error(pos, $"The suffix of {name} contradicts AS {typeName}.");
        }

        return kind == BasicTypeKind.String ? BasicType.Text(size) : new BasicType(kind);
    }

    private BasicTypeKind DefaultKind(string name, char suffix) =>
        suffix == '$' ? BasicTypeKind.String
        : suffix != '\0' ? BasicTypeKind.Integer
        : _defaultTypes.GetValueOrDefault(char.ToUpperInvariant(name[0]), BasicTypeKind.Integer);

    /// <summary>The visible variable or array of a name, or null.</summary>
    private VariableSymbol? Lookup(string name, char suffix, bool array = true)
    {
        var tail = array ? "()" : "";
        var upper = name.ToUpperInvariant();
        foreach (var scope in _scope.IsMain ? new[] { _scope } : [_scope, _program.Main])
        {
            VariableSymbol? Find(string slot) =>
                scope.Variables.TryGetValue(slot + tail, out var found) && (scope == _scope || found.Shared) ? found : null;

            var result = suffix switch
            {
                '$' => Find(upper + "$"),
                '\0' => (DefaultKind(name, suffix) == BasicTypeKind.String ? Find(upper + "$") : null) ?? Find(upper) ?? Find(upper + "$"),
                _ => Find(upper),
            };
            if (result is not null) return result;
        }

        return null;
    }

    private ConstantSymbol? LookupConstant(string name, char suffix)
    {
        var upper = name.ToUpperInvariant();
        foreach (var scope in _scope.IsMain ? new[] { _scope } : [_scope, _program.Main])
        {
            // A parameter or local variable hides a constant of the main program.
            if (scope != _scope && (_scope.Variables.ContainsKey(upper) || _scope.Variables.ContainsKey(upper + "$"))) return null;
            var result = suffix == '$' ? scope.Constants.GetValueOrDefault(upper + "$")
                : scope.Constants.GetValueOrDefault(upper) ?? (suffix == '\0' ? scope.Constants.GetValueOrDefault(upper + "$") : null);
            if (result is not null) return result;
        }

        return null;
    }

    private VariableSymbol Implicit(string name, char suffix, SourcePos pos)
    {
        CheckName(name, pos);
        if (Options.Explicit) Error(pos, $"{name} is not declared (OPTION EXPLICIT is on): add DIM {name}.");
        if (suffix is '&' or '!' or '#') Error(pos, "LONG and floating point variables are not available yet.");
        var kind = DefaultKind(name, suffix);
        var type = kind == BasicTypeKind.String ? BasicType.Text(Options.StringSize) : new BasicType(kind);
        var variable = new VariableSymbol(name, type, _scope.IsMain ? VariableStorage.Global : VariableStorage.Local, pos)
        {
            CName = Unique("v_" + Mangle(name, type) + (_scope.IsMain ? "" : "_" + _scope.Procedure!.Name.ToLowerInvariant())),
        };
        _scope.Variables[Slot(name, type)] = variable;
        return variable;
    }

    /// <summary>A variable or array element that is assigned to; returns its type.</summary>
    private BasicType? BindTarget(NameExpr target, BasicType? assigned)
    {
        var name = target.Name;
        if (Builtins.Find(name, target.Suffix) is not null || LookupConstant(name, target.Suffix) is not null && target.Args is null)
        {
            Error(target.Pos, $"{name} cannot be changed: it is a {(Builtins.IsReserved(name) ? "built-in function" : "constant")}.");
            return null;
        }

        var isResult = _scope.Procedure is { IsFunction: true } function && target.Args is null &&
            function.Name.Equals(name, StringComparison.OrdinalIgnoreCase);
        if (!isResult && _procedures.ContainsKey(name.ToUpperInvariant()))
        {
            Error(target.Pos, $"{name} is a procedure; only inside a FUNCTION is its name assigned to.");
            return null;
        }

        if (target.Args is { } indexes)
        {
            foreach (var index in indexes) Numeric(index);
            var array = Lookup(name, target.Suffix);
            if (array is null)
            {
                Error(target.Pos, $"{name} is not an array: declare it with DIM {name}(size).");
                return null;
            }

            CheckIndexes(array, indexes, target.Pos);
            target.Variable = array;
            target.Type = array.Type;
            return array.Type;
        }

        var variable = Lookup(name, target.Suffix, array: false) ?? Implicit(name, target.Suffix, target.Pos);
        target.Variable = variable;
        target.Type = variable.Type;
        return variable.Type;
    }

    private void CheckIndexes(VariableSymbol array, List<Expr> indexes, SourcePos pos)
    {
        if (indexes.Count != array.Dimensions!.Length)
        {
            Error(pos, $"{array.Name} has {array.Dimensions.Length} dimension(s).");
            return;
        }

        for (var i = 0; i < indexes.Count; i++)
        {
            var (lower, count) = array.Dimensions[i];
            if (indexes[i].Constant is { } value && (value < lower || value >= lower + count))
            {
                Error(indexes[i].Pos, $"{array.Name} is indexed from {lower} to {lower + count - 1}.");
            }
        }
    }

    private void CheckAssign(BasicType target, Expr value, SourcePos pos)
    {
        if (target.IsString != value.IsString)
        {
            Error(value.Pos, $"Type mismatch: {(target.IsString ? "a string" : "a number")} is needed.");
        }
        else if (target.Kind == BasicTypeKind.Byte && value.Constant is < 0 or > 255)
        {
            Error(value.Pos, "A BYTE holds 0 to 255.");
        }
    }

    // ---- calls ----

    private void BindCall(CallStmt call)
    {
        foreach (var argument in call.Args) Bind(argument);
        if (!_procedures.TryGetValue(call.Name.ToUpperInvariant(), out var procedure))
        {
            Error(call.Pos, $"Unknown statement or SUB {call.Name}.");
            return;
        }

        if (procedure.IsFunction) Error(call.Pos, $"{call.Name} is a FUNCTION: use its value.");
        call.Procedure = procedure;
        CheckArguments(procedure, call.Args, call.Pos);
    }

    private void CheckArguments(ProcedureSymbol procedure, List<Expr> arguments, SourcePos pos)
    {
        _scope.Procedure?.Calls.Add(procedure);
        if (arguments.Count != procedure.Parameters.Count)
        {
            Error(pos, $"{procedure.Name} takes {procedure.Parameters.Count} argument(s).");
            return;
        }

        for (var i = 0; i < arguments.Count; i++)
        {
            var parameter = procedure.Parameters[i];
            var argument = arguments[i];
            CheckAssign(parameter.Type, argument, pos);
            if (parameter.ByReference && !parameter.Type.IsString && argument is NameExpr { Variable: { } variable } &&
                variable.Type != parameter.Type)
            {
                Error(argument.Pos, $"{parameter.Name} is {parameter.Type} by reference; pass a {parameter.Type} variable, or put ({variable.Name}) in parentheses.");
            }
        }
    }

    // ---- expressions ----

    private void Numeric(Expr expression)
    {
        if (Bind(expression).IsString) Error(expression.Pos, "A number is needed here.");
    }

    private void Text(Expr expression)
    {
        if (!Bind(expression).IsString) Error(expression.Pos, "A string is needed here.");
    }

    private int ConstantNumber(Expr expression, string message)
    {
        Numeric(expression);
        if (expression.Constant is { } value) return value;
        Error(expression.Pos, message);
        return 1;
    }

    private BasicType Bind(Expr expression)
    {
        if (++_depth > 400)
        {
            if (_depth == 401) Error(expression.Pos, "The expression is too deeply nested.");
            _depth--;
            return expression.Type;
        }

        switch (expression)
        {
            case NumberExpr number:
                if (number.Value > (number.Pattern ? 65535 : 32767)) Error(number.Pos, "An INTEGER holds -32768 to 32767.");
                number.Constant = unchecked((short)number.Value);
                break;
            case StringExpr text:
                if (text.Value.Length > 255) Error(text.Pos, "A string holds at most 255 characters.");
                text.ConstantText = text.Value;
                text.MaxLength = Math.Min(text.Value.Length, 255);
                text.Type = BasicType.Text(text.MaxLength);
                break;
            case ParenExpr paren:
                paren.Type = Bind(paren.Inner);
                paren.Constant = paren.Inner.Constant;
                paren.ConstantText = paren.Inner.ConstantText;
                paren.MaxLength = paren.Inner.MaxLength;
                break;
            case UnaryExpr { Op: "-", Operand: NumberExpr { Value: 32768, Pattern: false } minimum } negative:
                minimum.Constant = -32768;
                negative.Constant = -32768;
                break;
            case UnaryExpr unary:
                Numeric(unary.Operand);
                if (unary.Operand.Constant is { } operand)
                {
                    unary.Constant = unchecked((short)(unary.Op == "-" ? -operand : ~operand));
                }

                break;
            case BinaryExpr binary:
                BindBinary(binary);
                break;
            case NameExpr name:
                BindName(name);
                break;
            case PropertyExpr property:
                BindProperty(property, assigned: false);
                break;
        }

        _depth--;
        return expression.Type;
    }

    private void BindBinary(BinaryExpr binary)
    {
        var left = Bind(binary.Left);
        var right = Bind(binary.Right);
        var comparison = binary.Op is "=" or "<>" or "<" or ">" or "<=" or ">=";
        if (left.IsString || right.IsString)
        {
            if (left.IsString != right.IsString || !(comparison || binary.Op == "+"))
            {
                Error(binary.Pos, $"Type mismatch: '{binary.Op}' cannot combine a string and a number this way.");
                return;
            }

            if (binary.Op == "+")
            {
                binary.MaxLength = Math.Min(binary.Left.MaxLength + binary.Right.MaxLength, 255);
                binary.Type = BasicType.Text(binary.MaxLength);
                if (binary.Left.ConstantText is { } a && binary.Right.ConstantText is { } b && a.Length + b.Length <= 255)
                {
                    binary.ConstantText = a + b;
                }
            }
            else if (binary.Left.ConstantText is { } a && binary.Right.ConstantText is { } b)
            {
                binary.Constant = Compare(binary.Op, string.CompareOrdinal(a, b));
            }

            return;
        }

        if (binary.Left.Constant is not { } x || binary.Right.Constant is not { } y)
        {
            if (binary.Op is "/" or "\\" or "MOD" && binary.Right.Constant == 0) Error(binary.Pos, "Division by zero.");
            return;
        }

        if (binary.Op is "/" or "\\" or "MOD" && y == 0)
        {
            Error(binary.Pos, "Division by zero.");
            return;
        }

        binary.Constant = unchecked((short)(binary.Op switch
        {
            "+" => x + y,
            "-" => x - y,
            "*" => x * y,
            "/" or "\\" => x / y,
            "MOD" => x % y,
            "AND" => x & y,
            "OR" => x | y,
            "XOR" => x ^ y,
            "SHL" => y is >= 0 and < 16 ? x << y : 0,
            "SHR" => y is >= 0 and < 16 ? (ushort)x >> y : 0,
            _ => Compare(binary.Op, x.CompareTo(y)),
        }));
    }

    private static int Compare(string op, int order) => (op switch
    {
        "=" => order == 0,
        "<>" => order != 0,
        "<" => order < 0,
        ">" => order > 0,
        "<=" => order <= 0,
        _ => order >= 0,
    }) ? -1 : 0;

    private void BindName(NameExpr name)
    {
        var arguments = name.Args ?? [];
        if (Builtins.Find(name.Name, name.Suffix) is { } builtin)
        {
            BindBuiltin(name, builtin, arguments);
            return;
        }

        if (_procedures.TryGetValue(name.Key, out var procedure))
        {
            var ownResult = procedure == _scope.Procedure && name.Args is null;
            if (!ownResult)
            {
                foreach (var argument in arguments) Bind(argument);
                if (!procedure.IsFunction)
                {
                    Error(name.Pos, $"{name.Name} is a SUB: it has no value.");
                    return;
                }

                if (name.Suffix == '$' && !procedure.ReturnType.IsString) Error(name.Pos, $"{name.Name} returns a number.");
                name.Function = procedure;
                name.Type = procedure.ReturnType;
                name.MaxLength = procedure.ReturnType.IsString ? procedure.ReturnType.Capacity : 0;
                CheckArguments(procedure, arguments, name.Pos);
                return;
            }
        }

        if (name.Args is null && LookupConstant(name.Name, name.Suffix) is { } constant)
        {
            name.Type = constant.Type;
            if (constant.Text is { } text)
            {
                name.ConstantText = text;
                name.MaxLength = text.Length;
            }
            else
            {
                name.Constant = constant.Number;
            }

            return;
        }

        if (name.Args is null && name.Suffix == '\0' && name.Key == "RND")
        {
            Error(name.Pos, "Use RND(n), a random number from 0 to n - 1 (or INT(RND * n)).");
            return;
        }

        if (name.Args is not null)
        {
            foreach (var argument in arguments) Numeric(argument);
            var array = Lookup(name.Name, name.Suffix);
            if (array is null)
            {
                Error(name.Pos, $"{name.Name} is not an array or function: declare the array with DIM {name.Name}(size).");
                return;
            }

            CheckIndexes(array, arguments, name.Pos);
            name.Variable = array;
        }
        else
        {
            name.Variable = Lookup(name.Name, name.Suffix, array: false) ?? Implicit(name.Name, name.Suffix, name.Pos);
        }

        name.Type = name.Variable.Type;
        name.MaxLength = name.Type.IsString ? name.Type.Capacity : 0;
    }

    private void BindBuiltin(NameExpr name, Builtin builtin, List<Expr> arguments)
    {
        name.Builtin = builtin.Name;
        name.Type = builtin.ReturnsString ? BasicType.Text(1) : BasicType.Integer;

        // INT(RND * n) is how GW-BASIC programs ask for a whole random number: it becomes RND(n).
        if (builtin.Name == "INT" && arguments is [BinaryExpr { Op: "*" } product] &&
            (IsBareRnd(product.Left) || IsBareRnd(product.Right)))
        {
            var limit = IsBareRnd(product.Left) ? product.Right : product.Left;
            Numeric(limit);
            name.Builtin = "RND";
            name.Args![0] = limit;
            return;
        }

        if (builtin.Name is "TAB" or "SPC")
        {
            Error(name.Pos, $"{builtin.Name} is only used in PRINT.");
            return;
        }

        var shape = builtin.Arguments;
        // INSTR's optional argument is the first one.
        if (builtin.Name == "INSTR" && arguments.Count == 2) shape = "SS";
        if (arguments.Count < builtin.Required || arguments.Count > builtin.Arguments.Length)
        {
            Error(name.Pos, $"Write {builtin.Signature}.");
            return;
        }

        for (var i = 0; i < arguments.Count; i++)
        {
            if (builtin.Name == "STRING$" && i == 1) Bind(arguments[i]);
            else if (shape[i] == 'S') Text(arguments[i]);
            else Numeric(arguments[i]);
        }

        switch (builtin.Name)
        {
            case "SENDER" or "KEYCODE" or "CONFIRM":
                UsesWindows(name.Pos);
                break;
            case "POINT":
                NeedGraphics(name.Pos, builtin.Name);
                break;
            case "EOF" or "FILEEXISTS":
                UsesFiles(name.Pos);
                break;
            case "HAS" or "PLATFORM":
            {
                var text = arguments[0].ConstantText;
                if (text is null)
                {
                    Error(name.Pos, $"{builtin.Name} takes a name in quotes.");
                    return;
                }

                var has = builtin.Name == "HAS";
                var result = has ? _program.Target.Has(text) : _program.Target.IsPlatform(text);
                if (result is null) Error(arguments[0].Pos, has ? BasicTargets.UnknownCapability(text) : BasicTargets.UnknownPlatform(text));
                name.Constant = result == true ? -1 : 0;
                break;
            }

            case "TIMER":
                if (!_program.Target.Has("timer")!.Value)
                {
                    Error(name.Pos, $"{_program.Target.Name} has no clock. TIMER works on {BasicTargets.PlatformsWith("timer")}; RANDOMIZE TIMER works everywhere.");
                }

                break;
            case "LEN" when arguments[0].ConstantText is { } text:
                name.Constant = text.Length;
                break;
            case "ASC" when arguments[0].ConstantText is { Length: > 0 } text:
                name.Constant = text[0];
                break;
            case "CHR$":
                if (arguments[0].Constant is { } code && code is < 1 or > 255)
                {
                    Error(arguments[0].Pos, "CHR$ takes 1 to 255 (CHR$(0) cannot be stored in a string).");
                }

                name.MaxLength = 1;
                break;
            case "INKEY$":
                name.MaxLength = 1;
                break;
            case "INPUTBOX$":
                UsesWindows(name.Pos);
                name.MaxLength = 80;
                break;
            case "INPUT$":
                name.MaxLength = Clamp(arguments[0].Constant, 255);
                break;
            case "STR$":
                name.MaxLength = 6;
                break;
            case "HEX$":
                name.MaxLength = 4;
                break;
            case "LEFT$" or "RIGHT$":
                name.MaxLength = Math.Min(arguments[0].MaxLength, Clamp(arguments[1].Constant, 255));
                break;
            case "MID$":
                name.MaxLength = Math.Min(arguments[0].MaxLength, arguments.Count > 2 ? Clamp(arguments[2].Constant, 255) : 255);
                break;
            case "UCASE$" or "LCASE$" or "LTRIM$" or "RTRIM$":
                name.MaxLength = arguments[0].MaxLength;
                break;
            case "SPACE$" or "STRING$":
                name.MaxLength = Clamp(arguments[0].Constant, 255);
                break;
        }

        if (builtin.ReturnsString) name.Type = BasicType.Text(name.MaxLength);
    }

    private static int Clamp(int? value, int most) => value is { } known ? Math.Clamp(known, 0, most) : most;

    private static bool IsBareRnd(Expr expression) => expression is NameExpr { Args: null, Suffix: '\0', Key: "RND" };

    // ---- recursion ----

    private void FindRecursion()
    {
        foreach (var procedure in _program.Procedures)
        {
            var seen = new HashSet<ProcedureSymbol>();
            var pending = new Stack<ProcedureSymbol>(procedure.Calls);
            while (pending.Count > 0)
            {
                var next = pending.Pop();
                if (next == procedure)
                {
                    procedure.Recursive = true;
                    break;
                }

                if (!seen.Add(next)) continue;
                foreach (var call in next.Calls) pending.Push(call);
            }
        }
    }
}
