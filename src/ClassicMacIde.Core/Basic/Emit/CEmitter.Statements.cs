namespace ClassicMacIde.Core.Basic;

public sealed partial class CEmitter
{
    private void Statements(List<Stmt> statements)
    {
        foreach (var statement in statements)
        {
            if (statement is ProcedureStmt or DimStmt or ConstStmt or OptionStmt or DefTypeStmt or DataStmt or WindowStmt) continue;
            if (statement is LabelStmt label)
            {
                if (_function.Scope.Labels.GetValueOrDefault(label.Label) is { Used: true }) Label("L_" + label.Label);
                continue;
            }

            _statement = statement;
            _function.NextNumber = 0;
            _function.NextString = 0;
            var directive = $"#line {statement.Pos.Line} {Literal(_linePath(statement.Pos.File))}";
            if (directive != _function.LastLine)
            {
                _function.Code.Append(directive).Append('\n');
                _function.LastLine = directive;
            }

            Statement(statement);
        }
    }

    private void Block(List<Stmt> statements)
    {
        _function.Indent++;
        _function.LastLine = null;
        // The condition of a following ELSEIF still belongs to the outer statement.
        var outer = _statement;
        Statements(statements);
        _statement = outer;
        _function.Indent--;
    }

    private void Statement(Stmt statement)
    {
        switch (statement)
        {
            case AssignStmt assign:
                Assign(assign);
                break;
            case MidAssignStmt mid:
            {
                Use("str");
                var start = Keep(Value(mid.Start), HasEffect(mid.Count) || HasEffect(mid.Value));
                var count = mid.Count is null ? "255" : Keep(Value(mid.Count), HasEffect(mid.Value));
                var value = Text(mid.Value);
                Line($"rb_mid_set({Reference(mid.Target)}, {start}, {count}, {value}, {Here});");
                break;
            }

            case PrintStmt { Channel: not null } print:
                PrintFile(print);
                break;
            case PrintStmt print:
                Print(print);
                break;
            case InputStmt { Channel: not null } input:
                InputFile(input);
                break;
            case InputStmt input:
                Input(input);
                break;
            case SelectStmt select:
                Select(select);
                break;
            case GuiStmt gui:
                Gui(gui);
                break;
            case OnEventStmt on:
                OnEvent(on);
                break;
            case MethodStmt method:
                Method(method);
                break;
            case PropertyAssignStmt property:
                PropertyAssign(property);
                break;
            case OpenStmt open:
                Open(open);
                break;
            case FileStmt file:
                FileStatement(file);
                break;
            case CallStmt call:
                Line(Call(call.Procedure!, call.Args, null) + ";");
                break;
            case JumpStmt jump:
                if (jump.Gosub) Gosub("L_" + jump.Target.Label);
                else Line($"goto L_{jump.Target.Label};");
                break;
            case ReturnStmt returns:
                Return(returns);
                break;
            case OnStmt on:
            {
                var selector = Value(on.Selector);
                Line($"switch ({selector}) {{");
                for (var i = 0; i < on.Targets.Count; i++)
                {
                    Line($"case {i + 1}:");
                    _function.Indent++;
                    if (on.Gosub) Gosub("L_" + on.Targets[i].Label, breaks: true);
                    else Line($"goto L_{on.Targets[i].Label};");
                    _function.Indent--;
                }

                Line("}");
                break;
            }

            case IfStmt conditional:
                If(conditional, 0);
                break;
            case ForStmt loop:
                For(loop);
                break;
            case LoopStmt loop:
                Loop(loop);
                break;
            case ExitStmt exit:
                if (exit.Kind is ExitKind.Sub or ExitKind.Function)
                {
                    _function.UsesExit = true;
                    Line("goto rb_exit;");
                }
                else
                {
                    Line($"goto rb_done{_function.Stack.Last(item => item.Kind == exit.Kind).Id};");
                    _exited.Add(_function.Stack.Last(item => item.Kind == exit.Kind).Id);
                }

                break;
            case ContinueStmt next:
            {
                var id = next.Kind is { } kind ? _function.Stack.Last(item => item.Kind == kind).Id : _function.Stack[^1].Id;
                _continued.Add(id);
                Line($"goto rb_next{id};");
                break;
            }

            case SwapStmt swap:
                Swap(swap);
                break;
            case EraseStmt erase:
                foreach (var array in erase.Arrays) Line($"memset({array.Variable!.CName}, 0, sizeof({array.Variable.CName}));");
                break;
            case ReadStmt read:
                foreach (var target in read.Targets)
                {
                    _function.NextNumber = 0;
                    var reference = Reference(target);
                    Line(target.Type.Kind switch
                    {
                        BasicTypeKind.String => $"rb_read_text({reference}, {Capacity(target.Variable!)}, {Here});",
                        BasicTypeKind.Byte => $"{reference} = rb_read_byte({Here});",
                        _ => $"{reference} = rb_read_number({Here});",
                    });
                }

                break;
            case RestoreStmt restore:
                if (_program.Data.Count > 0)
                {
                    Line($"rb_restore({(restore.Target is null ? 0 : _function.Scope.Labels[restore.Target.Label].DataIndex)});");
                }

                break;
            case EndStmt end:
                Line(end.Stop ? $"rb_stop({Here});" : "rb_end();");
                break;
            case ConsoleStmt console:
                Console(console);
                break;
            case GraphicsStmt graphics:
                Graphics(graphics);
                break;
        }
    }

    private readonly HashSet<int> _exited = [];
    private readonly HashSet<int> _continued = [];

    private void Gosub(string target, bool breaks = false)
    {
        var id = ++_function.Returns;
        Line($"if (rb_top == {_program.Options.GosubDepth}) rb_error(RB_E_MEMORY, {Here});");
        Line($"rb_gosubs[rb_top++] = {id};");
        Line($"goto {target};");
        _function.Code.Append($"R_{id}: ;\n");
        if (breaks) Line("break;");
    }

    private void Return(ReturnStmt returns)
    {
        if (!HasGosub(_function.Scope.Body))
        {
            Line($"rb_error(RB_E_RETURN, {Here});");
            return;
        }

        Line($"if (rb_top == 0) rb_error(RB_E_RETURN, {Here});");
        if (returns.Target is null)
        {
            _function.UsesReturn = true;
            Line("goto rb_return;");
        }
        else
        {
            Line("--rb_top;");
            Line($"goto L_{returns.Target.Label};");
        }
    }

    private static bool HasGosub(List<Stmt> statements) => statements.Any(statement => statement switch
    {
        JumpStmt jump => jump.Gosub,
        OnStmt on => on.Gosub,
        IfStmt conditional => conditional.Branches.Any(branch => !conditional.Dead.Contains(branch.Body) && HasGosub(branch.Body)) ||
            conditional.Else is not null && !conditional.Dead.Contains(conditional.Else) && HasGosub(conditional.Else),
        ForStmt loop => HasGosub(loop.Body),
        LoopStmt loop => HasGosub(loop.Body),
        SelectStmt select => select.Cases.Any(branch => HasGosub(branch.Body)) || select.Else is not null && HasGosub(select.Else),
        OnEventStmt on => on.Label is not null,
        _ => false,
    });

    private void Assign(AssignStmt assign)
    {
        var target = assign.Target;
        var variable = target.Variable!;
        if (variable.Type.IsString)
        {
            if (assign.Value.ConstantText is { Length: 0 })
            {
                Line($"{Reference(target)}[0] = 0;");
                return;
            }

            Use("str");
            var value = Text(assign.Value);
            var reference = Reference(target);
            Line($"rb_str_set({reference}, {Capacity(variable)}, {value}, {Here});");
            return;
        }

        var number = Keep(Value(assign.Value), target.Args?.Any(HasEffect) ?? false);
        var place = Reference(target);
        Line(variable.Type.Kind == BasicTypeKind.Byte ? $"{place} = (rb_u8)({number});" : $"{place} = {number};");
    }

    private void Print(PrintStmt print)
    {
        Use("print");
        foreach (var item in print.Items)
        {
            _function.NextNumber = 0;
            _function.NextString = 0;
            if (item.Value is NameExpr { Builtin: "TAB" or "SPC" } position)
            {
                Line($"rb_print_{position.Builtin!.ToLowerInvariant()}({Value(position.Args![0])});");
            }
            else if (item.Value is { IsString: true } text)
            {
                var value = Text(text);
                Line($"rcon_write({value});");
            }
            else if (item.Value is not null)
            {
                var value = Value(item.Value);
                Line($"rb_print_number({value});");
            }

            if (item.Separator == ',') Line("rb_print_zone();");
        }

        if (print.Items.Count == 0 || print.Items[^1].Separator == '\0') Line("rcon_put('\\n');");
    }

    private void Input(InputStmt input)
    {
        Use("input");
        var prompt = Literal(input.Prompt);
        if (input.WholeLine)
        {
            var target = input.Targets[0];
            var reference = Reference(target);
            Line($"rb_line_input({prompt}, {reference}, {Capacity(target.Variable!)});");
            return;
        }

        Line("do {");
        _function.Indent++;
        Line($"rb_input_line({prompt}, {(input.Question ? 1 : 0)});");
        foreach (var target in input.Targets)
        {
            _function.NextNumber = 0;
            var reference = Reference(target);
            Line(target.Type.Kind switch
            {
                BasicTypeKind.String => $"rb_input_text({reference}, {Capacity(target.Variable!)});",
                BasicTypeKind.Byte => $"rb_input_byte(&{reference});",
                _ => $"rb_input_number(&{reference});",
            });
        }

        _function.Indent--;
        Line("} while (!rb_input_done());");
    }

    private void If(IfStmt conditional, int index)
    {
        if (index >= conditional.Branches.Count)
        {
            if (conditional.Else is { } other && !conditional.Dead.Contains(other)) Statements(other);
            return;
        }

        var branch = conditional.Branches[index];
        if (conditional.Dead.Contains(branch.Body))
        {
            If(conditional, index + 1);
            return;
        }

        var condition = Condition(branch.Condition);
        Line($"if ({condition}) {{");
        Block(branch.Body);
        var more = conditional.Branches.Skip(index + 1).Any(next => !conditional.Dead.Contains(next.Body)) ||
            conditional.Else is not null && !conditional.Dead.Contains(conditional.Else);
        if (more)
        {
            Line("} else {");
            _function.Indent++;
            _function.LastLine = null;
            _function.NextNumber = 0;
            _function.NextString = 0;
            If(conditional, index + 1);
            _function.Indent--;
        }

        Line("}");
        _function.LastLine = null;
    }

    private void For(ForStmt loop)
    {
        var id = ++_function.Loops;
        var variable = loop.Variable.Variable!;
        var isByte = variable.Type.Kind == BasicTypeKind.Byte;
        var step = loop.Step is null ? 1 : loop.Step.Constant;

        var from = Keep(Value(loop.From), HasEffect(loop.To) || HasEffect(loop.Step));
        var limit = Value(loop.To);
        if (loop.To.Constant is null)
        {
            limit = Hold($"rb_limit{id}", limit);
        }

        string? stepName = null;
        if (step is null)
        {
            stepName = Hold($"rb_step{id}", Value(loop.Step!));
        }

        var reference = Reference(loop.Variable);
        var current = isByte ? $"(rb_i16){reference}" : reference;
        Line(isByte ? $"{reference} = (rb_u8){from};" : $"{reference} = {from};");

        var text = step is { } fixedStep ? Number(fixedStep) : stepName!;
        Label($"rb_top{id}");
        // if/else rather than ?: in all generated C: cc65 has been seen to miscompile chained conditional expressions.
        if (step is > 0) Line($"if ({current} > {limit}) goto rb_done{id};");
        else if (step is < 0) Line($"if ({current} < {limit}) goto rb_done{id};");
        else
        {
            Line($"if ({text} < 0) {{ if ({current} < {limit}) goto rb_done{id}; }}");
            Line($"else if ({current} > {limit}) goto rb_done{id};");
        }

        _function.Stack.Add((ExitKind.For, id));
        Block(loop.Body);
        _function.Stack.RemoveAt(_function.Stack.Count - 1);

        if (_continued.Remove(id)) Label($"rb_next{id}");
        _function.LastLine = null;
        // Stop before the counter would wrap around.
        var highest = isByte ? 255 : 32767;
        if (step is > 0)
        {
            if (loop.To.Constant is not { } end || end > highest - step) Line($"if ({current} > {Number(highest - step.Value)}) goto rb_done{id};");
        }
        else if (step is < 0)
        {
            if (loop.To.Constant is not { } end || end < -32768 - step) Line($"if ({current} < {Number(-32768 - step.Value)}) goto rb_done{id};");
        }
        else
        {
            Line($"if ({text} < 0) {{ if ({current} < (rb_i16)((-32767 - 1) - {text})) goto rb_done{id}; }}");
            Line($"else if ({current} > (rb_i16)(32767 - {text})) goto rb_done{id};");
        }

        Line(isByte ? $"{reference} = (rb_u8)({reference} + {text});" : $"{reference} = RB_ADD({reference}, {text});");
        Line($"goto rb_top{id};");
        _exited.Remove(id);
        Label($"rb_done{id}");
    }

    private string Hold(string name, string value)
    {
        _function.Declarations.Add($"{_function.Storage}rb_i16 {name};");
        Line($"{name} = {value};");
        return name;
    }

    private void Loop(LoopStmt loop)
    {
        var id = ++_function.Loops;
        var kind = loop.IsWhile ? ExitKind.While : ExitKind.Do;
        Label($"rb_top{id}");
        _function.LastLine = null;
        if (loop.Condition is not null && !loop.TestAtEnd)
        {
            var condition = Condition(loop.Condition);
            Line($"if ({(loop.Until ? "" : "!(")}{condition}{(loop.Until ? "" : ")")}) goto rb_done{id};");
            _exited.Add(id);
        }

        _function.Stack.Add((kind, id));
        Block(loop.Body);
        _function.Stack.RemoveAt(_function.Stack.Count - 1);
        if (_continued.Remove(id)) Label($"rb_next{id}");
        _function.LastLine = null;
        _function.NextNumber = 0;
        _function.NextString = 0;
        _statement = loop;
        if (loop.Condition is not null && loop.TestAtEnd)
        {
            var condition = Condition(loop.Condition);
            Line($"if ({(loop.Until ? "!(" : "")}{condition}{(loop.Until ? ")" : "")}) goto rb_top{id};");
        }
        else
        {
            Line($"goto rb_top{id};");
        }

        if (_exited.Remove(id)) Label($"rb_done{id}");
    }

    private void Swap(SwapStmt swap)
    {
        var left = swap.Left.Variable!;
        var a = Reference(swap.Left);
        var b = Reference(swap.Right);
        if (left.Type.IsString)
        {
            Use("str");
            var temporary = NewString(255);
            Line($"rb_str_set({temporary}, 255, {a}, {Here});");
            Line($"rb_str_set({a}, {Capacity(left)}, {b}, {Here});");
            Line($"rb_str_set({b}, {Capacity(swap.Right.Variable!)}, {temporary}, {Here});");
            return;
        }

        var holder = NewNumber();
        Line($"{holder} = {a};");
        Line($"{a} = {b};");
        Line(left.Type.Kind == BasicTypeKind.Byte ? $"{b} = (rb_u8){holder};" : $"{b} = {holder};");
    }

    /// <summary>The graphics statements: one call of the retro_graphics library each.</summary>
    private void Graphics(GraphicsStmt graphics)
    {
        Use("graphics");
        var values = new List<string>();
        for (var i = 0; i < graphics.Args.Count; i++)
        {
            var argument = graphics.Args[i];
            var later = graphics.Args.Skip(i + 1).Any(HasEffect);
            values.Add(argument is null ? ""
                : argument.IsString ? KeepText(Text(argument), argument.MaxLength, later)
                : Keep(Value(argument), later));
        }

        string At0(int index) => values[index];
        string Color(int index) => index < values.Count && values[index] != "" ? $"(unsigned char){values[index]}" : "RCON_KEEP";
        string Checked(string call) => $"if (!{call}) rb_error(RB_E_ILLEGAL, {Here});";
        switch (graphics.Keyword)
        {
            case "SCREEN":
                Line(Checked($"rgfx_screen({At0(0)}, {Color(1)})"));
                break;
            case "SPLIT":
                Line(Checked($"rgfx_split({At0(0)})"));
                break;
            case "PSET":
                Line($"rgfx_pset({At0(0)}, {At0(1)}, {Color(2)});");
                break;
            case "PRESET":
                Line($"rgfx_preset({At0(0)}, {At0(1)});");
                break;
            case "LINE":
                var shape = graphics.Shape switch { "B" => "box", "BF" => "bar", _ => "line" };
                Line($"rgfx_{shape}({At0(0)}, {At0(1)}, {At0(2)}, {At0(3)}, {Color(4)});");
                break;
            case "CIRCLE":
                Line($"rgfx_circle({At0(0)}, {At0(1)}, {At0(2)}, {Color(3)});");
                break;
            case "DRAWTEXT":
                Line(Checked($"rgfx_text({At0(0)}, {At0(1)}, {At0(2)}, {Color(3)})"));
                break;
        }
    }

    private void Console(ConsoleStmt console)
    {
        var args = console.Args;
        var values = new List<string>();
        for (var i = 0; i < args.Count; i++)
        {
            values.Add(args[i] is null || args[i] is NameExpr { Builtin: "TIMER" } && console.Keyword == "RANDOMIZE"
                ? ""
                : Keep(Value(args[i]!), args.Skip(i + 1).Any(HasEffect)));
        }

        string Argument(int index) => index < values.Count ? values[index] : "";
        switch (console.Keyword)
        {
            case "CLS":
                if (_program.GraphicsAt is not null)
                {
                    Use("graphics");
                    Line($"rgfx_cls({(values.Count == 0 ? "0" : $"(unsigned char){Argument(0)}")});");
                    break;
                }

                Line("rcon_clear();");
                break;
            case "BEEP":
                Line("rcon_beep();");
                break;
            case "LOCATE":
                Line($"rb_locate({(Argument(0) == "" ? "0" : Argument(0))}, {(Argument(1) == "" ? "0" : Argument(1))});");
                break;
            case "COLOR":
                Line($"rcon_color({(Argument(0) == "" ? "RCON_KEEP" : $"(unsigned char){Argument(0)}")}, " +
                     $"{(Argument(1) == "" ? "RCON_KEEP" : $"(unsigned char){Argument(1)}")});");
                break;
            case "SLEEP":
                if (values.Count == 0)
                {
                    Use("keys");
                    Line("rcon_wait_key();");
                }
                else
                {
                    Use("time");
                    Line($"rcon_sleep({Argument(0)});");
                }

                break;
            case "RANDOMIZE":
                Use("random");
                Line(Argument(0) == "" ? "rrnd_seed(rcon_entropy());" : $"rrnd_seed((unsigned int){Argument(0)});");
                break;
        }
    }
}
