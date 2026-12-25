namespace ClassicMacIde.Core.Basic;

/// <summary>Where the preprocessor reads sources from. Paths are full paths of the project's files.</summary>
public interface IBasicFiles
{
    /// <summary>The text of a file, or null when it does not exist.</summary>
    string? Read(string path);
}

/// <summary>Reads files from disk, with optional in-memory replacements (the editor's unsaved text).</summary>
public sealed class DiskBasicFiles(IReadOnlyDictionary<string, string>? overlay = null) : IBasicFiles
{
    private readonly Dictionary<string, string> _overlay = overlay is null
        ? new(StringComparer.OrdinalIgnoreCase)
        : new(overlay.Select(pair => new KeyValuePair<string, string>(Path.GetFullPath(pair.Key), pair.Value)), StringComparer.OrdinalIgnoreCase);

    public string? Read(string path)
    {
        if (_overlay.TryGetValue(path, out var text)) return text;
        try
        {
            return File.Exists(path) && new FileInfo(path).Length <= 4 * 1024 * 1024 ? File.ReadAllText(path) : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}

/// <summary>The libraries shipped with ClassicStudio, included with <c>#INCLUDE &lt;name.bas&gt;</c>.</summary>
public static class BasicLibraries
{
    private const string Prefix = "ClassicMacIde.Basic.Library.";

    public static IReadOnlyList<string> Names { get; } = typeof(BasicLibraries).Assembly.GetManifestResourceNames()
        .Where(name => name.StartsWith(Prefix, StringComparison.Ordinal)).Select(name => name[Prefix.Length..]).Order().ToArray();

    public static string? Read(string name)
    {
        var match = Names.FirstOrDefault(item => item.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (match is null) return null;
        using var stream = typeof(BasicLibraries).Assembly.GetManifestResourceStream(Prefix + match)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

/// <summary>The program text after <c>#INCLUDE</c> and <c>#IF</c>: one token list, every line closed by an end-of-line token.</summary>
public sealed record PreprocessedSource(List<Token> Tokens, List<string> Files);

/// <summary>Applies <c>#INCLUDE</c> (also <c>INCLUDE</c> and <c>'$INCLUDE:</c>) and <c>#IF HAS/PLATFORM</c>.</summary>
public sealed class Preprocessor
{
    private const int MaxLines = 100_000;

    private readonly IBasicFiles _files;
    private readonly BasicTargetProfile _target;
    private readonly string _projectDirectory;
    private readonly string _sourceDirectory;
    private readonly DiagnosticBag _diagnostics;
    private readonly List<Token> _output = [];
    private readonly List<string> _included = [];
    private readonly HashSet<string> _seen = new(StringComparer.OrdinalIgnoreCase);
    private int _procedureDepth;
    private int _lineCount;

    private Preprocessor(IBasicFiles files, BasicTargetProfile target, string projectDirectory, DiagnosticBag diagnostics)
    {
        _files = files;
        _target = target;
        _projectDirectory = Path.GetFullPath(projectDirectory);
        _sourceDirectory = Path.Combine(_projectDirectory, "src");
        _diagnostics = diagnostics;
    }

    public static PreprocessedSource Run(
        IBasicFiles files, string mainFile, string projectDirectory, BasicTargetProfile target, DiagnosticBag diagnostics)
    {
        var processor = new Preprocessor(files, target, projectDirectory, diagnostics);
        var main = Path.GetFullPath(mainFile);
        var text = files.Read(main);
        if (text is null)
        {
            diagnostics.Error(new SourcePos(main, 1, 1, 1), $"The main program {Path.GetFileName(main)} does not exist.");
        }
        else
        {
            processor.Process(main, text);
        }

        return new PreprocessedSource(processor._output, processor._included);
    }

    private sealed class Condition
    {
        public required bool ParentActive { get; init; }

        public required bool Value { get; set; }

        public bool Taken { get; set; }

        public bool InElse { get; set; }

        public required SourcePos Pos { get; init; }

        /// <summary>Lines of the branch that is not compiled; they are still checked for syntax.</summary>
        public List<Token> Skipped { get; } = [];

        public bool Active => ParentActive && Value;
    }

    private void Process(string file, string text)
    {
        _seen.Add(file);
        _included.Add(file);
        var conditions = new Stack<Condition>();
        foreach (var line in Lexer.Lex(file, text, _diagnostics))
        {
            if (++_lineCount > MaxLines)
            {
                _diagnostics.Error(line.End, "The program is too long.");
                return;
            }

            var tokens = line.Tokens;
            var active = conditions.Count == 0 || conditions.Peek().Active;
            if (tokens.Count == 1 && tokens[0].Kind == TokenKind.Directive || tokens.Count > 0 && IsIncludeWord(tokens))
            {
                Directive(file, tokens, conditions, active);
                continue;
            }

            if (!active)
            {
                var skipped = conditions.Peek().Skipped;
                skipped.AddRange(tokens);
                skipped.Add(new Token(TokenKind.EndOfLine, "", line.End));
                continue;
            }

            TrackProcedures(tokens);
            _output.AddRange(tokens);
            _output.Add(new Token(TokenKind.EndOfLine, "", line.End));
        }

        while (conditions.Count > 0)
        {
            var open = conditions.Pop();
            CheckSyntax(open);
            _diagnostics.Error(open.Pos, "#IF without #END IF.");
        }
    }

    private static bool IsIncludeWord(IReadOnlyList<Token> tokens) =>
        tokens.Count == 2 && tokens[0].Is("INCLUDE") && tokens[1].Kind == TokenKind.String;

    private void TrackProcedures(IReadOnlyList<Token> tokens)
    {
        if (tokens.Count == 0) return;
        var i = tokens[0].Kind == TokenKind.Number ? 1 : 0;
        if (i >= tokens.Count) return;
        if (tokens[i].Is("SUB") || tokens[i].Is("FUNCTION")) _procedureDepth++;
        else if (tokens[i].Is("END") && i + 1 < tokens.Count && (tokens[i + 1].Is("SUB") || tokens[i + 1].Is("FUNCTION")))
        {
            _procedureDepth = Math.Max(0, _procedureDepth - 1);
        }
    }

    private void Directive(string file, IReadOnlyList<Token> tokens, Stack<Condition> conditions, bool active)
    {
        var pos = tokens[0].Pos;
        string word;
        string rest;
        if (tokens[0].Kind == TokenKind.Directive)
        {
            var text = tokens[0].Text[1..];
            var length = 0;
            while (length < text.Length && char.IsAsciiLetter(text[length])) length++;
            word = text[..length].ToUpperInvariant();
            rest = text[length..].Trim();
        }
        else
        {
            word = "INCLUDE";
            rest = "\"" + tokens[1].Text + "\"";
        }

        if (word == "END" && rest.Equals("IF", StringComparison.OrdinalIgnoreCase)) word = "ENDIF";
        switch (word)
        {
            case "IF":
            {
                var value = active && Evaluate(rest, pos);
                conditions.Push(new Condition { ParentActive = active, Value = value, Taken = value, Pos = pos });
                break;
            }

            case "ELSEIF":
            case "ELSE":
            {
                if (conditions.Count == 0 || conditions.Peek().InElse)
                {
                    _diagnostics.Error(pos, $"#{word} without #IF.");
                    return;
                }

                var condition = conditions.Peek();
                CheckSyntax(condition);
                if (word == "ELSE")
                {
                    condition.InElse = true;
                    condition.Value = !condition.Taken;
                }
                else
                {
                    condition.Value = !condition.Taken && condition.ParentActive && Evaluate(rest, pos);
                    condition.Taken |= condition.Value;
                }

                break;
            }

            case "ENDIF":
                if (conditions.Count == 0) _diagnostics.Error(pos, "#END IF without #IF.");
                else CheckSyntax(conditions.Pop());
                break;
            case "INCLUDE":
                if (active) Include(file, rest, pos);
                break;
            default:
                _diagnostics.Error(pos, $"Unknown directive #{word}. RetroBASIC has #INCLUDE, #IF, #ELSEIF, #ELSE and #END IF.");
                break;
        }
    }

    /// <summary>A branch that is left out still has to be correct syntax.</summary>
    private void CheckSyntax(Condition condition)
    {
        if (condition.Skipped.Count == 0) return;
        Parser.Parse(condition.Skipped.ToList(), _diagnostics);
        condition.Skipped.Clear();
    }

    private void Include(string from, string argument, SourcePos pos)
    {
        var library = argument.Length > 2 && argument[0] == '<' && argument[^1] == '>';
        var quoted = argument.Length > 2 && argument[0] == '"' && argument[^1] == '"';
        if (!library && !quoted)
        {
            _diagnostics.Error(pos, "Write #INCLUDE \"file.bas\" or #INCLUDE <library.bas>.");
            return;
        }

        if (_procedureDepth > 0)
        {
            _diagnostics.Error(pos, "#INCLUDE cannot stand inside a SUB or FUNCTION.");
            return;
        }

        var name = argument[1..^1].Trim();
        var extension = Path.GetExtension(name).ToLowerInvariant();
        if (extension is ".h" or ".c" or ".s" or ".asm")
        {
            _diagnostics.Error(pos, "C and assembler files cannot be included in BASIC. Platform libraries (IMPORT) are planned for them.");
            return;
        }

        if (library)
        {
            var key = "<" + name.ToLowerInvariant() + ">";
            if (_seen.Contains(key)) return;
            var text = BasicLibraries.Read(name);
            if (text is null)
            {
                _diagnostics.Error(pos, $"There is no library <{name}>. Shipped libraries: {string.Join(", ", BasicLibraries.Names)}.");
                return;
            }

            _seen.Add(key);
            Process(key, text);
            return;
        }

        if (Path.IsPathRooted(name))
        {
            _diagnostics.Error(pos, "Include paths are relative to the including file or to src/.");
            return;
        }

        var bases = from.StartsWith('<') ? new[] { _sourceDirectory } : [Path.GetDirectoryName(from)!, _sourceDirectory];
        foreach (var directory in bases)
        {
            var path = Path.GetFullPath(Path.Combine(directory, name));
            var relative = Path.GetRelativePath(_projectDirectory, path);
            if (relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative))
            {
                _diagnostics.Error(pos, "The included file is outside the project folder.");
                return;
            }

            // A file is included once per program, which also makes a cycle harmless.
            if (_seen.Contains(path)) return;
            if (_files.Read(path) is { } text)
            {
                Process(path, text);
                return;
            }
        }

        _diagnostics.Error(pos, $"The included file \"{name}\" was not found next to this file or in src/.");
    }

    // ---- #IF conditions: HAS("x"), PLATFORM("x"), NOT, AND, OR, parentheses ----

    private bool Evaluate(string expression, SourcePos pos)
    {
        var tokens = Lexer.Lex(pos.File, expression, _diagnostics).SelectMany(line => line.Tokens).ToList();
        if (tokens.Count > 0 && tokens[^1].Is("THEN")) tokens.RemoveAt(tokens.Count - 1);
        var index = 0;
        var failed = false;

        void Fail(string message)
        {
            if (!failed) _diagnostics.Error(pos, message);
            failed = true;
        }

        bool Or()
        {
            var value = And();
            while (index < tokens.Count && tokens[index].Is("OR"))
            {
                index++;
                value |= And();
            }

            return value;
        }

        bool And()
        {
            var value = Not();
            while (index < tokens.Count && tokens[index].Is("AND"))
            {
                index++;
                value &= Not();
            }

            return value;
        }

        var depth = 0;
        bool Not()
        {
            if (++depth > 50)
            {
                Fail("The #IF condition is too deeply nested.");
                index = tokens.Count;
                return false;
            }

            if (index < tokens.Count && tokens[index].Is("NOT"))
            {
                index++;
                return !Not();
            }

            if (index < tokens.Count && tokens[index].IsSymbol("("))
            {
                index++;
                var inner = Or();
                if (index < tokens.Count && tokens[index].IsSymbol(")")) index++;
                else Fail("Expected ')' in the #IF condition.");
                return inner;
            }

            if (index + 3 < tokens.Count && (tokens[index].Is("HAS") || tokens[index].Is("PLATFORM")) &&
                tokens[index + 1].IsSymbol("(") && tokens[index + 2].Kind == TokenKind.String && tokens[index + 3].IsSymbol(")"))
            {
                var has = tokens[index].Is("HAS");
                var name = tokens[index + 2].Text;
                index += 4;
                var result = has ? _target.Has(name) : _target.IsPlatform(name);
                if (result is null) Fail(has ? BasicTargets.UnknownCapability(name) : BasicTargets.UnknownPlatform(name));
                return result ?? false;
            }

            Fail("An #IF condition uses HAS(\"...\") and PLATFORM(\"...\") with NOT, AND, OR.");
            index = tokens.Count;
            return false;
        }

        var outcome = Or();
        if (index < tokens.Count) Fail($"Unexpected '{tokens[index].Text}' in the #IF condition.");
        return outcome && !failed;
    }
}
