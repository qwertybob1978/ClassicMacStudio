using System.Text;

namespace ClassicMacIde.Core.Ai;

public enum ChatInlineKind
{
    Text,
    Bold,
    Italic,
    BoldItalic,
    Code,
    Link,
}

/// <summary>A styled run of text. <see cref="Url"/> is set for links only.</summary>
public sealed record ChatInline(ChatInlineKind Kind, string Text, string? Url = null);

public enum ChatBlockKind
{
    Paragraph,
    Heading,
    Code,
    ListItem,
    Quote,
    Rule,
    Table,
}

/// <summary>
/// One block of a chat answer. Code blocks keep their text verbatim in <see cref="Code"/>. Tables keep their cells in
/// <see cref="Rows"/> (the first row is the header).
/// </summary>
public sealed record ChatBlock(
    ChatBlockKind Kind,
    IReadOnlyList<ChatInline> Inlines,
    int Level = 0,
    bool Ordered = false,
    int Number = 0,
    string? Language = null,
    string? Code = null,
    IReadOnlyList<IReadOnlyList<string>>? Rows = null);

/// <summary>
/// A small Markdown reader for assistant answers: headings, paragraphs, bullet and numbered lists, block quotes, fenced code,
/// rules, tables, and inline bold, italic, code and links. Unfinished input (a streaming answer) renders as far as it goes;
/// an unclosed code fence shows what has arrived. Nothing here executes or fetches anything.
/// </summary>
public static class ChatMarkdown
{
    public static IReadOnlyList<ChatBlock> Parse(string? markdown)
    {
        var blocks = new List<ChatBlock>();
        var lines = (markdown ?? string.Empty).ReplaceLineEndings("\n").Split('\n');
        var paragraph = new List<string>();

        void FlushParagraph()
        {
            if (paragraph.Count > 0)
            {
                blocks.Add(new ChatBlock(ChatBlockKind.Paragraph, ParseInlines(string.Join(' ', paragraph.Select(l => l.Trim())))));
                paragraph.Clear();
            }
        }

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var trimmed = line.TrimStart();
            if (trimmed.StartsWith("```", StringComparison.Ordinal) || trimmed.StartsWith("~~~", StringComparison.Ordinal))
            {
                FlushParagraph();
                var fence = trimmed[..3];
                var language = trimmed[3..].Trim();
                var code = new StringBuilder();
                i++;
                while (i < lines.Length && !lines[i].TrimStart().StartsWith(fence, StringComparison.Ordinal))
                {
                    if (code.Length > 0)
                    {
                        code.Append('\n');
                    }

                    code.Append(lines[i]);
                    i++;
                }

                blocks.Add(new ChatBlock(ChatBlockKind.Code, [], Language: language.Length == 0 ? null : language, Code: code.ToString()));
                continue;
            }

            if (trimmed.Length == 0)
            {
                FlushParagraph();
                continue;
            }

            if (IsRule(trimmed))
            {
                FlushParagraph();
                blocks.Add(new ChatBlock(ChatBlockKind.Rule, []));
                continue;
            }

            var level = HeadingLevel(trimmed);
            if (level > 0)
            {
                FlushParagraph();
                blocks.Add(new ChatBlock(ChatBlockKind.Heading, ParseInlines(trimmed[level..].Trim().TrimEnd('#').Trim()), level));
                continue;
            }

            if (trimmed.StartsWith('>'))
            {
                FlushParagraph();
                blocks.Add(new ChatBlock(ChatBlockKind.Quote, ParseInlines(trimmed.TrimStart('>').Trim())));
                continue;
            }

            if (trimmed.StartsWith('|') && i + 1 < lines.Length && IsTableSeparator(lines[i + 1]))
            {
                FlushParagraph();
                var rows = new List<IReadOnlyList<string>> { SplitRow(trimmed) };
                i += 2;
                while (i < lines.Length && lines[i].TrimStart().StartsWith('|'))
                {
                    rows.Add(SplitRow(lines[i].TrimStart()));
                    i++;
                }

                i--;
                blocks.Add(new ChatBlock(ChatBlockKind.Table, [], Rows: rows));
                continue;
            }

            if (TryListItem(line, out var indent, out var ordered, out var number, out var itemText))
            {
                FlushParagraph();
                blocks.Add(new ChatBlock(ChatBlockKind.ListItem, ParseInlines(itemText), indent / 2, ordered, number));
                continue;
            }

            paragraph.Add(line);
        }

        FlushParagraph();
        return blocks;
    }

    /// <summary>The inline runs of one line or paragraph.</summary>
    public static IReadOnlyList<ChatInline> ParseInlines(string text)
    {
        var runs = new List<ChatInline>();
        var plain = new StringBuilder();

        void Flush()
        {
            if (plain.Length > 0)
            {
                runs.Add(new ChatInline(ChatInlineKind.Text, plain.ToString()));
                plain.Clear();
            }
        }

        var i = 0;
        while (i < text.Length)
        {
            var c = text[i];
            if (c == '\\' && i + 1 < text.Length && "\\`*_[]()#>|~".Contains(text[i + 1]))
            {
                plain.Append(text[i + 1]);
                i += 2;
                continue;
            }

            if (c == '`')
            {
                var end = text.IndexOf('`', i + 1);
                if (end > i)
                {
                    Flush();
                    runs.Add(new ChatInline(ChatInlineKind.Code, text[(i + 1)..end]));
                    i = end + 1;
                    continue;
                }
            }

            if (c is '*' or '_')
            {
                var count = 1;
                while (i + count < text.Length && text[i + count] == c && count < 3)
                {
                    count++;
                }

                // "_" inside a word (snake_case) is not emphasis.
                var wordInside = c == '_' && i > 0 && char.IsLetterOrDigit(text[i - 1]);
                var marker = new string(c, count);
                var end = wordInside ? -1 : text.IndexOf(marker, i + count, StringComparison.Ordinal);
                if (end > i + count && !char.IsWhiteSpace(text[i + count]))
                {
                    Flush();
                    var kind = count == 3 ? ChatInlineKind.BoldItalic : count == 2 ? ChatInlineKind.Bold : ChatInlineKind.Italic;
                    runs.Add(new ChatInline(kind, text[(i + count)..end]));
                    i = end + count;
                    continue;
                }

                plain.Append(marker);
                i += count;
                continue;
            }

            if (c == '[')
            {
                var close = text.IndexOf("](", i + 1, StringComparison.Ordinal);
                var end = close > 0 ? text.IndexOf(')', close + 2) : -1;
                if (close > 0 && end > close)
                {
                    Flush();
                    runs.Add(new ChatInline(ChatInlineKind.Link, text[(i + 1)..close], text[(close + 2)..end].Trim()));
                    i = end + 1;
                    continue;
                }
            }

            plain.Append(c);
            i++;
        }

        Flush();
        return runs;
    }

    /// <summary>True for a link the chat may open: web addresses only.</summary>
    public static bool IsSafeLink(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";

    private static int HeadingLevel(string trimmed)
    {
        var level = 0;
        while (level < trimmed.Length && trimmed[level] == '#')
        {
            level++;
        }

        return level is >= 1 and <= 6 && level < trimmed.Length && trimmed[level] == ' ' ? level : 0;
    }

    private static bool IsRule(string trimmed)
    {
        var compact = trimmed.Replace(" ", string.Empty);
        return compact.Length >= 3 && (compact.All(c => c == '-') || compact.All(c => c == '*') || compact.All(c => c == '_'));
    }

    private static bool IsTableSeparator(string line)
    {
        var t = line.Trim();
        return t.StartsWith('|') && t.Contains('-') && t.All(c => c is '|' or '-' or ':' or ' ');
    }

    private static IReadOnlyList<string> SplitRow(string line) =>
        line.Trim().Trim('|').Split('|').Select(cell => cell.Trim()).ToArray();

    private static bool TryListItem(string line, out int indent, out bool ordered, out int number, out string text)
    {
        indent = line.Length - line.TrimStart().Length;
        var t = line.TrimStart();
        ordered = false;
        number = 0;
        text = string.Empty;
        if (t.Length > 2 && t[0] is '-' or '*' or '+' && t[1] == ' ')
        {
            text = t[2..].Trim();
            return true;
        }

        var digits = 0;
        while (digits < t.Length && char.IsAsciiDigit(t[digits]))
        {
            digits++;
        }

        if (digits is > 0 and < 5 && digits + 1 < t.Length && t[digits] is '.' or ')' && t[digits + 1] == ' ')
        {
            ordered = true;
            number = int.Parse(t[..digits]);
            text = t[(digits + 2)..].Trim();
            return true;
        }

        return false;
    }
}
