using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using ClassicMacIde.Core.Ai;

namespace ClassicMacIde.App;

/// <summary>
/// A read-only, selectable view of an assistant answer in Markdown. While the answer streams in, <see cref="Append"/> adds
/// text and the view redraws at most every 80 ms; <see cref="Complete"/> draws the final text. Links open only for http(s).
/// </summary>
internal sealed class ChatMarkdownView : RichTextBox
{
    private static readonly FontFamily CodeFont = new("Consolas");
    private readonly StringBuilder _text = new();
    private readonly DispatcherTimer _redraw = new() { Interval = TimeSpan.FromMilliseconds(80) };

    public ChatMarkdownView()
    {
        IsReadOnly = true;
        IsDocumentEnabled = true;
        BorderThickness = new Thickness(0);
        Background = Brushes.Transparent;
        VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        Padding = new Thickness(0);
        _redraw.Tick += (_, _) =>
        {
            _redraw.Stop();
            Draw();
        };
        Draw();
    }

    public string Markdown => _text.ToString();

    public void Append(string delta)
    {
        _text.Append(delta);
        if (!_redraw.IsEnabled)
        {
            _redraw.Start();
        }
    }

    public void Complete(string? finalText = null)
    {
        _redraw.Stop();
        if (!string.IsNullOrEmpty(finalText))
        {
            _text.Clear().Append(finalText);
        }

        Draw();
    }

    private void Draw()
    {
        var document = new FlowDocument { PagePadding = new Thickness(0), FontSize = 12.5, LineHeight = 18 };
        document.SetResourceReference(FlowDocument.ForegroundProperty, "Theme.WindowText");
        document.PageWidth = Math.Max(200, ActualWidth - 4);
        foreach (var block in ChatMarkdown.Parse(_text.ToString()))
        {
            document.Blocks.Add(Convert(block));
        }

        Document = document;
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        if (Document is not null && sizeInfo.WidthChanged)
        {
            Document.PageWidth = Math.Max(200, ActualWidth - 4);
        }
    }

    private static Block Convert(ChatBlock block)
    {
        switch (block.Kind)
        {
            case ChatBlockKind.Heading:
                var heading = new Paragraph { Margin = new Thickness(0, 8, 0, 3), FontWeight = FontWeights.SemiBold, FontSize = block.Level switch { 1 => 20, 2 => 17, 3 => 15, _ => 13.5 } };
                AddInlines(heading.Inlines, block.Inlines);
                return heading;
            case ChatBlockKind.Code:
                var code = new Paragraph(new Run(block.Code ?? string.Empty))
                {
                    FontFamily = CodeFont,
                    FontSize = 12,
                    Padding = new Thickness(8, 6, 8, 6),
                    Margin = new Thickness(0, 4, 0, 6),
                    LineHeight = 16,
                };
                code.SetResourceReference(TextElement.BackgroundProperty, "Theme.EditorBackground");
                code.SetResourceReference(TextElement.ForegroundProperty, "Theme.EditorText");
                return code;
            case ChatBlockKind.ListItem:
                var item = new Paragraph { Margin = new Thickness(14 + block.Level * 16, 1, 0, 1) };
                item.Inlines.Add(new Run(block.Ordered ? $"{block.Number}. " : "\u2022 "));
                AddInlines(item.Inlines, block.Inlines);
                return item;
            case ChatBlockKind.Quote:
                var quote = new Paragraph { Margin = new Thickness(8, 2, 0, 4), Padding = new Thickness(8, 0, 0, 0), BorderThickness = new Thickness(3, 0, 0, 0) };
                quote.SetResourceReference(Block.BorderBrushProperty, "Theme.SurfaceBorder");
                quote.SetResourceReference(TextElement.ForegroundProperty, "Theme.MutedText");
                AddInlines(quote.Inlines, block.Inlines);
                return quote;
            case ChatBlockKind.Rule:
                var rule = new Paragraph { Margin = new Thickness(0, 6, 0, 6), BorderThickness = new Thickness(0, 0, 0, 1), FontSize = 2 };
                rule.SetResourceReference(Block.BorderBrushProperty, "Theme.SurfaceBorder");
                return rule;
            case ChatBlockKind.Table:
                return Table(block.Rows ?? []);
            default:
                var paragraph = new Paragraph { Margin = new Thickness(0, 0, 0, 6) };
                AddInlines(paragraph.Inlines, block.Inlines);
                return paragraph;
        }
    }

    private static Table Table(IReadOnlyList<IReadOnlyList<string>> rows)
    {
        var table = new Table { CellSpacing = 0, Margin = new Thickness(0, 2, 0, 6) };
        var columns = rows.Count == 0 ? 0 : rows.Max(r => r.Count);
        for (var c = 0; c < columns; c++)
        {
            table.Columns.Add(new TableColumn());
        }

        var group = new TableRowGroup();
        for (var r = 0; r < rows.Count; r++)
        {
            var row = new TableRow();
            for (var c = 0; c < columns; c++)
            {
                var paragraph = new Paragraph { Margin = new Thickness(0) };
                AddInlines(paragraph.Inlines, ChatMarkdown.ParseInlines(c < rows[r].Count ? rows[r][c] : string.Empty));
                if (r == 0)
                {
                    paragraph.FontWeight = FontWeights.SemiBold;
                }

                var cell = new TableCell(paragraph) { Padding = new Thickness(5, 2, 5, 2), BorderThickness = new Thickness(0.5) };
                cell.SetResourceReference(Block.BorderBrushProperty, "Theme.SurfaceBorder");
                row.Cells.Add(cell);
            }

            group.Rows.Add(row);
        }

        table.RowGroups.Add(group);
        return table;
    }

    private static void AddInlines(InlineCollection target, IReadOnlyList<ChatInline> inlines)
    {
        foreach (var inline in inlines)
        {
            switch (inline.Kind)
            {
                case ChatInlineKind.Bold:
                    target.Add(new Bold(new Run(inline.Text)));
                    break;
                case ChatInlineKind.Italic:
                    target.Add(new Italic(new Run(inline.Text)));
                    break;
                case ChatInlineKind.BoldItalic:
                    target.Add(new Bold(new Italic(new Run(inline.Text))));
                    break;
                case ChatInlineKind.Code:
                    var code = new Run(inline.Text) { FontFamily = CodeFont };
                    code.SetResourceReference(TextElement.BackgroundProperty, "Theme.EditorBackground");
                    target.Add(code);
                    break;
                case ChatInlineKind.Link when ChatMarkdown.IsSafeLink(inline.Url):
                    var link = new Hyperlink(new Run(inline.Text)) { NavigateUri = new Uri(inline.Url!), ToolTip = inline.Url };
                    link.RequestNavigate += (_, e) =>
                    {
                        Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
                        e.Handled = true;
                    };
                    target.Add(link);
                    break;
                case ChatInlineKind.Link:
                    target.Add(new Run(inline.Text));
                    break;
                default:
                    target.Add(new Run(inline.Text));
                    break;
            }
        }
    }
}
