using System.Text.RegularExpressions;

namespace ClassicMacIde.Core.Help;

public enum InlineKind
{
    Text,
    Bold,
    Italic,
    Code,
    Link,
    Image,
}

/// <summary>A run of inline text. For links <see cref="Text"/> is the label and <see cref="Href"/> the target.</summary>
public sealed record MarkdownInline(InlineKind Kind, string Text, string? Href = null);

public enum BlockKind
{
    Heading,
    Paragraph,
    ListItem,
    Code,
    Table,
    Quote,
    Rule,
}

/// <summary>One block of a document. Table rows are in <see cref="Rows"/> (the first row is the header).</summary>
public sealed record MarkdownBlock(
    BlockKind Kind,
    int Level,
    string Text,
    bool Ordered = false,
    IReadOnlyList<IReadOnlyList<string>>? Rows = null)
{
    public IReadOnlyList<MarkdownInline> Inlines => MarkdownDocument.ParseInlines(Text);
}

/// <summary>
/// A small Markdown reader for the IDE manuals: headings, paragraphs, nested lists, fenced code, tables, quotes and
/// the inline forms bold, italic, code, link and image. It is the single parser behind the Help window, the help index
/// and its tests.
/// </summary>
public static partial class MarkdownDocument
{
    public static IReadOnlyList<MarkdownBlock> Parse(string markdown)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        var blocks = new List<MarkdownBlock>();
        var paragraph = new List<string>();
        List<List<string>>? table = null;
        var inCode = false;
        var code = new List<string>();

        void FlushParagraph()
        {
            if (paragraph.Count > 0)
            {
                blocks.Add(new MarkdownBlock(BlockKind.Paragraph, 0, string.Join(' ', paragraph)));
                paragraph.Clear();
            }
        }

        void FlushTable()
        {
            if (table is { Count: > 0 })
            {
                blocks.Add(new MarkdownBlock(BlockKind.Table, 0, string.Empty, Rows: table.Select(row => (IReadOnlyList<string>)row).ToList()));
            }

            table = null;
        }

        foreach (var raw in markdown.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            var line = raw.TrimEnd();
            var trimmed = line.Trim();
            if (trimmed.StartsWith("```", StringComparison.Ordinal))
            {
                FlushParagraph();
                FlushTable();
                if (inCode)
                {
                    blocks.Add(new MarkdownBlock(BlockKind.Code, 0, string.Join('\n', code)));
                    code.Clear();
                }

                inCode = !inCode;
                continue;
            }

            if (inCode)
            {
                code.Add(raw.TrimEnd('\r'));
                continue;
            }

            if (trimmed.StartsWith('|'))
            {
                FlushParagraph();
                var cells = trimmed.Trim('|').Split('|').Select(cell => cell.Trim()).ToList();
                if (cells.All(cell => SeparatorCell().IsMatch(cell)))
                {
                    continue;
                }

                (table ??= []).Add(cells);
                continue;
            }

            FlushTable();
            if (trimmed.Length == 0)
            {
                FlushParagraph();
                continue;
            }

            if (trimmed is "---" or "***" or "___")
            {
                FlushParagraph();
                blocks.Add(new MarkdownBlock(BlockKind.Rule, 0, string.Empty));
                continue;
            }

            var heading = HeadingLine().Match(trimmed);
            if (heading.Success)
            {
                FlushParagraph();
                blocks.Add(new MarkdownBlock(BlockKind.Heading, heading.Groups[1].Length, heading.Groups[2].Value.Trim()));
                continue;
            }

            var item = ListLine().Match(line);
            if (item.Success)
            {
                FlushParagraph();
                blocks.Add(new MarkdownBlock(
                    BlockKind.ListItem,
                    item.Groups[1].Length / 2,
                    item.Groups[3].Value.Trim(),
                    Ordered: char.IsDigit(item.Groups[2].Value[0])));
                continue;
            }

            if (trimmed.StartsWith('>'))
            {
                FlushParagraph();
                blocks.Add(new MarkdownBlock(BlockKind.Quote, 0, trimmed.TrimStart('>').Trim()));
                continue;
            }

            // An indented line right after a list item continues that item.
            if (paragraph.Count == 0 && line.StartsWith("  ", StringComparison.Ordinal) && blocks.Count > 0 && blocks[^1].Kind == BlockKind.ListItem)
            {
                var last = blocks[^1];
                blocks[^1] = last with { Text = last.Text + " " + trimmed };
                continue;
            }

            paragraph.Add(trimmed);
        }

        FlushParagraph();
        FlushTable();
        if (inCode && code.Count > 0)
        {
            blocks.Add(new MarkdownBlock(BlockKind.Code, 0, string.Join('\n', code)));
        }

        return blocks;
    }

    public static IReadOnlyList<MarkdownInline> ParseInlines(string text)
    {
        var result = new List<MarkdownInline>();
        var position = 0;
        foreach (Match match in InlinePattern().Matches(text))
        {
            if (match.Index > position)
            {
                result.Add(new MarkdownInline(InlineKind.Text, text[position..match.Index]));
            }

            position = match.Index + match.Length;
            if (match.Groups["img"].Success)
            {
                result.Add(new MarkdownInline(InlineKind.Image, match.Groups["imgalt"].Value, match.Groups["imgsrc"].Value));
            }
            else if (match.Groups["link"].Success)
            {
                result.Add(new MarkdownInline(InlineKind.Link, match.Groups["label"].Value.Replace("`", string.Empty, StringComparison.Ordinal), match.Groups["href"].Value));
            }
            else if (match.Groups["code"].Success)
            {
                result.Add(new MarkdownInline(InlineKind.Code, match.Groups["code"].Value));
            }
            else if (match.Groups["bold"].Success)
            {
                result.Add(new MarkdownInline(InlineKind.Bold, match.Groups["bold"].Value));
            }
            else
            {
                result.Add(new MarkdownInline(InlineKind.Italic, match.Groups["em"].Value));
            }
        }

        if (position < text.Length)
        {
            result.Add(new MarkdownInline(InlineKind.Text, text[position..]));
        }

        return result;
    }

    /// <summary>The plain text of a block, without markup (used for searching).</summary>
    public static string PlainText(MarkdownBlock block) => block.Kind switch
    {
        BlockKind.Table => string.Join(' ', block.Rows!.SelectMany(row => row).Select(cell => string.Concat(ParseInlines(cell).Select(i => i.Text)))),
        BlockKind.Code => block.Text,
        _ => string.Concat(block.Inlines.Select(inline => inline.Text)),
    };

    [GeneratedRegex(@"^(#{1,6})\s+(.+)$")]
    private static partial Regex HeadingLine();

    [GeneratedRegex(@"^(\s*)([-*+]|\d+\.)\s+(.*)$")]
    private static partial Regex ListLine();

    [GeneratedRegex(@"^:?-{3,}:?$")]
    private static partial Regex SeparatorCell();

    [GeneratedRegex(@"!\[(?<imgalt>[^\]]*)\]\((?<imgsrc>[^)\s]+)\)(?<img>)|\[(?<label>[^\]]+)\]\((?<href>[^)\s]+)\)(?<link>)|`(?<code>[^`]+)`|\*\*(?<bold>[^*]+)\*\*|\*(?<em>[^*\s][^*]*)\*")]
    private static partial Regex InlinePattern();
}
