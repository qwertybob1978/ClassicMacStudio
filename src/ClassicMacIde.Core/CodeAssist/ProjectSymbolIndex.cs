using System.Text;
using System.Text.RegularExpressions;

namespace ClassicMacIde.Core.CodeAssist;

/// <summary>
/// Index of the symbols declared in a project's C sources (functions, macros, types, enum constants, globals and struct
/// members). It is incremental: each file is indexed on its own and only re-read when its timestamp or length changed.
/// Folders of build output are ignored. All members are thread-safe so a background task can refresh the index while the
/// editor reads a snapshot.
/// </summary>
public sealed partial class ProjectSymbolIndex
{
    private static readonly HashSet<string> IgnoredFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "build", "bin", "obj", ".git", ".vs", "out", "output", "node_modules", "dist", "release", "debug",
    };

    private static readonly HashSet<string> SourceExtensions = new(StringComparer.OrdinalIgnoreCase) { ".c", ".h" };

    private readonly object _gate = new();
    private readonly Dictionary<string, FileEntry> _files = new(StringComparer.OrdinalIgnoreCase);

    private sealed record FileEntry(DateTime Stamp, long Length, IReadOnlyList<CodeSymbol> Symbols);

    /// <summary>Number of files currently indexed.</summary>
    public int FileCount
    {
        get { lock (_gate) { return _files.Count; } }
    }

    /// <summary>True when a path is a source file of the project (extension, and not inside a build-output folder).</summary>
    public static bool IsIndexable(string path, string? rootDirectory = null)
    {
        if (!SourceExtensions.Contains(Path.GetExtension(path)))
        {
            return false;
        }

        var relative = rootDirectory is not null && path.StartsWith(rootDirectory, StringComparison.OrdinalIgnoreCase)
            ? path[rootDirectory.Length..]
            : path;
        var parts = relative.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);
        return !parts.Take(Math.Max(parts.Length - 1, 0)).Any(IgnoredFolders.Contains);
    }

    /// <summary>
    /// Brings the index up to date with a source folder: new and changed files are read, deleted files are dropped.
    /// Returns the number of files that were (re)indexed. Cancellable between files.
    /// </summary>
    public int Refresh(string sourceDirectory, CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(sourceDirectory))
        {
            lock (_gate) { _files.Clear(); }
            return 0;
        }

        var root = Path.GetFullPath(sourceDirectory);
        var present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var changed = 0;
        foreach (var file in EnumerateSources(root))
        {
            cancellationToken.ThrowIfCancellationRequested();
            present.Add(file);
            FileInfo info;
            try
            {
                info = new FileInfo(file);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            lock (_gate)
            {
                if (_files.TryGetValue(file, out var known) && known.Stamp == info.LastWriteTimeUtc && known.Length == info.Length)
                {
                    continue;
                }
            }

            try
            {
                var text = File.ReadAllText(file);
                SetFile(file, text, info.LastWriteTimeUtc, info.Length);
                changed++;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // A file that is locked right now is picked up by the next refresh.
            }
        }

        lock (_gate)
        {
            foreach (var gone in _files.Keys.Where(key => !present.Contains(key) && key.StartsWith(root, StringComparison.OrdinalIgnoreCase)).ToArray())
            {
                _files.Remove(gone);
            }
        }

        return changed;
    }

    private static IEnumerable<string> EnumerateSources(string root)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var directory = pending.Pop();
            string[] files;
            string[] folders;
            try
            {
                files = Directory.GetFiles(directory);
                folders = Directory.GetDirectories(directory);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var file in files.Where(item => SourceExtensions.Contains(Path.GetExtension(item))))
            {
                yield return file;
            }

            foreach (var folder in folders.Where(item => !IgnoredFolders.Contains(Path.GetFileName(item))))
            {
                pending.Push(folder);
            }
        }
    }

    /// <summary>Indexes text that is not (yet) saved, for example the open editor buffer.</summary>
    public void UpdateFile(string path, string text) => SetFile(path, text, DateTime.MinValue, -1);

    /// <summary>Forgets every file (a different project was opened).</summary>
    public void Clear()
    {
        lock (_gate) { _files.Clear(); }
    }

    /// <summary>The paths of the indexed header files.</summary>
    public IReadOnlyList<string> HeaderFiles()
    {
        lock (_gate)
        {
            return [.. _files.Keys.Where(path => path.EndsWith(".h", StringComparison.OrdinalIgnoreCase))];
        }
    }

    /// <summary>Forgets a file.</summary>
    public void RemoveFile(string path)
    {
        lock (_gate) { _files.Remove(path); }
    }

    private void SetFile(string path, string text, DateTime stamp, long length)
    {
        var symbols = Extract(text, Path.GetFileName(path));
        lock (_gate) { _files[path] = new FileEntry(stamp, length, symbols); }
    }

    /// <summary>All symbols of the project, optionally leaving out one file (the one being edited, which is parsed fresh).</summary>
    public IReadOnlyList<CodeSymbol> Snapshot(string? exceptFile = null)
    {
        lock (_gate)
        {
            return [.. _files.Where(item => exceptFile is null || !string.Equals(item.Key, exceptFile, StringComparison.OrdinalIgnoreCase))
                .SelectMany(item => item.Value.Symbols)];
        }
    }

    /// <summary>Member names of a struct or union type declared in the project.</summary>
    public IReadOnlyList<CodeSymbol> MembersOf(string typeName) =>
        [.. Snapshot().Where(symbol => symbol.Kind == CodeSymbolKind.Member && symbol.Parent == typeName)];

    /// <summary>Finds a symbol by name; functions win over macros of the same name.</summary>
    public CodeSymbol? Find(string name) =>
        Snapshot().Where(symbol => symbol.Name == name && symbol.Kind != CodeSymbolKind.Member)
            .OrderBy(symbol => symbol.Kind == CodeSymbolKind.Function ? 0 : 1).FirstOrDefault();

    // ---- extraction ----

    [GeneratedRegex(@"^\s*#\s*define\s+(?<name>[A-Za-z_]\w*)(?<args>\([^)]*\))?[ \t]*(?<value>[^\r\n]*)", RegexOptions.Multiline)]
    private static partial Regex DefineLine();

    [GeneratedRegex(@"\b(?<kind>struct|union|enum)\s+(?<tag>[A-Za-z_]\w*)?\s*\{", RegexOptions.None)]
    private static partial Regex AggregateStart();

    [GeneratedRegex(@"^(?<ret>(?:[A-Za-z_]\w*[\s\*]+)+?)(?<name>[A-Za-z_]\w*)\s*\((?<args>[^;{}()]*(?:\([^()]*\)[^;{}()]*)*)\)\s*$", RegexOptions.Singleline)]
    private static partial Regex FunctionHead();

    [GeneratedRegex(@"^(?<type>(?:(?:const|static|extern|volatile|unsigned|signed|struct|union|enum)\s+)*[A-Za-z_]\w*[\s\*]+)(?<name>[A-Za-z_]\w*)\s*(?<array>\[[^\]]*\])?\s*(?:=.*)?$", RegexOptions.Singleline)]
    private static partial Regex VariableDecl();

    /// <summary>Removes comments and the contents of string and character literals, keeping line structure and offsets.</summary>
    public static string StripCommentsAndStrings(string text)
    {
        var builder = new StringBuilder(text.Length);
        var i = 0;
        while (i < text.Length)
        {
            var c = text[i];
            if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
            {
                while (i < text.Length && text[i] != '\n')
                {
                    builder.Append(' ');
                    i++;
                }
            }
            else if (c == '/' && i + 1 < text.Length && text[i + 1] == '*')
            {
                builder.Append("  ");
                i += 2;
                while (i < text.Length && !(text[i] == '*' && i + 1 < text.Length && text[i + 1] == '/'))
                {
                    builder.Append(text[i] == '\n' ? '\n' : ' ');
                    i++;
                }

                if (i < text.Length)
                {
                    builder.Append("  ");
                    i += 2;
                }
            }
            else if (c is '"' or '\'')
            {
                builder.Append(c);
                i++;
                while (i < text.Length && text[i] != c && text[i] != '\n')
                {
                    if (text[i] == '\\' && i + 1 < text.Length)
                    {
                        builder.Append("  ");
                        i += 2;
                        continue;
                    }

                    builder.Append(' ');
                    i++;
                }

                if (i < text.Length && text[i] == c)
                {
                    builder.Append(c);
                    i++;
                }
            }
            else
            {
                builder.Append(c);
                i++;
            }
        }

        return builder.ToString();
    }

    /// <summary>Extracts the declared symbols of one C source or header text. Pure; used by the index and the tests.</summary>
    public static IReadOnlyList<CodeSymbol> Extract(string text, string source)
    {
        var symbols = new List<CodeSymbol>();
        var clean = StripCommentsAndStrings(text);
        foreach (Match match in DefineLine().Matches(clean))
        {
            var name = match.Groups["name"].Value;
            var args = match.Groups["args"].Value;
            if (name.StartsWith("CMS_", StringComparison.Ordinal) && name.EndsWith("_H", StringComparison.Ordinal))
            {
                continue;
            }

            var value = match.Groups["value"].Value.Trim();
            var original = LineDocBefore(text, match.Index);
            symbols.Add(new CodeSymbol(
                name, CodeSymbolKind.Macro, $"#define {name}{args} {value}".TrimEnd(),
                original, source, args.Length > 2 ? CodeSymbol.SplitParameters(args[1..^1]) : []));
        }

        // Walk the top level: statements end at ';' at depth 0, or at the '}' of a function body.
        var withoutPreprocessor = Regex.Replace(clean, @"^[ \t]*#(?:[^\n\\]|\\.)*(?:\\\r?\n(?:[^\n\\]|\\.)*)*", m => new string(' ', m.Length), RegexOptions.Multiline);
        var depth = 0;
        var statementStart = 0;
        for (var i = 0; i < withoutPreprocessor.Length; i++)
        {
            var c = withoutPreprocessor[i];
            if (c == '{')
            {
                if (depth == 0)
                {
                    var head = withoutPreprocessor[statementStart..i].Trim();
                    var handled = TryAggregate(withoutPreprocessor, head, i, source, symbols, text, statementStart, out var close);
                    if (handled)
                    {
                        // Skip the aggregate body and keep reading until its terminating ';' (a typedef name or variable may follow).
                        var after = close + 1;
                        var semicolon = withoutPreprocessor.IndexOf(';', after);
                        var tail = semicolon < 0 ? string.Empty : withoutPreprocessor[after..semicolon].Trim();
                        if (head.StartsWith("typedef", StringComparison.Ordinal) && tail.Length > 0 && tail.All(ch => char.IsLetterOrDigit(ch) || ch is '_' or '*' or ' ' or ','))
                        {
                            foreach (var alias in tail.Split(',', StringSplitOptions.TrimEntries).Select(item => item.TrimStart('*', ' ')).Where(item => item.Length > 0))
                            {
                                symbols.Add(new CodeSymbol(alias, CodeSymbolKind.Typedef, $"typedef {head["typedef".Length..].Trim()} {alias}", LineDocBefore(text, FirstNonSpace(withoutPreprocessor, statementStart)), source, []));
                                RenameParent(symbols, alias, head);
                            }
                        }

                        i = semicolon < 0 ? withoutPreprocessor.Length : semicolon;
                        statementStart = i + 1;
                        continue;
                    }

                    var function = FunctionHead().Match(head);
                    if (function.Success && !IsKeywordHead(function.Groups["name"].Value))
                    {
                        AddFunction(symbols, function, text, FirstNonSpace(withoutPreprocessor, statementStart), source);
                    }
                }

                depth++;
            }
            else if (c == '}')
            {
                depth = Math.Max(0, depth - 1);
                if (depth == 0)
                {
                    statementStart = i + 1;
                }
            }
            else if (c == ';' && depth == 0)
            {
                var statement = withoutPreprocessor[statementStart..i].Trim();
                var beforeStatement = statementStart;
                statementStart = i + 1;
                AddStatement(symbols, statement, text, FirstNonSpace(withoutPreprocessor, beforeStatement), source);
            }
        }

        return symbols;
    }

    private static bool IsKeywordHead(string name) => name is "if" or "while" or "for" or "switch" or "return" or "sizeof";

    private static void RenameParent(List<CodeSymbol> symbols, string alias, string head)
    {
        // typedef struct Tag { ... } Alias;  members were stored under the tag (or "" for anonymous); expose them under the alias too.
        var tagMatch = Regex.Match(head, @"\b(?:struct|union)\s+(?<tag>[A-Za-z_]\w*)");
        var parent = tagMatch.Success ? tagMatch.Groups["tag"].Value : "\0anonymous";
        var members = symbols.Where(symbol => symbol.Kind == CodeSymbolKind.Member && symbol.Parent == parent).ToArray();
        foreach (var member in members)
        {
            symbols.Add(member with { Parent = alias });
        }

        if (!tagMatch.Success)
        {
            symbols.RemoveAll(symbol => symbol.Kind == CodeSymbolKind.Member && symbol.Parent == "\0anonymous");
        }
    }

    private static string LineDocBefore(string text, int offset)
    {
        // The comment on the line above (or the same line after the declaration) is used as the description.
        var lineStart = text.LastIndexOf('\n', Math.Max(0, Math.Min(offset, text.Length - 1))) + 1;
        var previousEnd = lineStart - 1;
        if (previousEnd <= 0)
        {
            return string.Empty;
        }

        var previousStart = text.LastIndexOf('\n', previousEnd - 1) + 1;
        var previous = text[previousStart..previousEnd].Trim();
        if (previous.StartsWith("//", StringComparison.Ordinal))
        {
            return previous.TrimStart('/', ' ');
        }

        if (previous.EndsWith("*/", StringComparison.Ordinal))
        {
            var open = previous.IndexOf("/*", StringComparison.Ordinal);
            return open >= 0 ? previous[(open + 2)..^2].Trim(' ', '*') : previous[..^2].Trim(' ', '*');
        }

        return string.Empty;
    }

    private static void AddFunction(List<CodeSymbol> symbols, Match function, string text, int docOffset, string source)
    {
        var name = function.Groups["name"].Value;
        var returnType = Regex.Replace(function.Groups["ret"].Value, @"\s+", " ").Trim();
        var args = Regex.Replace(function.Groups["args"].Value, @"\s+", " ").Trim();
        var parameters = CodeSymbol.SplitParameters(args);
        var variadic = parameters.Count > 0 && parameters[^1] == "...";
        if (variadic)
        {
            parameters = parameters.Take(parameters.Count - 1).ToArray();
        }

        var doc = LineDocBefore(text, Math.Min(text.Length - 1, docOffset));
        symbols.Add(new CodeSymbol(
            name, CodeSymbolKind.Function, $"{returnType} {name}({(args.Length == 0 ? "void" : args)})".Replace("* ", "*").Replace(" *", " *"),
            doc, source, parameters, returnType, string.Empty, variadic));
    }

    private static int FirstNonSpace(string text, int start)
    {
        var i = Math.Min(start, text.Length);
        while (i < text.Length && char.IsWhiteSpace(text[i]))
        {
            i++;
        }

        return i;
    }

    private static void AddStatement(List<CodeSymbol> symbols, string statement, string text, int docOffset, string source)
    {
        if (statement.Length == 0)
        {
            return;
        }

        if (statement.StartsWith("typedef", StringComparison.Ordinal))
        {
            // typedef unsigned char byte;  or  typedef void (*Handler)(int);
            var rest = statement["typedef".Length..].Trim();
            var pointer = Regex.Match(rest, @"\(\s*\*\s*(?<name>[A-Za-z_]\w*)\s*\)");
            var name = pointer.Success ? pointer.Groups["name"].Value : Regex.Match(rest, @"([A-Za-z_]\w*)\s*(?:\[[^\]]*\])?\s*$").Groups[1].Value;
            if (name.Length > 0)
            {
                symbols.Add(new CodeSymbol(name, CodeSymbolKind.Typedef, $"typedef {Regex.Replace(rest, @"\s+", " ")}", string.Empty, source, []));
            }

            return;
        }

        var head = statement;
        var equals = head.IndexOf('=');
        var left = equals >= 0 ? head[..equals].Trim() : head;
        var function = FunctionHead().Match(left);
        if (function.Success && !IsKeywordHead(function.Groups["name"].Value) && equals < 0)
        {
            // A prototype.
            AddFunction(symbols, function, text, docOffset, source);
            return;
        }

        if (head.StartsWith("extern ", StringComparison.Ordinal) || head.StartsWith("static ", StringComparison.Ordinal) || !head.Contains('('))
        {
            var m = VariableDecl().Match(left);
            if (m.Success && !IsKeywordHead(m.Groups["name"].Value) && !left.StartsWith("return", StringComparison.Ordinal))
            {
                var type = Regex.Replace(m.Groups["type"].Value, @"\s+", " ").Trim();
                var name = m.Groups["name"].Value;
                symbols.Add(new CodeSymbol(name, CodeSymbolKind.Variable, $"{type} {name}{m.Groups["array"].Value}".Trim(), string.Empty, source, [], type));
            }
        }
    }

    private static bool TryAggregate(string clean, string head, int open, string source, List<CodeSymbol> symbols, string original, int headOffset, out int close)
    {
        close = -1;
        var match = Regex.Match(head, @"^(?:typedef\s+)?(?<kind>struct|union|enum)\s*(?<tag>[A-Za-z_]\w*)?\s*$");
        if (!match.Success)
        {
            return false;
        }

        var depth = 0;
        for (var i = open; i < clean.Length; i++)
        {
            if (clean[i] == '{')
            {
                depth++;
            }
            else if (clean[i] == '}')
            {
                depth--;
                if (depth == 0)
                {
                    close = i;
                    break;
                }
            }
        }

        if (close < 0)
        {
            close = clean.Length - 1;
        }

        var kind = match.Groups["kind"].Value;
        var tag = match.Groups["tag"].Value;
        var body = clean[(open + 1)..close];
        var doc = LineDocBefore(original, FirstNonSpace(clean, headOffset));
        if (kind == "enum")
        {
            if (tag.Length > 0)
            {
                symbols.Add(new CodeSymbol(tag, CodeSymbolKind.Enum, $"enum {tag}", doc, source, []));
            }

            foreach (var item in body.Split(',', StringSplitOptions.TrimEntries))
            {
                var constant = Regex.Match(item, @"^(?<name>[A-Za-z_]\w*)\s*(?:=\s*(?<value>.+))?$", RegexOptions.Singleline);
                if (constant.Success)
                {
                    var value = constant.Groups["value"].Success ? " = " + Regex.Replace(constant.Groups["value"].Value.Trim(), @"\s+", " ") : string.Empty;
                    symbols.Add(new CodeSymbol(constant.Groups["name"].Value, CodeSymbolKind.EnumConstant, $"{constant.Groups["name"].Value}{value}", tag.Length > 0 ? $"Constant of enum {tag}." : "Enum constant.", source, [], string.Empty, tag));
                }
            }

            return true;
        }

        if (tag.Length > 0)
        {
            symbols.Add(new CodeSymbol(tag, CodeSymbolKind.Struct, $"{kind} {tag}", doc, source, []));
        }

        var parent = tag.Length > 0 ? tag : "\0anonymous";
        foreach (var field in body.Split(';', StringSplitOptions.TrimEntries))
        {
            if (field.Length == 0 || field.Contains('{'))
            {
                continue;
            }

            // "unsigned char a, b;" gives a and b; "const char *text" gives text; bit-fields drop the width.
            var declaration = Regex.Replace(field, @"\s+", " ");
            var typeEnd = Regex.Match(declaration, @"^(?<type>(?:[A-Za-z_]\w*\s+)*?[A-Za-z_]\w*[\s\*]*?)(?<names>[\s\*]*[A-Za-z_]\w*(?:\[[^\]]*\])?(?:\s*:\s*\d+)?(?:\s*,\s*\**[A-Za-z_]\w*(?:\[[^\]]*\])?)*)$");
            var funcPointer = Regex.Match(declaration, @"\(\s*\*\s*(?<name>[A-Za-z_]\w*)\s*\)");
            if (funcPointer.Success)
            {
                symbols.Add(new CodeSymbol(funcPointer.Groups["name"].Value, CodeSymbolKind.Member, declaration, string.Empty, source, [], string.Empty, parent));
                continue;
            }

            if (!typeEnd.Success)
            {
                continue;
            }

            var type = typeEnd.Groups["type"].Value.Trim();
            foreach (var part in typeEnd.Groups["names"].Value.Split(',', StringSplitOptions.TrimEntries))
            {
                var name = Regex.Match(part, @"[A-Za-z_]\w*").Value;
                if (name.Length == 0)
                {
                    continue;
                }

                symbols.Add(new CodeSymbol(name, CodeSymbolKind.Member, $"{type} {part}".Trim(), string.Empty, source, [], type, parent));
            }
        }

        return true;
    }
}
