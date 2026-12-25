namespace ClassicMacIde.Core.Basic;

/// <summary>Windows, events, properties, SELECT CASE and files.</summary>
public sealed partial class Binder
{
    private readonly Dictionary<string, ControlSymbol> _controls = new(StringComparer.Ordinal);
    private readonly List<ScopeSymbol> _waiting = [];

    /// <summary>The names of a window and its controls become constants: their numbers.</summary>
    private void DeclareWindows(List<Stmt> statements)
    {
        var next = 0;
        foreach (var window in statements.OfType<WindowStmt>())
        {
            window.Id = _program.Windows.Count;
            _program.Windows.Add(window);
            DeclareControl(window.Name, "WINDOW", window.Id, window.Pos);
            if (window.Title is not null) ConstantText(window.Title);
            foreach (var value in window.Frame) ConstantNumber(value, "The position and size of a window are constants.");
            var menu = false;
            foreach (var control in window.Controls)
            {
                control.Id = next++;
                if (control.Kind == "MENU") menu = true;
                else if (control.Kind == "MENUITEM" && !menu) Error(control.Pos, "MENUITEM follows a MENU.");
                else if (control.Kind != "MENUITEM") menu = false;
                if (control.Name is not null) DeclareControl(control.Name, control.Kind, control.Id, control.Pos);
                if (control.Text is not null) ConstantText(control.Text);
                foreach (var value in new[] { control.X, control.Y, control.Width, control.Height, control.Group })
                {
                    if (value is not null) ConstantNumber(value, "The position and size of a control are constants.");
                }
            }
        }

        if (_program.Windows.Count > MaxWindows) Error(_program.Windows[MaxWindows].Pos, $"A program has at most {MaxWindows} windows.");
        var most = _program.Target.SmallMemory ? 32 : 96;
        if (next > most)
        {
            var window = _program.Windows[^1];
            Error(window.Pos, $"{_program.Target.Name} holds at most {most} controls (menus and menu items count too).");
        }
    }

    private const int MaxWindows = 4;

    private void ConstantText(Expr expression)
    {
        Text(expression);
        if (expression.ConstantText is null) Error(expression.Pos, "A constant text is needed here; change it later with .TEXT.");
    }

    private void DeclareControl(string name, string kind, int id, SourcePos pos)
    {
        CheckName(name, pos);
        var key = name.ToUpperInvariant();
        if (_controls.ContainsKey(key) || _program.Main.Constants.ContainsKey(key))
        {
            Error(pos, $"{name} is already in use.");
            return;
        }

        _controls[key] = new ControlSymbol(name, kind, id);
        _program.Main.Constants[key] = new ConstantSymbol(name, BasicType.Integer, id, null, pos);
    }

    /// <summary>The window or control a name stands for, or null after reporting that it is none.</summary>
    private ControlSymbol? Control(NameExpr name)
    {
        if (_controls.TryGetValue(name.Key, out var control))
        {
            name.Constant = control.Id;
            return control;
        }

        Error(name.Pos, _controls.Count == 0
            ? $"{name.Name} is not a window or control: declare it in a WINDOW block."
            : $"{name.Name} is not a window or control.");
        return null;
    }

    private void UsesWindows(SourcePos pos)
    {
        if (!_program.Target.Has("windows")!.Value) Error(pos, $"{_program.Target.Name} has no windows.");
        _program.UsesWindows = true;
    }

    private void BindGui(GuiStmt statement)
    {
        UsesWindows(statement.Pos);
        switch (statement.Keyword)
        {
            case "SHOW":
                if (statement.Args[0] is not NameExpr { Args: null } name || Control(name) is not { Kind: "WINDOW" })
                {
                    Error(statement.Args[0].Pos, "SHOW is followed by the name of a WINDOW.");
                }

                break;
            case "MSGBOX":
                foreach (var argument in statement.Args) Text(argument);
                break;
            case "WAIT" or "DOEVENTS":
                _waiting.Add(_scope);
                break;
        }
    }

    private static readonly Dictionary<string, string[]> EventKinds = new(StringComparer.Ordinal)
    {
        ["CLICK"] = ["BUTTON", "CHECKBOX", "RADIO", "MENUITEM", "LISTBOX"],
        ["CHANGE"] = ["TEXTBOX", "CHECKBOX", "RADIO", "LISTBOX", "SLIDER"],
        ["SELECT"] = ["LISTBOX", "TEXTBOX"],
        ["CLOSE"] = ["WINDOW"],
    };

    private void BindOnEvent(OnEventStmt on)
    {
        UsesWindows(on.Pos);
        if (on.Control is not null && Control(on.Control) is { } control && !EventKinds[on.Event].Contains(control.Kind))
        {
            Error(on.Control.Pos, $"ON {on.Event} works with {string.Join(", ", EventKinds[on.Event])}; {on.Control.Name} is a {control.Kind}.");
        }

        if (on.Interval is not null)
        {
            Numeric(on.Interval);
            if (!_program.Target.Has("timer")!.Value) Error(on.Pos, $"{_program.Target.Name} has no clock, so ON TIMER never happens.");
        }

        if (on.Sub is not null)
        {
            if (!_procedures.TryGetValue(on.Sub.ToUpperInvariant(), out var procedure) || procedure.IsFunction || procedure.Parameters.Count != 0)
            {
                Error(on.Pos, $"An event handler is a SUB without parameters; {on.Sub} is not one.");
            }

            on.Procedure = procedure;
        }
        else
        {
            if (!_scope.IsMain) Error(on.Pos, "ON ... GOSUB belongs in the main program; in a SUB use CALL.");
            Jump(on.Label!);
        }

        on.Handler = _program.Handlers.Count + 1;
        _program.Handlers.Add(on);
    }

    /// <summary>Handlers run from the scope that waits, which matters for recursion and GOSUB.</summary>
    private void CheckWaiting()
    {
        foreach (var scope in _waiting)
        {
            foreach (var handler in _program.Handlers)
            {
                if (handler.Procedure is not null) scope.Procedure?.Calls.Add(handler.Procedure);
                else if (!scope.IsMain)
                {
                    Error(handler.Pos, "A GOSUB handler needs WAIT EVENTS and DOEVENTS in the main program; use CALL with a SUB.");
                    return;
                }
            }
        }
    }

    private sealed record Property(BasicTypeKind Kind, bool Truth, bool Writable, string[]? Controls);

    private static readonly string[] Values = ["SLIDER", "PROGRESS", "LISTBOX", "CHECKBOX", "RADIO", "MENUITEM", "TEXTBOX"];

    private static readonly Dictionary<string, Property> Properties = new(StringComparer.Ordinal)
    {
        ["TEXT"] = new(BasicTypeKind.String, false, true, null),
        ["VALUE"] = new(BasicTypeKind.Integer, false, true, Values),
        ["SELECTED"] = new(BasicTypeKind.Integer, false, true, ["LISTBOX"]),
        ["CHECKED"] = new(BasicTypeKind.Integer, true, true, ["CHECKBOX", "RADIO", "MENUITEM"]),
        ["MIN"] = new(BasicTypeKind.Integer, false, true, ["SLIDER", "PROGRESS"]),
        ["MAX"] = new(BasicTypeKind.Integer, false, true, ["SLIDER", "PROGRESS"]),
        ["ENABLED"] = new(BasicTypeKind.Integer, true, true, null),
        ["VISIBLE"] = new(BasicTypeKind.Integer, true, true, null),
        ["FOCUS"] = new(BasicTypeKind.Integer, true, true, null),
        ["X"] = new(BasicTypeKind.Integer, false, true, null),
        ["Y"] = new(BasicTypeKind.Integer, false, true, null),
        ["WIDTH"] = new(BasicTypeKind.Integer, false, true, null),
        ["HEIGHT"] = new(BasicTypeKind.Integer, false, true, null),
        ["COLOR"] = new(BasicTypeKind.Integer, false, true, null),
        ["BACKCOLOR"] = new(BasicTypeKind.Integer, false, true, null),
        ["COUNT"] = new(BasicTypeKind.Integer, false, false, ["LISTBOX"]),
        ["ITEM$"] = new(BasicTypeKind.String, false, false, ["LISTBOX"]),
        ["ITEM"] = new(BasicTypeKind.String, false, false, ["LISTBOX"]),
    };

    /// <summary>The names a program can write after a control's dot.</summary>
    public static IReadOnlyList<string> PropertyNames { get; } =
        Properties.Keys.Where(name => !name.EndsWith('$')).Append("ADD").Append("CLEAR").ToArray();

    private void BindProperty(PropertyExpr expression, bool assigned)
    {
        UsesWindows(expression.Pos);
        if (expression.Index is not null) Numeric(expression.Index);
        if (Control(expression.Control) is not { } control) return;
        var name = expression.Property == "TEXT$" ? "TEXT" : expression.Property;
        if (!Properties.TryGetValue(name, out var property))
        {
            Error(expression.Pos, $"A control has no property {name}. Known: {string.Join(", ", PropertyNames)}.");
            return;
        }

        if (control.Kind == "WINDOW" && !(name == "TEXT" && assigned))
        {
            Error(expression.Pos, "Of a window only .TEXT (the title) is set.");
        }
        else if (property.Controls is not null && !property.Controls.Contains(control.Kind))
        {
            Error(expression.Pos, $"A {control.Kind} has no .{name}.");
        }
        else if (assigned && !property.Writable)
        {
            Error(expression.Pos, $".{name} can only be read.");
        }

        if (name is "ITEM" or "ITEM$" && expression.Index is null) Error(expression.Pos, "Write list.ITEM(row).");
        expression.Type = property.Kind == BasicTypeKind.String ? BasicType.Text(80) : BasicType.Integer;
        expression.MaxLength = expression.IsString ? 80 : 0;
    }

    private void BindMethod(MethodStmt method)
    {
        UsesWindows(method.Pos);
        if (method.Argument is not null) Text(method.Argument);
        if (Control(method.Control) is { } control && control.Kind != "LISTBOX") Error(method.Pos, $".{method.Method} works with a LISTBOX.");
    }

    // ---- SELECT CASE ----

    private void BindSelect(SelectStmt select)
    {
        var type = Bind(select.Selector);
        foreach (var branch in select.Cases)
        {
            foreach (var test in branch.Tests)
            {
                foreach (var value in new[] { test.Value, test.Upper })
                {
                    if (value is not null && Bind(value).IsString != type.IsString)
                    {
                        Error(value.Pos, $"Type mismatch: {(type.IsString ? "a string" : "a number")} is needed.");
                    }
                }
            }

            BindBody(branch.Body);
        }

        if (select.Else is not null) BindBody(select.Else);
    }

    // ---- files ----

    private void UsesFiles(SourcePos pos)
    {
        if (!_program.Target.Has("files")!.Value)
        {
            Error(pos, $"{_program.Target.Name} has no files here. Files work on {BasicTargets.PlatformsWith("files")}.");
        }

        _program.UsesFiles = true;
    }

    private void Channel(Expr channel)
    {
        UsesFiles(channel.Pos);
        Numeric(channel);
        if (channel.Constant is < 1 or > 4) Error(channel.Pos, "A file number is 1 to 4.");
    }

    private void BindOpen(OpenStmt open)
    {
        Text(open.Name);
        Channel(open.Channel);
    }

    private void BindFile(FileStmt statement)
    {
        UsesFiles(statement.Pos);
        if (statement.Keyword == "KILL") Text(statement.Args[0]);
        else foreach (var channel in statement.Args) Channel(channel);
    }
}
