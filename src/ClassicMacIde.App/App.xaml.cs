using System.IO;
using System.Windows;
using ClassicMacIde.Core;

namespace ClassicMacIde.App;

/// <summary>
/// Interaction logic for App.xaml. Handles the command line:
/// <c>ClassicMacStudio.exe [--smoke-test] [project.cmideproj]</c>.
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var storedTheme = new ClassicMacIdeSettingsStore(ClassicMacIdeSettingsStore.DefaultPath()).Load().Theme;
        ThemeManager.Install(storedTheme);
        var commandLine = ClassicMacCommandLine.Parse(e.Args);

        if (commandLine.SmokeTest)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Shutdown(SmokeTest.Run(commandLine));
            return;
        }

        var window = new MainWindow();
        MainWindow = window;
        window.Show();
        window.StartBridge();
        if (commandLine.Error is not null)
        {
            window.ReportStartupMessage(commandLine.Error);
        }
        else if (commandLine.ProjectPath is not null)
        {
            window.OpenProjectFromCommandLine(commandLine.ProjectPath);
        }
    }
}
