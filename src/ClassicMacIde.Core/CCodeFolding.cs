namespace ClassicMacIde.Core;

/// <summary>A foldable region of C/C++ source: <see cref="Start"/> to <see cref="End"/> (exclusive offsets).</summary>
public sealed record CFoldRegion(int Start, int End, string Title);

/// <summary>
/// Finds foldable regions in C, C++ and Rez source: brace blocks that span
/// more than one line and multi-line block comments. Braces inside strings,
/// character literals and comments are ignored.
/// </summary>
public static class CCodeFolding
{
    public static IReadOnlyList<CFoldRegion> Find(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var regions = new List<CFoldRegion>();
        var open = new Stack<int>();
        var i = 0;
        while (i < text.Length)
        {
            var c = text[i];
            if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
            {
                while (i < text.Length && text[i] != '\n')
                {
                    i++;
                }

                continue;
            }

            if (c == '/' && i + 1 < text.Length && text[i + 1] == '*')
            {
                var start = i;
                var end = text.IndexOf("*/", i + 2, StringComparison.Ordinal);
                i = end < 0 ? text.Length : end + 2;
                if (text.AsSpan(start, i - start).Contains('\n'))
                {
                    regions.Add(new CFoldRegion(start, i, "/* ... */"));
                }

                continue;
            }

            if (c is '"' or '\'')
            {
                i = SkipLiteral(text, i, c);
                continue;
            }

            if (c == '{')
            {
                open.Push(i);
            }
            else if (c == '}' && open.Count > 0)
            {
                var start = open.Pop();
                var end = i + 1;
                if (text.AsSpan(start, end - start).Contains('\n'))
                {
                    regions.Add(new CFoldRegion(start, end, "{ ... }"));
                }
            }

            i++;
        }

        return regions.OrderBy(region => region.Start).ToArray();
    }

    private static int SkipLiteral(string text, int index, char quote)
    {
        var i = index + 1;
        while (i < text.Length && text[i] != quote && text[i] != '\n')
        {
            i += text[i] == '\\' ? 2 : 1;
        }

        return Math.Min(i + 1, text.Length);
    }
}
