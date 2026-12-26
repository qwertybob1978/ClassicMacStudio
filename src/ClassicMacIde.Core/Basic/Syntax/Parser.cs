namespace ClassicMacIde.Core.Basic;

/// <summary>A recursive descent parser over preprocessed tokens. It recovers at the end of a line and never throws.</summary>
public sealed class Parser
{
    private static readonly HashSet<string> ReservedWords = new(StringComparer.Ordinal)
    {
        "AND", "AS", "BEEP", "BYTE", "BYVAL", "CALL", "CASE", "CLS", "COLOR", "CONST", "CONTINUE", "DATA", "DECLARE",
        "DEFBYT", "DEFINT", "DEFSTR", "DIM", "DO", "ELSE", "ELSEIF", "END", "ENUM", "ERASE", "EXIT", "FOR", "FUNCTION",
        "GOSUB", "GOTO", "IF", "INPUT", "INTEGER", "LET", "LOCATE", "LONG", "LOOP", "MOD", "NEXT", "NOT", "ON",
        "OPTION", "OR", "PRINT", "RANDOMIZE", "READ", "REM", "RESTORE", "RETURN", "SELECT", "SHARED", "SHL", "SHR",
        "SINGLE", "SLEEP", "STATIC", "STEP", "STOP", "STRING", "SUB", "SWAP", "THEN", "TO", "TYPE", "UNTIL", "WEND",
        "WHILE", "XOR",
    };

    /// <summary>Statements of the dialect that a later release delivers, with the message the user gets now.</summary>
    private static readonly Dictionary<string, string> Planned = BuildPlanned();

    private readonly IReadOnlyList<Token> _tokens;
    private readonly DiagnosticBag _diagnostics;
    private int _index;

    private Parser(IReadOnlyList<Token> tokens, DiagnosticBag diagnostics)
    {
        _tokens = tokens;
        _diagnostics = diagnostics;
    }

    public static IReadOnlyCollection<string> Reserved => ReservedWords;

    public static List<Stmt> Parse(IReadOnlyList<Token> tokens, DiagnosticBag diagnostics)
    {
        var parser = new Parser(tokens, diagnostics);
        parser.CollectProcedureNames();
        var statements = new List<Stmt>();
        while (parser._index < parser._tokens.Count)
        {
            var before = parser._index;
            var end = parser.ParseBlock(statements, topLevel: true);
            if (end is not null)
            {
                diagnostics.Error(parser.Current.Pos, $"{end} without a matching opening statement.");
                parser.SkipLine();
            }

            if (parser._index == before) parser._index++;
        }

        return statements;
    }

    /// <summary>The program's own SUB and FUNCTION names, which win over statements planned for a later release.</summary>
    private readonly HashSet<string> _procedures = new(StringComparer.OrdinalIgnoreCase);

    private void CollectProcedureNames()
    {
        for (var i = 0; i + 1 < _tokens.Count; i++)
        {
            if ((_tokens[i].Is("SUB") || _tokens[i].Is("FUNCTION")) && _tokens[i + 1].Kind == TokenKind.Identifier)
            {
                _procedures.Add(_tokens[i + 1].Text);
            }
        }
    }

    private static Dictionary<string, string> BuildPlanned()
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        void Add(string phase, params string[] words)
        {
            foreach (var word in words) result[word] = $"{word} is not available yet in RetroBASIC (planned: {phase}).";
        }

        Add("graphics and games", "PAINT", "TILE", "TILES", "SPRITE", "PRESENT",
            "SOUND", "PLAY", "MUSIC", "SFX", "LEVEL", "WAIT");
        Add("applications", "TYPE", "GET", "PUT", "SEEK", "NAME", "LPRINT", "RESUME", "ERROR", "ENUM");
        Add("hardware access", "PEEK", "POKE", "PEEKW", "POKEW", "INP", "OUT", "MOUSE", "DEFSNG", "DEFLNG");
        Add("form designer", "FORM");
        Add("platform libraries", "IMPORT");
        return result;
    }

    private Token Current => _index < _tokens.Count ? _tokens[_index] : _tokens.Count > 0
        ? _tokens[^1]
        : new Token(TokenKind.EndOfLine, "", new SourcePos("", 1, 1, 1));

    private Token Peek(int offset) => _index + offset < _tokens.Count ? _tokens[_index + offset] : Current;

    private bool AtEndOfLine => _index >= _tokens.Count || Current.Kind == TokenKind.EndOfLine;

    private bool AtEndOfStatement => AtEndOfLine || Current.IsSymbol(":");

    private Token Next()
    {
        var token = Current;
        if (_index < _tokens.Count) _index++;
        return token;
    }

    private bool TryKeyword(string keyword)
    {
        if (!Current.Is(keyword)) return false;
        _index++;
        return true;
    }

    private bool TrySymbol(string symbol)
    {
        if (!Current.IsSymbol(symbol)) return false;
        _index++;
        return true;
    }

    private void Expect(string symbol)
    {
        if (!TrySymbol(symbol)) Fail($"Expected '{symbol}'.");
    }

    private void ExpectKeyword(string keyword)
    {
        if (!TryKeyword(keyword)) Fail($"Expected {keyword}.");
    }

    private sealed class SyntaxError : Exception;

    private void Fail(string message)
    {
        _diagnostics.Error(Current.Pos, message);
        throw new SyntaxError();
    }

    private void SkipLine()
    {
        while (_index < _tokens.Count && Current.Kind != TokenKind.EndOfLine) _index++;
        if (_index < _tokens.Count) _index++;
    }

    /// <summary>What closes a block at the current position, or null.</summary>
    private string? Terminator()
    {
        if (Current.Kind != TokenKind.Identifier || Current.Suffix != '\0') return null;
        switch (Current.Upper)
        {
            case "NEXT": return "NEXT";
            case "WEND": return "WEND";
            case "LOOP": return "LOOP";
            case "ELSE": return "ELSE";
            case "ELSEIF": return "ELSEIF";
            case "ENDIF": return "END IF";
            case "CASE": return "CASE";
            case "END" when Peek(1).Is("SELECT"): return "END SELECT";
            case "END" when Peek(1).Is("WINDOW"): return "END WINDOW";
            case "END" when Peek(1).Is("IF"): return "END IF";
            case "END" when Peek(1).Is("SUB"): return "END SUB";
            case "END" when Peek(1).Is("FUNCTION"): return "END FUNCTION";
            default: return null;
        }
    }

    /// <summary>Parses statements until a block terminator (returned, not consumed) or the end.</summary>
    private string? ParseBlock(List<Stmt> statements, bool topLevel = false)
    {
        while (_index < _tokens.Count)
        {
            if (Current.Kind == TokenKind.EndOfLine || Current.IsSymbol(":"))
            {
                _index++;
                continue;
            }

            if (AtStartOfLine) ParseLabel(statements);
            if (AtEndOfStatement) continue;
            if (Terminator() is { } end) return end;
            try
            {
                if (ParseStatement(topLevel) is { } statement) statements.Add(statement);
                if (!AtEndOfStatement && Terminator() is null) Fail($"Expected the end of the statement before '{Current.Text}'.");
            }
            catch (SyntaxError)
            {
                SkipLine();
            }
        }

        return null;
    }

    private bool AtStartOfLine => _index == 0 || _tokens[_index - 1].Kind == TokenKind.EndOfLine;

    private void ParseLabel(List<Stmt> statements)
    {
        if (Current.Kind == TokenKind.Number)
        {
            var token = Next();
            statements.Add(new LabelStmt(token.Pos, token.Number.ToString(), numbered: true));
        }

        if (Current.Kind == TokenKind.Identifier && Current.Suffix == '\0' && !ReservedWords.Contains(Current.Upper) &&
            !Planned.ContainsKey(Current.Upper) && Peek(1).IsSymbol(":"))
        {
            var token = Next();
            _index++;
            statements.Add(new LabelStmt(token.Pos, token.Upper, numbered: false));
        }
    }

    private Stmt? ParseStatement(bool topLevel)
    {
        var token = Current;
        if (token.IsSymbol("?"))
        {
            _index++;
            return ParsePrint(token.Pos);
        }

        if (token.Kind != TokenKind.Identifier)
        {
            Fail($"A statement cannot start with '{token.Text}'.");
        }

        var next = Peek(1);
        var assignment = next.IsSymbol("=");
        // "name.PROPERTY = value", "name.ADD text", "name.CLEAR".
        if (next.IsSymbol(".") && !ReservedWords.Contains(token.Upper)) return ParseMember();
        if (token.Suffix == '\0')
        {
            switch (token.Upper)
            {
                case "REM":
                    SkipLine();
                    return null;
                case "PRINT":
                    _index++;
                    return ParsePrint(token.Pos);
                case "LET":
                    _index++;
                    return ParseAssignment(ParseTarget());
                case "IF":
                    _index++;
                    return ParseIf(token.Pos);
                case "FOR":
                    _index++;
                    return ParseFor(token.Pos);
                case "WHILE":
                    _index++;
                    return ParseWhile(token.Pos);
                case "DO":
                    _index++;
                    return ParseDo(token.Pos);
                case "GOTO":
                case "GOSUB":
                    _index++;
                    return new JumpStmt(token.Pos, ParseLabelRef(), token.Upper == "GOSUB");
                case "RETURN":
                    _index++;
                    return new ReturnStmt(token.Pos, AtEndOfStatement || Current.Is("ELSE") ? null : ParseLabelRef());
                case "ON":
                    _index++;
                    return ParseOn(token.Pos);
                case "END":
                    _index++;
                    return new EndStmt(token.Pos, stop: false);
                case "STOP":
                    _index++;
                    return new EndStmt(token.Pos, stop: true);
                case "EXIT":
                    _index++;
                    return new ExitStmt(token.Pos, ParseBlockKind() ?? FailKind("EXIT FOR, DO, WHILE, SUB or FUNCTION expected."));
                case "CONTINUE":
                    _index++;
                    return new ContinueStmt(token.Pos, ParseBlockKind());
                case "DIM":
                    _index++;
                    return ParseDim(token.Pos, TryKeyword("SHARED"), isStatic: false);
                case "STATIC":
                    _index++;
                    return ParseDim(token.Pos, shared: false, isStatic: true);
                case "CONST":
                    _index++;
                    return ParseConst(token.Pos);
                case "SUB":
                case "FUNCTION":
                    _index++;
                    if (!topLevel) Fail("SUB and FUNCTION cannot stand inside another block.");
                    return ParseProcedure(token.Pos, token.Upper == "FUNCTION");
                case "DECLARE":
                    SkipToEndOfStatement();
                    return null;
                case "CALL":
                    _index++;
                    return ParseCall(token.Pos, explicitCall: true);
                case "SWAP":
                {
                    _index++;
                    var left = ParseTarget();
                    Expect(",");
                    return new SwapStmt(token.Pos, left, ParseTarget());
                }

                case "ERASE":
                {
                    _index++;
                    var arrays = new List<NameExpr>();
                    do arrays.Add(ParseTarget()); while (TrySymbol(","));
                    return new EraseStmt(token.Pos, arrays);
                }

                case "READ":
                {
                    _index++;
                    var targets = new List<NameExpr>();
                    do targets.Add(ParseTarget()); while (TrySymbol(","));
                    return new ReadStmt(token.Pos, targets);
                }

                case "DATA":
                {
                    _index++;
                    var items = new List<string>();
                    while (Current.Kind == TokenKind.DataItem) items.Add(Next().Text);
                    return new DataStmt(token.Pos, items);
                }

                case "RESTORE":
                    _index++;
                    return new RestoreStmt(token.Pos, AtEndOfStatement || Current.Is("ELSE") ? null : ParseLabelRef());
                case "INPUT":
                    _index++;
                    return ParseInput(token.Pos, line: false);
                case "LINE" when next.Is("INPUT"):
                    _index += 2;
                    return ParseInput(token.Pos, line: true);
                case "BEEP":
                    _index++;
                    return new ConsoleStmt(token.Pos, token.Upper, []);
                case "CLS":
                    _index++;
                    return ParseConsole(token.Pos, token.Upper);
                case "SCREEN" or "SPLIT" or "PSET" or "PRESET" or "LINE" or "CIRCLE" or "DRAWTEXT"
                    when !assignment && !_procedures.Contains(token.Text) && !(next.IsSymbol("(") && IsAssignmentAfterParentheses()):
                    _index++;
                    return ParseGraphics(token.Pos, token.Upper);
                case "LOCATE":
                case "COLOR":
                case "SLEEP":
                case "RANDOMIZE":
                    _index++;
                    return ParseConsole(token.Pos, token.Upper);
                case "SELECT":
                    _index++;
                    return ParseSelect(token.Pos);
                case "WINDOW" when !assignment && next.Kind == TokenKind.Identifier:
                    _index++;
                    if (!topLevel) Fail("WINDOW stands in the main program, outside every block.");
                    return ParseWindow(token.Pos);
                case "SHOW" when !assignment && !_procedures.Contains(token.Text):
                    _index++;
                    return new GuiStmt(token.Pos, "SHOW", [ParseExpression()]);
                case "HIDE" or "DOEVENTS" or "QUIT" when !assignment && !_procedures.Contains(token.Text) && (next.Kind == TokenKind.EndOfLine || next.IsSymbol(":") || next.Is("ELSE") || _index + 1 >= _tokens.Count):
                    _index++;
                    return new GuiStmt(token.Pos, token.Upper, []);
                case "WAIT" when next.Is("EVENTS"):
                    _index += 2;
                    return new GuiStmt(token.Pos, "WAIT", []);
                case "MSGBOX" when !assignment && !_procedures.Contains(token.Text):
                {
                    _index++;
                    var args = new List<Expr> { ParseExpression() };
                    if (TrySymbol(",")) args.Add(ParseExpression());
                    return new GuiStmt(token.Pos, "MSGBOX", args);
                }

                case "OPEN" when !assignment && !next.IsSymbol("(") && !_procedures.Contains(token.Text):
                    _index++;
                    return ParseOpen(token.Pos);
                case "CLOSE" when !assignment && !_procedures.Contains(token.Text):
                {
                    _index++;
                    var channels = new List<Expr>();
                    while (!AtEndOfStatement && !Current.Is("ELSE"))
                    {
                        TrySymbol("#");
                        channels.Add(ParseExpression());
                        if (!TrySymbol(",")) break;
                    }

                    return new FileStmt(token.Pos, "CLOSE", channels);
                }

                case "KILL" when !assignment && !_procedures.Contains(token.Text):
                    _index++;
                    return new FileStmt(token.Pos, "KILL", [ParseExpression()]);
                case "WRITE" when next.IsSymbol("#"):
                    _index++;
                    return ParsePrint(token.Pos, write: true);
                case "OPTION":
                    _index++;
                    return ParseOption(token.Pos);
                case "DEFINT":
                case "DEFSTR":
                case "DEFBYT":
                    _index++;
                    return ParseDefType(token.Pos, token.Upper);
            }

            if (Planned.TryGetValue(token.Upper, out var message) && !assignment && !next.IsSymbol("(") && !_procedures.Contains(token.Text))
            {
                Fail(message);
            }

            if (ReservedWords.Contains(token.Upper)) Fail($"{token.Upper} cannot start a statement here.");
        }

        if (token.Upper == "MID" && token.Suffix == '$' && next.IsSymbol("("))
        {
            return ParseMidAssignment(token.Pos);
        }

        // An assignment "name =" / "name(i) =", or a call without CALL.
        if (assignment || next.IsSymbol("(") && IsAssignmentAfterParentheses())
        {
            return ParseAssignment(ParseTarget());
        }

        if (token.Suffix != '\0') Fail("Expected '=' after the variable.");
        return ParseCall(token.Pos, explicitCall: false);
    }

    private ExitKind FailKind(string message)
    {
        Fail(message);
        return ExitKind.For;
    }

    private ExitKind? ParseBlockKind()
    {
        if (TryKeyword("FOR")) return ExitKind.For;
        if (TryKeyword("DO")) return ExitKind.Do;
        if (TryKeyword("WHILE")) return ExitKind.While;
        if (TryKeyword("SUB")) return ExitKind.Sub;
        if (TryKeyword("FUNCTION")) return ExitKind.Function;
        return null;
    }

    private bool IsAssignmentAfterParentheses()
    {
        var depth = 0;
        for (var i = _index + 1; i < _tokens.Count && _tokens[i].Kind != TokenKind.EndOfLine; i++)
        {
            if (_tokens[i].IsSymbol("(")) depth++;
            else if (_tokens[i].IsSymbol(")") && --depth == 0) return i + 1 < _tokens.Count && _tokens[i + 1].IsSymbol("=");
        }

        return false;
    }

    private void SkipToEndOfStatement()
    {
        while (!AtEndOfStatement) _index++;
    }

    private NameExpr ParseTarget()
    {
        var token = Current;
        if (token.Kind != TokenKind.Identifier || token.Suffix == '\0' && ReservedWords.Contains(token.Upper))
        {
            Fail("Expected a variable name.");
        }

        _index++;
        List<Expr>? args = null;
        if (TrySymbol("("))
        {
            args = [];
            if (!TrySymbol(")"))
            {
                do args.Add(ParseExpression()); while (TrySymbol(","));
                Expect(")");
            }
        }

        if (Current.IsSymbol(".")) Fail("A property or a record field cannot be used here (records are planned for applications).");
        return new NameExpr(token.Pos, token.Text, token.Suffix, args);
    }

    private AssignStmt ParseAssignment(NameExpr target)
    {
        Expect("=");
        return new AssignStmt(target.Pos, target, ParseExpression());
    }

    private MidAssignStmt ParseMidAssignment(SourcePos pos)
    {
        _index++;
        Expect("(");
        var target = ParseTarget();
        Expect(",");
        var start = ParseExpression();
        var count = TrySymbol(",") ? ParseExpression() : null;
        Expect(")");
        Expect("=");
        return new MidAssignStmt(pos, target, start, count, ParseExpression());
    }

    private PrintStmt ParsePrint(SourcePos pos, bool write = false)
    {
        var items = new List<PrintItem>();
        var channel = ParseChannel();
        while (!AtEndOfStatement && !Current.Is("ELSE"))
        {
            if (Current.IsSymbol(";") || Current.IsSymbol(","))
            {
                items.Add(new PrintItem(null, Next().Text[0]));
                continue;
            }

            if (Current.Is("USING")) Fail("PRINT USING is not available yet in RetroBASIC (planned: applications).");
            var value = ParseExpression();
            var separator = '\0';
            if (Current.IsSymbol(";") || Current.IsSymbol(",")) separator = Next().Text[0];
            items.Add(new PrintItem(value, separator));
        }

        return new PrintStmt(pos, items) { Channel = channel, Write = write };
    }

    /// <summary>"#n," in PRINT, WRITE and INPUT; null when there is none.</summary>
    private Expr? ParseChannel()
    {
        if (!TrySymbol("#")) return null;
        var channel = ParseExpression();
        if (!AtEndOfStatement && !TrySymbol(",")) Expect(";");
        return channel;
    }

    private InputStmt ParseInput(SourcePos pos, bool line)
    {
        var prompt = "";
        var question = !line;
        var channel = ParseChannel();
        if (Current.Kind == TokenKind.String)
        {
            prompt = Next().Text;
            if (TrySymbol(",")) question = false;
            else Expect(";");
        }

        var targets = new List<NameExpr>();
        do targets.Add(ParseTarget()); while (TrySymbol(","));
        if (line && targets.Count != 1) Fail("LINE INPUT reads one string variable.");
        return new InputStmt(pos, prompt, question, targets, line) { Channel = channel };
    }

    private ConsoleStmt ParseConsole(SourcePos pos, string keyword)
    {
        var args = new List<Expr?>();
        while (!AtEndOfStatement && !Current.Is("ELSE"))
        {
            args.Add(Current.IsSymbol(",") ? null : ParseExpression());
            if (!TrySymbol(",")) break;
        }

        var most = keyword is "LOCATE" or "COLOR" ? 2 : 1;
        if (args.Count > most) Fail($"{keyword} takes at most {most} value(s).");
        return new ConsoleStmt(pos, keyword, args);
    }

    private GraphicsStmt ParseGraphics(SourcePos pos, string keyword)
    {
        var args = new List<Expr?>();
        var shape = "";
        switch (keyword)
        {
            case "SCREEN":
                args.Add(ParseExpression());
                if (TrySymbol(",")) args.Add(ParseExpression());
                break;
            case "SPLIT":
                args.Add(ParseExpression());
                break;
            case "PSET" or "PRESET":
                Point();
                if (keyword == "PSET" && TrySymbol(",")) args.Add(ParseExpression());
                break;
            case "LINE":
                Point();
                Expect("-");
                Point();
                if (TrySymbol(","))
                {
                    args.Add(Current.IsSymbol(",") ? null : ParseExpression());
                    if (TrySymbol(","))
                    {
                        if (!Current.Is("B") && !Current.Is("BF")) Fail("Expected B (a box) or BF (a filled box).");
                        shape = Next().Upper;
                    }
                }

                break;
            case "CIRCLE":
                Point();
                Expect(",");
                args.Add(ParseExpression());
                if (TrySymbol(",")) args.Add(ParseExpression());
                break;
            case "DRAWTEXT":
                args.Add(ParseExpression());
                Expect(",");
                args.Add(ParseExpression());
                Expect(",");
                args.Add(ParseExpression());
                if (TrySymbol(",")) args.Add(ParseExpression());
                break;
        }

        if (!AtEndOfStatement && !Current.Is("ELSE")) Fail($"{keyword} has too many values.");
        return new GraphicsStmt(pos, keyword, args, shape);

        // "(x, y)"
        void Point()
        {
            Expect("(");
            args.Add(ParseExpression());
            Expect(",");
            args.Add(ParseExpression());
            Expect(")");
        }
    }

    private OptionStmt ParseOption(SourcePos pos)
    {
        if (Current.Kind != TokenKind.Identifier) Fail("Expected the name of an option.");
        var name = Next().Upper;
        var value = "";
        if (!AtEndOfStatement) value = Next().Upper;
        return new OptionStmt(pos, name, value);
    }

    private DefTypeStmt ParseDefType(SourcePos pos, string keyword)
    {
        var ranges = new List<(char, char)>();
        do
        {
            var from = Letter();
            var to = TrySymbol("-") ? Letter() : from;
            ranges.Add((from, to));
        }
        while (TrySymbol(","));
        var type = keyword == "DEFINT" ? BasicType.Integer : keyword == "DEFBYT" ? BasicType.Byte : BasicType.String;
        return new DefTypeStmt(pos, type, ranges);

        char Letter()
        {
            if (Current.Kind != TokenKind.Identifier || Current.Text.Length != 1) Fail("Expected a letter.");
            return Next().Upper[0];
        }
    }

    private LabelRef ParseLabelRef()
    {
        var token = Current;
        if (token.Kind == TokenKind.Number)
        {
            _index++;
            return new LabelRef(token.Number.ToString(), token.Pos);
        }

        if (token.Kind != TokenKind.Identifier || token.Suffix != '\0' || ReservedWords.Contains(token.Upper))
        {
            Fail("Expected a line number or a label name.");
        }

        _index++;
        return new LabelRef(token.Upper, token.Pos);
    }

    private Stmt ParseOn(SourcePos pos)
    {
        if (Current.Is("ERROR")) Fail("ON ERROR is not available yet in RetroBASIC (planned: applications).");
        if (Current.Is("HIT")) Fail("Sprite collision events are not available yet in RetroBASIC (planned: graphics and games).");
        if (Current.Is("CLICK") || Current.Is("CHANGE") || Current.Is("SELECT") || Current.Is("CLOSE") || Current.Is("KEY") ||
            Current.Is("TIMER") && Peek(1).IsSymbol("("))
        {
            return ParseOnEvent(pos);
        }
        var selector = ParseExpression();
        var gosub = TryKeyword("GOSUB");
        if (!gosub) ExpectKeyword("GOTO");
        var targets = new List<LabelRef>();
        do targets.Add(ParseLabelRef()); while (TrySymbol(","));
        return new OnStmt(pos, selector, gosub, targets);
    }

    private IfStmt ParseIf(SourcePos pos)
    {
        var condition = ParseExpression();
        if (Current.Is("GOTO"))
        {
            return ParseSingleLineIf(pos, condition);
        }

        ExpectKeyword("THEN");
        if (!AtEndOfLine) return ParseSingleLineIf(pos, condition);

        var branches = new List<IfBranch>();
        List<Stmt>? elseBody = null;
        var body = new List<Stmt>();
        var end = ParseBlock(body);
        branches.Add(new IfBranch(condition, body));
        while (true)
        {
            if (end == "ELSEIF")
            {
                _index++;
                var next = ParseExpression();
                ExpectKeyword("THEN");
                body = [];
                end = ParseBlock(body);
                branches.Add(new IfBranch(next, body));
                continue;
            }

            if (end == "ELSE" && elseBody is null)
            {
                _index++;
                elseBody = [];
                end = ParseBlock(elseBody);
                continue;
            }

            if (end == "END IF")
            {
                _index += Current.Is("ENDIF") ? 1 : 2;
                return new IfStmt(pos, branches, elseBody);
            }

            _diagnostics.Error(pos, "IF without END IF.");
            return new IfStmt(pos, branches, elseBody);
        }
    }

    private IfStmt ParseSingleLineIf(SourcePos pos, Expr condition)
    {
        var then = ParseInlineStatements();
        List<Stmt>? elseBody = null;
        if (TryKeyword("ELSE")) elseBody = ParseInlineStatements();
        return new IfStmt(pos, [new IfBranch(condition, then)], elseBody);
    }

    private List<Stmt> ParseInlineStatements()
    {
        var result = new List<Stmt>();
        if (Current.Kind == TokenKind.Number)
        {
            var token = Next();
            result.Add(new JumpStmt(token.Pos, new LabelRef(token.Number.ToString(), token.Pos), gosub: false));
        }

        while (!AtEndOfLine && !Current.Is("ELSE"))
        {
            if (TrySymbol(":")) continue;
            if (ParseStatement(topLevel: false) is { } statement) result.Add(statement);
            if (!AtEndOfStatement && !Current.Is("ELSE")) Fail($"Expected the end of the statement before '{Current.Text}'.");
        }

        return result;
    }

    private ForStmt ParseFor(SourcePos pos)
    {
        var variable = ParseTarget();
        Expect("=");
        var from = ParseExpression();
        ExpectKeyword("TO");
        var to = ParseExpression();
        var step = TryKeyword("STEP") ? ParseExpression() : null;
        var body = new List<Stmt>();
        var end = ParseBlock(body);
        var loop = new ForStmt(pos, variable, from, to, step, body);
        if (end != "NEXT")
        {
            _diagnostics.Error(pos, "FOR without NEXT.");
            return loop;
        }

        _index++;
        if (!AtEndOfStatement && !Current.Is("ELSE"))
        {
            var name = ParseTarget();
            if (!name.Key.Equals(variable.Key, StringComparison.Ordinal))
            {
                _diagnostics.Error(name.Pos, $"NEXT {name.Name} closes the loop over {variable.Name}.");
            }

            // "NEXT j, i" closes two loops: leave ", i" as a NEXT of the outer loop.
            if (Current.IsSymbol(","))
            {
                var comma = Current.Pos;
                var tokens = _tokens as List<Token>;
                if (tokens is not null) tokens[_index] = new Token(TokenKind.Identifier, "NEXT", comma);
            }
        }

        return loop;
    }

    private LoopStmt ParseWhile(SourcePos pos)
    {
        var condition = ParseExpression();
        var body = new List<Stmt>();
        if (ParseBlock(body) != "WEND")
        {
            _diagnostics.Error(pos, "WHILE without WEND.");
        }
        else
        {
            _index++;
        }

        return new LoopStmt(pos, isWhile: true, condition, until: false, testAtEnd: false, body);
    }

    private LoopStmt ParseDo(SourcePos pos)
    {
        Expr? condition = null;
        var until = false;
        var atEnd = false;
        if (TryKeyword("WHILE")) condition = ParseExpression();
        else if (TryKeyword("UNTIL"))
        {
            condition = ParseExpression();
            until = true;
        }

        var body = new List<Stmt>();
        if (ParseBlock(body) != "LOOP")
        {
            _diagnostics.Error(pos, "DO without LOOP.");
            return new LoopStmt(pos, isWhile: false, condition, until, atEnd, body);
        }

        _index++;
        if (Current.Is("WHILE") || Current.Is("UNTIL"))
        {
            if (condition is not null) Fail("A loop has one condition: after DO or after LOOP.");
            until = Next().Upper == "UNTIL";
            condition = ParseExpression();
            atEnd = true;
        }

        return new LoopStmt(pos, isWhile: false, condition, until, atEnd, body);
    }

    private DimStmt ParseDim(SourcePos pos, bool shared, bool isStatic)
    {
        // "DIM AS STRING a, b" is not BASIC here: each name has its own type.
        var variables = new List<Declarator>();
        do
        {
            var token = Current;
            if (token.Kind != TokenKind.Identifier || token.Suffix == '\0' && ReservedWords.Contains(token.Upper))
            {
                Fail("Expected a variable name.");
            }

            _index++;
            List<Bounds>? bounds = null;
            if (TrySymbol("("))
            {
                bounds = [];
                if (!Current.IsSymbol(")"))
                {
                    do
                    {
                        Expr? lower = null;
                        var upper = ParseExpression();
                        if (TryKeyword("TO"))
                        {
                            lower = upper;
                            upper = ParseExpression();
                        }

                        bounds.Add(new Bounds(lower, upper));
                    }
                    while (TrySymbol(","));
                }

                Expect(")");
            }

            var (type, capacity) = ParseAsClause();
            variables.Add(new Declarator(token.Pos, token.Text, token.Suffix, bounds, type, capacity));
        }
        while (TrySymbol(","));
        return new DimStmt(pos, shared, isStatic, variables);
    }

    private (string? Type, Expr? Capacity) ParseAsClause()
    {
        if (!TryKeyword("AS")) return (null, null);
        if (Current.Kind != TokenKind.Identifier) Fail("Expected a type after AS.");
        var type = Next().Upper;
        Expr? capacity = null;
        if (type == "STRING" && TrySymbol("*")) capacity = ParseExpression();
        if (type is "LONG" or "SINGLE") Fail($"{type} is not available yet in RetroBASIC (planned: applications).");
        if (type is not ("BYTE" or "INTEGER" or "STRING")) Fail($"Unknown type {type}: use BYTE, INTEGER or STRING.");
        return (type, capacity);
    }

    private ConstStmt ParseConst(SourcePos pos)
    {
        var items = new List<(string, char, SourcePos, Expr)>();
        do
        {
            var name = ParseTarget();
            if (name.Args is not null) Fail("A constant cannot be an array.");
            Expect("=");
            items.Add((name.Name, name.Suffix, name.Pos, ParseExpression()));
        }
        while (TrySymbol(","));
        return new ConstStmt(pos, items);
    }

    private ProcedureStmt ParseProcedure(SourcePos pos, bool isFunction)
    {
        var token = Current;
        if (token.Kind != TokenKind.Identifier || ReservedWords.Contains(token.Upper)) Fail("Expected the name of the procedure.");
        _index++;
        var parameters = new List<ParameterSyntax>();
        string? returnType = null;
        Expr? returnCapacity = null;
        try
        {
            if (TrySymbol("("))
            {
                if (!TrySymbol(")"))
                {
                    do
                    {
                        var byVal = TryKeyword("BYVAL");
                        var name = Current;
                        if (name.Kind != TokenKind.Identifier || name.Suffix == '\0' && ReservedWords.Contains(name.Upper))
                        {
                            Fail("Expected a parameter name.");
                        }

                        _index++;
                        var isArray = TrySymbol("(");
                        if (isArray) Expect(")");
                        var (type, capacity) = ParseAsClause();
                        parameters.Add(new ParameterSyntax(name.Pos, name.Text, name.Suffix, byVal, isArray, type, capacity));
                    }
                    while (TrySymbol(","));
                    Expect(")");
                }
            }

            (returnType, returnCapacity) = ParseAsClause();
            if (returnType is not null && !isFunction) Fail("A SUB has no return type.");
            TryKeyword("STATIC");
            if (!AtEndOfStatement) Fail($"Expected the end of the line before '{Current.Text}'.");
        }
        catch (SyntaxError)
        {
            // Keep the body so that END SUB still matches.
            SkipLine();
        }

        var body = new List<Stmt>();
        var expected = isFunction ? "END FUNCTION" : "END SUB";
        while (true)
        {
            var end = ParseBlock(body);
            if (end == expected)
            {
                _index += 2;
                break;
            }

            if (end is null)
            {
                _diagnostics.Error(pos, $"{(isFunction ? "FUNCTION" : "SUB")} {token.Text} has no {expected}.");
                break;
            }

            _diagnostics.Error(Current.Pos, $"{end} without a matching opening statement.");
            SkipLine();
        }

        return new ProcedureStmt(pos, isFunction, token.Text, token.Suffix, parameters, returnType, returnCapacity, body);
    }

    private CallStmt ParseCall(SourcePos pos, bool explicitCall)
    {
        var token = Current;
        if (token.Kind != TokenKind.Identifier || ReservedWords.Contains(token.Upper)) Fail("Expected the name of a SUB.");
        _index++;
        var args = new List<Expr>();
        if (explicitCall)
        {
            if (TrySymbol("("))
            {
                if (!TrySymbol(")"))
                {
                    do args.Add(ParseExpression()); while (TrySymbol(","));
                    Expect(")");
                }
            }
        }
        else if (!AtEndOfStatement && !Current.Is("ELSE"))
        {
            // "Name a, b" or "Name(a)": in the second form the parentheses belong to the first argument, as in QBasic,
            // unless they enclose the whole list, "Name(a, b)".
            if (Current.IsSymbol("(") && EnclosesList())
            {
                _index++;
                do args.Add(ParseExpression()); while (TrySymbol(","));
                Expect(")");
            }
            else
            {
                do args.Add(ParseExpression()); while (TrySymbol(","));
            }
        }

        return new CallStmt(pos, token.Text, args);
    }

    private bool EnclosesList()
    {
        var depth = 0;
        var commas = false;
        for (var i = _index; i < _tokens.Count && _tokens[i].Kind != TokenKind.EndOfLine; i++)
        {
            if (_tokens[i].IsSymbol("(")) depth++;
            else if (_tokens[i].IsSymbol(")"))
            {
                if (--depth == 0)
                {
                    return commas && (i + 1 >= _tokens.Count || _tokens[i + 1].Kind == TokenKind.EndOfLine ||
                                      _tokens[i + 1].IsSymbol(":") || _tokens[i + 1].Is("ELSE"));
                }
            }
            else if (depth == 1 && _tokens[i].IsSymbol(",")) commas = true;
        }

        return false;
    }

    // ---- SELECT CASE ----

    private SelectStmt ParseSelect(SourcePos pos)
    {
        ExpectKeyword("CASE");
        var selector = ParseExpression();
        var cases = new List<CaseBranch>();
        List<Stmt>? elseBody = null;
        var before = new List<Stmt>();
        var end = ParseBlock(before);
        if (before.Any(statement => statement is not LabelStmt)) _diagnostics.Error(before[0].Pos, "Statements after SELECT CASE stand in a CASE.");
        while (end == "CASE")
        {
            _index++;
            var body = new List<Stmt>();
            if (TryKeyword("ELSE"))
            {
                if (elseBody is not null) _diagnostics.Error(pos, "SELECT CASE has one CASE ELSE.");
                elseBody = body;
            }
            else
            {
                if (elseBody is not null) _diagnostics.Error(Current.Pos, "CASE ELSE is the last CASE.");
                var tests = new List<CaseTest>();
                try
                {
                    do
                    {
                        if (TryKeyword("IS"))
                        {
                            var op = Next().Text;
                            if (op is not ("=" or "<>" or "<" or ">" or "<=" or ">=")) Fail("CASE IS is followed by a comparison.");
                            tests.Add(new CaseTest(ParseExpression(), null, op));
                        }
                        else
                        {
                            var value = ParseExpression();
                            tests.Add(new CaseTest(value, TryKeyword("TO") ? ParseExpression() : null, null));
                        }
                    }
                    while (TrySymbol(","));
                }
                catch (SyntaxError)
                {
                    SkipLine();
                }

                cases.Add(new CaseBranch(tests, body));
            }

            end = ParseBlock(body);
        }

        if (end == "END SELECT") _index += 2;
        else _diagnostics.Error(pos, "SELECT CASE without END SELECT.");
        return new SelectStmt(pos, selector, cases, elseBody);
    }

    // ---- windows ----

    private static readonly HashSet<string> ControlKinds = new(StringComparer.Ordinal)
    {
        "LABEL", "BUTTON", "CHECKBOX", "RADIO", "TEXTBOX", "LISTBOX", "SLIDER", "PROGRESS", "PANEL", "MENU", "MENUITEM",
    };

    private WindowStmt ParseWindow(SourcePos pos)
    {
        var name = Next().Text;
        Expr? title = null;
        var frame = new List<Expr>();
        try
        {
            if (TrySymbol(",")) title = ParseExpression();
            while (frame.Count < 4 && TrySymbol(",")) frame.Add(ParseExpression());
            if (!AtEndOfStatement) Fail($"Expected the end of the line before '{Current.Text}'.");
        }
        catch (SyntaxError)
        {
            SkipLine();
        }

        var controls = new List<ControlSyntax>();
        var closed = false;
        while (_index < _tokens.Count)
        {
            if (Current.Kind == TokenKind.EndOfLine || Current.IsSymbol(":"))
            {
                _index++;
                continue;
            }

            if (Current.Is("END") && Peek(1).Is("WINDOW"))
            {
                _index += 2;
                closed = true;
                break;
            }

            if (Current.Is("END") && Peek(1).Is("MENU"))
            {
                _index += 2;
                continue;
            }

            try
            {
                controls.Add(ParseControl());
                if (!AtEndOfStatement) Fail($"Expected the end of the line before '{Current.Text}'.");
            }
            catch (SyntaxError)
            {
                SkipLine();
            }
        }

        if (!closed) _diagnostics.Error(pos, $"WINDOW {name} has no END WINDOW.");
        return new WindowStmt(pos, name, title, frame, controls);
    }

    private ControlSyntax ParseControl()
    {
        var token = Current;
        if (token.Kind != TokenKind.Identifier || !ControlKinds.Contains(token.Upper))
        {
            Fail("Inside WINDOW stand LABEL, BUTTON, CHECKBOX, RADIO, TEXTBOX, LISTBOX, SLIDER, PROGRESS, PANEL, MENU and MENUITEM.");
        }

        _index++;
        var kind = token.Upper;
        if (kind == "MENU") return new ControlSyntax(token.Pos, kind, null, ParseExpression(), null, null, null, null, null);
        if (Current.Kind != TokenKind.Identifier || Current.Suffix != '\0' || ReservedWords.Contains(Current.Upper)) Fail($"{kind} is followed by the name of the control.");
        var name = Next().Text;
        Expr? text = null;
        var hasText = kind is "LABEL" or "BUTTON" or "CHECKBOX" or "RADIO" or "PANEL" or "MENUITEM";
        if (hasText)
        {
            Expect(",");
            text = ParseExpression();
        }

        if (kind == "MENUITEM") return new ControlSyntax(token.Pos, kind, name, text, null, null, null, null, null);
        var numbers = new List<Expr>();
        while (TrySymbol(",")) numbers.Add(ParseExpression());
        var most = kind switch
        {
            "TEXTBOX" or "SLIDER" or "PROGRESS" or "LABEL" or "CHECKBOX" => 3,
            _ => 4,
        };
        if (kind == "RADIO") most = 4;
        var needed = kind is "LISTBOX" or "PANEL" ? 4 : kind is "TEXTBOX" or "SLIDER" or "PROGRESS" ? 3 : 2;
        if (numbers.Count < needed || numbers.Count > most)
        {
            Fail(needed switch
            {
                4 => $"{kind} takes x, y, width, height.",
                3 => $"{kind} takes x, y, width.",
                _ => $"{kind} takes x, y{(kind == "RADIO" ? " [, width [, group]]" : kind == "BUTTON" ? " [, width [, height]]" : " [, width]")}.",
            });
        }

        Expr? At(int i) => i < numbers.Count ? numbers[i] : null;
        return kind == "RADIO"
            ? new ControlSyntax(token.Pos, kind, name, text, At(0), At(1), At(2), null, At(3))
            : new ControlSyntax(token.Pos, kind, name, text, At(0), At(1), At(2), At(3), null);
    }

    private OnEventStmt ParseOnEvent(SourcePos pos)
    {
        var eventName = Next().Upper;
        NameExpr? control = null;
        Expr? interval = null;
        if (eventName == "TIMER")
        {
            Expect("(");
            interval = ParseExpression();
            Expect(")");
        }
        else if (eventName != "KEY" && !(eventName == "CLOSE" && (Current.Is("CALL") || Current.Is("GOSUB"))))
        {
            var token = Current;
            if (token.Kind != TokenKind.Identifier || ReservedWords.Contains(token.Upper)) Fail($"ON {eventName} is followed by the name of a control.");
            _index++;
            control = new NameExpr(token.Pos, token.Text, token.Suffix, null);
        }

        if (TryKeyword("GOSUB")) return new OnEventStmt(pos, eventName, control, interval, null, ParseLabelRef());
        ExpectKeyword("CALL");
        if (Current.Kind != TokenKind.Identifier) Fail("Expected the name of a SUB.");
        return new OnEventStmt(pos, eventName, control, interval, Next().Text, null);
    }

    private PropertyExpr ParseProperty(NameExpr control)
    {
        Expect(".");
        if (Current.Kind != TokenKind.Identifier) Fail("Expected a property name after '.'.");
        var property = Next();
        var name = property.Upper + (property.Suffix == '$' ? "$" : "");
        Expr? index = null;
        if (name is "ITEM" or "ITEM$" && TrySymbol("("))
        {
            index = ParseExpression();
            Expect(")");
        }

        return new PropertyExpr(property.Pos, control, name, index);
    }

    private Stmt ParseMember()
    {
        var token = Next();
        var control = new NameExpr(token.Pos, token.Text, token.Suffix, null);
        var member = Peek(1);
        if (member.Is("ADD"))
        {
            _index += 2;
            return new MethodStmt(token.Pos, control, "ADD", ParseExpression());
        }

        if (member.Is("CLEAR") && !Peek(2).IsSymbol("="))
        {
            _index += 2;
            return new MethodStmt(token.Pos, control, "CLEAR", null);
        }

        var property = ParseProperty(control);
        Expect("=");
        return new PropertyAssignStmt(token.Pos, property, ParseExpression());
    }

    private OpenStmt ParseOpen(SourcePos pos)
    {
        var name = ParseExpression();
        if (Current.Kind != TokenKind.Identifier || Current.Upper != "FOR") Fail("OPEN is written: OPEN \"name\" FOR INPUT|OUTPUT|APPEND AS #1.");
        _index++;
        var mode = Current.Upper switch
        {
            "INPUT" => FileMode2.Input,
            "OUTPUT" => FileMode2.Output,
            "APPEND" => FileMode2.Append,
            _ => (FileMode2?)null,
        };
        if (mode is null) Fail("The mode of OPEN is INPUT, OUTPUT or APPEND.");
        _index++;
        ExpectKeyword("AS");
        TrySymbol("#");
        return new OpenStmt(pos, name, mode!.Value, ParseExpression());
    }

    // ---- expressions, from the loosest operator to the tightest ----

    private int _depth;

    private Expr ParseExpression()
    {
        if (++_depth > 100) Fail("The expression is too deeply nested.");
        try
        {
            return ParseBinary(0);
        }
        finally
        {
            _depth--;
        }
    }

    private static readonly string[][] Levels =
    [
        ["XOR"],
        ["OR"],
        ["AND"],
        [],
        ["=", "<>", "<", ">", "<=", ">="],
        ["+", "-"],
        ["MOD"],
        ["\\"],
        ["*", "/", "SHL", "SHR"],
    ];

    private Expr ParseBinary(int level)
    {
        if (level >= Levels.Length) return ParseUnary();
        if (level == 3)
        {
            if (Current.Is("NOT"))
            {
                var op = Next();
                return new UnaryExpr(op.Pos, "NOT", ParseBinary(3));
            }

            return ParseBinary(4);
        }

        var left = ParseBinary(level + 1);
        var count = 0;
        while (Current.Kind is TokenKind.Symbol or TokenKind.Identifier && Current.Suffix == '\0' &&
               Levels[level].Contains(Current.Upper))
        {
            if (++count > 200) Fail("The expression is too long: split it into several statements.");
            var op = Next();
            left = new BinaryExpr(op.Pos, op.Upper, left, ParseBinary(level + 1));
        }

        return left;
    }

    private Expr ParseUnary()
    {
        if (Current.IsSymbol("-") || Current.IsSymbol("+"))
        {
            var op = Next();
            if (++_depth > 100) Fail("The expression is too deeply nested.");
            var operand = ParseUnary();
            _depth--;
            return op.Text == "+" ? operand : new UnaryExpr(op.Pos, "-", operand);
        }

        var value = ParsePrimary();
        if (Current.IsSymbol("^")) Fail("The ^ operator needs floating point, which is not available yet: multiply instead.");
        return value;
    }

    private Expr ParsePrimary()
    {
        var token = Current;
        switch (token.Kind)
        {
            case TokenKind.Number:
                _index++;
                return new NumberExpr(token.Pos, token.Number) { Pattern = token.Text.StartsWith('&') };
            case TokenKind.String:
                _index++;
                return new StringExpr(token.Pos, token.Text);
            case TokenKind.Symbol when token.Text == "(":
            {
                _index++;
                var inner = ParseExpression();
                Expect(")");
                return new ParenExpr(token.Pos, inner);
            }

            case TokenKind.Identifier:
                if (token.Suffix == '\0' && token.Upper == "NOT")
                {
                    _index++;
                    return new UnaryExpr(token.Pos, "NOT", ParseBinary(4));
                }

                if (token.Suffix == '\0' && ReservedWords.Contains(token.Upper) && token.Upper != "STRING")
                {
                    Fail($"{token.Upper} cannot be used in an expression.");
                }

                _index++;
                List<Expr>? args = null;
                if (TrySymbol("("))
                {
                    args = [];
                    if (!TrySymbol(")"))
                    {
                        do args.Add(ParseExpression()); while (TrySymbol(","));
                        Expect(")");
                    }
                }

                if (Current.IsSymbol(".")) return ParseProperty(new NameExpr(token.Pos, token.Text, token.Suffix, args));
                return new NameExpr(token.Pos, token.Text, token.Suffix, args);
            default:
                Fail(AtEndOfLine ? "The expression is incomplete." : $"Unexpected '{token.Text}' in an expression.");
                return new NumberExpr(token.Pos, 0);
        }
    }
}
