using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ClassicMacIde.App;

/// <summary>Help &gt; About: the application icon, version, author and a summary of the licence.</summary>
public sealed class AboutWindow : Window
{
    public AboutWindow(string version)
    {
        Title = "About ClassicMacStudio";
        Width = 560;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        SetResourceReference(BackgroundProperty, "Theme.Window");
        SetResourceReference(ForegroundProperty, "Theme.WindowText");

        var picture = new Image { Source = AppIcon.Picture, Width = 96, Height = 96, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 16, 0) };
        RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.NearestNeighbor);
        var text = new StackPanel
        {
            Children =
            {
                new TextBlock { Text = $"ClassicMacStudio {version}", FontSize = 18, FontWeight = FontWeights.SemiBold },
                new TextBlock { Text = "Created by Maarten Roest", Margin = new Thickness(0, 4, 0, 10) },
                new TextBlock
                {
                    TextWrapping = TextWrapping.Wrap,
                    Text = "Licensed under the GNU General Public License v3.0.\n\n" +
                        "GPLv3 lets users run, study, modify, and redistribute the software. " +
                        "Redistribution requires preserving notices and license terms, making " +
                        "the corresponding source available, and keeping recipients' freedoms. " +
                        "The software is provided without warranty.\n\n" +
                        "This is a brief summary, not the license text.",
                },
            },
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Children = { picture, new Border { Width = 400, Child = text } } };
        var ok = new Button { Content = "OK", IsDefault = true, IsCancel = true, Width = 80, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
        Content = new StackPanel { Margin = new Thickness(20), Children = { row, ok } };
    }
}
