using System.IO;
using System.Windows.Threading;

namespace ClassicMacIde.App;

/// <summary>
/// Notices when the project file is changed by another tool (for example an AI
/// assistant using the MCP server) and reloads it when there are no unsaved edits.
/// </summary>
public partial class MainWindow
{
    private FileSystemWatcher? _projectWatcher;
    private DispatcherTimer? _projectWatchTimer;
    private DateTime _knownProjectWriteUtc;

    /// <summary>Starts watching <see cref="_projectFilePath"/>; call after a load or save.</summary>
    private void WatchProjectFile()
    {
        _projectWatcher?.Dispose();
        _projectWatcher = null;
        if (_projectFilePath is null || !File.Exists(_projectFilePath))
        {
            return;
        }

        _knownProjectWriteUtc = File.GetLastWriteTimeUtc(_projectFilePath);
        try
        {
            _projectWatcher = new FileSystemWatcher(
                Path.GetDirectoryName(_projectFilePath)!, Path.GetFileName(_projectFilePath))
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size,
                EnableRaisingEvents = true,
            };
        }
        catch (Exception error) when (error is ArgumentException or IOException)
        {
            return;
        }

        _projectWatchTimer ??= new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _projectWatchTimer.Tick -= OnProjectWatchTick;
        _projectWatchTimer.Tick += OnProjectWatchTick;
        _projectWatcher.Changed += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            _projectWatchTimer.Stop();
            _projectWatchTimer.Start();
        });
    }

    /// <summary>Records our own save so it is not mistaken for an outside edit.</summary>
    private void NoteProjectSaved()
    {
        if (_projectFilePath is not null && File.Exists(_projectFilePath))
        {
            _knownProjectWriteUtc = File.GetLastWriteTimeUtc(_projectFilePath);
        }
    }

    private void OnProjectWatchTick(object? sender, EventArgs e)
    {
        _projectWatchTimer?.Stop();
        if (_projectFilePath is null || !File.Exists(_projectFilePath) ||
            File.GetLastWriteTimeUtc(_projectFilePath) == _knownProjectWriteUtc)
        {
            return;
        }

        if (_projectDirty)
        {
            _knownProjectWriteUtc = File.GetLastWriteTimeUtc(_projectFilePath);
            StatusText.Text = "The project file changed on disk, but you have unsaved edits. " +
                "Saving will overwrite the outside change; use File > Open to load it instead.";
            return;
        }

        var path = _projectFilePath;
        if (OpenProjectFile(path))
        {
            StatusText.Text = $"Reloaded {Path.GetFileName(path)}: it was changed outside the IDE.";
        }
    }
}
