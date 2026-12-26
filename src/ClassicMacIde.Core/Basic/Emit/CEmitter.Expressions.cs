namespace ClassicMacIde.Core.Basic;

public sealed partial class CEmitter
{
    // ---- variables ----

    /// <summary>The C expression of a variable or an array element; index checks are part of it.</summary>
    private string Reference(NameExpr name)
    {
        var variable = name.Variable!;
        if (variable.IsArray)
        {
            var parts = new List<string>();
            var indexes = name.Args!;
            for (var i = 0; i < indexes.Count; i++)
            {
                var (lower, count) = variable.Dimensions![i];
                var stride = variable.Dimensions!.Skip(i + 1).Aggregate(1, (total, d) => total * d.Count);
                string part;
                if (indexes[i].Constant is { } constant)
                {
                    part = (constant - lower).ToString();
                }
                else
                {
                    var value = Keep(Value(indexes[i]), indexes.Skip(i + 1).Any(HasEffect));
                    part = _program.Options.Checks
                        ? $"rb_index({value}, {Number(lower)}, {count}, {Here})"
                        : $"(rb_u16)({value} - {Number(lower)})";
                }

                parts.Add(stride == 1 ? part : $"{part} * {stride}u");
            }

            return $"{variable.CName}[{string.Join(" + ", parts)}]";
        }

        return variable.Storage == VariableStorage.Parameter && variable.ByReference && !variable.Type.IsString
            ? $"(*{variable.CName})"
            : variable.CName;
    }

    private static string Capacity(VariableSymbol variable) =>
        variable.Storage == VariableStorage.Parameter && variable.ByReference && variable.Type.IsString
            ? variable.CName + "_cap"
            : variable.Capacity.ToString();

    // ---- conditions ----

    private static bool IsBoolean(Expr expression) => expression switch
    {
        BinaryExpr { Op: "=" or "<>" or "<" or ">" or "<=" or ">=" } => true,
        BinaryExpr { Op: "AND" or "OR" } binary => IsBoolean(binary.Left) && IsBoolean(binary.Right),
        UnaryExpr { Op: "NOT" } unary => IsBoolean(unary.Operand),
        ParenExpr paren => IsBoolean(paren.Inner),
        NameExpr name => name.Builtin is "HAS" or "PLATFORM",
        _ => false,
    };

    private string Condition(Expr expression)
    {
        if (expression.Constant is { } constant) return constant != 0 ? "1" : "0";
        switch (expression)
        {
            case ParenExpr paren:
                return Condition(paren.Inner);
            case UnaryExpr { Op: "NOT" } unary when IsBoolean(unary.Operand):
                return $"!({Condition(unary.Operand)})";
            case BinaryExpr { Op: "AND" or "OR" } binary when IsBoolean(binary) && !HasEffect(binary.Right):
            {
                var left = Condition(binary.Left);
                var right = Condition(binary.Right);
                return $"({left}) {(binary.Op == "AND" ? "&&" : "||")} ({right})";
            }

            case BinaryExpr { Op: "=" or "<>" or "<" or ">" or "<=" or ">=" } binary:
                return Comparison(binary);
            default:
                return $"{Value(expression)} != 0";
        }
    }

    private string Comparison(BinaryExpr binary)
    {
        var op = binary.Op switch { "=" => "==", "<>" => "!=", _ => binary.Op };
        if (binary.Left.IsString)
        {
            Use("str");
            var a = KeepText(Text(binary.Left), binary.Left.MaxLength, HasEffect(binary.Right));
            var b = Text(binary.Right);
            return $"strcmp({a}, {b}) {op} 0";
        }

        var left = Keep(Value(binary.Left), HasEffect(binary.Right));
        var right = Value(binary.Right);
        return $"{left} {op} {right}";
    }

    // ---- numbers ----

    /// <summary>A C expression with the value of a numeric BASIC expression; what must run first is written out.</summary>
    private string Value(Expr expression)
    {
        if (expression.Constant is { } constant) return Number(constant);
        switch (expression)
        {
            case ParenExpr paren:
                return Value(paren.Inner);
            case UnaryExpr unary:
            {
                var operand = Value(unary.Operand);
                return unary.Op == "-" ? $"RB_NEG({operand})" : $"RB_NOT({operand})";
            }

            case BinaryExpr binary:
                return Binary(binary);
            case PropertyExpr property:
                return PropertyValue(property);
            case NameExpr name:
                if (name.Builtin is not null) return NumberBuiltin(name);
                if (name.Function is not null)
                {
                    var call = Call(name.Function, name.Args ?? [], null);
                    var result = NewNumber();
                    Line($"{result} = {call};");
                    return result;
                }

                var reference = Reference(name);
                return name.Type.Kind == BasicTypeKind.Byte ? $"(rb_i16){reference}" : reference;
            default:
                throw new InvalidOperationException("Not a number: " + expression.GetType().Name);
        }
    }

    private string Binary(BinaryExpr binary)
    {
        // A comparison as a value is -1 or 0, made by a function: cc65 has miscompiled chained ?: and Z88DK has given
        // 1 for -(a == b).
        if (binary.Op is "=" or "<>" or "<" or ">" or "<=" or ">=") return $"rb_truth({Comparison(binary)})";
        var left = Keep(Value(binary.Left), HasEffect(binary.Right));
        var right = Value(binary.Right);
        var divisor = binary.Right.Constant;
        return binary.Op switch
        {
            "+" => $"RB_ADD({left}, {right})",
            "-" => $"RB_SUB({left}, {right})",
            "*" => $"RB_MUL({left}, {right})",
            "/" or "\\" => divisor is not null and not 0 and not -1 ? $"RB_DIVC({left}, {right})" : $"rb_div({left}, {right}, {Here})",
            "MOD" => divisor is not null and not 0 and not -1 ? $"RB_MODC({left}, {right})" : $"rb_mod({left}, {right}, {Here})",
            "AND" => $"RB_AND({left}, {right})",
            "OR" => $"RB_OR({left}, {right})",
            "XOR" => $"RB_XOR({left}, {right})",
            "SHL" => divisor is >= 0 and < 16 ? $"RB_SHL({left}, {right})" : $"rb_shl({left}, {right})",
            "SHR" => divisor is >= 0 and < 16 ? $"RB_SHR({left}, {right})" : $"rb_shr({left}, {right})",
            _ => throw new InvalidOperationException("Unknown operator " + binary.Op),
        };
    }

    private string NumberBuiltin(NameExpr name)
    {
        var args = name.Args ?? [];
        // Numeric arguments, each evaluated before anything a later argument changes.
        string Argument(int index) => Keep(Value(args[index]), args.Skip(index + 1).Any(HasEffect));

        switch (name.Builtin)
        {
            case "ABS":
                return $"rb_abs({Argument(0)})";
            case "SGN":
                return $"rb_sgn({Argument(0)})";
            case "INT" or "FIX" or "CINT":
                return Argument(0);
            case "MIN" or "MAX":
            {
                var a = Argument(0);
                var b = Argument(1);
                return $"rb_{name.Builtin.ToLowerInvariant()}({a}, {b})";
            }

            case "SQR":
                Use("math");
                return $"rb_sqr({Argument(0)}, {Here})";
            case "RND":
            {
                Use("random");
                var limit = Argument(0);
                var result = NewNumber();
                Line($"{result} = rrnd_below({limit});");
                return result;
            }

            case "LEN":
                return $"(rb_i16)strlen({Text(args[0])})";
            case "ASC":
                Use("str");
                return $"rb_asc({Text(args[0])}, {Here})";
            case "VAL":
                Use("str");
                return $"rb_val({Text(args[0])})";
            case "INSTR":
            {
                Use("str");
                var offset = args.Count == 3 ? 1 : 0;
                var start = offset == 1 ? Keep(Value(args[0]), HasEffect(args[1]) || HasEffect(args[2])) : "1";
                var text = KeepText(Text(args[offset]), args[offset].MaxLength, HasEffect(args[offset + 1]));
                return $"rb_instr({start}, {text}, {Text(args[offset + 1])}, {Here})";
            }

            case "TIMER":
                Use("time");
                return "(rb_i16)(rcon_seconds() & 0x7FFF)";
            case "POINT":
                Use("graphics");
                return $"(rb_i16)rgfx_point({Argument(0)}, {Argument(1)})";
            case "CSRLIN":
                return "(rb_i16)(rcon_row() + 1)";
            case "POS":
                return "(rb_i16)(rcon_column() + 1)";
            case "SENDER":
                return "rb_sender";
            case "KEYCODE":
                return "rb_keycode";
            case "CONFIRM":
            {
                var question = KeepText(Text(args[0]), args[0].MaxLength, args.Skip(1).Any(HasEffect));
                var result = NewNumber();
                Line($"{result} = rb_truth(rwin_confirm({(args.Count > 1 ? Text(args[1]) : "\"\"")}, {question}));");
                return result;
            }

            case "EOF":
                Use("file");
                return $"rb_file_eof({Argument(0)}, {Here})";
            case "FILEEXISTS":
                Use("file");
                return $"rb_truth(rfile_exists({Text(args[0])}))";
            default:
                throw new InvalidOperationException("Unknown built-in " + name.Builtin);
        }
    }

    // ---- strings ----

    /// <summary>A C pointer to the characters of a string expression.</summary>
    private string Text(Expr expression)
    {
        if (expression.ConstantText is { } constant) return Literal(constant);
        switch (expression)
        {
            case ParenExpr paren:
                return Text(paren.Inner);
            case BinaryExpr binary:
            {
                Use("str");
                var operands = new List<Expr>();
                Flatten(binary, operands);
                var parts = new List<string>();
                for (var i = 0; i < operands.Count; i++)
                {
                    parts.Add(KeepText(Text(operands[i]), operands[i].MaxLength, operands.Skip(i + 1).Any(HasEffect)));
                }

                var capacity = Math.Clamp(binary.MaxLength, 1, 255);
                var result = NewString(capacity);
                Line($"rb_str_set({result}, {capacity}, {parts[0]}, {Here});");
                foreach (var part in parts.Skip(1)) Line($"rb_str_append({result}, {capacity}, {part}, {Here});");
                return result;
            }

            case PropertyExpr property:
                return PropertyText(property);
            case NameExpr name when name.Builtin is not null:
                return TextBuiltin(name);
            case NameExpr name when name.Function is not null:
            {
                var result = NewString(name.Function.ReturnType.Capacity);
                Line(Call(name.Function, name.Args ?? [], result) + ";");
                return result;
            }

            case NameExpr name:
                return Reference(name);
            default:
                throw new InvalidOperationException("Not a string: " + expression.GetType().Name);
        }
    }

    private static void Flatten(Expr expression, List<Expr> operands)
    {
        while (expression is ParenExpr paren) expression = paren.Inner;
        if (expression is BinaryExpr { Op: "+" } binary && binary.ConstantText is null)
        {
            Flatten(binary.Left, operands);
            Flatten(binary.Right, operands);
        }
        else
        {
            operands.Add(expression);
        }
    }

    private string TextBuiltin(NameExpr name)
    {
        Use("str");
        var args = name.Args ?? [];
        var capacity = Math.Clamp(name.MaxLength, 1, 255);
        var values = new List<string>();
        for (var i = 0; i < args.Count; i++)
        {
            var later = args.Skip(i + 1).Any(HasEffect);
            values.Add(args[i].IsString ? KeepText(Text(args[i]), args[i].MaxLength, later) : Keep(Value(args[i]), later));
        }

        var result = NewString(capacity);
        var call = name.Builtin switch
        {
            "CHR$" => $"rb_chr({result}, {values[0]}, {Here})",
            "STR$" => $"rb_str_number({result}, {values[0]})",
            "HEX$" => $"rb_hex({result}, {values[0]})",
            "LEFT$" => $"rb_left({result}, {capacity}, {values[0]}, {values[1]}, {Here})",
            "RIGHT$" => $"rb_right({result}, {capacity}, {values[0]}, {values[1]}, {Here})",
            "MID$" => $"rb_mid({result}, {capacity}, {values[0]}, {values[1]}, {(values.Count > 2 ? values[2] : "255")}, {Here})",
            "UCASE$" => $"rb_ucase({result}, {values[0]})",
            "LCASE$" => $"rb_lcase({result}, {values[0]})",
            "LTRIM$" => $"rb_ltrim({result}, {values[0]})",
            "RTRIM$" => $"rb_rtrim({result}, {values[0]})",
            "SPACE$" => $"rb_repeat({result}, {capacity}, {values[0]}, ' ', {Here})",
            "STRING$" => args[1].IsString
                ? $"rb_repeat({result}, {capacity}, {values[0]}, rb_asc({values[1]}, {Here}), {Here})"
                : $"rb_repeat({result}, {capacity}, {values[0]}, {values[1]}, {Here})",
            "INKEY$" => $"rb_inkey({result})",
            "INPUTBOX$" => $"rb_window_input({result}, {capacity}, {values[0]}, {(values.Count > 1 ? values[1] : "\"\"")}, {(values.Count > 2 ? values[2] : "\"\"")})",
            "INPUT$" => $"rb_keys({result}, {capacity}, {values[0]}, {Here})",
            _ => throw new InvalidOperationException("Unknown built-in " + name.Builtin),
        };
        if (name.Builtin is "INKEY$" or "INPUT$") Use("input");
        Line(call + ";");
        return result;
    }

    // ---- calls ----

    /// <summary>The C call of a procedure; arguments are evaluated from left to right.</summary>
    private string Call(ProcedureSymbol procedure, List<Expr> arguments, string? resultBuffer)
    {
        var values = new List<string>();
        if (resultBuffer is not null) values.Add(resultBuffer);
        for (var i = 0; i < arguments.Count; i++)
        {
            var parameter = procedure.Parameters[i];
            var argument = arguments[i];
            var later = arguments.Skip(i + 1).Any(HasEffect);
            var variable = argument is NameExpr { Builtin: null, Function: null, Variable: { } found } ? found : null;
            if (parameter.Type.IsString)
            {
                if (!parameter.ByReference)
                {
                    values.Add(KeepText(Text(argument), argument.MaxLength, later));
                }
                else if (variable is not null)
                {
                    values.Add(Reference((NameExpr)argument));
                    values.Add(Capacity(variable));
                }
                else
                {
                    Use("str");
                    var text = Text(argument);
                    var copy = NewString(parameter.Capacity);
                    Line($"rb_str_set({copy}, {parameter.Capacity}, {text}, {Here});");
                    values.Add(copy);
                    values.Add(parameter.Capacity.ToString());
                }
            }
            else if (!parameter.ByReference)
            {
                var value = Value(argument);
                value = Keep(value, later);
                values.Add(parameter.Type.Kind == BasicTypeKind.Byte ? $"(rb_u8){value}" : value);
            }
            else if (variable is not null)
            {
                values.Add("&" + Reference((NameExpr)argument));
            }
            else
            {
                var value = Value(argument);
                if (parameter.Type.Kind == BasicTypeKind.Byte)
                {
                    var holder = NewByte();
                    Line($"{holder} = (rb_u8){value};");
                    values.Add("&" + holder);
                }
                else
                {
                    var holder = NewNumber();
                    Line($"{holder} = {value};");
                    values.Add("&" + holder);
                }
            }
        }

        return $"{procedure.CName}({string.Join(", ", values)})";
    }

    private string NewByte()
    {
        var name = "rb_b" + _function.Bytes++;
        _function.Declarations.Add($"{_function.Storage}rb_u8 {name};");
        return name;
    }
}
