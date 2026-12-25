using System.IO;
using System.Windows;
using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.App;

public partial class MainWindow
{
    /// <summary>Video recording runs DOS programs in DOSBox, so the menu shows for PC projects only.</summary>
    private void UpdateRecordVideoAvailability() =>
        RecordVideoMenuItem.Visibility = _projectFilePath is not null && _platform.Id == "dos-x86" && OperatingSystem.IsWindows()
            ? Visibility.Visible : Visibility.Collapsed;

    private void RecordVideo_Click(object sender, RoutedEventArgs e)
    {
        if (!OperatingSystem.IsWindows() || _projectFilePath is not { } projectPath) return;
        var directory = Path.GetDirectoryName(projectPath)!;
        var program = Path.Combine(directory, "build", CurrentProjectHasSource(DosTrackerProject.PlayerFile)
            ? DosTrackerProject.ProgramName
            : CurrentProjectHasSource(Core.Platforms.Source.RidgefallProject.EngineFile)
                ? Core.Platforms.Source.RidgefallProject.ProgramName : "FRTOSGUI.EXE");
        if (!File.Exists(program))
        {
            StatusText.Text = "Build the project before recording a video.";
            return;
        }

        var video = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "ClassicStudio",
            Path.GetFileNameWithoutExtension(projectPath) + ".mp4");
        new RecordVideoWindow(program, video, RecordingSeconds(directory), DosDisplayBackend() == "hercules", FindRepositoryRoot()) { Owner = this }.ShowDialog();
    }

    /// <summary>One pass of the project's song when it has one, else half a minute.</summary>
    private static double RecordingSeconds(string directory)
    {
        var path = Path.Combine(directory, "assets", "sound", SidTrackerProject.SongFile);
        try
        {
            if (File.Exists(path))
            {
                var song = SoundProject.Load(path);
                var rows = song.Order.Sum(pattern => song.Patterns[pattern].Rows);
                if (rows > 0 && song.FrameHz > 0) return Math.Min(3600, rows * song.Speed / (double)song.FrameHz);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
        {
        }

        return 30;
    }
}
