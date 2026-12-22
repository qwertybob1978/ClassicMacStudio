using System.IO;
using ClassicMacIde.Core;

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

    /// <summary>Environment variable that suppresses the start wizard (automation, tests).</summary>
    internal const string NoStartWizardVariable = "CLASSICMACSTUDIO_NO_START_WIZARD";

    /// <summary>Whether the start wizard should appear: enabled in settings and not suppressed by the environment.</summary>
    internal bool StartWizardEnabled =>
        _settings.ShowStartWizard && string.IsNullOrEmpty(Environment.GetEnvironmentVariable(NoStartWizardVariable));

    /// <summary>
    /// Shows the start wizard (open a recent project, browse, or create a new one) and carries out the choice.
    /// Cancelling the New Project wizard returns to the start window.
    /// </summary>
    internal void ShowStartWizard()
    {
        while (true)
        {
            var start = new StartWindow(RecentProjectCatalog.Entries(_settings), _settings.ShowStartWizard) { Owner = this };
            var accepted = start.ShowDialog() == true;
            _settings = _settings with { ShowStartWizard = start.ShowAtStartup };
            foreach (var removed in start.RemovedPaths)
            {
                _settings = _settings.WithoutRecentProject(removed);
            }

            PersistSettings();
            RefreshRecentProjectsMenu();
            if (!accepted)
            {
                return;
            }

            if (start.Choice == StartChoice.OpenProject && start.ProjectPath is { } path)
            {
                OpenProjectFile(path);
                return;
            }

            if (start.Choice == StartChoice.CreateProject && RunNewProjectWizard())
            {
                return;
            }
        }
    }
}
