using System.Text;
using System.Text.RegularExpressions;

namespace ClassicMacIde.Core;

public enum AdviceSeverity
{
    Note,
    Warning,
}

/// <summary>One piece of advice about the user's C source.</summary>
public sealed record AdviceItem(
    string File,
    int Line,
    AdviceSeverity Severity,
    string RuleId,
    string Message);

/// <summary>
/// Heuristic checks for classic Macintosh pitfalls in user C source. These are
/// text-based hints, not a compiler: they can miss problems and rarely
/// over-report, so each message says what to look at.
/// </summary>
public static partial class MacAdvisor
{
    private static readonly string[] YieldCalls =
    [
        "WaitNextEvent", "GetNextEvent", "EventAvail", "SystemTask", "StillDown",
        "WaitMouseUp", "MacStudioPumpEvents",
    ];

    /// <summary>Analyzes one source file.</summary>
    public static IReadOnlyList<AdviceItem> Analyze(string fileName, string source)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(source);
        var code = StripComments(source);
        var items = new List<AdviceItem>();
        CheckPascalStrings(fileName, code, items);
        CheckUnyieldingLoops(fileName, code, items);
        CheckConsoleIo(fileName, code, items);
        CheckLongPascalLiterals(fileName, code, items);
        return items.OrderBy(item => item.Line).ThenBy(item => item.RuleId).ToArray();
    }

    /// <summary>
    /// Replaces comments with spaces (keeping line breaks) and leaves string and
    /// character literals untouched.
    /// </summary>
    public static string StripComments(string source)
    {
        var result = new StringBuilder(source.Length);
        for (var i = 0; i < source.Length; i++)
        {
            var c = source[i];
            if (c == '"' || c == '\'')
            {
                var quote = c;
                result.Append(c);
                for (i++; i < source.Length; i++)
                {
                    result.Append(source[i]);
                    if (source[i] == '\\' && i + 1 < source.Length)
                    {
                        result.Append(source[++i]);
                    }
                    else if (source[i] == quote || source[i] == '\n')
                    {
                        break;
                    }
                }
            }
            else if (c == '/' && i + 1 < source.Length && source[i + 1] == '/')
            {
                while (i < source.Length && source[i] != '\n')
                {
                    result.Append(' ');
                    i++;
                }

                if (i < source.Length)
                {
                    result.Append('\n');
                }
            }
            else if (c == '/' && i + 1 < source.Length && source[i + 1] == '*')
            {
                result.Append("  ");
                for (i += 2; i < source.Length; i++)
                {
                    if (source[i] == '*' && i + 1 < source.Length && source[i + 1] == '/')
                    {
                        result.Append("  ");
                        i++;
                        break;
                    }

                    result.Append(source[i] == '\n' ? '\n' : ' ');
                }
            }
            else
            {
                result.Append(c);
            }
        }

        return result.ToString();
    }

    private static int LineOf(string code, int index)
    {
        var line = 1;
        for (var i = 0; i < index && i < code.Length; i++)
        {
            if (code[i] == '\n')
            {
                line++;
            }
        }

        return line;
    }

    // MacStudioSetControl<Id>Text(form, text) and MacStudioSetControlText(form, id, text)
    // take Pascal strings. A C literal needs a leading \p.
    [GeneratedRegex(@"\bMacStudioSetControl(?<id>\w*?)Text\s*\(")]
    private static partial Regex SetTextCall();

    private static void CheckPascalStrings(string file, string code, List<AdviceItem> items)
    {
        foreach (Match match in SetTextCall().Matches(code))
        {
            var open = match.Index + match.Length - 1;
            var arguments = SplitArguments(code, open);
            if (arguments is null)
            {
                continue;
            }

            var expected = match.Groups["id"].Length == 0 ? 3 : 2;
            if (arguments.Count != expected)
            {
                continue;
            }

            var text = arguments[^1].Trim();
            if (text.StartsWith('"') && !text.StartsWith("\"\\p", StringComparison.Ordinal))
            {
                items.Add(new AdviceItem(
                    file,
                    LineOf(code, match.Index),
                    AdviceSeverity.Warning,
                    "PASCAL001",
                    "This call takes a Pascal string, but the argument is a plain C string. " +
                    "Start the literal with \\p (for example \"\\pHello\") or convert it first; " +
                    "otherwise the first character is read as the length."));
            }
        }
    }

    [GeneratedRegex(@"\b(?:while\s*\(\s*(?:1|true)\s*\)|for\s*\(\s*;\s*;\s*\))\s*\{")]
    private static partial Regex InfiniteLoop();

    private static void CheckUnyieldingLoops(string file, string code, List<AdviceItem> items)
    {
        foreach (Match match in InfiniteLoop().Matches(code))
        {
            var open = match.Index + match.Length - 1;
            var close = FindMatchingBrace(code, open);
            if (close < 0)
            {
                continue;
            }

            var body = code[open..close];
            if (YieldCalls.Any(call => body.Contains(call, StringComparison.Ordinal)) ||
                BreakOrReturn().IsMatch(body))
            {
                continue;
            }

            items.Add(new AdviceItem(
                file,
                LineOf(code, match.Index),
                AdviceSeverity.Warning,
                "LOOP001",
                "This endless loop never calls WaitNextEvent (or similar) and never exits, so the " +
                "Mac will appear frozen. Call WaitNextEvent inside the loop, or do the work from " +
                "an event handler."));
        }
    }

    [GeneratedRegex(@"\b(?:break|return|exit)\b")]
    private static partial Regex BreakOrReturn();

    [GeneratedRegex(@"\b(?<fn>printf|puts|putchar|getchar|scanf|gets)\s*\(")]
    private static partial Regex ConsoleCall();

    private static void CheckConsoleIo(string file, string code, List<AdviceItem> items)
    {
        foreach (Match match in ConsoleCall().Matches(code))
        {
            // sprintf/fprintf contain "printf" but are not preceded by a word boundary here.
            items.Add(new AdviceItem(
                file,
                LineOf(code, match.Index),
                AdviceSeverity.Note,
                "IO001",
                $"{match.Groups["fn"].Value}() writes to a text console, which a graphical Mac " +
                "application does not have, so the output is lost. Show text in a control or use " +
                "MacStudioDebugLog to send it to the IDE."));
        }
    }

    [GeneratedRegex("\"\\\\p(?<text>(?:[^\"\\\\\\n]|\\\\.)*)\"")]
    private static partial Regex PascalLiteral();

    private static void CheckLongPascalLiterals(string file, string code, List<AdviceItem> items)
    {
        foreach (Match match in PascalLiteral().Matches(code))
        {
            var length = Regex.Unescape(match.Groups["text"].Value).Length;
            if (length > 255)
            {
                items.Add(new AdviceItem(
                    file,
                    LineOf(code, match.Index),
                    AdviceSeverity.Warning,
                    "PSTR001",
                    $"A Pascal string holds at most 255 characters; this literal has {length}."));
            }
        }
    }

    private static int FindMatchingBrace(string code, int open)
    {
        var depth = 0;
        for (var i = open; i < code.Length; i++)
        {
            var c = code[i];
            if (c is '"' or '\'')
            {
                var quote = c;
                for (i++; i < code.Length && code[i] != quote && code[i] != '\n'; i++)
                {
                    if (code[i] == '\\')
                    {
                        i++;
                    }
                }
            }
            else if (c == '{')
            {
                depth++;
            }
            else if (c == '}' && --depth == 0)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Splits the arguments of a call whose opening parenthesis is at <paramref name="open"/>.</summary>
    private static List<string>? SplitArguments(string code, int open)
    {
        var arguments = new List<string>();
        var depth = 0;
        var start = open + 1;
        for (var i = open; i < code.Length; i++)
        {
            var c = code[i];
            if (c is '"' or '\'')
            {
                var quote = c;
                for (i++; i < code.Length && code[i] != quote; i++)
                {
                    if (code[i] == '\\')
                    {
                        i++;
                    }
                }
            }
            else if (c is '(' or '[' or '{')
            {
                depth++;
            }
            else if (c is ')' or ']' or '}')
            {
                depth--;
                if (depth == 0)
                {
                    arguments.Add(code[start..i]);
                    return arguments;
                }
            }
            else if (c == ',' && depth == 1)
            {
                arguments.Add(code[start..i]);
                start = i + 1;
            }
            else if (c == ';')
            {
                return null;
            }
        }

        return null;
    }
}
