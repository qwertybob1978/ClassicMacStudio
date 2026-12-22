using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using ClassicMacIde.Core.Help;

namespace ClassicMacIde.App;

/// <summary>Turns the blocks of a help topic into a themed <see cref="FlowDocument"/>.</summary>
internal sealed class HelpMarkdownRenderer(HelpIndex index, Action<HelpLink> navigate)
{
    private static readonly FontFamily CodeFont = new("Consolas");

    public FlowDocument Render(HelpTopic topic)
    {
        var document = new FlowDocument
        {
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 14,
            PagePadding = new Thickness(28, 20, 28, 40),
            LineHeight = 21,
            ColumnWidth = double.PositiveInfinity,
            TextAlignment = TextAlignment.Left,
        };
        document.SetResourceReference(FlowDocument.BackgroundProperty, "Theme.Window");
        document.SetResourceReference(FlowDocument.ForegroundProperty, "Theme.WindowText");

        var source = index.Sources.First(s => s.Id == topic.SourceId);
        document.Blocks.Add(Heading(topic.Title, 1));
        var caption = new Paragraph(new Run(source.Title)) { FontSize = 12, Margin = new Thickness(0, 0, 0, 10) };
        caption.SetResourceReference(TextElement.ForegroundProperty, "Theme.MutedText");
        document.Blocks.Add(caption);

        var number = 0;
        foreach (var block in topic.Blocks)
        {
            number = block is { Kind: BlockKind.ListItem, Ordered: true } ? number + 1 : 0;
            document.Blocks.Add(Convert(block, topic.SourceId, number));
        }

        var children = index.ChildrenOf(topic.Id).ToList();
        if (children.Count > 0)
        {
            document.Blocks.Add(Heading("In this section", 3));
            foreach (var child in children)
            {
                var item = new Paragraph { Margin = new Thickness(18, 2, 0, 2) };
                item.Inlines.Add(new Run("\u2022 "));
                item.Inlines.Add(LinkTo(child.Title, new HelpLink(HelpLinkKind.Topic, child.Id, "topic:" + child.Id)));
                document.Blocks.Add(item);
            }
        }

        return document;
    }

    private Block Convert(MarkdownBlock block, string sourceId, int number)
    {
        switch (block.Kind)
        {
            case BlockKind.Heading:
                return Heading(block.Text, Math.Min(block.Level + 1, 4));
            case BlockKind.ListItem:
                var item = new Paragraph { Margin = new Thickness(14 + (block.Level * 20), 1, 0, 1) };
                item.Inlines.Add(new Run(block.Ordered ? number + ". " : "\u2022 "));
                AddInlines(item.Inlines, block.Inlines, sourceId);
                return item;
            case BlockKind.Code:
                var code = new Paragraph { FontFamily = CodeFont, FontSize = 12.5, Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 6, 0, 8), LineHeight = 17 };
                code.SetResourceReference(TextElement.BackgroundProperty, "Theme.Surface");
                var lines = block.Text.Split('\n');
                for (var i = 0; i < lines.Length; i++)
                {
                    if (i > 0)
                    {
                        code.Inlines.Add(new LineBreak());
                    }

                    code.Inlines.Add(new Run(lines[i]));
                }

                return code;
            case BlockKind.Quote:
                var quote = new Paragraph { Margin = new Thickness(12, 4, 0, 4), Padding = new Thickness(10, 2, 0, 2), BorderThickness = new Thickness(3, 0, 0, 0) };
                quote.SetResourceReference(Block.BorderBrushProperty, "Theme.Accent");
                AddInlines(quote.Inlines, block.Inlines, sourceId);
                return quote;
            case BlockKind.Rule:
                var rule = new Paragraph { FontSize = 1, Margin = new Thickness(0, 6, 0, 6), BorderThickness = new Thickness(0, 0, 0, 1) };
                rule.SetResourceReference(Block.BorderBrushProperty, "Theme.SurfaceBorder");
                return rule;
            case BlockKind.Table:
                return Table(block, sourceId);
            default:
                var paragraph = new Paragraph { Margin = new Thickness(0, 4, 0, 8) };
                AddInlines(paragraph.Inlines, block.Inlines, sourceId);
                return paragraph;
        }
    }

    private Table Table(MarkdownBlock block, string sourceId)
    {
        var rows = block.Rows!;
        var columns = rows.Max(row => row.Count);
        var table = new Table { CellSpacing = 0, Margin = new Thickness(0, 6, 0, 10) };
        for (var c = 0; c < columns; c++)
        {
            table.Columns.Add(new TableColumn { Width = new GridLength(1, GridUnitType.Star) });
        }

        var group = new TableRowGroup();
        for (var r = 0; r < rows.Count; r++)
        {
            var row = new TableRow();
            for (var c = 0; c < columns; c++)
            {
                var paragraph = new Paragraph { Margin = new Thickness(0), FontSize = 13 };
                if (c < rows[r].Count)
                {
                    AddInlines(paragraph.Inlines, MarkdownDocument.ParseInlines(rows[r][c]), sourceId);
                }

                if (r == 0)
                {
                    paragraph.FontWeight = FontWeights.SemiBold;
                }

                var cell = new TableCell(paragraph) { Padding = new Thickness(6, 4, 6, 4), BorderThickness = new Thickness(0.5) };
                cell.SetResourceReference(TableCell.BorderBrushProperty, "Theme.SurfaceBorder");
                if (r == 0)
                {
                    cell.SetResourceReference(TableCell.BackgroundProperty, "Theme.Surface");
                }

                row.Cells.Add(cell);
            }

            group.Rows.Add(row);
        }

        table.RowGroups.Add(group);
        return table;
    }

    private static Paragraph Heading(string text, int level)
    {
        var size = level switch { 1 => 26.0, 2 => 20.0, 3 => 16.0, _ => 14.0 };
        var heading = new Paragraph(new Run(text.Replace("`", string.Empty, StringComparison.Ordinal)))
        {
            FontSize = size,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, level == 1 ? 0 : 14, 0, level == 1 ? 0 : 6),
        };
        heading.SetResourceReference(TextElement.ForegroundProperty, level == 1 ? "Theme.Accent" : "Theme.WindowText");
        return heading;
    }

    private void AddInlines(InlineCollection target, IEnumerable<MarkdownInline> inlines, string sourceId)
    {
        foreach (var inline in inlines)
        {
            switch (inline.Kind)
            {
                case InlineKind.Bold:
                    target.Add(new Bold(new Run(inline.Text)));
                    break;
                case InlineKind.Italic:
                    target.Add(new Italic(new Run(inline.Text)));
                    break;
                case InlineKind.Code:
                    var code = new Run(inline.Text) { FontFamily = CodeFont, FontSize = 12.5 };
                    code.SetResourceReference(TextElement.BackgroundProperty, "Theme.Surface");
                    target.Add(code);
                    break;
                case InlineKind.Image:
                    var figure = new Italic(new Run("[" + (inline.Text.Length > 0 ? inline.Text : "figure") + "]"));
                    figure.SetResourceReference(TextElement.ForegroundProperty, "Theme.MutedText");
                    target.Add(figure);
                    break;
                case InlineKind.Link:
                    var link = index.ResolveLink(inline.Href!, sourceId);
                    if (link.Kind is HelpLinkKind.Topic or HelpLinkKind.External)
                    {
                        target.Add(LinkTo(inline.Text, link));
                    }
                    else
                    {
                        // A file the help does not carry: show the label as text.
                        target.Add(new Run(inline.Text));
                    }

                    break;
                default:
                    target.Add(new Run(inline.Text));
                    break;
            }
        }
    }

    private Hyperlink LinkTo(string text, HelpLink link)
    {
        var hyperlink = new Hyperlink(new Run(text)) { ToolTip = link.Kind == HelpLinkKind.External ? link.Target : null };
        hyperlink.SetResourceReference(TextElement.ForegroundProperty, "Theme.Accent");
        hyperlink.Click += (_, _) => navigate(link);
        return hyperlink;
    }
}
