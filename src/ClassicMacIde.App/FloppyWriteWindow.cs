using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms.Toolchains;
using Microsoft.Win32;

namespace ClassicMacIde.App;

public sealed class FloppyWriteWindow : Window
{
    private readonly ProjectDiskImage _image;
    private readonly string _name;
    private readonly bool _stale;
    private FloppyHardwareSettings _settings;
    private ToolDirectoryResolver _resolver;
    private readonly ComboBox _writer = new() { MinWidth = 160, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly CheckBox _verify = new() { Content = "Verify after writing", Margin = new Thickness(0, 8, 0, 4) };
    private readonly CheckBox _format = new() { Content = "Format the 1541 disk first", Margin = new Thickness(0, 0, 0, 4) };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 8) };
    private readonly TextBox _output = new()
    {
        IsReadOnly = true, FontFamily = new("Consolas"), VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, MinHeight = 120,
    };
    private readonly ProgressBar _progress = new() { Height = 4, Visibility = Visibility.Collapsed };
    private readonly Button _write = new() { Content = "Write floppy", MinWidth = 105 };
    private readonly Button _prepare = new() { Content = "Prepare only…", MinWidth = 105 };
    private readonly Button _cancel = new() { Content = "Close", MinWidth = 80 };
    private readonly Button _setup = new() { Content = "Configure…", Margin = new Thickness(8, 0, 0, 0), MinWidth = 95 };
    private readonly Button _openLog = new() { Content = "Open log", IsEnabled = false };
    private string? _logPath;
    private CancellationTokenSource? _active;

    public FloppyWriteWindow(ProjectDiskImage image, string name, bool stale,
        FloppyHardwareSettings settings, ToolDirectoryResolver resolver,
        Func<Window, FloppyWriter, (FloppyHardwareSettings Settings, ToolDirectoryResolver Resolver)>? configure = null)
    {
        _image = image;
        _name = name;
        _stale = stale;
        _settings = settings.Normalized();
        _resolver = resolver;
        Title = "Write Compiled Project to Floppy";
        Width = 700;
        Height = 460;
        MinWidth = 530;
        MinHeight = 390;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "Theme.Window");
        SetResourceReference(ForegroundProperty, "Theme.WindowText");

        var root = new DockPanel { Margin = new Thickness(16) };
        var top = new StackPanel();
        top.Children.Add(new TextBlock
        {
            Text = $"{_name}  ·  {_image.Medium.Name}  ·  {_image.Data.Length:N0} bytes",
            FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10),
        });
        if (stale)
        {
            top.Children.Add(new TextBlock
            {
                Text = "Project files have changed since the last build. This disk will contain the last compiled version.",
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8),
            });
        }
        _writer.Items.Add(new ComboBoxItem
        {
            Content = image.Medium.SupportsXum1541 ? "Greaseweazle (PC drive)" : "Greaseweazle", Tag = FloppyWriter.Greaseweazle,
        });
        if (image.Medium.SupportsXum1541)
        {
            _writer.Items.Add(new ComboBoxItem { Content = "XUM1541 / ZoomFloppy", Tag = FloppyWriter.Xum1541 });
        }
        AutomationProperties.SetName(_writer, "Floppy interface");
        var destination = new StackPanel { Orientation = Orientation.Horizontal, Children = { _writer } };
        if (configure is not null)
        {
            destination.Children.Add(_setup);
            _setup.Click += (_, _) =>
            {
                (_settings, _resolver) = configure(this, Writer);
                UpdateDestination();
            };
        }
        top.Children.Add(destination);
        top.Children.Add(_verify);
        top.Children.Add(_format);
        top.Children.Add(_status);
        top.Children.Add(_progress);
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top);

        var copy = new Button { Content = "Copy diagnostics", MinWidth = 105 };
        copy.Click += (_, _) =>
        {
            if (_output.Text.Length != 0)
            {
                try { Clipboard.SetText(_output.Text); }
                catch (System.Runtime.InteropServices.ExternalException error) { _status.Text = error.Message; }
            }
        };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        _openLog.Click += (_, _) =>
        {
            if (_logPath is not { } path) return;
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception error) when (error is IOException or Win32Exception) { _status.Text = error.Message; }
        };
        foreach (var button in new[] { copy, _openLog, _prepare, _write, _cancel })
        {
            button.Margin = new Thickness(8, 12, 0, 0);
            buttons.Children.Add(button);
        }
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);
        root.Children.Add(_output);
        Content = root;

        _writer.SelectionChanged += (_, _) => UpdateDestination();
        _writer.SelectedIndex = image.Medium.SupportsXum1541 ? 1 : 0;
        _format.Checked += (_, _) => UpdateWriteButton();
        _format.Unchecked += (_, _) => UpdateWriteButton();
        _prepare.Click += (_, _) => PrepareOnly();
        _write.Click += async (_, _) => await WriteAsync();
        _cancel.Click += (_, _) =>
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
    }

    public string? Result { get; private set; }

    private FloppyWriter Writer => (FloppyWriter)((ComboBoxItem)_writer.SelectedItem).Tag;

    private string Destination => Writer == FloppyWriter.Greaseweazle
        ? $"Greaseweazle, drive {_settings.GreaseweazleDrive}, USB serial port {(_settings.GreaseweazlePort.Length == 0 ? "auto" : _settings.GreaseweazlePort)}"
        : $"XUM1541, IEC device {_settings.CommodoreDevice} " +
            $"({FloppyHardware.XumTransfer(_image.Medium, _settings)} transfer)";

    private string ToolName => Writer == FloppyWriter.Greaseweazle ? "gw.exe" : FloppyHardware.XumCopyProgram(_image.Medium);
    private bool FormatBeforeWrite => _format.Visibility == Visibility.Visible && _format.IsChecked == true;

    private void UpdateDestination()
    {
        _verify.IsChecked = Writer == FloppyWriter.Greaseweazle ? _settings.GreaseweazleVerify : _settings.CommodoreVerify;
        _format.Visibility = Writer == FloppyWriter.Xum1541 && _image.Medium == ProjectDiskImage.Commodore
            ? Visibility.Visible : Visibility.Collapsed;
        _format.IsChecked = _settings.CommodoreFormat;
        UpdateWriteButton();
        _status.Text = _write.IsEnabled ? Destination : _write.ToolTip?.ToString();
    }

    private void UpdateWriteButton()
    {
        var installed = FloppyHardware.Locate(Writer, _image.Medium, _resolver) is not null;
        var canFormat = !FormatBeforeWrite || FloppyHardware.LocateXumFormatter(_resolver) is not null;
        var fluxDriveIssue = Writer == FloppyWriter.Greaseweazle ? FloppyHardware.CheckFluxDrive(_image.Medium, _settings).Error : null;
        _write.IsEnabled = installed && canFormat && fluxDriveIssue is null && _active is null;
        ToolTipService.SetShowOnDisabled(_write, true);
        _write.ToolTip = !installed ? $"{Destination}. Configure the folder containing {ToolName} in Tools > Options." :
            !canFormat ? "Install cbmformat.exe in your OpenCBM folder or clear Format the 1541 disk first." : fluxDriveIssue ?? Destination;
    }

    private IReadOnlyList<ToolCommand> Commands(string tool, string image, string readBack)
    {
        var verify = _verify.IsChecked == true;
        return FloppyHardware.WriteCommands(Writer, _image.Medium, tool, image, readBack,
            _settings with { GreaseweazleVerify = verify, CommodoreVerify = verify });
    }

    private void PrepareOnly()
    {
        var extension = _image.Medium.Extension;
        var save = new SaveFileDialog
        {
            Title = "Prepare Floppy Image", FileName = _name, DefaultExt = extension, AddExtension = true,
            Filter = $"{_image.Medium.Name} (*{extension})|*{extension}",
        };
        if (save.ShowDialog(this) != true) return;

        try
        {
            PrepareImage(save.FileName);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _status.Text = $"Could not prepare the image. {error.Message}";
        }
    }

    internal void PrepareImage(string path)
    {
        _image.Save(path);
        // A writer is given the bare sector data where the image file has a header or a container.
        var written = _image.Medium.FluxExtension == _image.Medium.Extension ? path : Path.ChangeExtension(path, _image.Medium.FluxExtension);
        if (written != path) SaveForWriter(written);
        var tool = FloppyHardware.Locate(Writer, _image.Medium, _resolver) ?? ToolName;
        _output.Clear();
        Report($"Image SHA-256 {Convert.ToHexString(SHA256.HashData(_image.Data))}");
        if (Writer == FloppyWriter.Xum1541)
        {
            var control = FloppyHardware.LocateControl(Writer, _resolver) ?? "cbmctrl.exe";
            foreach (var command in XumPreparation(control, FloppyHardware.LocateXumFormatter(_resolver) ?? "cbmformat.exe"))
                Report(DisplayCommand(command));
        }
        foreach (var command in Commands(tool, written, Path.ChangeExtension(path, ".verify" + _image.Medium.FluxExtension)))
        {
            Report(DisplayCommand(command));
        }
        _status.Text = Result = $"Prepared {Path.GetFileName(path)}. No hardware commands ran.";
    }

    private void SaveForWriter(string path)
    {
        if (_image.Medium.FluxExtension == _image.Medium.Extension) _image.Save(path);
        else File.WriteAllBytes(path, _image.Medium.ToFlux(_image.Data));
    }

    private async Task WriteAsync()
    {
        if (FloppyHardware.Locate(Writer, _image.Medium, _resolver) is not { } executable) return;
        var driveCheck = Writer == FloppyWriter.Greaseweazle ? FloppyHardware.CheckFluxDrive(_image.Medium, _settings) : new FloppyDriveCheck();
        if (driveCheck.Error is { } driveError)
        {
            _status.Text = Result = driveError;
            return;
        }
        using var cancellation = new CancellationTokenSource();
        _active = cancellation;
        var writer = Writer;
        _writer.IsEnabled = _verify.IsEnabled = _prepare.IsEnabled = _write.IsEnabled = _setup.IsEnabled = _format.IsEnabled = false;
        _openLog.IsEnabled = false;
        _logPath = null;
        _cancel.Content = "Cancel write";
        _progress.Visibility = Visibility.Visible;
        _progress.IsIndeterminate = true;
        _status.Text = "Checking the floppy interface…";
        _output.Clear();
        Report($"{DateTimeOffset.Now:O}  {Destination}");
        Report($"{_image.Medium.Name}  {_name}{_image.Medium.Extension}  SHA-256 {Convert.ToHexString(SHA256.HashData(_image.Data))}");
        DirectoryInfo? temporary = null;
        var mediaWriteStarted = false;
        try
        {
            await ReadToolOutputAsync(FloppyHardware.Version(writer, executable, _settings), TimeSpan.FromSeconds(15), cancellation.Token);
            var notes = new List<string>();
            if (driveCheck.Warning is { } driveWarning) notes.Add(driveWarning);
            string? control = null;
            string? formatter = null;
            if (writer == FloppyWriter.Greaseweazle && _settings.GreaseweazleCheckSpeed)
            {
                var warning = await CheckSpeedAsync(executable, cancellation.Token);
                if (warning is not null) notes.Add(warning);
            }
            if (writer == FloppyWriter.Xum1541)
            {
                control = FloppyHardware.LocateControl(writer, _resolver) ??
                    throw new FileNotFoundException("OpenCBM's cbmctrl.exe is required to detect the selected drive.");
                if (FormatBeforeWrite)
                {
                    formatter = FloppyHardware.LocateXumFormatter(_resolver) ??
                        throw new FileNotFoundException("OpenCBM's cbmformat.exe is required for 1541 formatting.");
                }
                notes.Add(await InspectIecDiskAsync(control, cancellation.Token));
            }
            cancellation.Token.ThrowIfCancellationRequested();
            if (!ConfirmOverwrite(notes))
            {
                Result = "Floppy write cancelled before making changes.";
                return;
            }
            if (control is not null)
            {
                foreach (var command in XumPreparation(control, formatter))
                {
                    var formatting = command.FileName == formatter;
                    mediaWriteStarted |= formatting;
                    _status.Text = formatting ? "Formatting the 1541 disk…" : "Resetting the IEC bus…";
                    var result = await ReadToolOutputAsync(command, TimeSpan.FromMinutes(3), cancellation.Token);
                    if (result.Code != 0 || formatting && !result.Lines.Any(FloppyHardware.IsIecStatusOk))
                        throw new InvalidOperationException($"{Path.GetFileName(command.FileName)} did not complete successfully.");
                }
            }

            temporary = Directory.CreateTempSubdirectory("cms-floppy-");
            var image = Path.Combine(temporary.FullName, "program" + _image.Medium.FluxExtension);
            var readBack = Path.Combine(temporary.FullName, "verify" + _image.Medium.FluxExtension);
            SaveForWriter(image);
            var commands = Commands(executable, image, readBack);
            var verify = _verify.IsChecked == true;
            for (var index = 0; index < commands.Count; index++)
            {
                var command = commands[index];
                _progress.IsIndeterminate = true;
                _progress.Value = 0;
                _status.Text = index == 0 ? "Writing floppy…" : "Reading the floppy back for verification…";
                Report(DisplayCommand(command));
                var complete = 0;
                cancellation.Token.ThrowIfCancellationRequested();
                mediaWriteStarted = true;
                var code = await FloppyHardware.RunAsync(command, line =>
                {
                    if (writer == FloppyWriter.Greaseweazle
                        ? FloppyHardware.IsGreaseweazleWriteComplete(line, verify)
                        : FloppyHardware.IsCommodoreCopyComplete(line, _image.Medium))
                    {
                        Interlocked.Exchange(ref complete, 1);
                    }
                    Dispatcher.InvokeAsync(() =>
                    {
                        Report(line);
                        if (FloppyHardware.Progress(writer, _image.Medium, line) is { } fraction)
                        {
                            _progress.IsIndeterminate = false;
                            _progress.Value = Math.Max(_progress.Value, 100 * fraction);
                        }
                    });
                }, TimeSpan.FromMinutes(_image.Medium.Extension == ".d81" ? 45 : 15), cancellation.Token);
                if (code != 0) throw new InvalidOperationException($"{Path.GetFileName(command.FileName)} exited with code {code}.");
                if (complete == 0)
                    throw new InvalidOperationException($"{Path.GetFileName(command.FileName)} did not report a complete transfer. See the tool output.");
            }
            if (commands.Count > 1 && !_image.Data.AsSpan().SequenceEqual(File.ReadAllBytes(readBack)))
            {
                throw new InvalidDataException("The read-back disk differs from the prepared image.");
            }
            Result = verify ? "Floppy written and verified." : "Floppy written.";
        }
        catch (OperationCanceledException)
        {
            Result = mediaWriteStarted ? "Floppy write cancelled. The disk may be incomplete." :
                "Floppy write cancelled before making changes.";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception or
                                      InvalidDataException or InvalidOperationException or TimeoutException)
        {
            Result = $"Floppy write failed. {error.Message}";
        }
        finally
        {
            _active = null;
            _writer.IsEnabled = _verify.IsEnabled = _prepare.IsEnabled = _setup.IsEnabled = _format.IsEnabled = true;
            UpdateWriteButton();
            _status.Text = Result;
            _cancel.Content = "Close";
            _progress.IsIndeterminate = false;
            _progress.Visibility = Visibility.Collapsed;
            Report(Result ?? "Floppy write stopped.");
            try { temporary?.Delete(recursive: true); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { Report(error.Message); }
            SaveLog();
        }
    }

    private async Task<string?> CheckSpeedAsync(string executable, CancellationToken token)
    {
        _status.Text = "Measuring drive speed…";
        var command = FloppyHardware.MeasureSpeed(executable, _settings);
        var result = await ReadToolOutputAsync(command, TimeSpan.FromSeconds(15), token);
        var observed = result.Lines.Select(FloppyHardware.MeasuredRpm).FirstOrDefault(value => value.HasValue);
        if (result.Code != 0 || observed is not { } rpm)
            throw new InvalidOperationException("Drive speed could not be measured. Check the inserted disk and selected drive.");
        var expected = _settings.GreaseweazleExpectedRpm;
        return Math.Abs(rpm - expected) > 3 ? $"The drive measured {rpm:F1} RPM. The configured speed is {expected} ± 3 RPM." : null;
    }

    private bool ConfirmOverwrite(List<string> notes)
    {
        var warning = $"Overwrite the floppy in {Destination}?\n\n" +
            $"Image: {_name}{_image.Medium.Extension}, {_image.Medium.Name}, {_image.Data.Length:N0} bytes.\n" +
            "The existing contents of the floppy will be lost.";
        if (_stale) notes.Add("The image contains the last compiled version.");
        if (FormatBeforeWrite && _image.DiskLabel is { } label) notes.Add($"Format the disk as {label.Name}, ID {label.Id}, before writing.");
        if (Writer == FloppyWriter.Xum1541 && _settings.CommodoreReset) notes.Add("Every device on the selected IEC bus will be reset.");
        if (Writer == FloppyWriter.Greaseweazle && _settings.GreaseweazlePreErase) notes.Add("Each track will be erased before it is written.");
        if (notes.Count != 0) warning += "\n\n" + string.Join("\n", notes);
        return MessageBox.Show(this, warning, Title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
    }

    private async Task<string> InspectIecDiskAsync(string control, CancellationToken token)
    {
        var probe = await ReadToolOutputAsync(FloppyHardware.Detect(FloppyWriter.Xum1541, control, _settings), TimeSpan.FromSeconds(20), token);
        var device = probe.Lines.Select(line => FloppyHardware.DetectedCommodoreDrive(line, _settings.CommodoreDevice))
            .FirstOrDefault(line => line is not null);
        if (probe.Code != 0 || device is null)
            throw new InvalidOperationException($"OpenCBM did not find IEC device {_settings.CommodoreDevice}. Check power, wiring and device number.");
        if (FloppyHardware.IecDriveMismatch(_image.Medium, device) is { } error)
            throw new InvalidOperationException(error);
        if (_image.Medium == ProjectDiskImage.Cpm) return $"Detected drive: {device}.";

        _status.Text = "Reading the existing disk directory…";
        var listing = await ReadToolOutputAsync(FloppyHardware.XumDirectory(control, _settings), TimeSpan.FromSeconds(20), token);
        var volume = listing.Lines.FirstOrDefault(line => line.Contains('"'));
        return listing.Code == 0 && volume is not null
            ? $"Detected drive: {device}. Existing disk: {volume.Trim()}."
            : $"Detected drive: {device}. The disk directory could not be read.";
    }

    private IEnumerable<ToolCommand> XumPreparation(string control, string? formatter)
    {
        if (_settings.CommodoreReset)
            yield return FloppyHardware.XumReset(control);
        if (FormatBeforeWrite && formatter is not null && _image.DiskLabel is { } label)
            yield return FloppyHardware.XumFormat(formatter, label, _settings);
    }

    private async Task<(int Code, IReadOnlyList<string> Lines)> ReadToolOutputAsync(ToolCommand command, TimeSpan timeout, CancellationToken token)
    {
        var lines = new ConcurrentQueue<string>();
        Report(DisplayCommand(command));
        var code = await FloppyHardware.RunAsync(command, line =>
        {
            lines.Enqueue(line);
            Dispatcher.InvokeAsync(() => Report(line));
        }, timeout, token);
        return (code, lines.ToArray());
    }

    private void Report(string line)
    {
        _output.AppendText(line + Environment.NewLine);
        _output.ScrollToEnd();
    }

    private void SaveLog()
    {
        try
        {
            var folder = Path.Combine(Path.GetDirectoryName(ClassicMacIdeSettingsStore.DefaultPath())!, "floppy-logs");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, $"floppy-{DateTime.UtcNow:yyyyMMdd-HHmmssfff}-{Guid.NewGuid():N}.log");
            File.WriteAllText(path, _output.Text);
            _logPath = path;
            _openLog.IsEnabled = true;
            Report($"Log saved to {path}");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Report($"Could not save the log. {error.Message}");
        }
    }

    private static string DisplayCommand(ToolCommand command) =>
        string.Join(" ", new[] { command.FileName }.Concat(command.Arguments).Select(value =>
            "\"" + value.Replace("\"", "\\\"", StringComparison.Ordinal) + "\""));
}
