using System.IO;

namespace ClassicMacIde.App;

/// <summary>Command-line startup hooks (W0 F6).</summary>
public partial class MainWindow
{
    internal void ReportStartupMessage(string message) => StatusText.Text = message;

    /// <summary>Opens a project passed on the command line. Returns whether it opened.</summary>
    internal bool OpenProjectFromCommandLine(string path)
    {
        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
        {
            StatusText.Text = $"Project not found: {fullPath}";
            return false;
        }

        return OpenProjectFile(fullPath);
    }
}
