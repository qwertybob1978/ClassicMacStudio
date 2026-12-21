using System.Windows;
using System.Windows.Controls;
using ClassicMacIde.Core;

namespace ClassicMacIde.App;

/// <summary>Source control window: changes, diff, stage, commit and history (W2 D6).</summary>
public sealed class SourceControlWindow : Window
{
    private sealed record Row(GitChange Change)
    {
        public string State => Change.IsStaged ? "Staged" : "Changed";

        public string Kind => Change.Description;

        public string Path => Change.Path;

        public string Label =>
            GitRepository.FindRiskyPaths([Change.Path]).Count > 0 ? "Not for Git?" : string.Empty;
    }

    private readonly string _folder;
    private GitRepository? _repository;
    private readonly TextBlock _branch = new() { FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
    private readonly ListView _changes = new() { SelectionMode = SelectionMode.Extended };
    private readonly TextBox _diff = new() { IsReadOnly = true, FontFamily = new System.Windows.Media.FontFamily("Consolas"), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly TextBox _message = new() { AcceptsReturn = true, Height = 56, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly Button _commit = new() { Content = "Commit staged", Width = 120, Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
    private readonly ListView _history = new();
    private readonly TextBlock _status = new() { Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };
    private readonly Button _createRepo = new() { Content = "Create repository here", Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Visibility = Visibility.Collapsed };

    public SourceControlWindow(string folder)
    {
        _folder = folder;
        Title = "Source Control";
        Width = 880;
        Height = 620;
        MinWidth = 640;
        MinHeight = 420;

        var grid = ((Func<Grid>)(() =>
        {
            var g = new Grid { Margin = new Thickness(10) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            return g;
        }))();

        var refresh = new Button { Content = "Refresh", Width = 80, Margin = new Thickness(12, 0, 0, 0) };
        refresh.Click += (_, _) => Reload();
        var stage = new Button { Content = "Stage", Width = 80, Margin = new Thickness(12, 0, 0, 0) };
        stage.Click += (_, _) => StageSelected(stage: true);
        var unstage = new Button { Content = "Unstage", Width = 80, Margin = new Thickness(6, 0, 0, 0) };
        unstage.Click += (_, _) => StageSelected(stage: false);
        var top = new StackPanel { Orientation = Orientation.Horizontal, Children = { new TextBlock { Text = "Branch: ", VerticalAlignment = VerticalAlignment.Center }, _branch, refresh, stage, unstage } };
        Grid.SetRow(top, 0);
        grid.Children.Add(top);

        var gridView = new GridView();
        gridView.Columns.Add(new GridViewColumn { Header = "State", Width = 70, DisplayMemberBinding = new System.Windows.Data.Binding(nameof(Row.State)) });
        gridView.Columns.Add(new GridViewColumn { Header = "Change", Width = 80, DisplayMemberBinding = new System.Windows.Data.Binding(nameof(Row.Kind)) });
        gridView.Columns.Add(new GridViewColumn { Header = "File", Width = 320, DisplayMemberBinding = new System.Windows.Data.Binding(nameof(Row.Path)) });
        gridView.Columns.Add(new GridViewColumn { Header = "", Width = 90, DisplayMemberBinding = new System.Windows.Data.Binding(nameof(Row.Label)) });
        _changes.View = gridView;
        _changes.SelectionChanged += (_, _) => ShowDiff();

        var historyView = new GridView();
        historyView.Columns.Add(new GridViewColumn { Header = "Commit", Width = 70, DisplayMemberBinding = new System.Windows.Data.Binding(nameof(GitCommitInfo.Hash)) });
        historyView.Columns.Add(new GridViewColumn { Header = "Message", Width = 360, DisplayMemberBinding = new System.Windows.Data.Binding(nameof(GitCommitInfo.Subject)) });
        historyView.Columns.Add(new GridViewColumn { Header = "Author", Width = 110, DisplayMemberBinding = new System.Windows.Data.Binding(nameof(GitCommitInfo.Author)) });
        historyView.Columns.Add(new GridViewColumn { Header = "When", Width = 100, DisplayMemberBinding = new System.Windows.Data.Binding(nameof(GitCommitInfo.When)) });
        _history.View = historyView;

        var tabs = new TabControl();
        var left = new Grid();
        left.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        left.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(_diff, 1);
        _diff.Margin = new Thickness(8, 0, 0, 0);
        left.Children.Add(_changes);
        left.Children.Add(_diff);
        tabs.Items.Add(new TabItem { Header = "Changes", Content = left });
        tabs.Items.Add(new TabItem { Header = "History", Content = _history });
        Grid.SetRow(tabs, 1);
        tabs.Margin = new Thickness(0, 8, 0, 0);
        grid.Children.Add(tabs);

        _commit.Click += (_, _) => CommitStaged();
        var bottom = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        bottom.Children.Add(new TextBlock { Text = "Commit message" });
        bottom.Children.Add(_message);
        bottom.Children.Add(_commit);
        bottom.Children.Add(_createRepo);
        bottom.Children.Add(_status);
        _createRepo.Click += (_, _) =>
        {
            try
            {
                GitRepository.Init(_folder);
                Reload();
            }
            catch (InvalidOperationException error)
            {
                _status.Text = error.Message;
            }
        };
        Grid.SetRow(bottom, 2);
        grid.Children.Add(bottom);
        Content = grid;
        Loaded += (_, _) => Reload();
    }

    /// <summary>Number of rows in the changes list (used by the startup self-test).</summary>
    internal int ChangeCount => _changes.Items.Count;

    internal bool HasRepository => _repository is not null;

    internal void Reload()
    {
        _repository = GitRepository.Find(_folder);
        var hasRepository = _repository is not null;
        _createRepo.Visibility = hasRepository ? Visibility.Collapsed : Visibility.Visible;
        _commit.IsEnabled = hasRepository;
        if (_repository is null)
        {
            _branch.Text = "(no repository)";
            _changes.ItemsSource = null;
            _history.ItemsSource = null;
            _diff.Text = string.Empty;
            _status.Text = "This folder is not under Git. Create a repository to track your project's history.";
            return;
        }

        try
        {
            _branch.Text = _repository.CurrentBranch();
            _changes.ItemsSource = _repository.Status().Select(change => new Row(change)).ToArray();
            _history.ItemsSource = _repository.Log(50);
            _status.Text = $"{_changes.Items.Count} changed file{(_changes.Items.Count == 1 ? string.Empty : "s")}.";
        }
        catch (InvalidOperationException error)
        {
            _status.Text = error.Message;
        }
    }

    private void ShowDiff()
    {
        if (_repository is null || _changes.SelectedItem is not Row row)
        {
            _diff.Text = string.Empty;
            return;
        }

        var text = _repository.Diff(row.Change, staged: false);
        if (string.IsNullOrWhiteSpace(text) && row.Change.IsStaged)
        {
            text = _repository.Diff(row.Change, staged: true);
        }

        _diff.Text = string.IsNullOrWhiteSpace(text) ? "(no textual changes)" : text;
    }

    private void StageSelected(bool stage)
    {
        if (_repository is null || _changes.SelectedItems.Count == 0)
        {
            return;
        }

        var paths = _changes.SelectedItems.OfType<Row>().Select(row => row.Change.Path).ToArray();
        try
        {
            if (stage)
            {
                var risky = GitRepository.FindRiskyPaths(paths);
                if (risky.Count > 0 &&
                    MessageBox.Show(
                        this,
                        "These files are usually not committed (ROMs, disk images, keys, local tools):" +
                        Environment.NewLine + string.Join(Environment.NewLine, risky) +
                        Environment.NewLine + Environment.NewLine + "Stage them anyway?",
                        "Stage risky files?",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning) != MessageBoxResult.Yes)
                {
                    return;
                }

                _repository.Stage(paths);
            }
            else
            {
                _repository.Unstage(paths);
            }
        }
        catch (InvalidOperationException error)
        {
            _status.Text = error.Message;
        }

        Reload();
    }

    private void CommitStaged()
    {
        if (_repository is null)
        {
            return;
        }

        try
        {
            var hash = _repository.Commit(_message.Text);
            _message.Clear();
            Reload();
            _status.Text = $"Committed {hash}.";
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException)
        {
            _status.Text = error is InvalidOperationException
                ? "Nothing was committed. Stage some changes first. " + error.Message
                : error.Message;
        }
    }
}
