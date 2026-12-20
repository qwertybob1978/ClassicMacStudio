using System.IO;
using System.Windows;
using System.Windows.Threading;
using ClassicMacIde.Core;

namespace ClassicMacIde.App;

/// <summary>
/// Startup check: builds the main window and the secondary windows off-screen
/// against a throwaway data directory, optionally opens a project, then exits
/// with 0 (ok) or 1 (failure). A WinExe has no console, so on failure the
/// error is written to <c>smoke-test.log</c> in that directory, which is kept;
/// on success the directory is deleted.
/// </summary>
internal static class SmokeTest
{
    public static int Run(ClassicMacCommandLine commandLine)
    {
        var dataDirectory = Path.Combine(
            Path.GetTempPath(), "cms-smoke-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataDirectory);
        // Must be set before MainWindow reads its settings store.
        Environment.SetEnvironmentVariable(
            ClassicMacIdeSettingsStore.DataDirectoryVariable, dataDirectory);
        var logPath = Path.Combine(dataDirectory, "smoke-test.log");

        try
        {
            if (commandLine.Error is not null)
            {
                throw new InvalidOperationException(commandLine.Error);
            }

            var windows = new List<Window>();
            var main = Track(new MainWindow(), windows);
            main.Show();
            Pump();
            if (commandLine.ProjectPath is not null)
            {
                var opened = main.OpenProjectFromCommandLine(commandLine.ProjectPath);
                Pump();
                if (!opened)
                {
                    throw new InvalidOperationException(
                        $"Could not open project '{commandLine.ProjectPath}'.");
                }
            }

            // Optional: CLASSICMACSTUDIO_SMOKE_SHOT=<file.png> saves the main window.
            var shot = Environment.GetEnvironmentVariable("CLASSICMACSTUDIO_SMOKE_SHOT");
            if (!string.IsNullOrWhiteSpace(shot))
            {
                SaveScreenshot(main, shot);
            }

            var historyProblem = main.SelfTestHistory();
            Pump();
            if (historyProblem is not null)
            {
                throw new InvalidOperationException("Undo self-test: " + historyProblem);
            }

            var editingProblem = main.SelfTestEditing();
            Pump();
            if (editingProblem is not null)
            {
                throw new InvalidOperationException("Editing self-test: " + editingProblem);
            }

            var profileProblem = main.SelfTestProfiles();
            Pump();
            if (profileProblem is not null)
            {
                throw new InvalidOperationException("Profile self-test: " + profileProblem);
            }

            var zoomProblem = main.SelfTestZoom();
            Pump();
            if (zoomProblem is not null)
            {
                throw new InvalidOperationException("Zoom self-test: " + zoomProblem);
            }

            Track(new HelpWindow(), windows).Show();
            Track(new SerialTerminalWindow(null, null), windows).Show();
            Track(new SerialAgentConnectionWindow(), windows).Show();
            Pump();

            foreach (var window in windows.AsEnumerable().Reverse())
            {
                window.Close();
            }

            Pump();
            TryDelete(dataDirectory);
            return 0;
        }
        catch (Exception error)
        {
            TryWrite(logPath, "FAIL: " + error + Environment.NewLine);
            return 1;
        }
    }

    private static void SaveScreenshot(Window window, string path)
    {
        window.UpdateLayout();
        var width = (int)Math.Ceiling(window.ActualWidth);
        var height = (int)Math.Ceiling(window.ActualHeight);
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(
            width, height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        bitmap.Render(window);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static T Track<T>(T window, List<Window> windows)
        where T : Window
    {
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = -32000;
        window.Top = -32000;
        window.ShowInTaskbar = false;
        windows.Add(window);
        return window;
    }

    private static void Pump() =>
        Application.Current.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, () => { });

    private static void TryDelete(string directory)
    {
        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static void TryWrite(string path, string text)
    {
        try
        {
            File.WriteAllText(path, text);
        }
        catch (IOException)
        {
        }
    }
}
