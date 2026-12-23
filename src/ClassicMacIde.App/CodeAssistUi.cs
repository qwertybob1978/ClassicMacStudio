using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClassicMacIde.Core.CodeAssist;
using ICSharpCode.AvalonEdit.Rendering;

namespace ClassicMacIde.App;

/// <summary>
/// Draws the AI inline suggestion as grey text at the caret (not part of the document until the user presses Tab).
/// Only the first line is drawn inline; the rest is summarised so the editor layout does not jump.
/// </summary>
internal sealed class GhostTextGenerator : VisualLineElementGenerator
{
    private readonly Func<FontFamily> _font;
    private readonly Func<double> _size;

    public GhostTextGenerator(Func<FontFamily> font, Func<double> size)
    {
        _font = font;
        _size = size;
    }

    /// <summary>The suggested text, or null when no suggestion is showing.</summary>
    public string? Text { get; set; }

    /// <summary>The document offset the suggestion belongs at.</summary>
    public int Offset { get; set; }

    public override int GetFirstInterestedOffset(int startOffset) =>
        Text is not null && Offset >= startOffset && Offset <= CurrentContext.VisualLine.LastDocumentLine.EndOffset ? Offset : -1;

    public override VisualLineElement? ConstructElement(int offset)
    {
        if (Text is null || offset != Offset)
        {
            return null;
        }

        var lines = Text.Split('\n');
        var shown = lines[0].TrimEnd('\r');
        if (lines.Length > 1)
        {
            shown += $"   (+{lines.Length - 1} line{(lines.Length == 2 ? string.Empty : "s")}, Tab to accept)";
        }
        else
        {
            shown += "   (Tab)";
        }

        var block = new TextBlock
        {
            Text = shown,
            Foreground = new SolidColorBrush(Color.FromArgb(150, 128, 128, 128)),
            FontFamily = _font(),
            FontSize = _size(),
            FontStyle = FontStyles.Italic,
            IsHitTestVisible = false,
        };
        return new InlineObjectElement(0, block);
    }
}

/// <summary>Shows the result of an AI code action: the reply, or a diff the user accepts hunk by hunk. Nothing is applied here.</summary>
internal sealed class AiResultWindow : Window
{
    private readonly List<(int Hunk, CheckBox Box)> _hunks = [];
    private readonly TextDiff? _diff;

    /// <summary>The text with the accepted changes, or null when the user rejected everything or the window shows only text.</summary>
    public string? AcceptedText { get; private set; }

    public bool HasDiff => _diff is not null;

    public int HunkCount => _hunks.Count;

    /// <summary>
    /// A window for one result. <paramref name="proposed"/> is the replacement code for actions that change code; null for
    /// Explain and Review (reply shown as Markdown). <paramref name="sent"/> is exactly what was sent to the model.
    /// </summary>
    public AiResultWindow(string title, string connection, string sent, string? original, string? proposed, string reply, Window? owner)
    {
        Title = "AI - " + title;
        Width = 880;
        Height = 640;
        Owner = owner;
        WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        SetResourceReference(BackgroundProperty, "Theme.Window");
        SetResourceReference(ForegroundProperty, "Theme.WindowText");

        var root = new DockPanel { Margin = new Thickness(12) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);

        var sentBox = new TextBox
        {
            Text = sent,
            IsReadOnly = true,
            FontFamily = new FontFamily("Consolas"),
            TextWrapping = TextWrapping.Wrap,
            MaxHeight = 160,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        var expander = new Expander
        {
            Header = $"What was sent to the model ({sent.Length:N0} characters, secrets removed)",
            Content = sentBox,
            Margin = new Thickness(0, 8, 0, 0),
        };
        DockPanel.SetDock(expander, Dock.Bottom);
        root.Children.Add(expander);

        var header = new TextBlock
        {
            Text = proposed is null
                ? $"{connection}. This is advice only; nothing in your project changes."
                : $"{connection}. Review the proposed change. Nothing is applied until you press Apply.",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8),
        };
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        if (proposed is not null && original is not null)
        {
            _diff = TextDiff.Compute(original, proposed);
            root.Children.Add(new ScrollViewer { Content = BuildDiff(_diff), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto });
            var apply = new Button { Content = "Apply selected changes", IsDefault = true, Padding = new Thickness(14, 4, 14, 4), Margin = new Thickness(0, 0, 8, 0), IsEnabled = _diff.HasChanges };
            apply.Click += (_, _) => Apply();
            buttons.Children.Add(apply);
            var reject = new Button { Content = "Reject", IsCancel = true, Padding = new Thickness(14, 4, 14, 4) };
            buttons.Children.Add(reject);
            if (!_diff.HasChanges)
            {
                header.Text = $"{connection}. The model proposes no change.";
            }
        }
        else
        {
            var view = new ChatMarkdownView();
            view.Complete(reply);
            root.Children.Add(new ScrollViewer { Content = view, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(4) });
            var copy = new Button { Content = "Copy", Padding = new Thickness(14, 4, 14, 4), Margin = new Thickness(0, 0, 8, 0) };
            copy.Click += (_, _) => Clipboard.SetText(reply);
            buttons.Children.Add(copy);
            buttons.Children.Add(new Button { Content = "Close", IsCancel = true, IsDefault = true, Padding = new Thickness(14, 4, 14, 4) });
        }

        Content = root;
    }

    private void Apply()
    {
        if (_diff is null)
        {
            return;
        }

        var accepted = _hunks.Where(item => item.Box.IsChecked == true).Select(item => item.Hunk).ToHashSet();
        AcceptedText = accepted.Count == 0 ? null : _diff.Apply(accepted);
        DialogResult = AcceptedText is not null;
    }

    private UIElement BuildDiff(TextDiff diff)
    {
        var panel = new StackPanel();
        var font = new FontFamily("Consolas");
        var lines = diff.Lines;
        var shownHunks = new HashSet<int>();
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (line.Kind == DiffLineKind.Same)
            {
                var near = (i > 0 && lines[i - 1].Hunk >= 0) || (i > 1 && lines[i - 2].Hunk >= 0) ||
                           (i + 1 < lines.Count && lines[i + 1].Hunk >= 0) || (i + 2 < lines.Count && lines[i + 2].Hunk >= 0);
                if (!near)
                {
                    if (panel.Children.Count > 0 && panel.Children[^1] is not TextBlock { Tag: "gap" })
                    {
                        panel.Children.Add(new TextBlock { Text = "   ...", Tag = "gap", Foreground = Brushes.Gray, FontFamily = font });
                    }

                    continue;
                }

                panel.Children.Add(new TextBlock { Text = "    " + line.Text, FontFamily = font, Foreground = Brushes.Gray });
                continue;
            }

            if (shownHunks.Add(line.Hunk))
            {
                var box = new CheckBox { Content = $"Change {shownHunks.Count} of {diff.HunkCount}", IsChecked = true, Margin = new Thickness(0, 8, 0, 2), FontWeight = FontWeights.SemiBold };
                _hunks.Add((line.Hunk, box));
                panel.Children.Add(box);
            }

            var added = line.Kind == DiffLineKind.Added;
            panel.Children.Add(new Border
            {
                Background = new SolidColorBrush(added ? Color.FromArgb(70, 46, 160, 67) : Color.FromArgb(70, 215, 58, 73)),
                Child = new TextBlock { Text = (added ? "+   " : "-   ") + line.Text, FontFamily = font },
            });
        }

        if (!diff.HasChanges)
        {
            panel.Children.Add(new TextBlock { Text = "No differences.", Margin = new Thickness(0, 8, 0, 0) });
        }

        return panel;
    }
}
