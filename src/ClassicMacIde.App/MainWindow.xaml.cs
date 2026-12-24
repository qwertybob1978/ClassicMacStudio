using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms;
using ICSharpCode.AvalonEdit.Highlighting;
using Microsoft.Win32;
using Path = System.IO.Path;

namespace ClassicMacIde.App;

public partial class MainWindow : Window
{
    private static readonly FontFamily ClassicMacFont = new("Chicago");

    private IDesignerPlatform _platform = DesignerPlatforms.For("mac");

    private DesignerWidgetRegistry _widgetRegistry = null!;

    private DesignerNonVisualComponentRegistry _componentRegistry = null!;

    private readonly IReadOnlyDictionary<string, Func<DesignerControl, FrameworkElement>>
        _previewRenderers;

    private readonly List<(DesignerControl Model, Border View)> _controls = [];

    private readonly List<DesignerNonVisualComponent> _nonVisualComponents = [];

    private readonly List<string> _selectedControlIds = [];

    private readonly Dictionary<string, List<Thumb>> _resizeHandles = new(StringComparer.Ordinal);

    private readonly Dictionary<string, Canvas> _gripCanvases = new(StringComparer.Ordinal);

    private readonly Dictionary<string, Dictionary<ResizeGripDirection, Thumb>> _resizeGrips =
        new(StringComparer.Ordinal);

    private readonly Dictionary<string, (Thumb Start, Thumb End)> _lineEndpointGrips =
        new(StringComparer.Ordinal);

    private readonly Dictionary<string, System.Windows.Shapes.Path> _graphicLinePaths =
        new(StringComparer.Ordinal);

    private readonly Dictionary<string, (double X, double Y)> _dragOrigins =
        new(StringComparer.Ordinal);

    private string? _selectedControlId;

    private string? _selectedNonVisualComponentId;

    private string? _resizingControlId;

    private string? _selectedWidgetTypeId;

    private Point _dragStart;

    private double _dragStartWidth;

    private double _dragStartHeight;

    private bool _updatingProperties;

    private bool _loadingProject;

    private bool _loadingCodeFile;

    private bool _synchronizingComponentPaletteSelection;

    private bool _projectDirty;

    private bool _codeFileDirty;

    private string? _projectFilePath;

    private string? _openCodeFilePath;

    private int? _emulatorProcessId;

    private string? _emulatorProcessName;

    private MacEmulator _selectedEmulator = MacEmulator.MiniVmac;

    private string? _basiliskSerialA;

    private string? _basiliskSerialB;

    private SerialTerminalWindow? _serialTerminalWindow;

    private DateTime _buildRunStartedAt;

    private string _formTypeName = "MainForm";
    private string _projectLanguage = ClassicMacProject.CLanguage;

    private MacFormProperties _formProperties = new();

    private SerialAgentConnectionWindow? _serialAgentConnectionWindow;

    public MainWindow()
    {
        InitializeComponent();
        AddOriginalSongItems(MusicTutorialMenuItem);
        InitializeDock();
        Loaded += (_, _) => EnsureAssistantPanel();
        InstallCrashServices();
        _previewRenderers =
            new Dictionary<string, Func<DesignerControl, FrameworkElement>>(
                StringComparer.Ordinal)
            {
                ["static-text"] = CreateStaticTextPreview,
                ["editable-text"] = CreateEditableTextPreview,
                ["button"] = CreateButtonPreview,
                ["checkbox"] = CreateCheckboxPreview,
                ["radio-button"] = CreateRadioButtonPreview,
                ["popup-menu"] = CreatePopupMenuPreview,
                ["list-box"] = CreateListBoxPreview,
                ["progress-bar"] = CreateProgressBarPreview,
                ["scrollbar"] = CreateScrollbarPreview,
                ["graphic-line"] = CreateGraphicLinePreview,
                ["graphic-rectangle"] = CreateGraphicRectanglePreview,
                ["graphic-circle"] = CreateGraphicCirclePreview,
                ["graphic-arc"] = CreateGraphicArcPreview,
            };
        ApplyPlatform(_platform);
        CodeEditor.TextChanged += CodeEditor_TextChanged;
        CodeEditor.PreviewKeyDown += CodeEditor_PreviewKeyDown;
        PreviewKeyDown += Window_PreviewKeyDown;
        UpdateGridAppearance();
        UpdateWindowTitle();
        ResetHistory();
        InitializeRulers();
        InitializeCompletion();
        InitializeCodeEditorFeatures();
        WireFlowEditor();
        InitializeSpriteEditor();
        InitializePaletteEditor();
        InitializeTileEditor();
        InitializeDataEditor();
        InitializeAnimationEditor();
        InitializeEntityEditor();
        InitializeSoundEditor();
        InitializeHexEditor();
        InitializeGameEditors();
        InitializeGameTests();
        LoadSettings();
        ApplyPlatformEditors(); // every editor exists now: hide the ones the open (empty) project does not use
    }

    private void UpdateWindowTitle()
    {
        var projectName = _projectFilePath is null
            ? "No project"
            : Path.GetFileNameWithoutExtension(_projectFilePath);
        Title = $"ClassicStudio {ApplicationVersion} — {projectName}" +
            (_projectDirty || _codeFileDirty ? "*" : string.Empty);
        ApplyPlatformRelevance();
    }

    private static string ApplicationVersion =>
        typeof(MainWindow).Assembly.GetName().Version?.ToString(2)
        ?? throw new InvalidOperationException(
            "The ClassicStudio assembly version is unavailable.");

    private void MarkProjectDirty(
        bool record = true,
        [System.Runtime.CompilerServices.CallerMemberName] string caller = "")
    {
        if (_loadingProject)
        {
            return;
        }

        if (record)
        {
            RecordHistory(HistoryKey(caller));
        }

        RequestLiveNativeRender();
        _projectDirty = true;
        SaveProjectMenuItem.IsEnabled = _projectFilePath is not null;
        UpdateWindowTitle();
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();

    /// <summary>
    /// Gives the music tutorial menu, and each machine's submenu in it, the original synthesizer songs, for the machine
    /// of the menu (the profile in the tags of its other songs).
    /// </summary>
    private void AddOriginalSongItems(MenuItem menu)
    {
        foreach (var machine in menu.Items.OfType<MenuItem>().Where(m => m.HasItems).ToList()) { AddOriginalSongItems(machine); }
        var last = menu.Items.OfType<MenuItem>().LastOrDefault(m => m.Tag is string);
        if (last?.Tag is not string tag) { return; }
        var bar = tag.IndexOf('|', StringComparison.Ordinal);
        var songs = new MenuItem { Header = "_Original synthesizer songs" };
        foreach (var (id, _, title) in ClassicMacIde.Core.Sound.SoundTutorialProject.OriginalSongs)
        {
            var item = new MenuItem { Header = title, Tag = bar < 0 ? id : id + tag[bar..] };
            item.Click += SoundTutorial_Click;
            songs.Items.Add(item);
        }

        menu.Items.Insert(menu.Items.IndexOf(last) + 1, songs);
    }

    /// <summary>Help &gt; Create SID music tutorial project &gt; [machine] &gt; song: builds the sound project in Documents and opens it. The menu
    /// tag is the song id, followed by <c>|profile</c> for a machine other than the Commodore 64 Ultimate.</summary>
    private void SoundTutorial_Click(object sender, RoutedEventArgs e)
    {
        if (!ConfirmDiscardChanges()) { return; }
        try
        {
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "ClassicStudio Projects");
            var tag = ((sender as MenuItem)?.Tag as string ?? "grieg-mountain-king").Split('|');
            var song = tag[0];
            var profile = tag.Length > 1 ? tag[1] : ClassicMacIde.Core.Platforms.PlatformFamily.UltimateU64;
            var machine = profile == ClassicMacIde.Core.Platforms.PlatformFamily.UltimateU64 ? "8sid" : profile.StartsWith("c128", StringComparison.Ordinal) ? "c128"
                : profile.StartsWith("amiga", StringComparison.Ordinal) ? profile.Replace("-", "", StringComparison.Ordinal)
                : profile.StartsWith("dos", StringComparison.Ordinal) ? "dos" : "c64";
            var shortName = ClassicMacIde.Core.Sound.SoundTutorialProject.ShortNameOf(song);
            var name = "sound-tutorial-" + machine + "-" + shortName;
            var directory = Path.Combine(root, name);
            for (var n = 2; Directory.Exists(directory); n++) { directory = Path.Combine(root, name + "-" + n); }
            OpenProjectFile(ClassicMacIde.Core.Sound.SoundTutorialProject.Create(directory, song, profile));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            MessageBox.Show(this, "The tutorial project could not be created: " + ex.Message, "ClassicStudio", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>
    /// Help &gt; Create SID music tutorial project &gt; The Tuneful Eight: the demo is copyrighted scene work without a
    /// redistribution licence, so it is not bundled; the page of its release (download, readme, Ultimate configuration) opens in the browser.
    /// </summary>
    private void TunefulEight_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://csdb.dk/release/?id=182735") { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            MessageBox.Show(this, "The browser could not be opened. The page is https://csdb.dk/release/?id=182735", "ClassicStudio", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    /// <summary>Help &gt; Install tools: runs the tool installer script in its own console (it shows a disclaimer first).</summary>
    private void InstallTools_Click(object sender, RoutedEventArgs e)
    {
        var script = new[]
        {
            FindRepositoryRoot() is { } root ? Path.Combine(root, "scripts", "windows", "install-tools.ps1") : null,
            Path.Combine(AppContext.BaseDirectory, "Tools", "install-tools.ps1"),
        }.FirstOrDefault(path => path is not null && File.Exists(path));
        if (script is null)
        {
            MessageBox.Show(this, "The installer script install-tools.ps1 was not found next to the IDE or in the source checkout.",
                "ClassicStudio", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            // A visible console: the script asks the user to type I AGREE and reports progress there.
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -NoExit -File \"{script}\"",
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(script)!,
            });
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            MessageBox.Show(this, $"Could not start the installer: {error.Message}", "ClassicStudio", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ModTrackerTutorial_Click(object sender, RoutedEventArgs e) => OpenHelp("tutorial-amiga-mod-tracker");

    private void OpenHelp_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            OpenHelp(null);
        }
        catch (InvalidOperationException error)
        {
            MessageBox.Show(
                this,
                $"Could not open IDE help: {error.Message}",
                "ClassicStudio",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    /// <summary>The git commit the IDE was built from (stamped by the build), or "unknown".</summary>
    internal static string ApplicationCommit =>
        typeof(MainWindow).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false)
            .OfType<System.Reflection.AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == "GitCommit")?.Value ?? "unknown";

    private void About_Click(object sender, RoutedEventArgs e) =>
        new AboutWindow(ApplicationCommit) { Owner = this }.ShowDialog();

    private bool _closingSmokeTest;

    internal void CloseAfterSmokeTest()
    {
        _closingSmokeTest = true;
        Close();
    }

    private void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        if (!_closingSmokeTest && !ConfirmDiscardChanges())
        {
            e.Cancel = true;
            return;
        }
        _assetRecovery?.Stop();
        SaveAssistState();
        SaveProjectDockLayout();
        SaveSettings();
        _serialTerminalWindow?.Close();
    }
}
