using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClassicMacIde.Core.Testing;

namespace ClassicMacIde.App;

/// <summary>One line of the Tests pane: a script and the outcome of its last run.</summary>
internal sealed class GameTestRow : INotifyPropertyChanged
{
    private GameTestResult? _result;

    public GameTestRow(GameTestScript script, string? file = null)
    {
        Script = script;
        File = file;
    }

    public GameTestScript Script { get; }

    /// <summary>The saved .cmtest file, or null while the script only exists in the pane.</summary>
    public string? File { get; set; }

    public GameTestResult? Result
    {
        get => _result;
        set
        {
            _result = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        }
    }

    public string Status => _result is null ? string.Empty : _result.Status switch
    {
        GameTestStatus.Passed => "PASS",
        GameTestStatus.Failed => "FAIL",
        GameTestStatus.Skipped => "SKIP",
        _ => "ERROR",
    };

    public Brush StatusBrush => _result?.Status switch
    {
        GameTestStatus.Passed => new SolidColorBrush(Color.FromRgb(0x2e, 0x8b, 0x57)),
        GameTestStatus.Failed or GameTestStatus.Error => new SolidColorBrush(Color.FromRgb(0xc0, 0x39, 0x2b)),
        GameTestStatus.Skipped => new SolidColorBrush(Color.FromRgb(0xb0, 0x80, 0x00)),
        _ => Brushes.Gray,
    };

    public string Name => Script.Name;

    public string Ending => $"{Script.Ending.Name} ({Script.Ending.Kind})";

    public string Source => Script.Source + (File is null ? " (not saved)" : string.Empty);

    public string Detail => _result is null
        ? string.Empty
        : _result.Status == GameTestStatus.Failed && _result.FailingStepText.Length > 0
            ? $"{_result.Message}  [{_result.FailingStepText}]"
            : _result.Message;

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>
/// The Tests pane of a game project: generates control scripts that play the game to each of its endings, runs them
/// headless through the host driver and lists pass or fail per ending. Self-contained so it can live in any pane or
/// docking panel; the host window only calls <see cref="SetProject"/> and listens for <see cref="OpenFile"/>.
/// </summary>
public sealed class GameTestPane : UserControl
{
    private readonly ObservableCollection<GameTestRow> _rows = [];
    private readonly ListView _list = new();
    private readonly TextBox _details = new() { IsReadOnly = true, FontFamily = new FontFamily("Consolas"), FontSize = 12, TextWrapping = TextWrapping.NoWrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly TextBlock _status = new() { Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly Button _generate = new() { Content = "Generate all", Margin = new Thickness(2), Padding = new Thickness(8, 2, 8, 2), ToolTip = "Derive one control script per game ending from the engine, the level solver and the scene graph." };
    private readonly Button _runAll = new() { Content = "Run all", Margin = new Thickness(2), Padding = new Thickness(8, 2, 8, 2), ToolTip = "Play every script headless on the host (needs gcc) and check its assertions." };
    private readonly Button _runOne = new() { Content = "Run selected", Margin = new Thickness(2), Padding = new Thickness(8, 2, 8, 2) };
    private readonly Button _export = new() { Content = "Export to project", Margin = new Thickness(2), Padding = new Thickness(8, 2, 8, 2), ToolTip = "Save the scripts as .cmtest files in assets/tests." };
    private readonly Button _open = new() { Content = "Open script", Margin = new Thickness(2), Padding = new Thickness(8, 2, 8, 2), ToolTip = "Open the script's JSON in the code editor (exports it first when needed)." };
    private string? _project;
    private string _sourceFolder = "src";
    private GameTestPlan? _plan;
    private bool _busy;

    public GameTestPane()
    {
        var bar = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var button in new[] { _generate, _runAll, _runOne, _export, _open }) bar.Children.Add(button);
        bar.Children.Add(_status);
        _status.SetResourceReference(TextBlock.ForegroundProperty, "Theme.MutedText");

        var grid = new GridView();
        void Column(string header, string path, double width, bool status = false)
        {
            var column = new GridViewColumn { Header = header, Width = width };
            if (status)
            {
                var text = new FrameworkElementFactory(typeof(TextBlock));
                text.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(path));
                text.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding(nameof(GameTestRow.StatusBrush)));
                text.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
                column.CellTemplate = new DataTemplate { VisualTree = text };
            }
            else
            {
                column.DisplayMemberBinding = new System.Windows.Data.Binding(path);
            }

            grid.Columns.Add(column);
        }

        Column("Result", nameof(GameTestRow.Status), 62, status: true);
        Column("Script", nameof(GameTestRow.Name), 200);
        Column("Ending", nameof(GameTestRow.Ending), 240);
        Column("Source", nameof(GameTestRow.Source), 190);
        Column("Detail", nameof(GameTestRow.Detail), 520);
        _list.View = grid;
        _list.ItemsSource = _rows;
        _list.SelectionMode = SelectionMode.Extended;

        var content = new Grid();
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
        Grid.SetColumn(_list, 0);
        var splitter = new GridSplitter { Width = 4, HorizontalAlignment = HorizontalAlignment.Stretch };
        Grid.SetColumn(splitter, 1);
        Grid.SetColumn(_details, 2);
        content.Children.Add(_list);
        content.Children.Add(splitter);
        content.Children.Add(_details);

        var root = new DockPanel();
        DockPanel.SetDock(bar, Dock.Top);
        root.Children.Add(bar);
        root.Children.Add(content);
        Content = root;

        _generate.Click += (_, _) => Generate();
        _runAll.Click += async (_, _) => await RunAsync(_rows.ToArray());
        _runOne.Click += async (_, _) => await RunAsync(_list.SelectedItems.OfType<GameTestRow>().ToArray());
        _export.Click += (_, _) => Export();
        _open.Click += (_, _) => OpenSelected();
        _list.SelectionChanged += (_, _) => ShowDetails();
        UpdateButtons();
    }

    /// <summary>Raised with the path of a script the user wants to read or edit.</summary>
    public event Action<string>? OpenFile;

    public int ScriptCount => _rows.Count;

    /// <summary>Points the pane at a project folder and loads its saved scripts.</summary>
    public void SetProject(string? projectDirectory, string sourceFolder)
    {
        if (string.Equals(_project, projectDirectory, StringComparison.OrdinalIgnoreCase) && _sourceFolder == sourceFolder)
        {
            return;
        }

        _project = projectDirectory;
        _sourceFolder = sourceFolder;
        _plan = null;
        _rows.Clear();
        if (projectDirectory is not null)
        {
            var folder = Path.Combine(projectDirectory, GameTestGenerator.TestsFolder.Replace('/', Path.DirectorySeparatorChar));
            foreach (var script in GameTestGenerator.LoadSaved(projectDirectory))
            {
                _rows.Add(new GameTestRow(script, Path.Combine(folder, script.Name + GameTestScript.FileExtension)));
            }
        }

        _status.Text = _rows.Count > 0 ? $"{_rows.Count} saved scripts. Run all to check them." : "No tests yet. Generate all creates a script for every ending of the game.";
        ShowDetails();
        UpdateButtons();
    }

    private void Generate()
    {
        if (_project is null || _busy) return;
        try
        {
            _plan = GameTestGenerator.ForProject(_project, _sourceFolder);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException)
        {
            _status.Text = "Could not generate: " + error.Message;
            return;
        }

        if (_plan is null)
        {
            _status.Text = "This project has no portable game engine, level pack or scene graph to derive tests from.";
            return;
        }

        var saved = _rows.Where(row => row.File is not null).ToDictionary(row => row.Name);
        _rows.Clear();
        foreach (var script in _plan.Scripts)
        {
            _rows.Add(new GameTestRow(script, saved.TryGetValue(script.Name, out var old) ? old.File : null));
        }

        _status.Text = $"Generated {_rows.Count} scripts for {_plan.Title}." + (_plan.Note is null ? string.Empty : " " + _plan.Note);
        UpdateButtons();
    }

    /// <summary>Smoke test entry: generate, then run every script on the calling thread; returns "passed/total" and the first problem.</summary>
    internal string? GenerateAndRunBlocking()
    {
        Generate();
        if (_rows.Count == 0 || _plan is null) return "no scripts were generated";
        var work = Path.Combine(Path.GetTempPath(), "cms-game-tests-smoke");
        var results = GameTestRunner.RunAll(_rows.Select(row => row.Script).ToArray(), new HostGameTestDriver(_plan.Sources, work));
        for (var i = 0; i < _rows.Count; i++) _rows[i].Result = results[i];
        _status.Text = $"{results.Count(result => result.Status == GameTestStatus.Passed)} passed of {results.Count} scripts.";
        ShowDetails();
        return results.FirstOrDefault(result => result.Status != GameTestStatus.Passed) is { } bad ? $"{bad.Script.Name}: {bad.Message}" : null;
    }

    internal int GenerateOnlyForSelfTest()
    {
        Generate();
        return _rows.Count;
    }

    internal void SelectFirst() => _list.SelectedIndex = _rows.Count > 0 ? 0 : -1;

    private async Task RunAsync(GameTestRow[] rows)
    {
        if (_project is null || rows.Length == 0 || _busy) return;
        _busy = true;
        UpdateButtons();
        foreach (var row in rows) row.Result = null;
        _status.Text = $"Running {rows.Length} scripts...";
        var project = _project;
        var source = _sourceFolder;
        try
        {
            var results = await Task.Run(() =>
            {
                if (_plan is null || _plan.Sources.ContainsKey("expedition_loop.h"))
                    _plan = GameTestGenerator.ForProject(project, source);
                var work = Path.Combine(Path.GetTempPath(), "cms-game-tests", Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(project.ToLowerInvariant())))[..12]);
                var driver = new HostGameTestDriver(_plan?.Sources ?? new Dictionary<string, string>(), work);
                return GameTestRunner.RunAll(rows.Select(row => row.Script).ToArray(), driver);
            });
            for (var i = 0; i < rows.Length; i++) rows[i].Result = results[i];
            var passed = results.Count(result => result.Status == GameTestStatus.Passed);
            var failed = results.Count(result => result.Status is GameTestStatus.Failed or GameTestStatus.Error);
            var skipped = results.Count(result => result.Status == GameTestStatus.Skipped);
            _status.Text = $"{passed} passed, {failed} failed, {skipped} skipped of {results.Count} scripts.";
        }
        catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or System.Text.Json.JsonException or InvalidOperationException or TimeoutException)
        {
            _status.Text = "The run failed: " + error.Message;
        }
        finally
        {
            _busy = false;
            UpdateButtons();
            ShowDetails();
        }
    }

    private void Export()
    {
        if (_project is null || _rows.Count == 0) return;
        var paths = GameTestGenerator.Export(_project, _rows.Select(row => row.Script));
        for (var i = 0; i < _rows.Count; i++)
        {
            _rows[i].File = paths[i];
            _rows[i].Result = _rows[i].Result;
        }

        _status.Text = $"Saved {paths.Count} scripts in {GameTestGenerator.TestsFolder}.";
        UpdateButtons();
    }

    private void OpenSelected()
    {
        if (_project is null || _list.SelectedItem is not GameTestRow row) return;
        if (row.File is null || !File.Exists(row.File))
        {
            row.File = GameTestGenerator.Export(_project, [row.Script])[0];
            row.Result = row.Result;
        }

        OpenFile?.Invoke(row.File);
    }

    private void ShowDetails()
    {
        if (_list.SelectedItem is not GameTestRow row)
        {
            _details.Text = string.Empty;
            return;
        }

        var text = new System.Text.StringBuilder();
        text.AppendLine(row.Script.Description).AppendLine();
        text.AppendLine($"Game: {row.Script.Game}   Ending: {row.Script.Ending.Id}   Source: {row.Script.Source}");
        text.AppendLine($"Steps: {row.Script.Steps.Count}   Assertions: {row.Script.Assertions.Count}").AppendLine();
        if (row.Result is { } result)
        {
            text.AppendLine($"Result: {row.Status} in {result.Duration.TotalSeconds:0.0} s").AppendLine(result.Message);
            if (result.FailingStepText.Length > 0) text.AppendLine("Failing: " + result.FailingStepText);
            text.AppendLine();
            foreach (var assertion in result.Assertions) text.AppendLine($"{(assertion.Passed ? "ok  " : "FAIL")} {assertion.Assertion}   (actual: {assertion.Actual})");
        }
        else
        {
            foreach (var assertion in row.Script.Assertions) text.AppendLine("assert " + assertion);
        }

        text.AppendLine().AppendLine("Steps:");
        for (var i = 0; i < row.Script.Steps.Count; i++)
        {
            var step = row.Script.Steps[i];
            text.AppendLine("  " + GameTestResult.Describe(step, i) + (step.Note is null ? string.Empty : "   // " + step.Note));
            if (i >= 60)
            {
                text.AppendLine($"  ... {row.Script.Steps.Count - i - 1} more");
                break;
            }
        }

        _details.Text = text.ToString();
    }

    private void UpdateButtons()
    {
        var project = _project is not null && !_busy;
        _generate.IsEnabled = project;
        _runAll.IsEnabled = project && _rows.Count > 0;
        _runOne.IsEnabled = project && _rows.Count > 0;
        _export.IsEnabled = project && _rows.Count > 0;
        _open.IsEnabled = project && _rows.Count > 0;
    }
}
