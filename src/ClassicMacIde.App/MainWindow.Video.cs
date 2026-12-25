using System.IO;
using System.Runtime.Versioning;
using System.Windows;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Toolchains;
using ClassicMacIde.Core.Sound;
using ClassicMacIde.Core.Video;

namespace ClassicMacIde.App;

public partial class MainWindow
{
    /// <summary>
    /// Video recording runs DOS programs in DOSBox, and the music trackers of the C64, C64 Ultimate, C128 and Amiga in VICE
    /// and the PUAE core, so the menu shows for those projects only.
    /// </summary>
    private void UpdateRecordVideoAvailability() =>
        RecordVideoMenuItem.Visibility = CanRecordVideo() ? Visibility.Visible : Visibility.Collapsed;

    private bool CanRecordVideo() =>
        _projectFilePath is not null && OperatingSystem.IsWindows() &&
        (_platform.Id == "dos-x86" ||
         TrackerRecording.UsesVice(_platform.Id) && CurrentProjectHasSource(SidTrackerProject.PlayerFile) ||
         _platform.Id == "amiga" && CurrentProjectHasSource(ModTrackerProject.PlayerFile));

    private void RecordVideo_Click(object sender, RoutedEventArgs e)
    {
        if (!OperatingSystem.IsWindows() || _projectFilePath is not { } projectPath) return;
        var directory = Path.GetDirectoryName(projectPath)!;
        var program = _platform.Id == "dos-x86"
            ? Path.Combine(directory, "build", CurrentProjectHasSource(DosTrackerProject.PlayerFile)
                ? DosTrackerProject.ProgramName
                : CurrentProjectHasSource(Core.Platforms.Source.RidgefallProject.EngineFile)
                    ? Core.Platforms.Source.RidgefallProject.ProgramName : "FRTOSGUI.EXE")
            : ProjectDiskImage.FindBuild(projectPath, _platform.Id);
        if (program is null || !File.Exists(program))
        {
            StatusText.Text = "Build the project before recording a video.";
            return;
        }

        var video = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "ClassicStudio",
            Path.GetFileNameWithoutExtension(projectPath) + ".mp4");
        new RecordVideoWindow(program, video, RecordingSeconds(directory), DosDisplayBackend() == "hercules", FindRepositoryRoot(),
            MachineRecordingFor(directory)) { Owner = this }.ShowDialog();
    }

    /// <summary>How the current project's machine records, or null for DOS.</summary>
    [SupportedOSPlatform("windows")]
    private MachineRecording? MachineRecordingFor(string directory)
    {
        if (_platform.Id == "dos-x86") return null;
        var platformId = _platform.Id;
        var profileId = (TargetProfileSelector.SelectedItem as MacTargetProfile)?.Id ?? "";
        var root = FindRepositoryRoot() ?? directory;
        var songPath = Path.Combine(directory, "assets", "sound", SidTrackerProject.SongFile);
        if (TrackerRecording.UsesVice(platformId))
        {
            var viceId = TrackerRecording.ViceProgram(profileId) == "x128.exe" ? "c128" : "c64";
            return new MachineRecording(
                "The tracker runs twice in VICE without a window: once for the sound and once for the picture. Nothing is " +
                "played aloud and no other sounds of this computer are recorded.",
                "Commodore programs (*.prg)|*.prg",
                async (resolver, ffmpeg, program, output, seconds, height, progress, cancel) =>
                {
                    var vice = new ViceRunner(viceId).Locate(root)
                        ?? throw new InvalidOperationException("Set the VICE folder under Tools > Options, or install it with Tools > Install tools.");
                    var request = TrackerRecording.Vice(platformId, profileId, SoundProject.Load(songPath), program, output, seconds, height);
                    await ViceRecorder.RecordAsync(vice, ffmpeg, request, progress, cancel);
                });
        }

        return new MachineRecording(
            "The tracker runs in the PUAE core with your Amiga Forever Kickstart, without a window. Nothing is played aloud and " +
            "no other sounds of this computer are recorded. A recording takes about as long as the video.",
            "Amiga programs|*",
            async (resolver, ffmpeg, program, output, seconds, height, progress, cancel) =>
            {
                var core = RecordVideoWindow.Executable(resolver, "puae", "puae_libretro.dll")
                    ?? throw new InvalidOperationException("Set the PUAE core folder under Tools > Options, or install it with Tools > Install tools (puae).");
                var work = Directory.CreateTempSubdirectory("cms-amiga-video-");
                try
                {
                    var disk = Path.Combine(work.FullName, "tracker.adf");
                    ProjectDiskImage.Create("amiga", program).Save(disk);
                    var system = Path.Combine(work.FullName, "system");
                    TrackerRecording.PrepareKickstart(profileId, system);
                    await LibretroRecorder.RecordAsync(ffmpeg,
                        TrackerRecording.Amiga(profileId, core, disk, system, output, seconds, height), progress, cancel);
                }
                finally
                {
                    try { work.Delete(recursive: true); }
                    catch (IOException) { }
                }
            });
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
                var seconds = SoundSequencer.Seconds(song);
                if (seconds >= 1) return Math.Min(3600, seconds);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
        {
        }

        return 30;
    }
}
