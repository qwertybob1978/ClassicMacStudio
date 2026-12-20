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
using ICSharpCode.AvalonEdit.Highlighting;
using Microsoft.Win32;
using Path = System.IO.Path;

namespace ClassicMacIde.App;

public partial class MainWindow : Window
{
    private static readonly FontFamily ClassicMacFont = new("Chicago");

    private readonly DesignerWidgetRegistry _widgetRegistry =
        ClassicMacWidgetCatalog.CreateRegistry();

    private readonly DesignerNonVisualComponentRegistry _componentRegistry =
        ClassicMacNonVisualComponentCatalog.CreateRegistry();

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

    private MacFormProperties _formProperties = new();

    private SerialAgentConnectionWindow? _serialAgentConnectionWindow;

    public MainWindow()
    {
        InitializeComponent();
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
        TargetProfileSelector.ItemsSource = MacTargetProfiles.All;
        TargetProfileSelector.SelectedIndex = 0;
        WidgetPalette.ItemsSource = _widgetRegistry.Definitions
            .Where(definition => definition.Category == DesignerWidgetCategory.Controls)
            .ToArray();
        GraphicsPalette.ItemsSource = _widgetRegistry.Definitions
            .Where(definition => definition.Category == DesignerWidgetCategory.Graphics)
            .ToArray();
        NonVisualComponentPalette.ItemsSource = _componentRegistry.Definitions;
        RibbonComponentPalette.ItemsSource = _componentRegistry.Definitions;
        GraphicsPalette.SelectedIndex = 0;
        WidgetPalette.SelectedItem = _widgetRegistry.GetRequired("button");
        var initialComponent = _componentRegistry.GetRequired("file-access");
        NonVisualComponentPalette.SelectedItem = initialComponent;
        RibbonComponentPalette.SelectedItem = initialComponent;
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
        LoadSettings();
    }

    private void UpdateWindowTitle()
    {
        var projectName = _projectFilePath is null
            ? "No project"
            : Path.GetFileNameWithoutExtension(_projectFilePath);
        Title = $"ClassicMacStudio {ApplicationVersion} — {projectName}" +
            (_projectDirty || _codeFileDirty ? "*" : string.Empty);
    }

    private static string ApplicationVersion =>
        typeof(MainWindow).Assembly.GetName().Version?.ToString(2)
        ?? throw new InvalidOperationException(
            "The ClassicMacStudio assembly version is unavailable.");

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

        _projectDirty = true;
        SaveProjectMenuItem.IsEnabled = _projectFilePath is not null;
        UpdateWindowTitle();
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();

    private void OpenHelp_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            new HelpWindow { Owner = this }.ShowDialog();
        }
        catch (InvalidOperationException error)
        {
            MessageBox.Show(
                this,
                $"Could not open IDE help: {error.Message}",
                "ClassicMacStudio",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void About_Click(object sender, RoutedEventArgs e) =>
        MessageBox.Show(
            this,
            $"ClassicMacStudio {ApplicationVersion}\n\nCreated by Maarten Roest\n\n" +
            "Licensed under the GNU General Public License v3.0.\n\n" +
            "GPLv3 lets users run, study, modify, and redistribute the software. " +
            "Redistribution requires preserving notices and license terms, making " +
            "the corresponding source available, and keeping recipients' freedoms. " +
            "The software is provided without warranty.\n\n" +
            "This is a brief summary, not the license text.",
            "About ClassicMacStudio",
            MessageBoxButton.OK,
            MessageBoxImage.Information);

    private void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        if (!ConfirmDiscardChanges())
        {
            e.Cancel = true;
            return;
        }
        SaveSettings();
        _serialTerminalWindow?.Close();
    }
}
