namespace ClassicMacIde.Core.CodeAssist;

/// <summary>The parameter tooltip of a call: the full signature, where each parameter sits in it, and which one the caret is in.</summary>
public sealed record SignatureInfo(
    CodeSymbol Symbol,
    string Label,
    IReadOnlyList<(int Start, int Length)> ParameterSpans,
    int ActiveParameter);

public static class SignatureHelp
{
    /// <summary>The innermost call the caret is inside: the called name and the zero-based argument index; null outside a call.</summary>
    public static (string Name, int ArgumentIndex, int OpenParen)? CallAt(string text, int caret)
    {
        caret = Math.Clamp(caret, 0, text.Length);
        var start = Math.Max(0, caret - 4000);
        var clean = ProjectSymbolIndex.StripCommentsAndStrings(text[start..caret]);
        var depth = 0;
        var commas = 0;
        for (var i = clean.Length - 1; i >= 0; i--)
        {
            var c = clean[i];
            if (c is ')' or ']')
            {
                depth++;
            }
            else if (c is '(' or '[')
            {
                if (depth > 0)
                {
                    depth--;
                    continue;
                }

                if (c == '[')
                {
                    return null;
                }

                var end = i;
                while (end > 0 && char.IsWhiteSpace(clean[end - 1]))
                {
                    end--;
                }

                var nameStart = end;
                while (nameStart > 0 && (char.IsLetterOrDigit(clean[nameStart - 1]) || clean[nameStart - 1] == '_'))
                {
                    nameStart--;
                }

                if (nameStart == end || char.IsDigit(clean[nameStart]))
                {
                    return null;
                }

                var name = clean[nameStart..end];
                return name is "if" or "while" or "for" or "switch" or "return" or "sizeof" ? null : (name, commas, start + i);
            }
            else if (c == ',' && depth == 0)
            {
                commas++;
            }
            else if (c is ';' or '{' or '}' && depth == 0)
            {
                return null;
            }
        }

        return null;
    }

    /// <summary>Signature help for the call at the caret, or null when the caret is not in a call of a known function.</summary>
    public static SignatureInfo? Find(string text, int caret, Func<string, CodeSymbol?> lookup)
    {
        if (CallAt(text, caret) is not var (name, index, _))
        {
            return null;
        }

        var symbol = lookup(name);
        if (symbol is null || (symbol.Kind != CodeSymbolKind.Function && !(symbol.Kind == CodeSymbolKind.Macro && symbol.Signature.Contains('('))))
        {
            return null;
        }

        return Describe(symbol, index);
    }

    /// <summary>Builds the label and parameter spans of a symbol for the given active argument.</summary>
    public static SignatureInfo Describe(CodeSymbol symbol, int activeIndex)
    {
        var label = symbol.Signature;
        var spans = new List<(int, int)>();
        var open = label.IndexOf('(');
        var cursor = open + 1;
        foreach (var parameter in symbol.Parameters)
        {
            var found = open < 0 ? -1 : label.IndexOf(parameter, cursor, StringComparison.Ordinal);
            if (found >= 0)
            {
                spans.Add((found, parameter.Length));
                cursor = found + parameter.Length;
            }
        }

        if (symbol.Variadic)
        {
            label = label.Contains("...", StringComparison.Ordinal) ? label : label[..^1] + ", ...)";
            var dots = label.LastIndexOf("...", StringComparison.Ordinal);
            if (dots >= 0)
            {
                spans.Add((dots, 3));
            }
        }

        var active = spans.Count == 0 ? -1 : activeIndex < spans.Count ? activeIndex : -1;
        return new SignatureInfo(symbol, label, spans, active);
    }
}
