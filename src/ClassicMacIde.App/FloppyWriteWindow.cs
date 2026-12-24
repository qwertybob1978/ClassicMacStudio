using System.ComponentModel;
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
    private readonly FloppyHardwareSettings _settings;
    private readonly ToolDirectoryResolver _resolver;
    private readonly ComboBox _writer = new() { MinWidth = 160, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly CheckBox _verify = new() { Content = "Verify after writing", Margin = new Thickness(0, 8, 0, 4) };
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
    private CancellationTokenSource? _active;

    public FloppyWriteWindow(ProjectDiskImage image, string name, bool stale,
        FloppyHardwareSettings settings, ToolDirectoryResolver resolver)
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
        _writer.Items.Add(new ComboBoxItem { Content = "Greaseweazle", Tag = FloppyWriter.Greaseweazle });
        if (image.Medium.SupportsXum1541)
        {
            _writer.Items.Add(new ComboBoxItem { Content = "XUM1541 / ZoomFloppy", Tag = FloppyWriter.Xum1541 });
        }
        AutomationProperties.SetName(_writer, "Floppy interface");
        top.Children.Add(_writer);
        top.Children.Add(_verify);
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
        foreach (var button in new[] { copy, _prepare, _write, _cancel })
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
            $"({(_image.Medium == ProjectDiskImage.Cpm ? "original" : _settings.CommodoreTransfer)} transfer)";

    private string ToolName => Writer == FloppyWriter.Greaseweazle ? "gw.exe" : FloppyHardware.XumCopyProgram(_image.Medium);

    private void UpdateDestination()
    {
        _verify.IsChecked = Writer == FloppyWriter.Greaseweazle ? _settings.GreaseweazleVerify : _settings.CommodoreVerify;
        var installed = FloppyHardware.Locate(Writer, _image.Medium, _resolver) is not null;
        _write.IsEnabled = installed;
        _status.Text = installed
            ? Destination
            : $"{Destination}. Configure the folder containing {ToolName} in Tools > Options.";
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
        var tool = FloppyHardware.Locate(Writer, _image.Medium, _resolver) ?? ToolName;
        _output.Clear();
        Report($"Image SHA-256 {Convert.ToHexString(SHA256.HashData(_image.Data))}");
        foreach (var command in Commands(tool, path, Path.ChangeExtension(path, ".verify" + _image.Medium.Extension)))
        {
            Report(DisplayCommand(command));
        }
        _status.Text = Result = $"Prepared {Path.GetFileName(path)}. No hardware commands ran.";
    }

    private async Task WriteAsync()
    {
        if (FloppyHardware.Locate(Writer, _image.Medium, _resolver) is not { } executable) return;
        var warning = $"Overwrite the floppy in {Destination}?\n\n" +
            $"Image: {_name}{_image.Medium.Extension}, {_image.Medium.Name}, {_image.Data.Length:N0} bytes.\n" +
            "The existing contents of the floppy will be lost.";
        if (_stale) warning += "\n\nThe image contains the last compiled version.";
        if (MessageBox.Show(this, warning, Title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
        {
            return;
        }

        using var cancellation = new CancellationTokenSource();
        _active = cancellation;
        _writer.IsEnabled = _verify.IsEnabled = _prepare.IsEnabled = _write.IsEnabled = false;
        _cancel.Content = "Cancel write";
        _progress.Visibility = Visibility.Visible;
        _progress.IsIndeterminate = true;
        _status.Text = "Writing floppy…";
        _output.Clear();
        Report($"{DateTimeOffset.Now:O}  {Destination}");
        Report($"{_image.Medium.Name}  {_name}{_image.Medium.Extension}  SHA-256 {Convert.ToHexString(SHA256.HashData(_image.Data))}");
        DirectoryInfo? temporary = null;
        try
        {
            temporary = Directory.CreateTempSubdirectory("cms-floppy-");
            var image = Path.Combine(temporary.FullName, "program" + _image.Medium.Extension);
            var readBack = Path.Combine(temporary.FullName, "verify" + _image.Medium.Extension);
            _image.Save(image);
            var commands = Commands(executable, image, readBack);
            var verify = _verify.IsChecked == true;
            foreach (var command in commands)
            {
                Report(DisplayCommand(command));
                var complete = 0;
                var code = await FloppyHardware.RunAsync(command, line =>
                {
                    if (FloppyHardware.IsGreaseweazleWriteComplete(line, verify)) Interlocked.Exchange(ref complete, 1);
                    Dispatcher.InvokeAsync(() => Report(line));
                }, TimeSpan.FromMinutes(15), cancellation.Token);
                if (code != 0) throw new InvalidOperationException($"{Path.GetFileName(command.FileName)} exited with code {code}.");
                if (Writer == FloppyWriter.Greaseweazle && complete == 0)
                    throw new InvalidOperationException("Greaseweazle did not report a completed write. See the tool output.");
            }
            if (commands.Count > 1 && !_image.Data.AsSpan().SequenceEqual(File.ReadAllBytes(readBack)))
            {
                throw new InvalidDataException("The read-back disk differs from the prepared image.");
            }
            Result = verify ? "Floppy written and verified." : "Floppy written.";
        }
        catch (OperationCanceledException)
        {
            Result = "Floppy write cancelled. The disk may be incomplete.";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception or
                                      InvalidDataException or InvalidOperationException or TimeoutException)
        {
            Result = $"Floppy write failed. {error.Message}";
        }
        finally
        {
            _active = null;
            _writer.IsEnabled = _verify.IsEnabled = _prepare.IsEnabled = _write.IsEnabled = true;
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
