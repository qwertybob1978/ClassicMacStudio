using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.App;

internal sealed class FloppyFormatWindow : Window
{
    private readonly ComboBox _formats;
    private readonly TextBox _diskName = new() { MaxLength = 16, Margin = new Thickness(0, 5, 0, 0) };
    private readonly TextBox _diskId = new() { MaxLength = 2, Width = 60, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 5, 0, 0) };

    public FloppyFormatWindow(IReadOnlyList<FloppyMedium> formats, string projectName = "")
    {
        Title = "Select Floppy Format";
        Width = 380;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "Theme.Window");
        SetResourceReference(ForegroundProperty, "Theme.WindowText");

        _formats = new ComboBox
        {
            ItemsSource = formats, DisplayMemberPath = nameof(FloppyMedium.Name),
            SelectedIndex = 0, Margin = new Thickness(0, 5, 0, 0),
        };
        AutomationProperties.SetName(_formats, "Floppy format");
        var select = new Button { Content = "Continue", IsDefault = true, MinWidth = 80, Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 80 };
        var fields = new StackPanel { Margin = new Thickness(16), Children = { new TextBlock { Text = "Floppy format" }, _formats } };
        if (formats.Contains(ProjectDiskImage.Commodore))
        {
            var defaults = CommodoreDiskLabel.DefaultFor(projectName);
            _diskName.Text = defaults.Name;
            _diskId.Text = defaults.Id;
            AutomationProperties.SetName(_diskName, "Disk name");
            AutomationProperties.SetName(_diskId, "Disk ID");
            fields.Children.Add(new TextBlock { Text = "Disk name", Margin = new Thickness(0, 10, 0, 0) });
            fields.Children.Add(_diskName);
            fields.Children.Add(new TextBlock { Text = "Disk ID", Margin = new Thickness(0, 10, 0, 0) });
            fields.Children.Add(_diskId);
            var issue = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
            fields.Children.Add(issue);
            void ValidateLabel()
            {
                select.IsEnabled = DiskLabel is not null;
                issue.Text = select.IsEnabled ? "" : "Use letters, numbers, spaces, periods or dashes for the name and two letters or numbers for the ID.";
            }
            _diskName.TextChanged += (_, _) => ValidateLabel();
            _diskId.TextChanged += (_, _) => ValidateLabel();
            ValidateLabel();
        }
        select.Click += (_, _) => DialogResult = true;
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 16, 0, 0), Children = { select, cancel },
        };
        fields.Children.Add(buttons);
        Content = fields;
    }

    public FloppyMedium Format => (FloppyMedium)_formats.SelectedItem;
    public CommodoreDiskLabel? DiskLabel => CommodoreDiskLabel.TryCreate(_diskName.Text, _diskId.Text);
}
