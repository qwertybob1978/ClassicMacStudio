using System.IO;
using System.Windows;
using ClassicMacIde.Core;

namespace ClassicMacIde.App;

/// <summary>
/// Interaction logic for App.xaml. Handles the command line:
/// <c>ClassicStudio.exe [--smoke-test] [project.cmideproj]</c>.
/// </summary>
public partial class App : Application
{
    /// <summary>
    /// Menu dropdowns open right-aligned (their right edge under the right edge of the menu header). WPF reads this
    /// from the system setting (<c>SystemParameters.MenuDropAlignment</c>), which has no public setter.
    /// </summary>
    private static void AlignMenuDropdownsRight()
    {
        if (SystemParameters.MenuDropAlignment)
        {
            return;
        }

        typeof(SystemParameters).GetField("_menuDropAlignment", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
            ?.SetValue(null, true);
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        AlignMenuDropdownsRight();
        AppIcon.Install();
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
        else if (window.StartWizardEnabled)
        {
            // Start wizard: open a recent project or create a new one. Not shown for project-argument,
            // smoke-test or CLASSICSTUDIO_NO_START_WIZARD launches.
            Dispatcher.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.ApplicationIdle,
                new Action(window.ShowStartWizard));
        }
    }
}
