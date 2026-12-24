using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.App;

/// <summary>Guided setup of a floppy interface: choose it, find its tool, detect the hardware, test the drive, save.</summary>
internal sealed class FloppySetupWindow : Window
{
    internal delegate Task<int> ToolRunner(ToolCommand command, Action<string> output, TimeSpan timeout, CancellationToken token);

    private static readonly string[] StepTitles = ["Choose the interface", "Install the tool", "Find the hardware", "Test the drive", "Save the setup"];

    private readonly FloppyMedium _medium;
    private readonly FloppyHardwareSettings _initial;
    private readonly Dictionary<string, string> _toolPaths;
    private readonly string? _repositoryRoot;
    private readonly ToolRunner _run;
    private readonly Func<string, bool> _confirm;
    private readonly StackPanel[] _pages;
    private readonly TextBlock _heading = new() { FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10) };
    private readonly ContentControl _page = new();
    private readonly Button _back = new() { Content = "Back", MinWidth = 80 };
    private readonly Button _next = new() { Content = "Next", MinWidth = 80, IsDefault = true };
    private readonly Button _close = new() { Content = "Cancel", MinWidth = 80 };

    private readonly RadioButton _greaseweazle = new() { Content = "Greaseweazle (PC floppy drive)", Margin = new Thickness(0, 4, 0, 4) };
    private readonly RadioButton _xum = new() { Content = "XUM1541 / ZoomFloppy (Commodore drive)", Margin = new Thickness(0, 4, 0, 4) };
    private readonly TextBlock _explanation = Text("");
    private readonly TextBlock _toolPrompt = Text("");
    private readonly TextBox _folder = new() { Padding = new Thickness(3) };
    private readonly TextBlock _toolStatus = Text("");
    private readonly StackPanel _fluxDevice = new();
    private readonly StackPanel _iecDevicePanel = new();
    private readonly ComboBox _port = new() { IsEditable = true, Width = 160 };
    private readonly ComboBox _iecDevice = new() { ItemsSource = Enumerable.Range(8, 4), Width = 100, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly StackPanel _fluxTest = new();
    private readonly StackPanel _iecTest = new();
    private readonly ComboBox _drive = new() { ItemsSource = FloppyHardwareSettings.Drives, Width = 100, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly ComboBox _driveType = new() { Width = 220, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly ComboBox _rpm = new() { ItemsSource = new[] { 300, 360 }, Width = 100, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly Dictionary<string, FloppyDriveType> _driveTypes = new(StringComparer.Ordinal);
    private readonly Button _detect = new() { Content = "Detect" };
    private readonly Button _speed = new() { Content = "Measure speed" };
    private readonly Button _directory = new() { Content = "Read disk directory" };
    private readonly Button _scratch = new();
    private readonly TextBox _deviceOutput = Output();
    private readonly TextBox _testOutput = Output();
    private readonly TextBlock _deviceResult = Text("");
    private readonly TextBlock _testResult = Text("");
    private readonly TextBlock _summary = Text("");

    private FloppyCheck? _deviceCheck;
    private FloppyCheck? _driveCheck;
    private FloppyCheck? _scratchCheck;
    private CancellationTokenSource? _active;
    private int _step;

    public FloppySetupWindow(FloppyMedium medium, FloppyHardwareSettings settings, IReadOnlyDictionary<string, string> toolPaths,
        string? repositoryRoot, Action? runInstaller = null, ToolRunner? run = null, Func<string, bool>? confirm = null)
    {
        _medium = medium;
        _initial = settings.Normalized();
        _toolPaths = new Dictionary<string, string>(toolPaths);
        _repositoryRoot = repositoryRoot;
        _run = run ?? FloppyHardware.RunAsync;
        _confirm = confirm ?? (message => MessageBox.Show(this, message, Title, MessageBoxButton.YesNo,
            MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes);

        Title = "Floppy Hardware Setup";
        Width = 660;
        Height = 540;
        MinWidth = 540;
        MinHeight = 440;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "Theme.Window");
        SetResourceReference(ForegroundProperty, "Theme.WindowText");

        _pages = [InterfacePage(), ToolPage(runInstaller), DevicePage(), TestPage(), SavePage()];

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        foreach (var button in new[] { _back, _next, _close })
        {
            button.Margin = new Thickness(8, 12, 0, 0);
            buttons.Children.Add(button);
        }
        var root = new DockPanel { Margin = new Thickness(16) };
        DockPanel.SetDock(_heading, Dock.Top);
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(_heading);
        root.Children.Add(buttons);
        root.Children.Add(new ScrollViewer { Content = _page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = root;

        _back.Click += (_, _) => Show(_step - 1);
        _next.Click += (_, _) =>
        {
            if (_step < _pages.Length - 1) Show(_step + 1);
            else DialogResult = true;
        };
        _close.Click += (_, _) =>
        {
            if (_active is { } active) active.Cancel();
            else Close();
        };
        Closing += (_, args) =>
        {
            if (_active is not { } active) return;
            args.Cancel = true;
            active.Cancel();
        };

        var useXum = medium.SupportsXum1541;
        (useXum ? _xum : _greaseweazle).IsChecked = true;
        Show(0);
    }

    public FloppyWriter Writer => _xum.IsChecked == true ? FloppyWriter.Xum1541 : FloppyWriter.Greaseweazle;

    /// <summary>The tool folders including the one entered in the wizard.</summary>
    public IReadOnlyDictionary<string, string> ToolPaths => _toolPaths;

    public FloppyHardwareSettings Settings => (Writer == FloppyWriter.Greaseweazle
        ? _initial with
        {
            GreaseweazlePort = _port.Text,
            GreaseweazleDrive = _drive.SelectedItem as string ?? "A",
            GreaseweazleDriveTypes = new Dictionary<string, FloppyDriveType>(_driveTypes, StringComparer.Ordinal),
            GreaseweazleExpectedRpm = _rpm.SelectedItem is int rpm ? rpm : 300,
        }
        : _initial with { CommodoreDevice = _iecDevice.SelectedItem is int device ? device : 8 }).Normalized();

    private string ToolId => Writer == FloppyWriter.Greaseweazle ? "greaseweazle" : "opencbm";

    private string? Executable => FloppyHardware.LocateControl(Writer, new ToolDirectoryResolver(_toolPaths, repositoryRoot: _repositoryRoot));

    private StackPanel InterfacePage()
    {
        var page = new StackPanel();
        page.Children.Add(Text($"Disk to write: {_medium.Name}."));
        page.Children.Add(_greaseweazle);
        if (_medium.SupportsXum1541) page.Children.Add(_xum);
        page.Children.Add(_explanation);
        _greaseweazle.Checked += (_, _) => InterfaceChanged();
        _xum.Checked += (_, _) => InterfaceChanged();
        return page;
    }

    private void InterfaceChanged()
    {
        _explanation.Text = FloppySetup.InterfaceExplanation(Writer, _medium);
        _folder.Text = _toolPaths.GetValueOrDefault(ToolId, "");
        ResetChecks();
    }

    private StackPanel ToolPage(Action? runInstaller)
    {
        var page = new StackPanel();
        page.Children.Add(_toolPrompt);
        var browse = new Button { Content = "Browse…", Margin = new Thickness(8, 0, 0, 0), MinWidth = 80 };
        var row = new DockPanel();
        DockPanel.SetDock(browse, Dock.Right);
        row.Children.Add(browse);
        row.Children.Add(_folder);
        AutomationProperties.SetName(_folder, "Tool folder");
        page.Children.Add(row);
        page.Children.Add(_toolStatus);
        var check = new Button { Content = "Check again" };
        var actions = Actions(check);
        if (runInstaller is not null)
        {
            var install = new Button { Content = "Run the tool installer…", Margin = new Thickness(8, 0, 0, 0) };
            install.Click += (_, _) => runInstaller();
            actions.Children.Add(install);
        }
        page.Children.Add(actions);
        page.Children.Add(Text("Leave the folder empty to use the one the IDE finds. The installer asks you to agree before it downloads " +
            "anything; choose Check again when it finishes."));
        browse.Click += (_, _) =>
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "Tool folder", InitialDirectory = _folder.Text };
            if (dialog.ShowDialog(this) == true) _folder.Text = dialog.FolderName;
        };
        check.Click += (_, _) => RefreshTool();
        _folder.TextChanged += (_, _) =>
        {
            if (_folder.Text.Trim().Length == 0) _toolPaths.Remove(ToolId);
            else _toolPaths[ToolId] = _folder.Text.Trim();
            ResetChecks();
            RefreshTool();
        };
        return page;
    }

    private void RefreshTool()
    {
        var found = Executable;
        var program = Writer == FloppyWriter.Greaseweazle ? "gw.exe" : "cbmctrl.exe";
        var copy = found is null || Writer == FloppyWriter.Greaseweazle
            ? null
            : Path.Combine(Path.GetDirectoryName(found)!, FloppyHardware.XumCopyProgram(_medium));
        var missingCopy = copy is not null && !File.Exists(copy);
        _toolStatus.Text = found is null
            ? $"{program} was not found. Install the tool, or choose the folder that contains {program}."
            : missingCopy
                ? $"Found {found}, but {Path.GetFileName(copy)} is missing from that folder."
                : $"Found {found}";
        if (_step == 1) _next.IsEnabled = found is not null && !missingCopy;
    }

    private StackPanel DevicePage()
    {
        var page = new StackPanel();
        var refresh = new Button { Content = "Refresh ports", Margin = new Thickness(8, 0, 0, 0) };
        _port.Text = _initial.GreaseweazlePort;
        refresh.Click += (_, _) => RefreshPorts();
        RefreshPorts();
        _fluxDevice.Children.Add(Text("Connect the Greaseweazle board to USB. Leave the port empty for automatic detection."));
        _fluxDevice.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { _port, refresh } });
        _iecDevice.SelectedItem = _initial.CommodoreDevice;
        _iecDevicePanel.Children.Add(Text("Connect the adapter to USB and the Commodore drive to its IEC port, then switch the drive on."));
        _iecDevicePanel.Children.Add(Text("IEC device number"));
        _iecDevicePanel.Children.Add(_iecDevice);
        page.Children.Add(_fluxDevice);
        page.Children.Add(_iecDevicePanel);
        page.Children.Add(Actions(_detect));
        page.Children.Add(_deviceResult);
        page.Children.Add(_deviceOutput);
        _detect.Click += async (_, _) => await DetectAsync();
        _port.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent, new TextChangedEventHandler((_, _) => ResetChecks()));
        _iecDevice.SelectionChanged += (_, _) => ResetChecks();
        return page;
    }

    private void RefreshPorts()
    {
        try
        {
            SerialPortChoices.RefreshEditable(_port, SerialPortChoices.Available().Prepend(""));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            _deviceResult.Text = $"Could not list COM ports. {error.Message}";
        }
    }

    private StackPanel TestPage()
    {
        var page = new StackPanel();
        foreach (var (label, kind) in ToolOptionsWindow.DriveTypeChoices)
            _driveType.Items.Add(new ComboBoxItem { Content = label, Tag = kind });
        foreach (var (slot, kind) in _initial.GreaseweazleDriveTypes) _driveTypes[slot] = kind;
        void SelectDriveType()
        {
            var kind = _driveTypes.GetValueOrDefault(_drive.SelectedItem as string ?? "A");
            _driveType.SelectedItem = _driveType.Items.OfType<ComboBoxItem>().Single(item => (FloppyDriveType)item.Tag == kind);
        }
        _drive.SelectedItem = _initial.GreaseweazleDrive;
        SelectDriveType();
        _rpm.SelectedItem = _initial.GreaseweazleExpectedRpm;
        _drive.SelectionChanged += (_, _) => { SelectDriveType(); ResetDriveChecks(); };
        _driveType.SelectionChanged += (_, _) =>
        {
            if (_drive.SelectedItem is string slot && _driveType.SelectedItem is ComboBoxItem { Tag: FloppyDriveType kind })
                _driveTypes[slot] = kind;
            ResetDriveChecks();
        };
        _rpm.SelectionChanged += (_, _) => ResetDriveChecks();

        _fluxTest.Children.Add(Text("Insert a disk. Choose the drive select that matches your jumper and cable."));
        foreach (var (label, control) in new (string, Control)[] { ("Drive select", _drive), ("Drive type", _driveType), ("Expected speed (RPM)", _rpm) })
        {
            _fluxTest.Children.Add(Text(label));
            _fluxTest.Children.Add(control);
        }
        _iecTest.Children.Add(Text("Insert a disk. Reading the directory does not change it."));
        page.Children.Add(_fluxTest);
        page.Children.Add(_iecTest);

        _scratch.Margin = new Thickness(8, 0, 0, 0);
        var actions = Actions(_speed);
        actions.Children.Add(_directory);
        actions.Children.Add(_scratch);
        page.Children.Add(actions);
        page.Children.Add(_testResult);
        page.Children.Add(_testOutput);
        _speed.Click += async (_, _) => await MeasureAsync();
        _directory.Click += async (_, _) => await ReadDirectoryAsync();
        _scratch.Click += async (_, _) => await ScratchAsync();
        return page;
    }

    private StackPanel SavePage()
    {
        var page = new StackPanel();
        page.Children.Add(_summary);
        page.Children.Add(Text("Choose Finish to save. Tools > Options holds these and the remaining write settings."));
        return page;
    }

    private void Show(int step)
    {
        _step = step;
        _heading.Text = $"Step {step + 1} of {_pages.Length}: {StepTitles[step]}";
        _page.Content = _pages[step];
        var flux = Writer == FloppyWriter.Greaseweazle;
        _toolPrompt.Text = flux
            ? "The Greaseweazle host tools (gw.exe) run the board."
            : "OpenCBM (cbmctrl.exe, d64copy.exe, imgcopy.exe, cbmformat.exe) and its XUM1541 plugin run the adapter.";
        _fluxDevice.Visibility = _fluxTest.Visibility = _speed.Visibility = flux ? Visibility.Visible : Visibility.Collapsed;
        _iecDevicePanel.Visibility = _iecTest.Visibility = _directory.Visibility = flux ? Visibility.Collapsed : Visibility.Visible;
        // cbmformat is the 1541 formatter, so the destructive test is offered only for D64 on the IEC route.
        _scratch.Visibility = flux || _medium == ProjectDiskImage.Commodore ? Visibility.Visible : Visibility.Collapsed;
        _scratch.Content = flux ? "Write test track…" : "Format test disk…";
        _back.IsEnabled = step > 0;
        _next.IsEnabled = true;
        _next.Content = step == _pages.Length - 1 ? "Finish" : "Next";
        if (step == 1) RefreshTool();
        if (step == 4)
        {
            _summary.Text = string.Join(Environment.NewLine + Environment.NewLine,
                $"Interface: {(flux ? $"Greaseweazle, drive {Settings.GreaseweazleDrive}" : $"XUM1541, IEC device {Settings.CommodoreDevice}")}",
                $"Hardware detection: {Describe(_deviceCheck)}",
                $"Drive check: {Describe(_driveCheck)}",
                $"Write test: {Describe(_scratchCheck)}");
        }
        UpdateButtons();
    }

    private static string Describe(FloppyCheck? check) =>
        check is null ? "not run" : (check.Passed ? "passed. " : "failed. ") + check.Summary;

    private void ResetChecks()
    {
        _deviceCheck = null;
        _deviceResult.Text = "";
        _deviceOutput.Clear();
        ResetDriveChecks();
    }

    private void ResetDriveChecks()
    {
        _driveCheck = _scratchCheck = null;
        _testResult.Text = "";
        _testOutput.Clear();
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        var idle = _active is null;
        _detect.IsEnabled = _speed.IsEnabled = _directory.IsEnabled = idle;
        // Nothing is overwritten before the hardware has answered.
        _scratch.IsEnabled = idle && _deviceCheck is { Passed: true };
        ToolTipService.SetShowOnDisabled(_scratch, true);
        _scratch.ToolTip = _deviceCheck is { Passed: true } ? "Destroys data on the inserted disk." : "Detect the hardware first (step 3).";
    }

    internal async Task DetectAsync()
    {
        if (Executable is not { } tool) return;
        var settings = Settings;
        var writer = Writer;
        await CheckAsync(FloppyHardware.Detect(writer, tool, settings), _deviceOutput, _deviceResult, TimeSpan.FromSeconds(20),
            (code, lines) => _deviceCheck = writer == FloppyWriter.Greaseweazle
                ? FloppySetup.EvaluateGreaseweazleInfo(lines)
                : FloppySetup.EvaluateXumDetect(lines, _medium, settings.CommodoreDevice));
    }

    internal async Task MeasureAsync()
    {
        if (Executable is not { } tool) return;
        var settings = Settings;
        if (FloppyHardware.CheckFluxDrive(_medium, settings).Error is { } error)
        {
            _driveCheck = new(false, error);
            _testResult.Text = error;
            return;
        }
        await CheckAsync(FloppyHardware.MeasureSpeed(tool, settings), _testOutput, _testResult, TimeSpan.FromSeconds(20),
            (code, lines) => _driveCheck = FloppySetup.EvaluateSpeed(lines, code, settings.GreaseweazleExpectedRpm));
    }

    internal async Task ReadDirectoryAsync()
    {
        if (Executable is not { } tool) return;
        await CheckAsync(FloppyHardware.XumDirectory(tool, Settings), _testOutput, _testResult, TimeSpan.FromSeconds(30),
            (code, lines) => _driveCheck = code == 0 && lines.Any(line => line.Contains('"'))
                ? new(true, "The disk directory was read.")
                : new(false, "The disk directory could not be read.", "A blank disk has no directory. Otherwise check the disk and the drive."));
    }

    internal async Task ScratchAsync()
    {
        if (Executable is not { } tool || _deviceCheck is not { Passed: true }) return;
        var settings = Settings;
        if (Writer == FloppyWriter.Xum1541)
        {
            var resolver = new ToolDirectoryResolver(_toolPaths, repositoryRoot: _repositoryRoot);
            if (FloppyHardware.LocateXumFormatter(resolver) is not { } formatter)
            {
                _testResult.Text = "cbmformat.exe was not found in the OpenCBM folder.";
                return;
            }
            if (!_confirm($"Format the disk in drive {settings.CommodoreDevice}?\n\nEverything on that disk will be lost.")) return;
            await CheckAsync(FloppyHardware.XumFormat(formatter, CommodoreDiskLabel.TryCreate("SCRATCH", "00")!, settings),
                _testOutput, _testResult, TimeSpan.FromMinutes(3),
                (code, lines) => _scratchCheck = code == 0 && lines.Any(FloppyHardware.IsIecStatusOk)
                    ? new(true, "The test disk was formatted and verified.")
                    : new(false, "Formatting did not complete.", "Check the write-protect notch and try another disk."));
            return;
        }

        if (FloppyHardware.CheckFluxDrive(_medium, settings).Error is { } error)
        {
            _testResult.Text = error;
            return;
        }
        if (!_confirm($"Overwrite the first track of the disk in drive {settings.GreaseweazleDrive} with a {_medium.Name} test track?\n\n" +
                      "Use a scratch disk: its contents will be lost.")) return;
        var folder = Directory.CreateTempSubdirectory("cms-floppy-setup-");
        try
        {
            var image = Path.Combine(folder.FullName, "scratch" + _medium.FluxExtension);
            File.WriteAllBytes(image, new byte[_medium.FluxSize]);
            await CheckAsync(FloppySetup.ScratchTrackWrite(_medium, tool, image, settings), _testOutput, _testResult, TimeSpan.FromMinutes(2),
                (code, lines) => _scratchCheck = code == 0 && lines.Any(line => FloppyHardware.IsGreaseweazleWriteComplete(line, verify: true))
                    ? new(true, "A test track was written and verified.")
                    : new(false, "The test track could not be written.",
                        "Check the write-protect tab, the disk density and the drive type, then try another disk."));
        }
        finally
        {
            try { folder.Delete(recursive: true); }
            catch (Exception error2) when (error2 is IOException or UnauthorizedAccessException) { _testOutput.AppendText(error2.Message); }
        }
    }

    private async Task CheckAsync(ToolCommand command, TextBox output, TextBlock result, TimeSpan timeout,
        Func<int, IReadOnlyList<string>, FloppyCheck> evaluate)
    {
        if (_active is not null) return;
        using var cancellation = new CancellationTokenSource();
        _active = cancellation;
        var lines = new List<string>();
        output.Clear();
        result.Text = "Working…";
        _back.IsEnabled = _next.IsEnabled = false;
        UpdateButtons();
        FloppyCheck check;
        try
        {
            var code = await _run(command, line =>
            {
                lock (lines) lines.Add(line);
                Dispatcher.InvokeAsync(() => output.AppendText(line + Environment.NewLine));
            }, timeout, cancellation.Token);
            string[] copy;
            lock (lines) copy = [.. lines];
            check = evaluate(code, copy);
            result.Text = check.Text;
        }
        catch (OperationCanceledException)
        {
            result.Text = "Cancelled.";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or
                                      TimeoutException or Win32Exception)
        {
            result.Text = error.Message;
        }
        finally
        {
            _active = null;
            _back.IsEnabled = _step > 0;
            _next.IsEnabled = true;
            UpdateButtons();
        }
    }

    private static TextBlock Text(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 6) };

    private static StackPanel Actions(Button first) =>
        new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0), Children = { first } };

    private static TextBox Output() => new()
    {
        IsReadOnly = true, FontFamily = new("Consolas"), MinHeight = 90, MaxHeight = 160,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
    };
}
