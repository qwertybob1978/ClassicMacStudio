using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace ClassicMacIde.App;

/// <summary>Help > About: product, author, licence summary and the support link.</summary>
internal sealed class AboutWindow : Window
{
    internal const string SupportUrl = "https://www.paypal.com/donate/?hosted_button_id=JGSPTGV6QTP8W";

    public AboutWindow(string commit)
    {
        Title = "About ClassicStudio";
        Width = 460;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "Theme.Window");
        SetResourceReference(ForegroundProperty, "Theme.WindowText");

        var panel = new StackPanel { Margin = new Thickness(20) };
        var picture = new Image { Source = AppIcon.Picture, Width = 64, Height = 64, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 10) };
        RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.NearestNeighbor);
        panel.Children.Add(picture);
        panel.Children.Add(new TextBlock { Text = "ClassicStudio", FontSize = 20, FontWeight = FontWeights.SemiBold });
        panel.Children.Add(new TextBlock { Text = $"Commit {commit}", Opacity = 0.7, Margin = new Thickness(0, 2, 0, 0) });
        panel.Children.Add(new TextBlock
        {
            Text = "An IDE for classic computers: Macintosh, MS-DOS, Amiga, Commodore 64/128, Apple II and CP/M.",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 12),
        });
        panel.Children.Add(new TextBlock { Text = "Created by Maarten Roest", Margin = new Thickness(0, 0, 0, 12) });
        panel.Children.Add(new TextBlock
        {
            Text = "Licensed under the GNU General Public License v3.0. GPLv3 lets users run, study, modify and redistribute " +
                   "the software. Redistribution requires preserving notices and licence terms, making the corresponding source " +
                   "available, and keeping recipients' freedoms. The software is provided without warranty. " +
                   "This is a brief summary, not the licence text.",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 16),
        });

        var support = new Button
        {
            Content = "Support by buying me a coffee",
            Padding = new Thickness(12, 6, 12, 6),
            HorizontalAlignment = HorizontalAlignment.Left,
            ToolTip = SupportUrl,
        };
        support.Click += (_, _) => OpenSupportPage();
        var close = new Button { Content = "Close", Padding = new Thickness(16, 6, 16, 6), IsCancel = true, IsDefault = true };
        close.Click += (_, _) => Close();

        var buttons = new DockPanel { LastChildFill = false };
        DockPanel.SetDock(close, Dock.Right);
        buttons.Children.Add(close);
        buttons.Children.Add(support);
        panel.Children.Add(buttons);
        Content = panel;
    }

    private static void OpenSupportPage()
    {
        try
        {
            Process.Start(new ProcessStartInfo(SupportUrl) { UseShellExecute = true });
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            MessageBox.Show($"Could not open the browser. The support page is:\n{SupportUrl}", "Support", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
