namespace ClassicMacIde.Core.CodeAssist;

/// <summary>Finds the span of source text an editor action should work on when nothing is selected.</summary>
public static class CodeRegion
{
    /// <summary>
    /// The function definition that contains the caret (from the first line of its header, including a comment block right
    /// above it, to its closing brace), or null when the caret is not inside a function body.
    /// </summary>
    public static (int Start, int Length)? EnclosingFunction(string text, int caret)
    {
        caret = Math.Clamp(caret, 0, text.Length);
        var clean = ProjectSymbolIndex.StripCommentsAndStrings(text);
        var depth = 0;
        var open = -1;
        for (var i = 0; i < clean.Length; i++)
        {
            if (clean[i] == '{')
            {
                if (depth == 0)
                {
                    open = i;
                }

                depth++;
            }
            else if (clean[i] == '}' && depth > 0)
            {
                depth--;
                if (depth == 0 && open >= 0)
                {
                    if (caret > open && caret <= i + 1 && IsFunctionHead(clean, open))
                    {
                        var start = HeaderStart(clean, text, open);
                        return (start, i + 1 - start);
                    }

                    open = -1;
                }
            }
        }

        return null;
    }

    private static bool IsFunctionHead(string clean, int open)
    {
        var i = open - 1;
        while (i >= 0 && char.IsWhiteSpace(clean[i]))
        {
            i--;
        }

        return i >= 0 && clean[i] == ')';
    }

    private static int HeaderStart(string clean, string text, int open)
    {
        // Walk back over the header lines until a blank line, a closing brace, a semicolon or the start of the file.
        var lineStart = clean.LastIndexOf('\n', Math.Max(0, open - 1)) + 1;
        while (lineStart > 0)
        {
            var previousEnd = lineStart - 1;
            var previousStart = clean.LastIndexOf('\n', Math.Max(0, previousEnd - 1)) + 1;
            if (previousEnd <= 0 && previousStart == 0 && previousEnd < 0)
            {
                break;
            }

            var cleaned = clean[previousStart..previousEnd].Trim();
            var original = text[previousStart..previousEnd].Trim();
            if (cleaned.Length == 0 && original.Length == 0)
            {
                break;
            }

            if (cleaned.Length > 0 && (cleaned.EndsWith(';') || cleaned.EndsWith('}') || cleaned.EndsWith('{') || cleaned.StartsWith('#')))
            {
                break;
            }

            // A line that was only a comment is kept as the function's comment.
            lineStart = previousStart;
        }

        return lineStart;
    }
}
