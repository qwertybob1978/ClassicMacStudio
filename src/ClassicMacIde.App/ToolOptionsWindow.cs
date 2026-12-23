using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using ClassicMacIde.Core;

namespace ClassicMacIde.App;

/// <summary>Tools &gt; Options &gt; Tool directories: one folder per third-party tool or asset root, with a validation indicator.</summary>
public sealed class ToolOptionsWindow : Window
{
    private sealed record Row(ToolDirectoryDefinition Definition, TextBox Box, Ellipse Light, TextBlock Status);

    private readonly List<Row> _rows = [];
    private readonly TextBox _feedbackEmail = new() { Padding = new Thickness(3) };
    private readonly TextBlock _feedbackProblem = new() { TextWrapping = TextWrapping.Wrap };
    private readonly string? _repositoryRoot;

    public ToolOptionsWindow(IReadOnlyDictionary<string, string> current, string? repositoryRoot, string feedbackEmail = "")
    {
        Title = "Options";
        Width = 860;
        Height = 640;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        _repositoryRoot = repositoryRoot;

        var list = new StackPanel { Margin = new Thickness(12) };
        list.Children.Add(new TextBlock
        {
            Text = "Folders of the third-party tools, ROMs and disk images the IDE uses. A folder set here wins over the tool's " +
                   "environment variable, which wins over the auto-detected default. The settings are per user and never stored in a project.",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8),
        });
        list.Children.Add(new TextBlock { Text = "Feedback", FontWeight = FontWeights.Bold, FontSize = 14, Margin = new Thickness(0, 4, 0, 4) });
        list.Children.Add(new TextBlock
        {
            Text = "The address that Help > Send feedback and the crash dialog mail their report to, through your mail program (you press Send there). " +
                   "Empty by default: with no address the report can only be copied or saved. Also settable as FeedbackEmail in settings.json.",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 4),
        });
        _feedbackEmail.Text = feedbackEmail;
        list.Children.Add(_feedbackEmail);
        _feedbackProblem.Foreground = Brushes.Firebrick;
        list.Children.Add(_feedbackProblem);
        _feedbackEmail.TextChanged += (_, _) => _feedbackProblem.Text =
            _feedbackEmail.Text.Trim().Length == 0 || ClassicMacIde.Core.Feedback.FeedbackMail.IsValidAddress(_feedbackEmail.Text)
                ? string.Empty
                : "This does not look like a single mail address.";
        foreach (var group in ToolDirectoryCatalog.All.GroupBy(d => d.Group))
        {
            list.Children.Add(new TextBlock { Text = group.Key, FontWeight = FontWeights.Bold, FontSize = 14, Margin = new Thickness(0, 12, 0, 4) });
            foreach (var definition in group)
            {
                list.Children.Add(CreateRow(definition, current.TryGetValue(definition.Id, out var value) ? value : string.Empty));
            }
        }

        var ok = new Button { Content = "Save", IsDefault = true, Width = 80, Margin = new Thickness(0, 0, 8, 0) };
        ok.Click += (_, _) =>
        {
            if (_feedbackEmail.Text.Trim().Length > 0 && !ClassicMacIde.Core.Feedback.FeedbackMail.IsValidAddress(_feedbackEmail.Text))
            {
                _feedbackProblem.Text = "Enter one mail address, or leave the field empty.";
                return;
            }

            DialogResult = true;
        };
        var cancel = new Button { Content = "Cancel", IsCancel = true, Width = 80 };
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(12),
            Children = { ok, cancel },
        };
        var root = new DockPanel();
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);
        root.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = root;
    }

    /// <summary>The feedback address; empty when none is set.</summary>
    public string FeedbackEmail => _feedbackEmail.Text.Trim();

    /// <summary>The folders the user set; empty entries are left out (they use the environment or the default).</summary>
    public IReadOnlyDictionary<string, string> Result => _rows
        .Where(row => !string.IsNullOrWhiteSpace(row.Box.Text))
        .ToDictionary(row => row.Definition.Id, row => row.Box.Text.Trim());

    private UIElement CreateRow(ToolDirectoryDefinition definition, string value)
    {
        var grid = new Grid { Margin = new Thickness(0, 3, 0, 3) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });

        var label = new TextBlock { Text = definition.Label, VerticalAlignment = VerticalAlignment.Center, ToolTip = definition.Hint };
        var box = new TextBox { Text = value, Margin = new Thickness(0, 0, 4, 0), VerticalContentAlignment = VerticalAlignment.Center, ToolTip = definition.Hint };
        var browse = new Button { Content = "...", Width = 28, Margin = new Thickness(0, 0, 6, 0), IsEnabled = definition.Kind == ToolDirectoryKind.Folder };
        var light = new Ellipse { Width = 10, Height = 10, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        var status = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var statusPanel = new StackPanel { Orientation = Orientation.Horizontal, Children = { light, status } };
        Grid.SetColumn(box, 1);
        Grid.SetColumn(browse, 2);
        Grid.SetColumn(statusPanel, 3);
        grid.Children.Add(label);
        grid.Children.Add(box);
        grid.Children.Add(browse);
        grid.Children.Add(statusPanel);

        var row = new Row(definition, box, light, status);
        _rows.Add(row);
        browse.Click += (_, _) =>
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog { Title = definition.Label, InitialDirectory = box.Text };
            if (dialog.ShowDialog(this) == true)
            {
                box.Text = dialog.FolderName;
            }
        };
        box.TextChanged += (_, _) => Refresh(row);
        Refresh(row);
        return grid;
    }

    private void Refresh(Row row)
    {
        var settings = new Dictionary<string, string>();
        if (!string.IsNullOrWhiteSpace(row.Box.Text))
        {
            settings[row.Definition.Id] = row.Box.Text.Trim();
        }

        var resolution = new ToolDirectoryResolver(settings, repositoryRoot: _repositoryRoot).Resolve(row.Definition);
        var (color, text) = resolution switch
        {
            { Source: ToolDirectorySource.None } => (Colors.Gray, "not found"),
            { IsValid: false } => (Colors.Firebrick, "invalid: " + resolution.Path),
            { Source: ToolDirectorySource.Setting } => (Colors.SeaGreen, "OK (setting)"),
            { Source: ToolDirectorySource.Environment } => (Colors.SeaGreen, "OK (environment): " + resolution.Path),
            _ => (Colors.SeaGreen, "OK (auto): " + resolution.Path),
        };
        if (row.Definition.Kind == ToolDirectoryKind.WslText && resolution.Source is ToolDirectorySource.Setting or ToolDirectorySource.Default or ToolDirectorySource.Environment)
        {
            (color, text) = (Colors.SteelBlue, "WSL, not checked: " + resolution.Path);
        }

        row.Light.Fill = new SolidColorBrush(color);
        row.Status.Text = text;
        row.Status.ToolTip = text;
    }
}
