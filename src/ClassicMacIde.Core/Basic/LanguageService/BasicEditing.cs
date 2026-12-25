using System.Text.RegularExpressions;

namespace ClassicMacIde.Core.Basic;

/// <summary>A name the editor offers, with what it is.</summary>
public sealed record BasicSuggestion(string Text, string Description);

/// <summary>A place of a program to jump to: a SUB, FUNCTION, WINDOW or label, with its line from 1.</summary>
public sealed record BasicOutlineItem(string Kind, string Name, int Line);

/// <summary>Completion, outline and RENUM for the code editor. They work on the text, also while it has errors.</summary>
public static partial class BasicEditing
{
    private static readonly string[] Statements =
    [
        "SELECT CASE", "CASE", "END SELECT", "WINDOW", "END WINDOW", "MENU", "MENUITEM", "LABEL", "BUTTON", "CHECKBOX", "RADIO",
        "TEXTBOX", "LISTBOX", "SLIDER", "PROGRESS", "PANEL", "SHOW", "HIDE", "WAIT EVENTS", "DOEVENTS", "QUIT", "MSGBOX",
        "ON CLICK", "ON CHANGE", "ON SELECT", "ON CLOSE", "ON KEY", "ON TIMER", "OPEN", "CLOSE", "WRITE", "KILL", "OUTPUT",
        "APPEND",
    ];

    [GeneratedRegex(@"""[^""]*""?|'.*$|\bREM\b.*$", RegexOptions.IgnoreCase)]
    private static partial Regex Masked();

    [GeneratedRegex(@"^\s*(?:\d+\s+)?(?:DECLARE\s+)?(SUB|FUNCTION)\s+([A-Za-z_]\w*\$?)", RegexOptions.IgnoreCase)]
    private static partial Regex Procedure();

    [GeneratedRegex(@"^\s*WINDOW\s+([A-Za-z_]\w*)", RegexOptions.IgnoreCase)]
    private static partial Regex Window();

    [GeneratedRegex(@"^\s*([A-Za-z_]\w*):(?!=)")]
    private static partial Regex Label();

    [GeneratedRegex(@"^\s*(?:MENUITEM|LABEL|BUTTON|CHECKBOX|RADIO|TEXTBOX|LISTBOX|SLIDER|PROGRESS|PANEL)\s+([A-Za-z_]\w*)", RegexOptions.IgnoreCase)]
    private static partial Regex Control();

    [GeneratedRegex(@"^\s*(?:DIM|STATIC|CONST)\s+(?:SHARED\s+)?(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex Declaration();

    [GeneratedRegex(@"(?:^|,)\s*([A-Za-z_]\w*\$?)")]
    private static partial Regex DeclaredName();

    [GeneratedRegex(@"^(\s*)(\d+)(?=\s|$|:)")]
    private static partial Regex LineNumber();

    [GeneratedRegex(@"\b(?:GOTO|GOSUB|RESTORE|THEN|ELSE)\s+(\d+(?:\s*,\s*\d+)*)", RegexOptions.IgnoreCase)]
    private static partial Regex Reference();

    /// <summary>The line without its strings and comment, with every other character in place.</summary>
    private static string Code(string line) => Masked().Replace(line, match => new string(' ', match.Length));

    private static string[] Lines(string source) => source.Replace("\r\n", "\n").Split('\n');

    public static IReadOnlyList<BasicOutlineItem> Outline(string source)
    {
        var items = new List<BasicOutlineItem>();
        var lines = Lines(source);
        for (var i = 0; i < lines.Length; i++)
        {
            var code = Code(lines[i]);
            if (code.TrimStart().StartsWith("DECLARE", StringComparison.OrdinalIgnoreCase)) continue;
            if (Procedure().Match(code) is { Success: true } procedure)
                items.Add(new(procedure.Groups[1].Value.ToUpperInvariant(), procedure.Groups[2].Value, i + 1));
            else if (Window().Match(code) is { Success: true } window) items.Add(new("WINDOW", window.Groups[1].Value, i + 1));
            else if (Label().Match(code) is { Success: true } label && !Parser.Reserved.Contains(label.Groups[1].Value, StringComparer.OrdinalIgnoreCase))
                items.Add(new("LABEL", label.Groups[1].Value, i + 1));
        }

        return items;
    }

    /// <summary>
    /// What fits at the caret: the properties after <c>control.</c>, else the words of the language and the names of the
    /// program that start with what is typed. <paramref name="start"/> is where the typed part begins.
    /// </summary>
    public static IReadOnlyList<BasicSuggestion> Complete(string source, int caret, out int start)
    {
        caret = Math.Clamp(caret, 0, source.Length);
        start = caret;
        while (start > 0 && (char.IsAsciiLetterOrDigit(source[start - 1]) || source[start - 1] is '_' or '$')) start--;
        var prefix = source[start..caret];
        var lineStart = start == 0 ? 0 : source.LastIndexOf('\n', start - 1) + 1;
        var before = source[lineStart..start];
        // Nothing is offered inside a string or a comment.
        if (before.Count(c => c == '"') % 2 == 1 || Code(before + "x")[^1] != 'x') return [];

        IEnumerable<BasicSuggestion> all;
        if (start > 0 && source[start - 1] == '.')
        {
            all = Binder.PropertyNames.Append("ITEM").Select(name => new BasicSuggestion(name, "Control property"));
        }
        else
        {
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in Outline(source)) names.TryAdd(item.Name, item.Kind);
            foreach (var line in Lines(source))
            {
                var code = Code(line);
                if (Control().Match(code) is { Success: true } control) names.TryAdd(control.Groups[1].Value, "Control");
                if (Declaration().Match(code) is not { Success: true } declaration) continue;
                // Commas inside bounds are not between names.
                var list = Regex.Replace(declaration.Groups[1].Value, @"\([^)]*\)", "");
                foreach (Match name in DeclaredName().Matches(list)) names.TryAdd(name.Groups[1].Value, "Variable or constant");
            }

            all = names.Select(pair => new BasicSuggestion(pair.Key, pair.Value))
                .Concat(Builtins.All.Select(item => new BasicSuggestion(item.Name, "Function")))
                .Concat(Parser.Reserved.Concat(Statements).Select(word => new BasicSuggestion(word, "Keyword")));
        }

        return all.Where(item => item.Text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .DistinctBy(item => item.Text, StringComparer.OrdinalIgnoreCase)
            .OrderBy(item => item.Text, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    /// <summary>
    /// Renumbers the numbered lines and the references to them. The main program and every SUB and FUNCTION are
    /// numbered on their own, each from <paramref name="first"/>. A reference to a number that does not exist stays.
    /// </summary>
    public static string Renumber(string source, int first = 10, int step = 10)
    {
        var newline = source.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = Lines(source);
        var scope = new int[lines.Length];
        var current = 0;
        var scopes = 0;
        for (var i = 0; i < lines.Length; i++)
        {
            var code = Code(lines[i]).TrimStart();
            if (Procedure().IsMatch(code) && !code.StartsWith("DECLARE", StringComparison.OrdinalIgnoreCase)) current = ++scopes;
            scope[i] = current;
            if (Regex.IsMatch(code, @"^(?:\d+\s+)?END\s+(SUB|FUNCTION)\b", RegexOptions.IgnoreCase)) current = 0;
        }

        var numbers = new Dictionary<(int, string), int>();
        var next = new Dictionary<int, int>();
        for (var i = 0; i < lines.Length; i++)
        {
            if (LineNumber().Match(Code(lines[i])) is not { Success: true } match) continue;
            var number = next.GetValueOrDefault(scope[i], first);
            numbers[(scope[i], match.Groups[2].Value)] = number;
            next[scope[i]] = number + step;
        }

        for (var i = 0; i < lines.Length; i++)
        {
            var code = Code(lines[i]);
            var edits = new List<(int At, int Length, string Text)>();
            if (LineNumber().Match(code) is { Success: true } own)
                edits.Add((own.Groups[2].Index, own.Groups[2].Length, numbers[(scope[i], own.Groups[2].Value)].ToString()));
            foreach (Match reference in Reference().Matches(code))
            {
                foreach (Match target in Regex.Matches(reference.Groups[1].Value, @"\d+"))
                {
                    if (numbers.TryGetValue((scope[i], target.Value), out var number))
                        edits.Add((reference.Groups[1].Index + target.Index, target.Length, number.ToString()));
                }
            }

            foreach (var (at, length, text) in edits.OrderByDescending(edit => edit.At))
                lines[i] = lines[i].Remove(at, length).Insert(at, text);
        }

        return string.Join(newline, lines);
    }
}
