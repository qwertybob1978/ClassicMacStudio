using System.IO;
using System.Windows;
using System.Windows.Controls;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

/// <summary>The Tests pane (generated game control scripts) hosted as a tab of the bottom pane.</summary>
public partial class MainWindow
{
    private GameTestPane? _gameTests;
    private TabItem? _gameTestsTab;

    private void InitializeGameTests()
    {
        _gameTests = new GameTestPane();
        _gameTests.OpenFile += OpenCodeFile;
        _gameTestsTab = new TabItem { Header = "Tests", Content = _gameTests, Visibility = Visibility.Collapsed };
        BuildPane.Items.Add(_gameTestsTab);
    }

    private void ApplyGameTests(EditorLayout layout)
    {
        if (_gameTestsTab is null || _gameTests is null)
        {
            return;
        }

        _gameTestsTab.Visibility = layout.Tests && ProjectFolder is not null ? Visibility.Visible : Visibility.Collapsed;
        _gameTests.SetProject(layout.Tests ? ProjectFolder : null, ProjectSourceFolder);
        if (!layout.Tests && BuildPane.SelectedItem == _gameTestsTab)
        {
            BuildPane.SelectedIndex = 0;
        }
    }

    /// <summary>Shows the bottom pane on the Tests tab (Window > Editors > Tests).</summary>
    private void ShowGameTests()
    {
        if (_gameTestsTab is { Visibility: Visibility.Visible })
        {
            SetBuildOutputVisible(true);
            BuildPane.SelectedItem = _gameTestsTab;
        }
    }

    /// <summary>Smoke-test check: games show the Tests pane, applications do not, and the pane generates and passes every script of a real game.</summary>
    internal string? SelfTestGameTests(string dataDirectory, string? shot)
    {
        foreach (var platform in new[] { "c64", "c64u", "mac", "dos-x86", "amiga", "apple2", "cpm-z80", "atari-st", "msx", "nes", "sms", "gamegear", "lynx", "megadrive", "archimedes" })
        {
            if (!EditorLayouts.Defaults(platform, ProjectKind.Game, GameProfile.Arcade).Tests) return $"{platform}: a game does not show the Tests pane.";
            if (EditorLayouts.Defaults(platform, ProjectKind.Application, null).Tests) return $"{platform}: an application shows the Tests pane.";
        }

        var project = Path.Combine(dataDirectory, "game-tests-project");
        Directory.CreateDirectory(Path.Combine(project, "src"));
        foreach (var (name, content) in ClassicMacIde.Core.Testing.GameTestGames.TemplateSources("cellar-chase"))
        {
            File.WriteAllText(Path.Combine(project, "src", name), content);
        }

        var pane = new GameTestPane();
        pane.SetProject(project, "src");
        var problem = ClassicMacIde.Core.Testing.HostGameTestDriver.FindGcc() is null
            ? (pane.GenerateOnlyForSelfTest() == 0 ? "no scripts were generated" : null)
            : pane.GenerateAndRunBlocking();
        if (problem is not null) return "Tests pane: " + problem;
        if (shot is not null)
        {
            pane.SelectFirst();
            var window = new Window { Content = pane, Width = 1180, Height = 360, WindowStartupLocation = WindowStartupLocation.CenterScreen, Title = "Tests" };
            window.Show();
            window.UpdateLayout();
            SmokeTest.SaveScreenshot(window, shot);
            window.Close();
        }

        return null;
    }
}
