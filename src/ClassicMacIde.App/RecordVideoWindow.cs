using System.Diagnostics;
using System.IO;
using System.Runtime.Versioning;
using System.Windows;
using System.Windows.Controls;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Video;
using Microsoft.Win32;

namespace ClassicMacIde.App;

/// <summary>A recording on a machine other than DOS: its explanation, its programs and how it records.</summary>
internal sealed record MachineRecording(string Explanation, string ProgramFilter,
    Func<ToolDirectoryResolver, string, string, string, double, int, IProgress<string>, CancellationToken, Task> Record);

/// <summary>Records the project's program and saves it as an MP4 (Run &gt; Record Video).</summary>
[SupportedOSPlatform("windows")]
internal sealed class RecordVideoWindow : Window
{
    private readonly TextBox _program = new();
    private readonly TextBox _arguments = new();
    private readonly TextBox _seconds = new();
    private readonly TextBox _warmUp = new() { Text = "5" };
    private readonly ComboBox _height = new();
    private readonly TextBox _output = new();
    private readonly CheckBox _keep = new() { Content = "Also keep DOSBox's lossless recording (.avi)" };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) };
    private readonly Button _record = new() { Content = "Record", MinWidth = 90, IsDefault = true };
    private readonly Button _close = new() { Content = "Close", MinWidth = 90, Margin = new Thickness(8, 0, 0, 0) };
    private readonly string? _repositoryRoot;
    private readonly bool _hercules;
    private readonly MachineRecording? _machine;
    private CancellationTokenSource? _recording;

    /// <param name="machine">How a machine other than DOS records; null records in DOSBox.</param>
    public RecordVideoWindow(string programPath, string outputPath, double seconds, bool hercules, string? repositoryRoot,
        MachineRecording? machine = null)
    {
        _repositoryRoot = repositoryRoot;
        _hercules = hercules;
        _machine = machine;
        Title = "Record Video";
        Width = 620;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;

        _program.Text = programPath;
        _output.Text = outputPath;
        _seconds.Text = Math.Ceiling(seconds).ToString("0");
        foreach (var height in new[] { 720, 1080, 1440, 2160 }) { _height.Items.Add(height); }
        _height.SelectedItem = 1080;

        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock
        {
            Text = machine?.Explanation ??
                   "The program runs in DOSBox with a Sound Blaster 16. Only DOSBox's picture and sound are recorded: " +
                   "no window frame and no other sounds of this computer. A recording takes as long as the video.",
            TextWrapping = TextWrapping.Wrap,
        });
        Row(panel, "Program", _program, Browse(machine?.ProgramFilter ?? "DOS programs (*.exe;*.com)|*.exe;*.com", _program, save: false));
        if (machine is null) { Row(panel, "Arguments", _arguments); }
        Row(panel, "Length (seconds)", _seconds);
        if (machine is null) { Row(panel, "Start delay (seconds)", _warmUp); }
        Row(panel, "Video height", _height);
        Row(panel, "Save as", _output, Browse("MP4 video (*.mp4)|*.mp4", _output, save: true));
        _keep.Margin = new Thickness(0, 10, 0, 0);
        if (machine is null) { panel.Children.Add(_keep); }
        panel.Children.Add(_status);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        buttons.Children.Add(_record);
        buttons.Children.Add(_close);
        panel.Children.Add(buttons);
        Content = panel;

        _record.Click += Record_Click;
        _close.Click += (_, _) => { if (_recording is null) { Close(); } else { _recording.Cancel(); } };
        Closing += (_, e) =>
        {
            if (_recording is null) { return; }
            _recording.Cancel();
            e.Cancel = true;
        };
    }

    private static void Row(Panel panel, string label, FrameworkElement field, Button? button = null)
    {
        var row = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        var text = new TextBlock { Text = label, Width = 130, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(text, Dock.Left);
        row.Children.Add(text);
        if (button is not null)
        {
            DockPanel.SetDock(button, Dock.Right);
            row.Children.Add(button);
        }

        row.Children.Add(field);
        panel.Children.Add(row);
    }

    private Button Browse(string filter, TextBox target, bool save)
    {
        var button = new Button { Content = "...", MinWidth = 30, Margin = new Thickness(6, 0, 0, 0) };
        button.Click += (_, _) =>
        {
            FileDialog dialog = save ? new SaveFileDialog { DefaultExt = ".mp4" } : new OpenFileDialog();
            dialog.Filter = filter;
            if (dialog.ShowDialog(this) == true) { target.Text = dialog.FileName; }
        };
        return button;
    }

    private async void Record_Click(object sender, RoutedEventArgs e)
    {
        var resolver = ToolDirectories.CreateResolver(_repositoryRoot);
        var dosbox = _machine is null ? Executable(resolver, "dosbox", "DOSBox.exe") : null;
        var ffmpeg = Executable(resolver, "ffmpeg", "ffmpeg.exe") ?? Executable(resolver, "ffmpeg", @"bin\ffmpeg.exe");
        if (_machine is null && (dosbox is null || ffmpeg is null))
        {
            _status.Text = "Set the " + (dosbox is null ? "DOSBox" : "FFmpeg") + " folder under Tools > Options, or install it with Tools > Install tools.";
            return;
        }

        if (ffmpeg is null)
        {
            _status.Text = "Set the FFmpeg folder under Tools > Options, or install it with Tools > Install tools.";
            return;
        }

        if (!double.TryParse(_seconds.Text, out var seconds) || seconds is < 1 or > 3600 ||
            !double.TryParse(_warmUp.Text, out var warmUp) || warmUp is < 0 or > 120)
        {
            _status.Text = "Give a length of 1 to 3600 seconds and a start delay of 0 to 120 seconds.";
            return;
        }

        var request = new VideoRecordingRequest
        {
            ProgramPath = _program.Text.Trim(),
            Arguments = _arguments.Text.Trim(),
            OutputPath = _output.Text.Trim(),
            Seconds = seconds,
            WarmUpSeconds = warmUp,
            Height = (int)_height.SelectedItem,
            KeepCapture = _keep.IsChecked == true,
            Machine = _hercules ? "hercules" : "svga_s3",
        };
        if (Path.GetFileName(request.ProgramPath).Equals(Core.Sound.DosTrackerProject.ProgramName, StringComparison.OrdinalIgnoreCase))
        {
            request = DosboxRecorder.ForTracker(request);
        }

        using var cancel = new CancellationTokenSource();
        _recording = cancel;
        _record.IsEnabled = false;
        _close.Content = "Cancel";
        try
        {
            var progress = new Progress<string>(text => _status.Text = text);
            var video = request.OutputPath;
            if (_machine is null)
            {
                video = await DosboxRecorder.RecordAsync(dosbox!, ffmpeg, request, progress, cancel.Token);
            }
            else
            {
                await _machine.Record(resolver, ffmpeg, request.ProgramPath, request.OutputPath, seconds, request.Height, progress, cancel.Token);
            }

            _status.Text = "Saved " + video;
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{video}\"") { UseShellExecute = true });
        }
        catch (OperationCanceledException)
        {
            _status.Text = "Recording cancelled.";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException or
                                      System.ComponentModel.Win32Exception)
        {
            _status.Text = error.Message;
        }
        finally
        {
            _recording = null;
            _record.IsEnabled = true;
            _close.Content = "Close";
        }
    }

    internal static string? Executable(ToolDirectoryResolver resolver, string tool, string name)
    {
        var folder = resolver.Resolve(tool).Path;
        if (folder is null) { return null; }
        var path = Path.Combine(folder, name);
        return File.Exists(path) ? path : null;
    }
}
