using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.App;

internal sealed class FloppyFormatWindow : Window
{
    private readonly ComboBox _formats;

    public FloppyFormatWindow(IReadOnlyList<FloppyMedium> formats)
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
        select.Click += (_, _) => DialogResult = true;
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 16, 0, 0), Children = { select, cancel },
        };
        Content = new StackPanel
        {
            Margin = new Thickness(16),
            Children = { new TextBlock { Text = "Floppy format" }, _formats, buttons },
        };
    }

    public FloppyMedium Format => (FloppyMedium)_formats.SelectedItem;
}
