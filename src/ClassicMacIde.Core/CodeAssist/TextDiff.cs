using System.Text;

namespace ClassicMacIde.Core.CodeAssist;

public enum DiffLineKind
{
    Same,
    Removed,
    Added,
}

public sealed record DiffLine(DiffLineKind Kind, string Text, int Hunk);

/// <summary>
/// A line diff between the original text and a proposed replacement, grouped into hunks so the user can accept or reject
/// each change on its own. <see cref="Apply"/> builds the text for any set of accepted hunks; accepting all gives the
/// proposal, accepting none gives the original.
/// </summary>
public sealed class TextDiff
{
    private readonly string _newline;
    private readonly bool _trailingNewline;

    private TextDiff(IReadOnlyList<DiffLine> lines, int hunkCount, string newline, bool trailingNewline)
    {
        Lines = lines;
        HunkCount = hunkCount;
        _newline = newline;
        _trailingNewline = trailingNewline;
    }

    public IReadOnlyList<DiffLine> Lines { get; }

    /// <summary>Number of changed regions (each a run of removed and/or added lines).</summary>
    public int HunkCount { get; }

    public bool HasChanges => HunkCount > 0;

    /// <summary>Computes the diff with a longest-common-subsequence on lines (inputs are small: a selection or one function).</summary>
    public static TextDiff Compute(string original, string proposed)
    {
        var newline = original.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var trailing = original.EndsWith('\n');
        var a = SplitLines(original);
        var b = SplitLines(proposed);

        // Trim the common head and tail first: most AI edits touch a few lines.
        var head = 0;
        while (head < a.Length && head < b.Length && a[head] == b[head])
        {
            head++;
        }

        var tail = 0;
        while (tail < a.Length - head && tail < b.Length - head && a[a.Length - 1 - tail] == b[b.Length - 1 - tail])
        {
            tail++;
        }

        var am = a[head..(a.Length - tail)];
        var bm = b[head..(b.Length - tail)];
        var middle = LcsDiff(am, bm);

        var lines = new List<DiffLine>();
        lines.AddRange(a[..head].Select(text => new DiffLine(DiffLineKind.Same, text, -1)));
        lines.AddRange(middle);
        lines.AddRange(a[(a.Length - tail)..].Select(text => new DiffLine(DiffLineKind.Same, text, -1)));

        // Number the hunks: consecutive non-Same lines form one.
        var numbered = new List<DiffLine>(lines.Count);
        var hunk = -1;
        var inHunk = false;
        foreach (var line in lines)
        {
            if (line.Kind == DiffLineKind.Same)
            {
                inHunk = false;
                numbered.Add(line with { Hunk = -1 });
            }
            else
            {
                if (!inHunk)
                {
                    hunk++;
                    inHunk = true;
                }

                numbered.Add(line with { Hunk = hunk });
            }
        }

        return new TextDiff(numbered, hunk + 1, newline, trailing);
    }

    private static string[] SplitLines(string text)
    {
        if (text.Length == 0)
        {
            return [];
        }

        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal);
        if (normalized.EndsWith('\n'))
        {
            normalized = normalized[..^1];
        }

        return normalized.Split('\n');
    }

    private static List<DiffLine> LcsDiff(string[] a, string[] b)
    {
        var result = new List<DiffLine>();
        if (a.Length == 0 || b.Length == 0 || (long)a.Length * b.Length > 4_000_000)
        {
            result.AddRange(a.Select(text => new DiffLine(DiffLineKind.Removed, text, 0)));
            result.AddRange(b.Select(text => new DiffLine(DiffLineKind.Added, text, 0)));
            return result;
        }

        var table = new int[a.Length + 1, b.Length + 1];
        for (var i = a.Length - 1; i >= 0; i--)
        {
            for (var j = b.Length - 1; j >= 0; j--)
            {
                table[i, j] = a[i] == b[j] ? table[i + 1, j + 1] + 1 : Math.Max(table[i + 1, j], table[i, j + 1]);
            }
        }

        int x = 0, y = 0;
        while (x < a.Length && y < b.Length)
        {
            if (a[x] == b[y])
            {
                result.Add(new DiffLine(DiffLineKind.Same, a[x], -1));
                x++;
                y++;
            }
            else if (table[x + 1, y] >= table[x, y + 1])
            {
                result.Add(new DiffLine(DiffLineKind.Removed, a[x++], 0));
            }
            else
            {
                result.Add(new DiffLine(DiffLineKind.Added, b[y++], 0));
            }
        }

        while (x < a.Length)
        {
            result.Add(new DiffLine(DiffLineKind.Removed, a[x++], 0));
        }

        while (y < b.Length)
        {
            result.Add(new DiffLine(DiffLineKind.Added, b[y++], 0));
        }

        return result;
    }

    /// <summary>The text with the accepted hunks applied and the others left as in the original.</summary>
    public string Apply(IReadOnlySet<int> acceptedHunks)
    {
        var builder = new List<string>();
        foreach (var line in Lines)
        {
            var accepted = line.Hunk >= 0 && acceptedHunks.Contains(line.Hunk);
            switch (line.Kind)
            {
                case DiffLineKind.Same:
                    builder.Add(line.Text);
                    break;
                case DiffLineKind.Removed when !accepted:
                    builder.Add(line.Text);
                    break;
                case DiffLineKind.Added when accepted:
                    builder.Add(line.Text);
                    break;
            }
        }

        var text = string.Join(_newline, builder);
        return builder.Count > 0 && _trailingNewline ? text + _newline : text;
    }

    /// <summary>The text with every hunk applied (the model's proposal, in the original's line-ending style).</summary>
    public string ApplyAll() => Apply(Enumerable.Range(0, HunkCount).ToHashSet());

    /// <summary>A unified-style rendering for logs and tests: "+" added, "-" removed, two spaces for unchanged.</summary>
    public string ToUnifiedText()
    {
        var builder = new StringBuilder();
        foreach (var line in Lines)
        {
            builder.Append(line.Kind switch { DiffLineKind.Added => "+ ", DiffLineKind.Removed => "- ", _ => "  " }).AppendLine(line.Text);
        }

        return builder.ToString();
    }
}
