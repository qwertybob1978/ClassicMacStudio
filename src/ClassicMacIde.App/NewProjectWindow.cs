using System.Windows;
using System.Windows.Controls;
using ClassicMacIde.Core;

namespace ClassicMacIde.App;

/// <summary>New Project wizard: pick a template and a target profile (W2 D5).</summary>
public sealed class NewProjectWindow : Window
{
    private readonly ListBox _templates = new();
    private readonly ComboBox _profiles = new();
    private readonly TextBlock _description = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _profileInfo = new() { Foreground = System.Windows.Media.Brushes.DimGray, TextWrapping = TextWrapping.Wrap };

    public NewProjectWindow()
    {
        Title = "New Project";
        Width = 560;
        Height = 420;
        MinWidth = 480;
        MinHeight = 360;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;

        _templates.ItemsSource = MacProjectTemplates.All;
        _templates.DisplayMemberPath = nameof(MacProjectTemplate.DisplayName);
        _templates.SelectionChanged += (_, _) => UpdateDescription();
        _profiles.ItemsSource = MacTargetProfiles.All;
        _profiles.DisplayMemberPath = nameof(MacTargetProfile.DisplayName);
        _profiles.SelectionChanged += (_, _) => UpdateDescription();
        _templates.SelectedIndex = 0;
        _profiles.SelectedItem = MacTargetProfiles.All.First(profile => profile.Id == "mac-se-68k");

        var ok = new Button { Content = "Next...", IsDefault = true, Width = 90, Margin = new Thickness(0, 0, 8, 0) };
        ok.Click += (_, _) => DialogResult = true;
        var cancel = new Button { Content = "Cancel", IsCancel = true, Width = 90 };
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0),
            Children = { ok, cancel },
        };

        var grid = new Grid { Margin = new Thickness(16) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var left = new DockPanel { Margin = new Thickness(0, 0, 12, 0) };
        left.Children.Add(new TextBlock { Text = "Template", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
        DockPanel.SetDock(left.Children[0], Dock.Top);
        left.Children.Add(_templates);

        var right = new StackPanel();
        right.Children.Add(new TextBlock { Text = "About this template", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
        right.Children.Add(_description);
        right.Children.Add(new TextBlock { Text = "Target profile", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 16, 0, 4) });
        right.Children.Add(_profiles);
        right.Children.Add(new TextBlock { Margin = new Thickness(0, 6, 0, 0) });
        right.Children.Add(_profileInfo);

        Grid.SetColumn(right, 1);
        grid.Children.Add(left);
        grid.Children.Add(right);
        Grid.SetRow(buttons, 1);
        Grid.SetColumnSpan(buttons, 2);
        grid.Children.Add(buttons);
        Content = grid;
    }

    public MacProjectTemplate? SelectedTemplate => _templates.SelectedItem as MacProjectTemplate;

    public MacTargetProfile? SelectedProfile => _profiles.SelectedItem as MacTargetProfile;

    private void UpdateDescription()
    {
        _description.Text = SelectedTemplate?.Description ?? string.Empty;
        _profileInfo.Text = SelectedProfile is { } profile
            ? $"{profile.ScreenWidth} x {profile.ScreenHeight}, {profile.ModeDescription}. {profile.VerificationDescription}"
            : string.Empty;
    }
}
