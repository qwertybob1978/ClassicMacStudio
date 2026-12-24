using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using ClassicMacIde.Core;
using ClassicMacIde.Core.CodeAssist;
using ClassicMacIde.Core.Platforms.Toolchains;
using Microsoft.Win32;

namespace ClassicMacIde.App;

/// <summary>Per-user tools, physical floppy interfaces, editing assistance and feedback preferences.</summary>
public sealed class ToolOptionsWindow : Window
{
    private sealed record Row(ToolDirectoryDefinition Definition, TextBox Box, Ellipse Light, TextBlock Status);

    private readonly List<Row> _rows = [];
    private readonly TextBox _feedbackEmail = new() { Padding = new Thickness(3) };
    private readonly TextBlock _feedbackProblem = new() { TextWrapping = TextWrapping.Wrap };
    private readonly string? _repositoryRoot;
    private readonly CodeAssistSettings _codeAssist;
    private readonly CheckBox _completion = new() { Content = "Code completion, signature help and quick info in the C editor", Margin = new Thickness(0, 2, 0, 2) };
    private readonly CheckBox _whileTyping = new() { Content = "Open the completion list while typing (otherwise only Ctrl+Space does)", Margin = new Thickness(18, 2, 0, 2) };
    private readonly CheckBox _intelliCode = new() { Content = "IntelliCode: rank suggestions by what you picked before (statistics stay on this PC)", Margin = new Thickness(0, 2, 0, 2) };
    private readonly CheckBox _aiEnabled = new() { Content = "AI code helpers (Explain, Fix, Refactor, Generate, Document, Review, Optimize)", Margin = new Thickness(0, 2, 0, 2) };
    private readonly CheckBox _aiInline = new() { Content = "AI inline suggestions while typing (sends the code around the caret to your assistant model)", Margin = new Thickness(18, 2, 0, 2) };
    private readonly ComboBox _aiContext = new() { Width = 360, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 2) };
    private readonly TextBox _aiMaxCharacters = new() { Width = 80, Padding = new Thickness(3) };
    private readonly TextBox _aiDelay = new() { Width = 80, Padding = new Thickness(3) };
    private readonly Func<int>? _resetIntelliCode;
    private readonly ComboBox _floppyPort = new() { IsEditable = true, MinWidth = 110, ToolTip = "Leave empty for automatic USB device selection." };
    private readonly ComboBox _floppyDrive = new() { ItemsSource = FloppyHardwareSettings.Drives, Width = 100 };
    private readonly ComboBox _floppyDriveType = new() { MinWidth = 150 };
    private readonly Dictionary<string, FloppyDriveType> _fluxDriveTypes = new(StringComparer.Ordinal);
    private readonly ComboBox _density = new() { MinWidth = 110 };
    private readonly ComboBox _floppyRetries = new() { ItemsSource = Enumerable.Range(0, 11), Width = 100 };
    private readonly CheckBox _doubleStep = new() { Content = "Double-step a 40-track disk in an 80-track drive" };
    private readonly CheckBox _preErase = new() { Content = "Erase each track before writing" };
    private readonly CheckBox _fluxVerify = new() { Content = "Verify tracks after writing" };
    private readonly CheckBox _checkSpeed = new() { Content = "Check drive speed before writing" };
    private readonly ComboBox _rpm = new() { ItemsSource = new[] { 300, 360 }, Width = 100 };
    private readonly ComboBox _iecDevice = new() { ItemsSource = Enumerable.Range(8, 4), Width = 100 };
    private readonly ComboBox _iecTransfer = new() { ItemsSource = FloppyHardwareSettings.TransferModes, Width = 120 };
    private readonly ComboBox _iecRetries = new() { ItemsSource = Enumerable.Range(0, 11), Width = 100 };
    private readonly CheckBox _iecVerify = new() { Content = "Read the disk back and compare the image" };
    private readonly CheckBox _iecReset = new() { Content = "Reset the IEC bus before writing" };
    private readonly CheckBox _iecFormat = new() { Content = "Offer to format a 1541 disk before writing" };

    public ToolOptionsWindow(
        IReadOnlyDictionary<string, string> current,
        string? repositoryRoot,
        string feedbackEmail = "",
        CodeAssistSettings? codeAssist = null,
        Func<int>? resetIntelliCode = null,
        FloppyHardwareSettings? floppyHardware = null,
        FloppyWriter? openHardwareTab = null)
    {
        _codeAssist = (codeAssist ?? new CodeAssistSettings()).Normalized();
        _resetIntelliCode = resetIntelliCode;
        Title = "Options";
        Width = 860;
        Height = 720;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        SetResourceReference(BackgroundProperty, "Theme.Window");
        SetResourceReference(ForegroundProperty, "Theme.WindowText");
        _repositoryRoot = repositoryRoot;

        var list = new StackPanel { Margin = new Thickness(12) };
        list.Children.Add(new TextBlock
        {
            Text = "Folders of the third-party tools, ROMs and disk images the IDE uses. A folder set here wins over the tool's " +
                   "environment variable, which wins over the auto-detected default. The settings are per user and never stored in a project.",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8),
        });
        var feedback = Panel();
        feedback.Children.Add(new TextBlock
        {
            Text = "The address that Help > Send feedback and the crash dialog mail their report to, through your mail program (you press Send there). " +
                   "Empty by default: with no address the report can only be copied or saved. Also settable as FeedbackEmail in settings.json.",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 4),
        });
        _feedbackEmail.Text = feedbackEmail;
        feedback.Children.Add(_feedbackEmail);
        _feedbackProblem.Foreground = Brushes.Firebrick;
        feedback.Children.Add(_feedbackProblem);
        _feedbackEmail.TextChanged += (_, _) => _feedbackProblem.Text =
            _feedbackEmail.Text.Trim().Length == 0 || ClassicMacIde.Core.Feedback.FeedbackMail.IsValidAddress(_feedbackEmail.Text)
                ? string.Empty
                : "This does not look like a single mail address.";
        var assist = Panel();
        AddCodeAssistSection(assist);
        foreach (var group in ToolDirectoryCatalog.All.Where(d => d.Id is not ("greaseweazle" or "opencbm")).GroupBy(d => d.Group))
        {
            list.Children.Add(new TextBlock { Text = group.Key, FontWeight = FontWeights.Bold, FontSize = 14, Margin = new Thickness(0, 12, 0, 4) });
            foreach (var definition in group)
            {
                list.Children.Add(CreateRow(definition, current.TryGetValue(definition.Id, out var value) ? value : string.Empty));
            }
        }

        var settings = (floppyHardware ?? new FloppyHardwareSettings()).Normalized();
        var tabs = new TabControl();
        tabs.Items.Add(Tab("Tool directories", list));
        tabs.Items.Add(Tab("Greaseweazle", CreateGreaseweazleTab(current, settings)));
        tabs.Items.Add(Tab("XUM1541", CreateXum1541Tab(current, settings)));
        tabs.Items.Add(Tab("Code assistance", assist));
        tabs.Items.Add(Tab("Feedback", feedback));
        tabs.SelectedIndex = openHardwareTab switch { FloppyWriter.Greaseweazle => 1, FloppyWriter.Xum1541 => 2, _ => 0 };

        var ok = new Button { Content = "Save", IsDefault = true, Width = 80, Margin = new Thickness(0, 0, 8, 0) };
        ok.Click += (_, _) =>
        {
            if (_feedbackEmail.Text.Trim().Length > 0 && !ClassicMacIde.Core.Feedback.FeedbackMail.IsValidAddress(_feedbackEmail.Text))
            {
                _feedbackProblem.Text = "Enter one mail address, or leave the field empty.";
                tabs.SelectedIndex = 4;
                return;
            }

            if (!int.TryParse(_aiMaxCharacters.Text.Trim(), out _) || !int.TryParse(_aiDelay.Text.Trim(), out _))
            {
                _feedbackProblem.Text = "The AI context size and the inline delay must be whole numbers.";
                MessageBox.Show(this, _feedbackProblem.Text, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                tabs.SelectedIndex = 3;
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
        root.Children.Add(tabs);
        Content = root;
    }

    private static StackPanel Panel() => new() { Margin = new Thickness(12) };

    private static TabItem Tab(string title, StackPanel body) =>
        new() { Header = title, Content = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } };

    private StackPanel CreateGreaseweazleTab(IReadOnlyDictionary<string, string> current, FloppyHardwareSettings settings)
    {
        var panel = Panel();
        var definition = ToolDirectoryCatalog.All.Single(tool => tool.Id == "greaseweazle");
        panel.Children.Add(CreateRow(definition, current.GetValueOrDefault(definition.Id, "")));
        _floppyPort.Text = settings.GreaseweazlePort;
        var refresh = new Button { Content = "Refresh ports", Margin = new Thickness(8, 0, 0, 0),
            ToolTip = "Refresh the COM ports reported by Windows." };
        refresh.Click += (_, _) => RefreshSerialPorts();
        RefreshSerialPorts();
        var portRow = new StackPanel { Orientation = Orientation.Horizontal, Children = { _floppyPort, refresh } };
        panel.Children.Add(new TextBlock { Text = "USB serial port (optional)", Margin = new Thickness(0, 9, 0, 3) });
        panel.Children.Add(portRow);

        foreach (var (slot, kind) in settings.GreaseweazleDriveTypes) _fluxDriveTypes[slot] = kind;
        foreach (var (label, kind) in new (string, FloppyDriveType)[]
        {
            ("Auto", FloppyDriveType.Auto),
            ("3.5-inch DD", FloppyDriveType.ThreeAndHalfDd),
            ("3.5-inch HD", FloppyDriveType.ThreeAndHalfHd),
            ("5.25-inch DD (40-track)", FloppyDriveType.FiveAndQuarterDd),
            ("5.25-inch HD (80-track)", FloppyDriveType.FiveAndQuarterHd),
        })
            _floppyDriveType.Items.Add(new ComboBoxItem { Content = label, Tag = kind });
        _floppyDrive.SelectedItem = settings.GreaseweazleDrive;
        void SelectDriveType()
        {
            var kind = _fluxDriveTypes.GetValueOrDefault(_floppyDrive.SelectedItem as string ?? "A");
            _floppyDriveType.SelectedItem = _floppyDriveType.Items.OfType<ComboBoxItem>().Single(item => (FloppyDriveType)item.Tag == kind);
        }
        SelectDriveType();
        _floppyDrive.SelectionChanged += (_, _) => SelectDriveType();
        _floppyDriveType.SelectionChanged += (_, _) =>
        {
            if (_floppyDrive.SelectedItem is string slot && _floppyDriveType.SelectedItem is ComboBoxItem { Tag: FloppyDriveType kind })
                _fluxDriveTypes[slot] = kind;
        };
        foreach (var (label, pin) in new[] { ("Automatic", ""), ("High", "H"), ("Low", "L") })
            _density.Items.Add(new ComboBoxItem { Content = label, Tag = pin });
        _density.SelectedItem = _density.Items.OfType<ComboBoxItem>().Single(item => (string)item.Tag == settings.GreaseweazleDensitySelect);
        _floppyRetries.SelectedItem = settings.GreaseweazleRetries;
        _doubleStep.IsChecked = settings.GreaseweazleDoubleStep;
        _preErase.IsChecked = settings.GreaseweazlePreErase;
        _fluxVerify.IsChecked = settings.GreaseweazleVerify;
        _checkSpeed.IsChecked = settings.GreaseweazleCheckSpeed;
        _rpm.SelectedItem = settings.GreaseweazleExpectedRpm;
        AddSetting(panel, "Drive select", _floppyDrive);
        AddSetting(panel, "Drive type for this slot", _floppyDriveType);
        AddSetting(panel, "Density-select pin", _density);
        AddSetting(panel, "Verification retries", _floppyRetries);
        panel.Children.Add(_doubleStep);
        panel.Children.Add(_preErase);
        panel.Children.Add(_fluxVerify);
        panel.Children.Add(_checkSpeed);
        AddSetting(panel, "Expected drive speed (RPM)", _rpm);
        _floppyPort.ToolTip = "Leave empty to let Greaseweazle find its USB serial port.";
        _floppyDrive.ToolTip = "Match the drive select to your drive's jumper and cable wiring.";
        _floppyDriveType.ToolTip = "Select the connected drive type to check whether the drive can write the chosen disk format.";
        _density.ToolTip = "Override pin 2 only if your drive needs a specific density-select level.";
        _rpm.ToolTip = "Most drives use 300 RPM. Select 360 for a 5¼-inch HD drive that runs at 360 RPM.";
        AddDetect(panel, FloppyWriter.Greaseweazle);
        return panel;
    }

    private void RefreshSerialPorts()
    {
        var current = _floppyPort.Text;
        try
        {
            using var devices = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DEVICEMAP\SERIALCOMM");
            _floppyPort.ItemsSource = devices?.GetValueNames().Select(name => devices.GetValue(name) as string)
                .OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).Prepend("").ToArray()
                ?? new[] { "" };
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            _floppyPort.ItemsSource = new[] { "" };
        }
        _floppyPort.Text = current;
    }

    private StackPanel CreateXum1541Tab(IReadOnlyDictionary<string, string> current, FloppyHardwareSettings settings)
    {
        var panel = Panel();
        var definition = ToolDirectoryCatalog.All.Single(tool => tool.Id == "opencbm");
        panel.Children.Add(CreateRow(definition, current.GetValueOrDefault(definition.Id, "")));
        _iecDevice.SelectedItem = settings.CommodoreDevice;
        _iecTransfer.SelectedItem = settings.CommodoreTransfer;
        _iecRetries.SelectedItem = settings.CommodoreRetries;
        _iecVerify.IsChecked = settings.CommodoreVerify;
        _iecReset.IsChecked = settings.CommodoreReset;
        _iecFormat.IsChecked = settings.CommodoreFormat;
        AddSetting(panel, "IEC device number", _iecDevice);
        AddSetting(panel, "Transfer mode", _iecTransfer);
        AddSetting(panel, "Transfer retries", _iecRetries);
        panel.Children.Add(_iecVerify);
        panel.Children.Add(_iecReset);
        panel.Children.Add(_iecFormat);
        _iecReset.ToolTip = "Resets every device connected to the selected IEC bus.";
        _iecFormat.ToolTip = "Requires cbmformat.exe. The write dialog asks before formatting.";
        _iecDevice.ToolTip = "The device number of the drive connected to the Commodore IEC bus.";
        _iecTransfer.ToolTip = "Auto lets OpenCBM select a transfer mode supported by the drive.";
        AddDetect(panel, FloppyWriter.Xum1541);
        return panel;
    }

    private static void AddSetting(StackPanel panel, string title, Control control)
    {
        panel.Children.Add(new TextBlock { Text = title, Margin = new Thickness(0, 9, 0, 3) });
        control.HorizontalAlignment = HorizontalAlignment.Left;
        control.MinWidth = 100;
        panel.Children.Add(control);
    }

    private void AddDetect(StackPanel panel, FloppyWriter writer)
    {
        var detect = new Button { Content = "Detect", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 4) };
        var output = new TextBox { IsReadOnly = true, TextWrapping = TextWrapping.Wrap, MinHeight = 60 };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Children = { detect } };
        var speed = new Button { Content = "Check speed", Margin = new Thickness(8, 12, 0, 4),
            ToolTip = "Measure spindle speed with a disk inserted in the selected drive." };
        if (writer == FloppyWriter.Greaseweazle) actions.Children.Add(speed);
        panel.Children.Add(actions);
        panel.Children.Add(output);
        detect.Click += async (_, _) => await Diagnose(measure: false);
        speed.Click += async (_, _) => await Diagnose(measure: true);

        async Task Diagnose(bool measure)
        {
            var resolver = new ToolDirectoryResolver(Result, repositoryRoot: _repositoryRoot);
            if (FloppyHardware.LocateControl(writer, resolver) is not { } executable)
            {
                output.Text = "Choose the folder containing the installed tool first.";
                return;
            }

            detect.IsEnabled = speed.IsEnabled = false;
            output.Clear();
            try
            {
                var options = FloppySettings;
                var command = measure ? FloppyHardware.MeasureSpeed(executable, options) : FloppyHardware.Detect(writer, executable, options);
                var code = await FloppyHardware.RunAsync(command,
                    line => Dispatcher.InvokeAsync(() =>
                    {
                        output.AppendText(line + Environment.NewLine);
                        if (measure && FloppyHardware.MeasuredRpm(line) is { } rpm && Math.Abs(rpm - options.GreaseweazleExpectedRpm) > 3)
                            output.AppendText($"The measured speed is outside {options.GreaseweazleExpectedRpm} ± 3 RPM.{Environment.NewLine}");
                    }), TimeSpan.FromSeconds(15));
                if (code != 0)
                {
                    output.AppendText($"Detection exited with code {code}.");
                }
            }
            catch (Exception error) when (error is IOException or InvalidOperationException or TimeoutException or System.ComponentModel.Win32Exception)
            {
                output.AppendText(error.Message);
            }
            finally
            {
                detect.IsEnabled = speed.IsEnabled = true;
            }
        }
    }

    public FloppyHardwareSettings FloppySettings => new FloppyHardwareSettings
    {
        GreaseweazlePort = _floppyPort.Text,
        GreaseweazleDrive = _floppyDrive.SelectedItem as string ?? "A",
        GreaseweazleRetries = _floppyRetries.SelectedItem is int retries ? retries : 3,
        GreaseweazleDoubleStep = _doubleStep.IsChecked == true,
        GreaseweazlePreErase = _preErase.IsChecked == true,
        GreaseweazleVerify = _fluxVerify.IsChecked == true,
        GreaseweazleCheckSpeed = _checkSpeed.IsChecked == true,
        GreaseweazleExpectedRpm = _rpm.SelectedItem is int rpm ? rpm : 300,
        GreaseweazleDriveTypes = new Dictionary<string, FloppyDriveType>(_fluxDriveTypes, StringComparer.Ordinal),
        GreaseweazleDensitySelect = (_density.SelectedItem as ComboBoxItem)?.Tag as string ?? "",
        CommodoreDevice = _iecDevice.SelectedItem is int device ? device : 8,
        CommodoreTransfer = _iecTransfer.SelectedItem as string ?? "auto",
        CommodoreRetries = _iecRetries.SelectedItem is int iecRetries ? iecRetries : 3,
        CommodoreVerify = _iecVerify.IsChecked == true,
        CommodoreReset = _iecReset.IsChecked == true,
        CommodoreFormat = _iecFormat.IsChecked == true,
    }.Normalized();

    private static readonly (AiContextLevel Level, string Text)[] ContextChoices =
    [
        (AiContextLevel.SelectionOnly, "Selection only: nothing but the code you selected is sent"),
        (AiContextLevel.Surrounding, "Selection and the code around it"),
        (AiContextLevel.SurroundingAndSymbols, "Surrounding code and signatures of the functions it uses"),
    ];

    private void AddCodeAssistSection(StackPanel list)
    {
        list.Children.Add(new TextBlock { Text = "Code assistance", FontWeight = FontWeights.Bold, FontSize = 14, Margin = new Thickness(0, 12, 0, 4) });
        list.Children.Add(new TextBlock
        {
            Text = "Completion and IntelliCode work offline. The AI helpers use the connection and key of the Assistant pane and send code only when " +
                   "you start an action (or, if you turn it on, while you type). Keys, passwords and tokens found in the code are removed before sending, " +
                   "and nothing is applied without your approval in the result window. No telemetry: IntelliCode statistics are one small file per project " +
                   "under the user data folder (code-assist) and hold names and counters only.",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 4),
        });
        _completion.IsChecked = _codeAssist.CompletionEnabled;
        _whileTyping.IsChecked = _codeAssist.CompleteWhileTyping;
        _intelliCode.IsChecked = _codeAssist.IntelliCodeEnabled;
        _aiEnabled.IsChecked = _codeAssist.AiEnabled;
        _aiInline.IsChecked = _codeAssist.AiInlineEnabled;
        _aiContext.ItemsSource = ContextChoices.Select(choice => choice.Text).ToArray();
        _aiContext.SelectedIndex = Array.FindIndex(ContextChoices, choice => choice.Level == _codeAssist.AiContext);
        _aiMaxCharacters.Text = _codeAssist.AiMaxContextCharacters.ToString(System.Globalization.CultureInfo.InvariantCulture);
        _aiDelay.Text = _codeAssist.AiInlineDelayMilliseconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        list.Children.Add(_completion);
        list.Children.Add(_whileTyping);
        var intelliRow = new StackPanel { Orientation = Orientation.Horizontal };
        intelliRow.Children.Add(_intelliCode);
        var reset = new Button { Content = "Reset statistics", Margin = new Thickness(12, 0, 0, 0), Padding = new Thickness(8, 1, 8, 1), ToolTip = "Delete the IntelliCode statistics of every project." };
        reset.Click += (_, _) =>
        {
            var removed = _resetIntelliCode?.Invoke() ?? 0;
            reset.Content = removed > 0 ? "Statistics deleted" : "Nothing to delete";
        };
        intelliRow.Children.Add(reset);
        list.Children.Add(intelliRow);
        list.Children.Add(_aiEnabled);
        list.Children.Add(_aiInline);
        list.Children.Add(new TextBlock { Text = "What the AI helpers may send:", Margin = new Thickness(0, 6, 0, 0) });
        list.Children.Add(_aiContext);
        var limits = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
        limits.Children.Add(new TextBlock { Text = "Largest request (characters of code):  ", VerticalAlignment = VerticalAlignment.Center });
        limits.Children.Add(_aiMaxCharacters);
        limits.Children.Add(new TextBlock { Text = "     Inline delay (ms):  ", VerticalAlignment = VerticalAlignment.Center });
        limits.Children.Add(_aiDelay);
        list.Children.Add(limits);
        list.Children.Add(new TextBlock
        {
            Text = "Shortcuts: Ctrl+Space completion, Ctrl+Shift+Space parameter info, Ctrl+. code actions menu (also the editor's right-click menu), " +
                   "Alt+\\ ask for an inline suggestion, Tab accepts and Esc dismisses it or cancels a running request.",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 0),
        });
    }

    /// <summary>The code assistance settings as edited.</summary>
    public CodeAssistSettings CodeAssist => (_codeAssist with
    {
        CompletionEnabled = _completion.IsChecked == true,
        CompleteWhileTyping = _whileTyping.IsChecked == true,
        IntelliCodeEnabled = _intelliCode.IsChecked == true,
        AiEnabled = _aiEnabled.IsChecked == true,
        AiInlineEnabled = _aiInline.IsChecked == true,
        AiContext = _aiContext.SelectedIndex >= 0 ? ContextChoices[_aiContext.SelectedIndex].Level : _codeAssist.AiContext,
        AiMaxContextCharacters = int.TryParse(_aiMaxCharacters.Text.Trim(), out var maxCharacters) ? maxCharacters : _codeAssist.AiMaxContextCharacters,
        AiInlineDelayMilliseconds = int.TryParse(_aiDelay.Text.Trim(), out var delay) ? delay : _codeAssist.AiInlineDelayMilliseconds,
    }).Normalized();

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
