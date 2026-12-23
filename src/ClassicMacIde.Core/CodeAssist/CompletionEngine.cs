using System.Text.RegularExpressions;

namespace ClassicMacIde.Core.CodeAssist;

/// <summary>What the caret is doing: typing a name, a member after "." or "->", a header name, or a preprocessor directive.</summary>
public enum CompletionContextKind
{
    None,
    Identifier,
    Member,
    Include,
    Directive,
}

/// <summary>The syntactic context of the caret. <see cref="Key"/> is the IntelliCode context the picks are filed under.</summary>
public sealed record CompletionContext(
    CompletionContextKind Kind,
    string Prefix,
    int PrefixStart,
    string Key,
    string? MemberExpression = null,
    string? IncludeQuote = null);

/// <summary>One entry of the completion list.</summary>
public sealed record CompletionItem(
    string Label,
    string InsertText,
    CodeSymbolKind Kind,
    string Detail,
    string Documentation,
    double Score,
    string Origin,
    CodeSymbol? Symbol = null,
    CodeSnippet? Snippet = null);

/// <summary>
/// The completion engine: it merges the project index, the platform catalog, generated names, Toolbox names, snippets,
/// keywords and identifiers of the open file, filters them by the typed prefix and ranks them. The ranking is: how well the
/// name matches, what kind of thing it is, platform and included-header boosts, and the IntelliCode statistics. Pure
/// logic with no UI types; the editor shows the list.
/// </summary>
public sealed partial class CompletionEngine
{
    private static readonly string[] Keywords =
    [
        "auto", "break", "case", "char", "const", "continue", "default", "do", "double", "else", "enum", "extern", "float",
        "for", "goto", "if", "int", "long", "register", "return", "short", "signed", "sizeof", "static", "struct", "switch",
        "typedef", "union", "unsigned", "void", "volatile", "while", "NULL", "true", "false",
    ];

    private static readonly string[] Directives = ["include", "define", "undef", "if", "ifdef", "ifndef", "else", "elif", "endif", "pragma", "error"];

    private readonly object _gate = new();
    private IReadOnlyList<CodeSymbol> _external = [];

    public CompletionEngine(ProjectSymbolIndex index, IntelliCodeStore? intelliCode = null, string platformId = "mac")
    {
        Index = index;
        IntelliCode = intelliCode;
        PlatformId = platformId;
    }

    public ProjectSymbolIndex Index { get; }

    /// <summary>The usage statistics, or null when IntelliCode is off.</summary>
    public IntelliCodeStore? IntelliCode { get; set; }

    public string PlatformId { get; set; }

    /// <summary>Project header files for include completion (file names relative to the source folder).</summary>
    public IReadOnlyList<string> ProjectHeaders { get; set; } = [];

    /// <summary>Names that do not come from the project index or the catalog: generated form names and Toolbox functions.</summary>
    public void SetExternalSymbols(IEnumerable<CodeSymbol> symbols)
    {
        lock (_gate) { _external = [.. symbols]; }
    }

    private IReadOnlyList<CodeSymbol> External
    {
        get { lock (_gate) { return _external; } }
    }

    [GeneratedRegex(@"^[ \t]*#[ \t]*include[ \t]*(?<q>[<""])(?<partial>[^>""\r\n]*)$")]
    private static partial Regex IncludeLine();

    [GeneratedRegex(@"^[ \t]*#[ \t]*(?<partial>[A-Za-z]*)$")]
    private static partial Regex DirectiveLine();

    [GeneratedRegex(@"#\s*include\s*[<""](?<name>[^>""\r\n]+)[>""]")]
    private static partial Regex IncludedHeader();

    /// <summary>Works out the context at the caret.</summary>
    public static CompletionContext Analyze(string text, int caret)
    {
        caret = Math.Clamp(caret, 0, text.Length);
        var lineStart = text.LastIndexOf('\n', Math.Max(0, caret - 1)) + 1;
        if (caret == 0)
        {
            lineStart = 0;
        }

        var linePrefix = text[lineStart..caret];
        var include = IncludeLine().Match(linePrefix);
        if (include.Success)
        {
            var partial = include.Groups["partial"].Value;
            return new CompletionContext(CompletionContextKind.Include, partial, caret - partial.Length, "include", null, include.Groups["q"].Value);
        }

        var directive = DirectiveLine().Match(linePrefix);
        if (directive.Success)
        {
            var partial = directive.Groups["partial"].Value;
            return new CompletionContext(CompletionContextKind.Directive, partial, caret - partial.Length, "directive");
        }

        var prefix = CodeCompletionProvider.PrefixAt(text, caret);
        var start = caret - prefix.Length;
        if (InCommentOrString(text, caret))
        {
            return new CompletionContext(CompletionContextKind.None, prefix, start, "none");
        }

        // Member access: expression, then "." or "->", then the typed prefix.
        var before = start;
        while (before > 0 && text[before - 1] is ' ' or '\t')
        {
            before--;
        }

        if (before >= 1 && (text[before - 1] == '.' || (before >= 2 && text[before - 2] == '-' && text[before - 1] == '>')))
        {
            var operatorStart = text[before - 1] == '.' ? before - 1 : before - 2;
            var expressionEnd = operatorStart;
            var expressionStart = expressionEnd;
            while (expressionStart > 0 && (char.IsLetterOrDigit(text[expressionStart - 1]) || text[expressionStart - 1] is '_' or '.' or '>' or '-' or '[' or ']'))
            {
                expressionStart--;
            }

            var expression = text[expressionStart..expressionEnd];
            var type = expression.Length == 0 ? "?" : expression;
            return new CompletionContext(CompletionContextKind.Member, prefix, start, $"member:{type}", expression);
        }

        return new CompletionContext(CompletionContextKind.Identifier, prefix, start, IdentifierKey(text, start));
    }

    private static string IdentifierKey(string text, int prefixStart)
    {
        var call = SignatureHelp.CallAt(text, prefixStart);
        if (call is { } c)
        {
            return $"arg:{c.Name}:{c.ArgumentIndex}";
        }

        var i = prefixStart;
        while (i > 0 && char.IsWhiteSpace(text[i - 1]))
        {
            i--;
        }

        if (i == 0)
        {
            return "after:start";
        }

        var end = i;
        if (char.IsLetterOrDigit(text[i - 1]) || text[i - 1] == '_')
        {
            while (i > 0 && (char.IsLetterOrDigit(text[i - 1]) || text[i - 1] == '_'))
            {
                i--;
            }

            return "after:" + text[i..end];
        }

        return "after:" + text[i - 1];
    }

    private static bool InCommentOrString(string text, int caret)
    {
        if (caret == 0 || text.Length > 300_000)
        {
            return false;
        }

        // Only the current line and the block comments that might span it matter; stripping a window is enough.
        var windowStart = Math.Max(0, caret - 6000);
        var window = text[windowStart..caret];
        var clean = ProjectSymbolIndex.StripCommentsAndStrings(window + "x");
        var last = window.Length - 1;
        return last >= 0 && !char.IsWhiteSpace(window[last]) && clean[last] == ' ';
    }

    /// <summary>
    /// Completion items for the caret, best first. <paramref name="forced"/> is true for Ctrl+Space, which also offers
    /// names with no prefix typed. <paramref name="currentFile"/> is the open file (its own declarations come from the text).
    /// </summary>
    public IReadOnlyList<CompletionItem> Complete(
        string text, int caret, bool forced, string? currentFile = null, int limit = 80, CancellationToken cancellationToken = default)
    {
        var context = Analyze(text, caret);
        switch (context.Kind)
        {
            case CompletionContextKind.None:
                return [];
            case CompletionContextKind.Include:
                return Rank(IncludeItems(context), context, limit);
            case CompletionContextKind.Directive:
                return Rank(Directives.Select(d => new CompletionItem(d, d, CodeSymbolKind.Keyword, "#" + d, "Preprocessor directive.", 0, "directive")), context, limit);
            case CompletionContextKind.Member:
                return Rank(MemberItems(text, caret, context), context, limit);
        }

        if (context.Prefix.Length == 0 && !forced)
        {
            return [];
        }

        cancellationToken.ThrowIfCancellationRequested();
        var items = new Dictionary<string, CompletionItem>(StringComparer.Ordinal);
        var included = IncludedHeaders(text);

        void Add(CompletionItem item)
        {
            if (!items.TryGetValue(item.Label, out var existing) || item.Score > existing.Score)
            {
                items[item.Label] = item;
            }
        }

        // 1. Project symbols (the open file is read from the live text so unsaved edits show up at once).
        var local = currentFile is null ? [] : ProjectSymbolIndex.Extract(text, Path.GetFileName(currentFile));
        foreach (var symbol in local.Concat(Index.Snapshot(currentFile)))
        {
            Add(FromSymbol(symbol, "project", 14, included));
        }

        cancellationToken.ThrowIfCancellationRequested();

        // 2. Generated names and Toolbox.
        foreach (var symbol in External)
        {
            Add(FromSymbol(symbol, symbol.Source == "designer_form.h" ? "generated" : "toolbox", 12, included));
        }

        // 3. The platform catalog: native libraries rank above the portable ones.
        foreach (var section in SymbolCatalog.Sections.Where(section => SymbolCatalog.Applies(section, PlatformId)))
        {
            var native = section.Platforms.Length > 0;
            var weight = native ? 11 : section.IsGameLibrary ? 9 : 5;
            if (included.Contains(section.Header))
            {
                weight += 6;
            }

            foreach (var symbol in SymbolCatalog.For(PlatformId).Where(s => s.Source == section.Header))
            {
                Add(FromSymbol(symbol, native ? "platform" : "library", weight, included));
            }
        }

        // 4. Snippets and keywords.
        foreach (var snippet in SnippetCatalog.For(PlatformId))
        {
            Add(new CompletionItem(snippet.Trigger, snippet.Trigger, CodeSymbolKind.Snippet, "snippet: " + snippet.Description, snippet.Description, 3, "snippet", null, snippet));
        }

        foreach (var keyword in Keywords)
        {
            Add(new CompletionItem(keyword, keyword, CodeSymbolKind.Keyword, "C keyword", "C keyword or standard type.", 0, "keyword"));
        }

        // 5. Other words of the open file.
        var caretWordStart = context.PrefixStart;
        foreach (Match word in CodeCompletionProvider.IdentifierPattern().Matches(text))
        {
            if (word.Index != caretWordStart && word.Length > 2 && !items.ContainsKey(word.Value) && !char.IsDigit(word.Value[0]))
            {
                items[word.Value] = new CompletionItem(word.Value, word.Value, CodeSymbolKind.Variable, "in this file", "Word used in this file.", 6, "file");
            }
        }

        return Rank(items.Values, context, limit);
    }

    private CompletionItem FromSymbol(CodeSymbol symbol, string origin, double weight, HashSet<string> included)
    {
        var detail = symbol.Signature;
        if (symbol.Source.Length > 0 && symbol.Source.EndsWith(".h", StringComparison.OrdinalIgnoreCase) && !included.Contains(symbol.Source) &&
            origin is "platform" or "library")
        {
            detail += $"   [needs #include <{symbol.Source}>]";
        }

        var documentation = symbol.Description;
        return new CompletionItem(symbol.Name, symbol.Name, symbol.Kind, detail, documentation, weight, origin, symbol);
    }

    private static HashSet<string> IncludedHeaders(string text)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in IncludedHeader().Matches(text))
        {
            set.Add(match.Groups["name"].Value);
        }

        return set;
    }

    private IEnumerable<CompletionItem> IncludeItems(CompletionContext context)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (context.IncludeQuote == "\"")
        {
            foreach (var header in ProjectHeaders)
            {
                if (names.Add(header))
                {
                    yield return new CompletionItem(header, header, CodeSymbolKind.Header, "project header", "Header in this project.", 10, "project");
                }
            }
        }

        foreach (var header in SymbolCatalog.Headers(PlatformId))
        {
            if (names.Add(header))
            {
                yield return new CompletionItem(header, header, CodeSymbolKind.Header, "library header", "Header of a library available on this platform.", 6, "library");
            }
        }

        if (context.IncludeQuote == "<")
        {
            foreach (var header in ProjectHeaders)
            {
                if (names.Add(header))
                {
                    yield return new CompletionItem(header, header, CodeSymbolKind.Header, "project header", "Header in this project.", 4, "project");
                }
            }
        }
    }

    private IEnumerable<CompletionItem> MemberItems(string text, int caret, CompletionContext context)
    {
        var types = ResolveMemberTypes(text, context.MemberExpression ?? string.Empty);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var type in types)
        {
            foreach (var member in Index.MembersOf(type))
            {
                if (seen.Add(member.Name))
                {
                    yield return new CompletionItem(member.Name, member.Name, CodeSymbolKind.Member, member.Signature, $"Member of {type}.", 14, "project", member);
                }
            }

            if (SymbolCatalog.KnownStructs.TryGetValue(type, out var known))
            {
                foreach (var name in known.Where(seen.Add))
                {
                    yield return new CompletionItem(name, name, CodeSymbolKind.Member, $"{type}.{name}", $"Member of {type}.", 12, "library");
                }
            }
        }

        if (seen.Count == 0 && types.Count == 0)
        {
            // Unknown type: offer every member name in the project, low rank, rather than nothing.
            foreach (var member in Index.Snapshot().Where(s => s.Kind == CodeSymbolKind.Member && seen.Add(s.Name)))
            {
                yield return new CompletionItem(member.Name, member.Name, CodeSymbolKind.Member, member.Signature, $"Member of {member.Parent}.", 1, "project", member);
            }
        }
    }

    /// <summary>Resolves the type names of an expression like <c>win.widgets</c> or <c>p-&gt;pos</c> using declarations in the text and the index.</summary>
    private List<string> ResolveMemberTypes(string text, string expression)
    {
        var parts = Regex.Split(expression, @"\.|->").Select(part => Regex.Replace(part, @"\[[^\]]*\]", string.Empty).Trim()).Where(part => part.Length > 0).ToArray();
        if (parts.Length == 0)
        {
            return [];
        }

        var type = TypeOfVariable(text, parts[0]);
        for (var i = 1; i < parts.Length && type is not null; i++)
        {
            var member = Index.MembersOf(type).FirstOrDefault(m => m.Name == parts[i]);
            type = member is null ? null : TypeNameOf(member.ReturnType);
        }

        return type is null ? [] : [type];
    }

    private string? TypeOfVariable(string text, string name)
    {
        var clean = ProjectSymbolIndex.StripCommentsAndStrings(text);
        var declaration = Regex.Matches(clean, $@"(?<type>(?:struct\s+|union\s+|enum\s+)?[A-Za-z_]\w*)[\s\*]+(?:const\s+)?{Regex.Escape(name)}\s*(?:\[[^\]]*\])?\s*[;,=\)]");
        foreach (Match match in declaration.Cast<Match>().Reverse())
        {
            var type = TypeNameOf(match.Groups["type"].Value);
            if (type is not null && type is not ("return" or "else" or "case"))
            {
                return type;
            }
        }

        var variable = Index.Snapshot().FirstOrDefault(s => s.Kind == CodeSymbolKind.Variable && s.Name == name);
        return variable is null ? null : TypeNameOf(variable.ReturnType);
    }

    private static string? TypeNameOf(string declared)
    {
        var words = Regex.Matches(declared, @"[A-Za-z_]\w*").Select(m => m.Value)
            .Where(w => w is not ("const" or "static" or "extern" or "volatile" or "struct" or "union" or "enum" or "unsigned" or "signed")).ToArray();
        return words.Length == 0 ? null : words[^1];
    }

    // ---- ranking ----

    /// <summary>How well a name matches the typed prefix, 0 for no match: prefix beats word-initials beats substring beats subsequence.</summary>
    public static double MatchScore(string prefix, string name)
    {
        if (prefix.Length == 0)
        {
            return 40;
        }

        if (name.StartsWith(prefix, StringComparison.Ordinal))
        {
            return name.Length == prefix.Length ? 100 : 90;
        }

        if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return name.Length == prefix.Length ? 95 : 80;
        }

        var initials = WordInitials(name);
        if (initials.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return 62;
        }

        if (name.Contains(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return 50;
        }

        var p = 0;
        foreach (var ch in name)
        {
            if (p < prefix.Length && char.ToLowerInvariant(ch) == char.ToLowerInvariant(prefix[p]))
            {
                p++;
            }
        }

        return p == prefix.Length && prefix.Length >= 2 ? 30 : 0;
    }

    private static string WordInitials(string name)
    {
        var builder = new System.Text.StringBuilder();
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (c == '_')
            {
                continue;
            }

            if (i == 0 || name[i - 1] == '_' || (char.IsUpper(c) && !char.IsUpper(name[i - 1])))
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }

    private IReadOnlyList<CompletionItem> Rank(IEnumerable<CompletionItem> items, CompletionContext context, int limit)
    {
        var store = IntelliCode;
        var ranked = new List<CompletionItem>();
        foreach (var item in items)
        {
            var match = MatchScore(context.Prefix, item.Label);
            if (match <= 0 || (context.Prefix.Length > 0 && item.Label.Length == context.Prefix.Length && item.Label == context.Prefix && item.Kind != CodeSymbolKind.Function))
            {
                continue;
            }

            var boost = store?.Boost(context.Key, item.Label) ?? 0;
            ranked.Add(item with { Score = match + item.Score + boost * 40 });
        }

        return [.. ranked.OrderByDescending(i => i.Score).ThenBy(i => i.Label.Length).ThenBy(i => i.Label, StringComparer.Ordinal).Take(limit)];
    }

    // ---- lookup (signature help, hover) ----

    /// <summary>Finds what a name means: the open file's and the project's declarations first, then generated and Toolbox names, then the platform catalog.</summary>
    public CodeSymbol? Lookup(string name, string? text = null, string? currentFile = null)
    {
        if (text is not null)
        {
            var local = ProjectSymbolIndex.Extract(text, Path.GetFileName(currentFile ?? string.Empty))
                .FirstOrDefault(symbol => symbol.Name == name && symbol.Kind != CodeSymbolKind.Member);
            if (local is not null)
            {
                return local;
            }
        }

        return Index.Find(name)
            ?? External.FirstOrDefault(symbol => symbol.Name == name)
            ?? SymbolCatalog.Find(PlatformId, name);
    }

    /// <summary>Signature help for the call at the caret.</summary>
    public SignatureInfo? Signature(string text, int caret, string? currentFile = null) =>
        SignatureHelp.Find(text, caret, name => Lookup(name, text, currentFile));

    /// <summary>Quick info text for a name (hover), or null when it is unknown.</summary>
    public string? QuickInfo(string name, string? text = null, string? currentFile = null)
    {
        var symbol = Lookup(name, text, currentFile);
        if (symbol is null)
        {
            return null;
        }

        var where = symbol.Source.Length > 0 ? $"\n({symbol.Source})" : string.Empty;
        return symbol.Description.Length > 0 ? $"{symbol.Signature}\n{symbol.Description}{where}" : $"{symbol.Signature}{where}";
    }
}
