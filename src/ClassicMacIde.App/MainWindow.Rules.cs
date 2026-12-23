using System.IO;
using System.Windows;
using System.Windows.Controls;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

/// <summary>
/// The Rules tab: puzzle, board and card rule packs. Edit the levels as text, run the solver to prove each puzzle level
/// can be won (and fill in its par move count), then export the pack as C tables.
/// </summary>
public partial class MainWindow
{
    private RulesPack _rulesPack = RulesPack.SampleSokoban();
    private TabItem? _rulesTab;
    private ListBox? _rulesLevels;
    private TextBox? _rulesRows;
    private TextBox? _rulesJson;
    private TextBox? _rulesName;
    private TextBox? _rulesWidth;
    private TextBox? _rulesHeight;
    private ComboBox? _rulesKind;
    private TextBlock? _rulesStatus;
    private ListBox? _rulesResults;
    private bool _rulesUpdating;

    private void InitializeRulesEditor()
    {
        _rulesLevels = new ListBox { Width = 170, Margin = new Thickness(4) };
        _rulesRows = new TextBox { AcceptsReturn = true, FontFamily = new System.Windows.Media.FontFamily("Consolas"), FontSize = 18, Margin = new Thickness(4), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        _rulesJson = GameJsonBox();
        _rulesName = new TextBox { Text = _rulesPack.Name, Width = 100, Margin = new Thickness(4) };
        _rulesWidth = new TextBox { Width = 36, Margin = new Thickness(2) };
        _rulesHeight = new TextBox { Width = 36, Margin = new Thickness(2) };
        _rulesKind = new ComboBox { ItemsSource = Enum.GetValues<RulesKind>(), Margin = new Thickness(4), MinWidth = 110 };
        _rulesStatus = GameStatus();
        _rulesResults = new ListBox { Height = 110, Margin = new Thickness(4) };

        var toolbar = new WrapPanel { Margin = new Thickness(4) };
        foreach (UIElement element in new UIElement[]
        {
            _rulesName, new TextBlock { Text = "Kind", VerticalAlignment = VerticalAlignment.Center }, _rulesKind,
            new TextBlock { Text = "Grid", VerticalAlignment = VerticalAlignment.Center }, _rulesWidth, new TextBlock { Text = "x", VerticalAlignment = VerticalAlignment.Center }, _rulesHeight,
            GameButton("New pack", (_, _) => LoadRulesPack(NewRulesPack((RulesKind)_rulesKind!.SelectedItem))),
            GameButton("Add level", (_, _) => RulesAddLevel()),
            GameButton("Delete level", (_, _) => RulesDeleteLevel()),
            GameButton("Check with solver", (_, _) => RulesCheck()),
            GameButton("Save", (_, _) => RulesSave()),
            GameButton("Load", (_, _) => RulesLoad()),
            GameButton("Export C", (_, _) => RulesExport()),
            _rulesStatus,
        })
        {
            toolbar.Children.Add(element);
        }

        _rulesKind.SelectionChanged += (_, _) => { if (!_rulesUpdating) RulesApplyHeader(); };
        _rulesLevels.SelectionChanged += (_, _) => { if (!_rulesUpdating) RulesShowLevel(); };
        _rulesRows.TextChanged += (_, _) => RulesRowsEdited();
        foreach (var box in new[] { _rulesName, _rulesWidth, _rulesHeight }) box.LostFocus += (_, _) => RulesApplyHeader();

        var apply = GameButton("Apply JSON", (_, _) =>
        {
            try { LoadRulesPack(RulesPack.FromJson(_rulesJson!.Text)); _rulesStatus!.Text = "Applied."; }
            catch (InvalidDataException error) { _rulesStatus!.Text = error.Message; }
        });
        var centre = new DockPanel();
        var legend = new TextBlock { Margin = new Thickness(6), TextWrapping = TextWrapping.Wrap, Text = "Sokoban: # wall, space floor, . goal, $ crate, * crate on goal, @ worker, + worker on goal.  Sliding: 1-9 a-f tiles, space is the blank.  Board: pieces from the JSON piece list, . is empty.  Card packs use the JSON deck settings." };
        DockPanel.SetDock(legend, Dock.Top);
        centre.Children.Add(legend);
        DockPanel.SetDock(_rulesResults, Dock.Bottom);
        centre.Children.Add(_rulesResults);
        centre.Children.Add(_rulesRows);

        var layout = new DockPanel();
        DockPanel.SetDock(toolbar, Dock.Top);
        layout.Children.Add(toolbar);
        DockPanel.SetDock(_rulesLevels, Dock.Left);
        layout.Children.Add(_rulesLevels);
        var side = GameSidePanel("Pack, rules, pieces and deck (JSON)", _rulesJson, apply);
        DockPanel.SetDock(side, Dock.Right);
        layout.Children.Add(side);
        layout.Children.Add(centre);

        _rulesTab = new TabItem { Header = "Rules", Content = layout };
        WorkspaceTabs.Items.Add(_rulesTab);
        LoadRulesPack(_rulesPack);
    }

    private static RulesPack NewRulesPack(RulesKind kind) => kind switch
    {
        RulesKind.SlidingTiles => RulesPack.SampleSliding(),
        RulesKind.Board => RulesPack.SampleBoard(),
        RulesKind.Cards => RulesPack.SampleCards(),
        _ => RulesPack.SampleSokoban(),
    };

    private void LoadRulesPack(RulesPack pack)
    {
        _rulesPack = pack;
        RefreshRulesEditor(0);
    }

    private void RefreshRulesEditor(int selected)
    {
        _rulesUpdating = true;
        _rulesName!.Text = _rulesPack.Name;
        _rulesKind!.SelectedItem = _rulesPack.Kind;
        _rulesWidth!.Text = _rulesPack.Width.ToString();
        _rulesHeight!.Text = _rulesPack.Height.ToString();
        _rulesLevels!.ItemsSource = null;
        _rulesLevels.ItemsSource = _rulesPack.Levels.Select((level, index) => $"{index + 1}. {level.Name}" + (level.ParMoves > 0 ? $" (par {level.ParMoves})" : string.Empty)).ToArray();
        _rulesLevels.SelectedIndex = _rulesPack.Levels.Count == 0 ? -1 : Math.Clamp(selected, 0, _rulesPack.Levels.Count - 1);
        _rulesUpdating = false;
        RulesShowLevel();
        _rulesJson!.Text = _rulesPack.ToJson();
    }

    private void RulesShowLevel()
    {
        _rulesUpdating = true;
        _rulesRows!.IsEnabled = _rulesPack.Kind != RulesKind.Cards && _rulesLevels!.SelectedIndex >= 0;
        _rulesRows.Text = _rulesLevels!.SelectedIndex >= 0 && _rulesLevels.SelectedIndex < _rulesPack.Levels.Count
            ? string.Join(Environment.NewLine, _rulesPack.Levels[_rulesLevels.SelectedIndex].Rows)
            : string.Empty;
        _rulesUpdating = false;
    }

    private void RulesRowsEdited()
    {
        if (_rulesUpdating || _rulesLevels!.SelectedIndex < 0 || _rulesLevels.SelectedIndex >= _rulesPack.Levels.Count)
        {
            return;
        }

        _rulesPack.Levels[_rulesLevels.SelectedIndex].Rows = _rulesRows!.Text.Replace("\r", string.Empty).Split('\n').ToList();
        _rulesJson!.Text = _rulesPack.ToJson();
        var problems = _rulesPack.Validate();
        _rulesStatus!.Text = problems.Count == 0 ? "Valid." : problems[0];
    }

    private void RulesApplyHeader()
    {
        if (_rulesUpdating || _rulesKind!.SelectedItem is not RulesKind kind)
        {
            return;
        }

        _rulesPack.Kind = kind;
        _rulesPack.Name = _rulesName!.Text;
        if (int.TryParse(_rulesWidth!.Text, out var width)) _rulesPack.Width = width;
        if (int.TryParse(_rulesHeight!.Text, out var height)) _rulesPack.Height = height;
        _rulesJson!.Text = _rulesPack.ToJson();
        var problems = _rulesPack.Validate();
        _rulesStatus!.Text = problems.Count == 0 ? "Valid." : problems[0];
        RulesShowLevel();
    }

    private void RulesAddLevel()
    {
        var level = new RulesLevel { Name = "Level " + (_rulesPack.Levels.Count + 1), Rows = Enumerable.Repeat(new string(_rulesPack.Kind == RulesKind.Board ? '.' : ' ', _rulesPack.Width), _rulesPack.Height).ToList() };
        _rulesPack.Levels.Add(level);
        RefreshRulesEditor(_rulesPack.Levels.Count - 1);
    }

    private void RulesDeleteLevel()
    {
        if (_rulesLevels!.SelectedIndex is >= 0 and var index && index < _rulesPack.Levels.Count)
        {
            _rulesPack.Levels.RemoveAt(index);
            RefreshRulesEditor(index);
        }
    }

    private void RulesCheck()
    {
        var problems = _rulesPack.Validate();
        if (problems.Count > 0)
        {
            _rulesStatus!.Text = problems[0];
            _rulesResults!.ItemsSource = problems;
            return;
        }

        var checks = RulesChecker.Check(_rulesPack);
        RulesChecker.ApplyPar(_rulesPack, checks);
        _rulesResults!.ItemsSource = checks.Select(check => check.Status switch
        {
            LevelStatus.Solved => $"{check.Name}: solved in {check.ShortestMoves} moves",
            LevelStatus.Unsolvable => $"{check.Name}: NO SOLUTION",
            LevelStatus.LimitReached => $"{check.Name}: search limit reached (too big to prove)",
            _ => $"{check.Name}: valid (no solver for {_rulesPack.Kind})",
        }).ToArray();
        var bad = checks.Count(check => check.Status == LevelStatus.Unsolvable);
        _rulesStatus!.Text = bad == 0 ? "All levels check out." : $"{bad} level(s) cannot be solved.";
        var selected = _rulesLevels!.SelectedIndex;
        RefreshRulesEditor(selected);
    }

    private string? RulesPath(string extension)
    {
        _rulesPack.Name = GameAssetName(_rulesName!.Text, "puzzle1");
        return GameAssetPath(_rulesPack.Name + extension, _rulesStatus!);
    }

    private void RulesSave()
    {
        if (RulesPath(RulesPack.FileExtension) is { } path)
        {
            _rulesPack.Save(path);
            _rulesStatus!.Text = "Saved " + Path.GetFileName(path);
            RefreshProjectTree();
        }
    }

    private void RulesLoad()
    {
        if (RulesPath(RulesPack.FileExtension) is { } path)
        {
            OpenRulesPack(path);
        }
    }

    private void OpenRulesPack(string path)
    {
        LoadRulesPack(RulesPack.FromJson(ReadWorkspaceAsset(path, EditorIds.Rules)));
        TrackWorkspaceAsset(path, EditorIds.Rules, () => _rulesPack.ToJson());
        WorkspaceTabs.SelectedItem = _rulesTab;
        _rulesStatus!.Text = "Loaded " + Path.GetFileName(path);
    }

    private void RulesExport()
    {
        if (RulesPath(".rules.h") is not { } path)
        {
            return;
        }

        try
        {
            if (_rulesPack.Name == "hcm_rules" && _projectFilePath is not null)
            {
                var source = Path.Combine(Path.GetDirectoryName(_projectFilePath)!, ProjectSourceFolder);
                if (File.Exists(Path.Combine(source, "hcm_engine.h"))) path = Path.Combine(source, "hcm_rules.rules.h");
            }
            File.WriteAllText(path, _rulesPack.ToC(AssetPlatformId));
            _rulesStatus!.Text = "Exported " + Path.GetFileName(path);
            RefreshProjectTree();
        }
        catch (ArgumentException error)
        {
            _rulesStatus!.Text = error.Message;
        }
    }
}
