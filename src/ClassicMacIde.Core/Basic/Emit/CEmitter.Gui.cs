namespace ClassicMacIde.Core.Basic;

/// <summary>Windows, events, properties, SELECT CASE and files.</summary>
public sealed partial class CEmitter
{
    private static readonly Dictionary<string, string> ControlKinds = new(StringComparer.Ordinal)
    {
        ["LABEL"] = "RWIN_LABEL", ["BUTTON"] = "RWIN_BUTTON", ["CHECKBOX"] = "RWIN_CHECKBOX", ["RADIO"] = "RWIN_RADIO",
        ["TEXTBOX"] = "RWIN_TEXTBOX", ["LISTBOX"] = "RWIN_LISTBOX", ["SLIDER"] = "RWIN_SLIDER",
        ["PROGRESS"] = "RWIN_PROGRESS", ["PANEL"] = "RWIN_PANEL", ["MENU"] = "RWIN_MENU", ["MENUITEM"] = "RWIN_MENUITEM",
    };

    /// <summary>The declarations of the WINDOW blocks, run before the program's first statement.</summary>
    private IEnumerable<string> WindowDeclarations()
    {
        yield return "rb_window_start();";
        foreach (var window in _program.Windows)
        {
            string Frame(int i, int fallback) => Number(i < window.Frame.Count ? window.Frame[i].Constant ?? fallback : fallback);
            var title = window.Title?.ConstantText ?? window.Name;
            yield return $"rwin_window({window.Id}, {Literal(title)}, {Frame(0, 0)}, {Frame(1, 0)}, {Frame(2, 0)}, {Frame(3, 0)});";
            foreach (var control in window.Controls)
            {
                string Value(Expr? expression) => Number(expression?.Constant ?? 0);
                yield return $"rwin_add({window.Id}, {control.Id}, {ControlKinds[control.Kind]}, {Literal(control.Text?.ConstantText ?? "")}, " +
                             $"{Value(control.X)}, {Value(control.Y)}, {Value(control.Width)}, {Value(control.Height)});";
                if (control.Group is not null) yield return $"rwin_set({control.Id}, RWIN_P_MAX, {Value(control.Group)});";
            }
        }
    }

    private void Gui(GuiStmt statement)
    {
        switch (statement.Keyword)
        {
            case "SHOW":
                Line($"rwin_show({Value(statement.Args[0])});");
                break;
            case "HIDE":
                Line("rwin_hide();");
                break;
            case "QUIT":
                Line("rwin_quit();");
                break;
            case "MSGBOX":
            {
                var text = KeepText(Text(statement.Args[0]), statement.Args[0].MaxLength, statement.Args.Skip(1).Any(HasEffect));
                var title = statement.Args.Count > 1 ? Text(statement.Args[1]) : "\"\"";
                Line($"rwin_message({title}, {text});");
                break;
            }

            default:
                Events(statement.Keyword == "WAIT");
                break;
        }
    }

    /// <summary>WAIT EVENTS runs handlers until QUIT or the window closes; DOEVENTS runs the pending ones.</summary>
    private void Events(bool wait)
    {
        var id = ++_function.Loops;
        Label($"rb_top{id}");
        _function.LastLine = null;
        var handler = NewNumber();
        Line($"{handler} = rb_window_next({(wait ? 1 : 0)});");
        Line(wait ? $"if ({handler} >= 0) {{" : $"if ({handler} == -1) rb_end();");
        if (!wait) Line($"if ({handler} >= 0) {{");
        _function.Indent++;
        Line($"switch ({handler}) {{");
        foreach (var on in _program.Handlers)
        {
            if (on.Label is not null && !_function.Scope.IsMain) continue;
            Line($"case {on.Handler}:");
            _function.Indent++;
            if (on.Procedure is not null) Line($"{on.Procedure.CName}();");
            else Gosub("L_" + on.Label!.Label);
            Line("break;");
            _function.Indent--;
        }

        Line("}");
        Line($"goto rb_top{id};");
        _function.Indent--;
        Line("}");
    }

    private void OnEvent(OnEventStmt on)
    {
        switch (on.Event)
        {
            case "TIMER":
                var seconds = Value(on.Interval!);
                Line($"rwin_on(RWIN_TIMER, -1, {on.Handler});");
                Line($"rwin_timer((unsigned int){seconds});");
                break;
            case "KEY":
                Line($"rwin_on(RWIN_KEY, -1, {on.Handler});");
                break;
            default:
                var control = on.Control is null ? "-1" : Number(on.Control.Constant ?? 0);
                Line($"rwin_on(RWIN_{on.Event}, {control}, {on.Handler});");
                break;
        }
    }

    private void Method(MethodStmt method)
    {
        var id = method.Control.Constant ?? 0;
        if (method.Method == "CLEAR") Line($"rwin_clear_items({id});");
        else Line($"rwin_add_item({id}, {Text(method.Argument!)});");
    }

    private static string PropertyId(string name) => name switch
    {
        "CHECKED" or "SELECTED" => "RWIN_P_VALUE",
        _ => "RWIN_P_" + name,
    };

    private void PropertyAssign(PropertyAssignStmt assign)
    {
        var target = assign.Target;
        var id = target.Control.Constant ?? 0;
        if (target.Property is "TEXT" or "TEXT$")
        {
            var value = Text(assign.Value);
            var isWindow = _program.Windows.Any(window => window.Name.Equals(target.Control.Name, StringComparison.OrdinalIgnoreCase));
            Line(isWindow ? $"rwin_set_title({id}, {value});" : $"rwin_set_text({id}, {value});");
            return;
        }

        var number = Value(assign.Value);
        if (target.Property is "CHECKED" or "ENABLED" or "VISIBLE" or "FOCUS") number = $"({number}) != 0";
        Line($"rwin_set({id}, {PropertyId(target.Property)}, {number});");
    }

    private string PropertyValue(PropertyExpr property)
    {
        var id = property.Control.Constant ?? 0;
        var get = $"rwin_get({id}, {PropertyId(property.Property)})";
        return property.Property is "CHECKED" or "ENABLED" or "VISIBLE" or "FOCUS" ? $"rb_truth({get})" : $"(rb_i16){get}";
    }

    private string PropertyText(PropertyExpr property)
    {
        var id = property.Control.Constant ?? 0;
        if (property.Property is "ITEM" or "ITEM$") return $"rwin_item({id}, {Value(property.Index!)})";
        return $"rwin_text({id})";
    }

    // ---- SELECT CASE ----

    private void Select(SelectStmt select)
    {
        var id = ++_function.Loops;
        var isString = select.Selector.IsString;
        string selector;
        if (isString)
        {
            Use("str");
            var capacity = Math.Clamp(select.Selector.MaxLength, 1, 255);
            selector = "rb_sel" + id;
            _function.Declarations.Add($"{_function.Storage}char {selector}[{capacity + 1}];");
            Line($"rb_str_set({selector}, {capacity}, {Text(select.Selector)}, {Here});");
        }
        else
        {
            selector = Hold("rb_sel" + id, Value(select.Selector));
        }

        Case(select, 0, selector);
    }

    private void Case(SelectStmt select, int index, string selector)
    {
        if (index >= select.Cases.Count)
        {
            if (select.Else is { } other) Statements(other);
            return;
        }

        var branch = select.Cases[index];
        var matched = "rb_m" + _function.Matches++;
        _function.Declarations.Add($"{_function.Storage}rb_u8 {matched};");
        Line($"{matched} = 0;");
        // Each test is made only while none has matched, so calls in later tests are not made early.
        foreach (var test in branch.Tests)
        {
            Line($"if (!{matched}) {{");
            _function.Indent++;
            _function.NextNumber = 0;
            _function.NextString = 0;
            var op = test.Comparison switch { null => "==", "=" => "==", "<>" => "!=", var other => other };
            if (select.Selector.IsString)
            {
                var value = Text(test.Value);
                if (test.Upper is null)
                {
                    Line($"{matched} = strcmp({selector}, {value}) {op} 0;");
                }
                else
                {
                    var low = KeepText(value, test.Value.MaxLength, HasEffect(test.Upper));
                    var high = Text(test.Upper);
                    Line($"{matched} = strcmp({selector}, {low}) >= 0 && strcmp({selector}, {high}) <= 0;");
                }
            }
            else
            {
                var value = Keep(Value(test.Value), HasEffect(test.Upper));
                Line(test.Upper is null
                    ? $"{matched} = {selector} {op} {value};"
                    : $"{matched} = {selector} >= {value} && {selector} <= {Value(test.Upper)};");
            }

            _function.Indent--;
            Line("}");
        }

        Line($"if ({matched}) {{");
        Block(branch.Body);
        if (index + 1 < select.Cases.Count || select.Else is not null)
        {
            Line("} else {");
            _function.Indent++;
            _function.LastLine = null;
            _function.NextNumber = 0;
            _function.NextString = 0;
            Case(select, index + 1, selector);
            _function.Indent--;
        }

        Line("}");
        _function.LastLine = null;
    }

    // ---- files ----

    private void Open(OpenStmt open)
    {
        Use("file");
        var name = KeepText(Text(open.Name), open.Name.MaxLength, HasEffect(open.Channel));
        var channel = Value(open.Channel);
        Line($"rb_file_open({channel}, {name}, {(int)open.Mode}, {Here});");
    }

    private void FileStatement(FileStmt statement)
    {
        Use("file");
        if (statement.Keyword == "KILL")
        {
            Line($"rb_file_kill({Text(statement.Args[0])}, {Here});");
        }
        else if (statement.Args.Count == 0)
        {
            Line("rfile_close_all();");
        }
        else
        {
            foreach (var channel in statement.Args) Line($"rfile_close({Value(channel)});");
        }
    }

    private void PrintFile(PrintStmt print)
    {
        Use("file");
        var channel = Keep(Value(print.Channel!), print.Items.Any(item => HasEffect(item.Value)));
        foreach (var item in print.Items)
        {
            _function.NextNumber = 0;
            _function.NextString = 0;
            if (item.Value is { IsString: true } text)
            {
                var value = Text(text);
                Line($"rb_file_{(print.Write ? "quoted" : "text")}({channel}, {value}, {Here});");
            }
            else if (item.Value is not null)
            {
                var value = Value(item.Value);
                Line($"rb_file_number({channel}, {value}, {Here});");
            }

            if (print.Write && item.Separator != '\0') Line($"rb_file_text({channel}, \",\", {Here});");
            else if (item.Separator == ',') Line($"rb_file_zone({channel}, {Here});");
        }

        if (print.Write || print.Items.Count == 0 || print.Items[^1].Separator == '\0') Line($"rb_file_newline({channel}, {Here});");
    }

    private void InputFile(InputStmt input)
    {
        Use("file");
        var channel = Keep(Value(input.Channel!), input.Targets.Any(target => target.Args?.Any(HasEffect) ?? false));
        foreach (var target in input.Targets)
        {
            _function.NextNumber = 0;
            var reference = Reference(target);
            if (input.WholeLine) Line($"rb_file_line({channel}, {reference}, {Capacity(target.Variable!)}, {Here});");
            else if (target.Type.IsString) Line($"rb_file_item({channel}, {reference}, {Capacity(target.Variable!)}, {Here});");
            else if (target.Type.Kind == BasicTypeKind.Byte) Line($"{reference} = (rb_u8)rb_file_read_number({channel}, {Here});");
            else Line($"{reference} = rb_file_read_number({channel}, {Here});");
        }
    }
}
