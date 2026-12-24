using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.App;

/// <summary>
/// New Project wizard. Pages run from coarse to fine: platform, version,
/// hardware, type of software, starting template. The state lives in
/// <see cref="NewProjectWizardModel"/>; this window only shows it.
/// </summary>
public sealed class NewProjectWindow : Window
{
    private static readonly WizardStep[] Steps =
    [
        WizardStep.Platform, WizardStep.Version, WizardStep.Hardware,
        WizardStep.SoftwareType, WizardStep.Template,
    ];

    private readonly NewProjectWizardModel _model = new(RetroPlatformCatalog.CreateDefault());
    private readonly TextBlock _stepHeader = new() { FontSize = 16, FontWeight = FontWeights.SemiBold };
    private readonly TextBlock _breadcrumb = new() { Margin = new Thickness(0, 2, 0, 10), Opacity = 0.7, TextWrapping = TextWrapping.Wrap };
    private readonly ListBox _options = new();
    private readonly TextBlock _description = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Button _back = new() { Content = "< Back", Width = 90, Margin = new Thickness(0, 0, 8, 0) };
    private readonly Button _next = new() { Content = "Next >", Width = 90, IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
    private readonly Button _finish = new() { Content = "Create", Width = 90, Margin = new Thickness(0, 0, 8, 0) };
    private readonly TextBox _name = new() { Text = "MyProject", Margin = new Thickness(0, 2, 0, 10) };
    private readonly TextBox _location = new() { Margin = new Thickness(0, 2, 6, 10) };
    private readonly TextBlock _pathPreview = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) };
    private readonly TextBlock _nameProblem = new() { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Firebrick };
    private readonly StackPanel _namePanel = new() { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 4, 0, 0) };
    private readonly ComboBox _song = new() { Margin = new Thickness(0, 2, 0, 0) };
    private readonly StackPanel _songPanel = new() { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 8, 0, 0) };
    private readonly Image _preview = new() { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly Border _previewFrame = new() { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, BorderThickness = new Thickness(1), BorderBrush = Brushes.Gray, MaxHeight = 240 };
    private int _page;
    private bool _filling;

    /// <summary>The page after the model's pages: project name and location.</summary>
    private static int NamePage => Steps.Length;

    /// <summary>The default folder that new project folders are created in.</summary>
    public static string DefaultLocation =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "ClassicStudio Projects");

    public NewProjectWindow(string? defaultLocation = null)
    {
        _location.Text = string.IsNullOrWhiteSpace(defaultLocation) ? DefaultLocation : defaultLocation;
        Title = "New Project";
        Width = 680;
        Height = 480;
        MinWidth = 560;
        MinHeight = 400;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;

        // Sensible defaults so the wizard can finish from any page.
        _model.SelectPlatform("mac");
        _model.SelectVersion("system-7");
        _model.SelectHardware("mac-se-68k");
        _model.SelectSoftwareType(RetroSoftwareType.Desktop);
        _model.SelectTemplate(_model.TemplateOptions[0].Id);

        _options.SelectionChanged += (_, _) => OnOptionSelected();
        _back.Click += (_, _) => Go(-1);
        _next.Click += (_, _) => Go(1);
        _finish.Click += (_, _) => DialogResult = true;
        _name.TextChanged += (_, _) => UpdateNamePage();
        _location.TextChanged += (_, _) => UpdateNamePage();
        var cancel = new Button { Content = "Cancel", IsCancel = true, Width = 90 };
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0),
            Children = { _back, _next, _finish, cancel },
        };

        var header = new StackPanel { Children = { _stepHeader, _breadcrumb } };
        var content = new Grid();
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var details = new Grid { Margin = new Thickness(12, 0, 0, 0) };
        details.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        details.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        details.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        foreach (var (id, _, title) in SoundTutorialProject.Songs.Concat(SoundTutorialProject.OriginalSongs))
        {
            _song.Items.Add(new ComboBoxItem { Content = title, Tag = id, IsSelected = id == SoundTutorialProject.DefaultSong });
        }

        _songPanel.Children.Add(new TextBlock { Text = "Song the program plays" });
        _songPanel.Children.Add(_song);
        var descriptionScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _description };
        _previewFrame.Child = _preview;
        Grid.SetRow(_songPanel, 1);
        Grid.SetRow(_previewFrame, 2);
        details.Children.Add(descriptionScroll);
        details.Children.Add(_songPanel);
        details.Children.Add(_previewFrame);
        Grid.SetColumn(details, 1);
        content.Children.Add(_options);
        content.Children.Add(details);
        var browse = new Button { Content = "Browse...", Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 2, 0, 10) };
        browse.Click += (_, _) =>
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "Folder that will hold the project folder" };
            if (Directory.Exists(_location.Text)) dialog.InitialDirectory = _location.Text;
            if (dialog.ShowDialog(this) == true) _location.Text = dialog.FolderName;
        };
        var locationRow = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(browse, Dock.Right);
        locationRow.Children.Add(browse);
        locationRow.Children.Add(_location);
        _namePanel.Children.Add(new TextBlock { Text = "Project name" });
        _namePanel.Children.Add(_name);
        _namePanel.Children.Add(new TextBlock { Text = "Location (a folder named after the project is created here)" });
        _namePanel.Children.Add(locationRow);
        _namePanel.Children.Add(_pathPreview);
        _namePanel.Children.Add(_nameProblem);
        Grid.SetColumnSpan(_namePanel, 2);
        content.Children.Add(_namePanel);

        var grid = new Grid { Margin = new Thickness(16) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.Children.Add(header);
        Grid.SetRow(content, 1);
        grid.Children.Add(content);
        Grid.SetRow(buttons, 2);
        grid.Children.Add(buttons);
        Content = grid;

        ShowPage(0);
    }

    /// <summary>Gets the finished choice of the wizard run.</summary>
    public WizardSelection Selection => _model.GetSelection();

    /// <summary>Gets the chosen Mac template (null for other platforms).</summary>
    public MacProjectTemplate? SelectedTemplate =>
        _model.Platform?.Id == "mac" && _model.Template is { } template
            ? MacProjectTemplates.All.FirstOrDefault(item => item.Id == template.Id)
            : null;

    /// <summary>Gets the chosen Mac target profile (null for other platforms).</summary>
    public MacTargetProfile? SelectedProfile =>
        _model.Platform?.Id == "mac" && _model.Hardware is { } hardware
            ? MacTargetProfiles.All.FirstOrDefault(item => item.Id == hardware.Id)
            : null;

    /// <summary>Gets the designer platform of the chosen platform, when it has one.</summary>
    public IDesignerPlatform? SelectedDesignerPlatform =>
        _model.Platform is { } platform ? platform as IDesignerPlatform : null;

    /// <summary>Gets the chosen template id of any designer platform.</summary>
    public string? SelectedTemplateId => _model.Template?.Id;

    /// <summary>Gets the chosen target profile of any designer platform.</summary>
    public MacTargetProfile? SelectedTargetProfile =>
        SelectedDesignerPlatform is { } platform && _model.Hardware is { } hardware
            ? platform.TargetProfiles.FirstOrDefault(item => item.Id == hardware.Id)
            : null;

    /// <summary>Gets the full path of the project file to create: <c>location\name\name.cmideproj</c>.</summary>
    public string ProjectFilePath =>
        Path.Combine(Path.GetFullPath(_location.Text.Trim()), _name.Text.Trim(), _name.Text.Trim() + ".cmideproj");

    /// <summary>The song chosen for a tracker (music tutorial) project; null for every other template.</summary>
    public string? SelectedSongId =>
        SoundTutorialProject.IsTrackerTemplate(_model.Template?.Id) ? (string)((ComboBoxItem)_song.SelectedItem).Tag : null;

    private string? NameProblem()
    {
        var name = _name.Text.Trim();
        if (name.Length == 0) return "Enter a project name.";
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.EndsWith('.')) return "The name contains characters that cannot be used in a file name.";
        if (string.IsNullOrWhiteSpace(_location.Text)) return "Choose a location.";
        try
        {
            if (File.Exists(ProjectFilePath)) return "A project with this name already exists in that location.";
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return "The location is not a valid folder path.";
        }

        return null;
    }

    private void UpdateNamePage()
    {
        if (_page != NamePage) return;
        var problem = NameProblem();
        _nameProblem.Text = problem ?? string.Empty;
        _pathPreview.Text = problem is null ? "Creates: " + ProjectFilePath : string.Empty;
        _finish.IsEnabled = problem is null && _model.IsComplete;
    }

    private void Go(int delta) => ShowPage(Math.Clamp(_page + delta, 0, NamePage));

    private void ShowPage(int page)
    {
        _page = page;
        var onName = page == NamePage;
        _namePanel.Visibility = onName ? Visibility.Visible : Visibility.Collapsed;
        _options.Visibility = onName ? Visibility.Collapsed : Visibility.Visible;
        _description.Visibility = onName ? Visibility.Collapsed : Visibility.Visible;
        if (onName)
        {
            _songPanel.Visibility = Visibility.Collapsed;
            _stepHeader.Text = $"Step {page + 1} of {NamePage + 1}: Name and location";
            _breadcrumb.Text = Breadcrumb(Steps.Length);
            _back.IsEnabled = true;
            _next.Visibility = Visibility.Collapsed;
            _finish.Visibility = Visibility.Visible;
            _finish.IsDefault = true;
            UpdateNamePage();
            return;
        }

        var step = Steps[page];
        EnsureChoice(step);

        _filling = true;
        _options.Items.Clear();
        foreach (var name in OptionNames(step))
        {
            _options.Items.Add(name);
        }

        _options.SelectedIndex = SelectedIndex(step);
        _filling = false;

        _stepHeader.Text = $"Step {page + 1} of {NamePage + 1}: {StepTitle(step)}";
        _breadcrumb.Text = Breadcrumb(page);
        _back.IsEnabled = page > 0;
        _next.Visibility = Visibility.Visible;
        _finish.Visibility = Visibility.Collapsed;
        _finish.IsDefault = false;
        _next.IsDefault = true;
        UpdateDescription();
        UpdateButtons();
    }

    private void OnOptionSelected()
    {
        if (_filling || _options.SelectedIndex < 0)
        {
            return;
        }

        var step = Steps[_page];
        var index = _options.SelectedIndex;
        switch (step)
        {
            case WizardStep.Platform: _model.SelectPlatform(_model.PlatformOptions[index].Id); break;
            case WizardStep.Version: _model.SelectVersion(_model.VersionOptions[index].Id); break;
            case WizardStep.Hardware: _model.SelectHardware(_model.HardwareOptions[index].Id); break;
            case WizardStep.SoftwareType: _model.SelectSoftwareType(_model.SoftwareTypeOptions[index]); break;
            case WizardStep.Template: _model.SelectTemplate(_model.TemplateOptions[index].Id); break;
        }

        _breadcrumb.Text = Breadcrumb(_page);
        UpdateDescription();
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        _next.IsEnabled = HasChoice(Steps[_page]);
    }

    /// <summary>A page reached after changing an earlier one may be empty; pick its first option.</summary>
    private void EnsureChoice(WizardStep step)
    {
        switch (step)
        {
            case WizardStep.Version when _model.Version is null && _model.VersionOptions.Count > 0:
                _model.SelectVersion(_model.VersionOptions[0].Id);
                break;
            case WizardStep.Hardware when _model.Hardware is null && _model.HardwareOptions.Count > 0:
                _model.SelectHardware(_model.HardwareOptions[0].Id);
                break;
            case WizardStep.SoftwareType when _model.SoftwareType is null && _model.SoftwareTypeOptions.Count > 0:
                _model.SelectSoftwareType(_model.SoftwareTypeOptions[0]);
                break;
            case WizardStep.Template when _model.Template is null && _model.TemplateOptions.Count > 0:
                _model.SelectTemplate(_model.TemplateOptions[0].Id);
                break;
        }

        // Later pages inherit the new choice.
        for (var later = Array.IndexOf(Steps, step) + 1; later < Steps.Length; later++)
        {
            if (!HasChoice(Steps[later]))
            {
                EnsureChoice(Steps[later]);
            }
        }
    }

    private bool HasChoice(WizardStep step) => step switch
    {
        WizardStep.Platform => _model.Platform is not null,
        WizardStep.Version => _model.Version is not null,
        WizardStep.Hardware => _model.Hardware is not null,
        WizardStep.SoftwareType => _model.SoftwareType is not null,
        _ => _model.Template is not null,
    };

    private IEnumerable<string> OptionNames(WizardStep step) => step switch
    {
        WizardStep.Platform => _model.PlatformOptions.Select(option => option.DisplayName),
        WizardStep.Version => _model.VersionOptions.Select(option => option.DisplayName),
        WizardStep.Hardware => _model.HardwareOptions.Select(option => option.DisplayName),
        WizardStep.SoftwareType => _model.SoftwareTypeOptions.Select(option => option.ToString()),
        _ => _model.TemplateOptions.Select(option => option.DisplayName),
    };

    private int SelectedIndex(WizardStep step) => step switch
    {
        WizardStep.Platform => IndexOf(_model.PlatformOptions, _model.Platform),
        WizardStep.Version => IndexOf(_model.VersionOptions, _model.Version),
        WizardStep.Hardware => IndexOf(_model.HardwareOptions, _model.Hardware),
        WizardStep.SoftwareType => _model.SoftwareType is { } type ? _model.SoftwareTypeOptions.ToList().IndexOf(type) : -1,
        _ => IndexOf(_model.TemplateOptions, _model.Template),
    };

    private static int IndexOf<T>(IReadOnlyList<T> list, T? item) where T : class =>
        item is null ? -1 : list.ToList().IndexOf(item);

    private static string StepTitle(WizardStep step) => step switch
    {
        WizardStep.Platform => "Platform",
        WizardStep.Version => "Version",
        WizardStep.Hardware => "Hardware",
        WizardStep.SoftwareType => "Type of software",
        _ => "Starting template",
    };

    private string Breadcrumb(int upTo)
    {
        var parts = new List<string>();
        if (upTo > 0 && _model.Platform is { } platform)
        {
            parts.Add(platform.DisplayName + (platform.KernelLayer is { } kernel ? $" on {kernel}" : string.Empty));
        }

        if (upTo > 1 && _model.Version is { } version)
        {
            parts.Add(version.DisplayName);
        }

        if (upTo > 2 && _model.Hardware is { } hardware)
        {
            parts.Add(hardware.DisplayName);
        }

        if (upTo > 3 && _model.SoftwareType is { } type)
        {
            parts.Add(type.ToString());
        }

        return parts.Count == 0 ? "Choose from coarse to fine." : string.Join("  >  ", parts);
    }

    private void UpdateDescription()
    {
        _description.Text = Steps[_page] switch
        {
            WizardStep.Platform => _model.Platform is { } platform
                ? platform.Description + (platform.KernelLayer is { } kernel ? $"\n\nRuns on: {kernel}." : string.Empty)
                : string.Empty,
            WizardStep.Version => _model.Version is { } version
                ? $"{version.DisplayName}: {version.Hardware.Count} supported machine(s)."
                : string.Empty,
            WizardStep.Hardware => _model.Hardware is { } hardware
                ? $"CPU: {hardware.Cpu}\nMemory: {hardware.MemoryKilobytes} KB\nGraphics: {hardware.GraphicsDescription}\n" +
                  (hardware.CanBuildAndRun ? "Can build and run in an emulator." : "Build and run is not available yet.") +
                  (hardware.Notes is { } notes ? $"\n\n{notes}" : string.Empty)
                : string.Empty,
            WizardStep.SoftwareType => _model.SoftwareType switch
            {
                RetroSoftwareType.Desktop => "An application with windows and controls, built with the visual designer.",
                RetroSoftwareType.Game => "A game with sprites, tiles, palettes and a frame loop.",
                _ => string.Empty,
            },
            _ => _model.Template?.Description ?? string.Empty,
        };
        _songPanel.Visibility = Steps[_page] == WizardStep.Template && SelectedSongId is not null ? Visibility.Visible : Visibility.Collapsed;
        ShowPreview();
    }

    /// <summary>Shows the screenshot of the chosen game or desktop template below the description (template page only).</summary>
    private void ShowPreview()
    {
        _preview.Source = null;
        _previewFrame.Visibility = Visibility.Collapsed;
        if (Steps[_page] != WizardStep.Template || _model.Platform is not { } platform || _model.Template is not { } template)
        {
            return;
        }

        var roots = new List<string> { Path.Combine(AppContext.BaseDirectory, "Previews") };
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var images = Path.Combine(directory.FullName, "docs", "images");
            if (Directory.Exists(images))
            {
                roots.Add(images);
                break;
            }
        }

        if (TemplatePreviews.Find(platform.Id, template.Id, roots) is not { } file)
        {
            return;
        }

        try
        {
            var image = new System.Windows.Media.Imaging.BitmapImage();
            image.BeginInit();
            image.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            image.UriSource = new Uri(file);
            image.EndInit();
            image.Freeze();
            _preview.Source = image;
            _previewFrame.Visibility = Visibility.Visible;
        }
        catch (Exception error) when (error is IOException or NotSupportedException or InvalidOperationException or UriFormatException)
        {
            // A missing or unreadable preview is not an error: the wizard just shows the description.
        }
    }
}
