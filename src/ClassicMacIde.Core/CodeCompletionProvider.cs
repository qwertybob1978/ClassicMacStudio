using System.Text.RegularExpressions;

namespace ClassicMacIde.Core;

public enum CompletionKind
{
    Project,
    Generated,
    Toolbox,
    Keyword,
    Identifier,
}

/// <summary>One suggestion for the code editor popup.</summary>
public sealed record CompletionSuggestion(
    string Text,
    CompletionKind Kind,
    string Description);

/// <summary>
/// Local, offline completion for C source: project and generated names,
/// Toolbox functions from the Retro68 headers, C keywords, and identifiers
/// already in the file. Pure logic; the editor shows the popup.
/// </summary>
public static partial class CodeCompletionProvider
{
    public static IReadOnlyList<string> Keywords { get; } =
    [
        "auto", "break", "case", "char", "const", "continue", "default", "do", "double", "else", "enum",
        "extern", "float", "for", "goto", "if", "int", "long", "register", "return", "short", "signed",
        "sizeof", "static", "struct", "switch", "typedef", "union", "unsigned", "void", "volatile", "while",
        "Boolean", "OSErr", "Str255", "Rect", "Point", "Handle", "Ptr", "DialogPtr", "WindowPtr", "EventRecord",
        "noErr", "true", "false", "NULL",
    ];

    [GeneratedRegex(@"[A-Za-z_]\w*")]
    private static partial Regex Word();

    /// <summary>The pattern of one C identifier (shared with the completion engine).</summary>
    public static Regex IdentifierPattern() => Word();

    // designer_form.h: "short MacStudioGetControlFooText(DialogPtr dialog, ...);" and "#define MACSTUDIO_ID_X "x""
    [GeneratedRegex(@"^\s*(?<ret>[A-Za-z_][\w \*]*?[\s\*]+)(?<name>(?:MacStudio|[A-Za-z_])\w*)\s*\((?<args>[^;{}]*)\)\s*;\s*$", RegexOptions.Multiline)]
    private static partial Regex HeaderFunction();

    [GeneratedRegex(@"^\s*#define\s+(?<name>MACSTUDIO_\w+)\s+(?<value>.+?)\s*$", RegexOptions.Multiline)]
    private static partial Regex HeaderMacro();

    /// <summary>Extracts the generated function and macro names from <c>designer_form.h</c>.</summary>
    public static IReadOnlyList<CompletionSuggestion> ParseGeneratedHeader(string headerText)
    {
        var items = new List<CompletionSuggestion>();
        foreach (Match match in HeaderFunction().Matches(headerText))
        {
            var ret = Regex.Replace(match.Groups["ret"].Value.Trim(), @"\s+", " ");
            items.Add(new(
                match.Groups["name"].Value,
                CompletionKind.Generated,
                $"{ret} {match.Groups["name"].Value}({Regex.Replace(match.Groups["args"].Value.Trim(), @"\s+", " ")})"));
        }

        foreach (Match match in HeaderMacro().Matches(headerText))
        {
            items.Add(new(match.Groups["name"].Value, CompletionKind.Generated, $"#define {match.Groups["name"].Value} {match.Groups["value"].Value}"));
        }

        return items;
    }

    /// <summary>Returns the identifier prefix that ends at <paramref name="caret"/>.</summary>
    public static string PrefixAt(string text, int caret)
    {
        var start = Math.Clamp(caret, 0, text.Length);
        var end = start;
        while (start > 0 && (char.IsLetterOrDigit(text[start - 1]) || text[start - 1] == '_'))
        {
            start--;
        }

        return text[start..end];
    }

    /// <summary>
    /// Suggests completions for the identifier ending at the caret. Order:
    /// generated names, project names, identifiers in the file, Toolbox, keywords.
    /// </summary>
    public static IReadOnlyList<CompletionSuggestion> Suggest(
        string text,
        int caret,
        IEnumerable<CompletionSuggestion> generated,
        IEnumerable<ToolboxFunction>? toolbox,
        int minimumPrefixLength = 2,
        int limit = 60)
    {
        var prefix = PrefixAt(text, caret);
        if (prefix.Length < minimumPrefixLength)
        {
            return [];
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<CompletionSuggestion>();

        bool Matches(string name) =>
            name.Length > prefix.Length &&
            name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);

        void Add(CompletionSuggestion suggestion)
        {
            if (result.Count < limit && Matches(suggestion.Text) && seen.Add(suggestion.Text))
            {
                result.Add(suggestion);
            }
        }

        foreach (var item in generated.OrderBy(g => g.Text, StringComparer.Ordinal))
        {
            Add(item);
        }

        var caretWordStart = caret - prefix.Length;
        foreach (Match match in Word().Matches(text))
        {
            if (match.Index != caretWordStart)
            {
                Add(new(match.Value, CompletionKind.Identifier, "in this file"));
            }
        }

        foreach (var function in toolbox ?? [])
        {
            Add(new(
                function.Name,
                CompletionKind.Toolbox,
                function.Trap is null ? function.Signature : $"{function.Signature}   [trap {function.Trap}]"));
        }

        foreach (var keyword in Keywords)
        {
            Add(new(keyword, CompletionKind.Keyword, "C keyword or common type"));
        }

        return result
            .OrderBy(s => Rank(s.Kind))
            .ThenBy(s => s.Text.Length)
            .ThenBy(s => s.Text, StringComparer.Ordinal)
            .ToArray();
    }

    // Generated and project names first, then words already in the file, then Toolbox, then keywords.
    private static int Rank(CompletionKind kind) => kind switch
    {
        CompletionKind.Project => 0,
        CompletionKind.Generated => 1,
        CompletionKind.Identifier => 2,
        CompletionKind.Toolbox => 3,
        _ => 4,
    };

    /// <summary>The word under <paramref name="caret"/> (for the reference lookup).</summary>
    public static string WordAt(string text, int caret)
    {
        var left = PrefixAt(text, caret);
        var end = Math.Clamp(caret, 0, text.Length);
        var right = end;
        while (right < text.Length && (char.IsLetterOrDigit(text[right]) || text[right] == '_'))
        {
            right++;
        }

        return left + text[end..right];
    }
}
