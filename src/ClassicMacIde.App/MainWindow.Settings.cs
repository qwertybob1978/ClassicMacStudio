using System.IO;
using System.Windows;
using System.Windows.Controls;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.App;

/// <summary>Per-user IDE settings: recent projects, layout, emulator (W0 F4).</summary>
public partial class MainWindow
{
    private readonly ClassicMacIdeSettingsStore _settingsStore =
        new(ClassicMacIdeSettingsStore.DefaultPath());

    private ClassicMacIdeSettings _settings = new();

    private void LoadSettings()
    {
        _settings = _settingsStore.Load();
        ToolDirectories.Configure(_settings.ToolPaths);
        InitializeThemes();

        if (Enum.TryParse<MacEmulator>(_settings.Emulator, out var emulator))
        {
            _selectedEmulator = emulator;
            MiniVmacMenuItem.IsChecked = emulator == MacEmulator.MiniVmac;
            BasiliskIIMenuItem.IsChecked = emulator == MacEmulator.BasiliskII;
        }

        _basiliskSerialA = _settings.BasiliskSerialA;
        _basiliskSerialB = _settings.BasiliskSerialB;
        GridSpacingSelector.Text = _settings.GridSpacing.ToString(
            System.Globalization.CultureInfo.InvariantCulture);
        SnapToGridToggle.IsChecked = _settings.SnapToGrid;
        RulersToggle.IsChecked = _settings.RulersVisible;
        ZoomSelector.SelectedItem = ZoomSelector.Items
            .OfType<ComboBoxItem>()
            .FirstOrDefault(item => item.Content as string == _settings.Zoom)
            ?? ZoomSelector.Items[0];
        ApplyWindowPlacement(_settings.Window);
        UpdateBuildRunAvailability();
        RefreshRecentProjectsMenu();
    }

    private void ToolOptions_Click(object sender, RoutedEventArgs e) => ShowToolOptions(this);

    private void FloppyOptions_Click(object sender, RoutedEventArgs e) =>
        ShowToolOptions(this, ProjectDiskImage.ForPlatform(_platform.Id)?.SupportsXum1541 == true
            ? FloppyWriter.Xum1541 : FloppyWriter.Greaseweazle);

    private void ShowToolOptions(Window owner, FloppyWriter? openHardwareTab = null)
    {
        var dialog = new ToolOptionsWindow(_settings.ToolPaths, FindRepositoryRoot(), _settings.FeedbackEmail,
            _settings.CodeAssist, ResetIntelliCode, _settings.FloppyHardware, openHardwareTab) { Owner = owner };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        _settings = _settings with
        {
            ToolPaths = dialog.Result,
            FeedbackEmail = dialog.FeedbackEmail,
            CodeAssist = dialog.CodeAssist,
            FloppyHardware = dialog.FloppySettings,
        };
        ApplyCodeAssistSettings();
        ToolDirectories.Configure(_settings.ToolPaths);
        PersistSettings();
        UpdateBuildRunAvailability();
        StatusText.Text = "Options saved.";
    }

    private void SaveSettings()
    {
        var bounds = WindowState == WindowState.Normal
            ? new Rect(Left, Top, Width, Height)
            : RestoreBounds;
        _settings = _settings with
        {
            Emulator = _selectedEmulator.ToString(),
            Theme = ThemeManager.Current.Id,
            BasiliskSerialA = _basiliskSerialA,
            BasiliskSerialB = _basiliskSerialB,
            ToolboxPaneVisible = ToolboxPaneMenuItem.IsChecked,
            InspectorPaneVisible = InspectorPaneMenuItem.IsChecked,
            BuildOutputVisible = BuildOutputMenuItem.IsChecked,
            SnapToGrid = SnapToGridToggle.IsChecked == true,
            RulersVisible = RulersToggle.IsChecked == true,
            Zoom = (ZoomSelector.SelectedItem as ComboBoxItem)?.Content as string ?? "Fit",
            GridSpacing = int.TryParse(
                GridSpacingSelector.Text,
                System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture,
                out var spacing)
                ? spacing
                : _settings.GridSpacing,
            Window = bounds.IsEmpty
                ? _settings.Window
                : new WindowPlacement(
                    bounds.Left,
                    bounds.Top,
                    bounds.Width,
                    bounds.Height,
                    WindowState == WindowState.Maximized),
        };
        PersistSettings();
    }

    private void PersistSettings()
    {
        try
        {
            _settingsStore.Save(_settings);
        }
        catch (Exception error) when (
            error is IOException or UnauthorizedAccessException)
        {
            StatusText.Text = $"Could not save IDE settings: {error.Message}";
        }
    }

    private void ApplyWindowPlacement(WindowPlacement? placement)
    {
        if (placement is null)
        {
            return;
        }

        // Ignore a saved position that is no longer on any screen (for
        // example after a monitor was unplugged).
        var visible = new Rect(
            SystemParameters.VirtualScreenLeft,
            SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth,
            SystemParameters.VirtualScreenHeight);
        var saved = new Rect(
            placement.Left, placement.Top, placement.Width, placement.Height);
        var overlap = Rect.Intersect(visible, saved);
        if (overlap.IsEmpty || overlap.Width < 100 || overlap.Height < 60)
        {
            return;
        }

        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = placement.Left;
        Top = placement.Top;
        Width = Math.Max(MinWidth, placement.Width);
        Height = Math.Max(MinHeight, placement.Height);
        if (placement.Maximized)
        {
            WindowState = WindowState.Maximized;
        }
    }

    private void AddRecentProject(string path)
    {
        _settings = _settings.WithRecentProject(path);
        RefreshRecentProjectsMenu();
        PersistSettings();
    }

    private void RefreshRecentProjectsMenu()
    {
        RecentProjectsMenuItem.Items.Clear();
        foreach (var path in _settings.RecentProjects)
        {
            var item = new MenuItem
            {
                Header = path.Replace("_", "__", StringComparison.Ordinal),
                Tag = path,
                ToolTip = path,
            };
            item.Click += RecentProject_Click;
            RecentProjectsMenuItem.Items.Add(item);
        }

        RecentProjectsMenuItem.IsEnabled = RecentProjectsMenuItem.Items.Count > 0;
    }

    private void RecentProject_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { Tag: string path } || !ConfirmDiscardChanges())
        {
            return;
        }

        if (!File.Exists(path))
        {
            _settings = _settings.WithoutRecentProject(path);
            RefreshRecentProjectsMenu();
            PersistSettings();
            StatusText.Text = $"Project no longer exists: {path}";
            return;
        }

        OpenProjectFile(path);
    }
}
