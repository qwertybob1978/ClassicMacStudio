using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using ClassicMacIde.Core.Data;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

/// <summary>
/// The Data tab: spreadsheet-like game data tables (monsters, items, quiz questions, pay tables) with a typed schema,
/// enums, references and flags, exported as portable C structs, binary blobs, CSV or Mac resources.
/// </summary>
public sealed partial class MainWindow
{
    /// <summary>A grid row; WPF binds cells through the indexer onto the model row.</summary>
    private sealed class DataRowView(List<string> cells)
    {
        public string this[int index]
        {
            get => cells[index];
            set => cells[index] = value;
        }
    }

    private DataSet _dataSet = DataSet.CreateSample();
    private string? _loadedGameDataPath;
    private TabItem? _dataTab;
    private ComboBox? _dataTableBox;
    private DataGrid? _dataGrid;
    private ListBox? _dataColumnList;
    private ListBox? _dataEnumList;
    private TextBox? _dataTableNameBox;
    private TextBox? _dataStatus;
    private TextBox? _dataColName;
    private ComboBox? _dataColType;
    private TextBox? _dataColMin;
    private TextBox? _dataColMax;
    private TextBox? _dataColExtra;
    private CheckBox? _dataColKey;
    private TextBox? _dataEnumName;
    private TextBox? _dataEnumMembers;
    private bool _dataUpdating;

    private void InitializeDataEditor()
    {
        _dataTableBox = new ComboBox { MinWidth = 140, Margin = new Thickness(4) };
        _dataTableNameBox = new TextBox { Width = 110, Margin = new Thickness(4), ToolTip = "Table name (a C identifier)" };
        _dataGrid = new DataGrid { AutoGenerateColumns = false, CanUserAddRows = false, CanUserDeleteRows = false, SelectionUnit = DataGridSelectionUnit.FullRow, Margin = new Thickness(8) };
        _dataStatus = new TextBox { IsReadOnly = true, BorderThickness = new Thickness(0), Margin = new Thickness(8, 2, 8, 2), Background = System.Windows.Media.Brushes.Transparent };
        _dataStatus.SetResourceReference(Control.ForegroundProperty, "Theme.MutedText");

        Button Make(string text, RoutedEventHandler handler)
        {
            var button = new Button { Content = text, Margin = new Thickness(2), Padding = new Thickness(8, 2, 8, 2) };
            button.Click += handler;
            return button;
        }

        var toolbar = new WrapPanel { Margin = new Thickness(4) };
        foreach (UIElement element in new UIElement[]
        {
            _dataTableBox, _dataTableNameBox,
            Make("Rename", (_, _) => RenameDataTable()),
            Make("New table", (_, _) => { var t = new DataTable { Name = UniqueName("table", _dataSet.Tables.Select(x => x.Name)) }; t.Columns.Add(new DataColumn { Name = "id", Type = DataColumnType.Int16 }); _dataSet.Tables.Add(t); BindDataSet(t); }),
            Make("Delete table", (_, _) => { if (CurrentDataTable is { } t) { _dataSet.Tables.Remove(t); BindDataSet(null); } }),
            Make("Add row", (_, _) => { if (CurrentDataTable is { } t) { t.AddRow(_dataSet); RebindGrid(); } }),
            Make("Delete row", (_, _) => DataRowOp((t, i) => t.RemoveRow(i), keep: false)),
            Make("Row up", (_, _) => DataRowOp((t, i) => t.MoveRow(i, i - 1), -1)),
            Make("Row down", (_, _) => DataRowOp((t, i) => t.MoveRow(i, i + 1), 1)),
            Make("Validate", async (sender, _) => await ValidateDataAsync((Button)sender)),
            Make("Save", (_, _) => DataFile(".cmdata", path => { _dataSet.Save(path); return "Saved " + Path.GetFileName(path); }, useGameSource: true)),
            Make("Load", (_, _) => LoadData()),
            Make("Sample", (_, _) => { _loadedGameDataPath = null; _dataSet = DataSet.CreateSample(); BindDataSet(null); }),
            Make("Import CSV", (_, _) => DataFile(".csv", path => { DataTableExporters.ImportCsv(_dataSet, CurrentDataTable!, File.ReadAllText(path)); RebindGrid(); return "Imported " + Path.GetFileName(path); }, CurrentDataTable?.Name)),
            Make("Export CSV", (_, _) => DataFile(".csv", path => { File.WriteAllText(path, DataTableExporters.ToCsv(CurrentDataTable!)); return "Wrote " + Path.GetFileName(path); }, CurrentDataTable?.Name)),
            Make("Export C", (_, _) => DataFile(".data.h", path => { File.WriteAllText(path, IsDepotData ? DepotLevelPack.Export(_dataSet) : DataTableExporters.ToC(_dataSet, DataCExportOptions.For(AssetPlatformId))); return "Wrote " + Path.GetFileName(path); }, "data", useGameSource: true)),
            Make("Export binary", (_, _) => DataFile(".bin", path => { File.WriteAllBytes(path, DataTableExporters.ToBinary(_dataSet, CurrentDataTable!.Name, bigEndian: AssetPlatformId is "mac" or "amiga")); return "Wrote " + Path.GetFileName(path) + (AssetPlatformId is "mac" or "amiga" ? " (big endian)" : " (little endian)"); }, CurrentDataTable?.Name)),
            Make("Export Mac resource", (_, _) => DataFile(".r", path => { var n = CurrentDataTable!.Name; File.WriteAllText(path, DataTableExporters.ToMacTemplate(_dataSet, n, 128) + "\r\n" + DataTableExporters.ToMacResourceData(_dataSet, n, "DATA", 128)); return "Wrote " + Path.GetFileName(path); }, CurrentDataTable?.Name)),
        })
        {
            toolbar.Children.Add(element);
        }

        _dataTableBox.SelectionChanged += (_, _) => { if (!_dataUpdating) { BindTable(); } };

        // schema panel
        _dataColumnList = new ListBox { MinHeight = 110, MaxHeight = 200 };
        _dataColumnList.SelectionChanged += (_, _) => LoadColumnForm();
        _dataColName = new TextBox { Margin = new Thickness(0, 2, 0, 2) };
        _dataColType = new ComboBox { ItemsSource = Enum.GetValues<DataColumnType>(), Margin = new Thickness(0, 2, 0, 2) };
        _dataColMin = new TextBox { Margin = new Thickness(0, 2, 0, 2), ToolTip = "Minimum (integers)" };
        _dataColMax = new TextBox { Margin = new Thickness(0, 2, 0, 2), ToolTip = "Maximum (integers)" };
        _dataColExtra = new TextBox { Margin = new Thickness(0, 2, 0, 2), ToolTip = "String: length (0 = pointer). Enum: enum name. Reference: table name. Flags: names separated by commas." };
        _dataColKey = new CheckBox { Content = "Key column (#define names)", Margin = new Thickness(0, 2, 0, 2) };
        var schema = new StackPanel { Width = 250, Margin = new Thickness(8) };
        schema.Children.Add(new TextBlock { Text = "Columns", FontWeight = FontWeights.SemiBold });
        schema.Children.Add(_dataColumnList);
        var columnButtons = new WrapPanel();
        foreach (var button in new[]
        {
            Make("Add", (_, _) => { if (CurrentDataTable is { } t) { t.AddColumn(new DataColumn { Name = UniqueName("col", t.Columns.Select(c => c.Name)), Type = DataColumnType.Int16 }, _dataSet); BindTable(t.Columns.Count - 1); } }),
            Make("Remove", (_, _) => { if (CurrentDataTable is { } t && _dataColumnList.SelectedIndex >= 0) { t.RemoveColumn(_dataColumnList.SelectedIndex); BindTable(); } }),
            Make("Up", (_, _) => MoveDataColumn(-1)),
            Make("Down", (_, _) => MoveDataColumn(1)),
            Make("Apply", (_, _) => ApplyColumnForm()),
        })
        {
            columnButtons.Children.Add(button);
        }

        schema.Children.Add(columnButtons);
        foreach (var (label, box) in new (string, UIElement)[] { ("Name", _dataColName), ("Type", _dataColType), ("Min", _dataColMin), ("Max", _dataColMax), ("Length / enum / table / flags", _dataColExtra) })
        {
            schema.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 4, 0, 0) });
            schema.Children.Add(box);
        }

        schema.Children.Add(_dataColKey);

        _dataEnumList = new ListBox { MinHeight = 70, MaxHeight = 120 };
        _dataEnumList.SelectionChanged += (_, _) =>
        {
            if (_dataEnumList.SelectedItem is DataEnum item)
            {
                _dataEnumName!.Text = item.Name;
                _dataEnumMembers!.Text = string.Join(", ", item.Members);
            }
        };
        _dataEnumName = new TextBox { Margin = new Thickness(0, 2, 0, 2) };
        _dataEnumMembers = new TextBox { Margin = new Thickness(0, 2, 0, 2), ToolTip = "Members separated by commas; the value of a member is its position." };
        schema.Children.Add(new TextBlock { Text = "Enums", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 0) });
        schema.Children.Add(_dataEnumList);
        schema.Children.Add(_dataEnumName);
        schema.Children.Add(_dataEnumMembers);
        var enumButtons = new WrapPanel();
        enumButtons.Children.Add(Make("Set enum", (_, _) => SetDataEnum()));
        enumButtons.Children.Add(Make("Remove enum", (_, _) => { if (_dataEnumList.SelectedItem is DataEnum item) { _dataSet.Enums.Remove(item); BindTable(); } }));
        schema.Children.Add(enumButtons);

        var layout = new DockPanel();
        DockPanel.SetDock(toolbar, Dock.Top);
        layout.Children.Add(toolbar);
        DockPanel.SetDock(_dataStatus, Dock.Bottom);
        layout.Children.Add(_dataStatus);
        var host = new ScrollViewer { Content = schema, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        DockPanel.SetDock(host, Dock.Left);
        layout.Children.Add(host);
        layout.Children.Add(_dataGrid);

        _dataTab = new TabItem { Header = "Data", Content = layout };
        WorkspaceTabs.Items.Add(_dataTab);
        BindDataSet(null);
        ApplyDataEditor();
    }

    private DataTable? CurrentDataTable => _dataTableBox?.SelectedItem as DataTable;

    /// <summary>Shows the Data tab on every platform that has game editors.</summary>
    private void ApplyDataEditor()
    {
        if (_dataTab is not null)
        {
            _dataTab.Visibility = DataEditorVisibility.IsVisible(AssetPlatformId) ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private static string UniqueName(string stem, IEnumerable<string> existing)
    {
        var used = existing.ToHashSet();
        for (var i = 1; ; i++)
        {
            if (!used.Contains(stem + i))
            {
                return stem + i;
            }
        }
    }

    private void SetDataStatus(string text) => _dataStatus!.Text = text;

    private void BindDataSet(DataTable? select)
    {
        _dataUpdating = true;
        _dataTableBox!.ItemsSource = null;
        _dataTableBox.DisplayMemberPath = nameof(DataTable.Name);
        _dataTableBox.ItemsSource = _dataSet.Tables;
        _dataTableBox.SelectedItem = select ?? _dataSet.Tables.FirstOrDefault();
        _dataUpdating = false;
        BindTable();
    }

    private void BindTable(int selectColumn = -1)
    {
        var table = CurrentDataTable;
        _dataTableNameBox!.Text = table?.Name ?? "";
        _dataEnumList!.ItemsSource = null;
        _dataEnumList.DisplayMemberPath = nameof(DataEnum.Name);
        _dataEnumList.ItemsSource = _dataSet.Enums;
        _dataColumnList!.ItemsSource = table?.Columns.Select(column => $"{column.Name} : {column.Type}").ToList();
        if (table is not null && table.Columns.Count > 0)
        {
            _dataColumnList.SelectedIndex = Math.Clamp(selectColumn, 0, table.Columns.Count - 1);
        }

        RebindGrid();
        LoadColumnForm();
    }

    private void RebindGrid()
    {
        var grid = _dataGrid!;
        grid.CommitEdit(DataGridEditingUnit.Row, true);
        grid.Columns.Clear();
        grid.ItemsSource = null;
        if (CurrentDataTable is not { } table)
        {
            return;
        }

        for (var c = 0; c < table.Columns.Count; c++)
        {
            var column = table.Columns[c];
            var binding = new Binding($"[{c}]") { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.LostFocus };
            IEnumerable<string>? choices = column.Type switch
            {
                DataColumnType.Bool => ["false", "true"],
                DataColumnType.Enum => _dataSet.FindEnum(column.EnumName)?.Members,
                _ => null,
            };
            DataGridColumn gridColumn = choices is null
                ? new DataGridTextColumn { Binding = binding }
                : new DataGridComboBoxColumn { ItemsSource = choices.ToList(), SelectedItemBinding = binding };
            gridColumn.Header = column.Name;
            grid.Columns.Add(gridColumn);
        }

        grid.ItemsSource = table.Rows.Select(row => new DataRowView(row)).ToList();
        SetDataStatus($"{table.Name}: {table.Rows.Count} rows, {table.Columns.Count} columns.");
    }

    private void DataRowOp(Action<DataTable, int> operation, int shift = 0, bool keep = true)
    {
        var index = _dataGrid!.SelectedIndex;
        if (CurrentDataTable is not { } table || index < 0)
        {
            return;
        }

        _dataGrid.CommitEdit(DataGridEditingUnit.Row, true);
        operation(table, index);
        RebindGrid();
        if (keep && index + shift >= 0 && index + shift < table.Rows.Count)
        {
            _dataGrid.SelectedIndex = index + shift;
        }
    }

    private void RenameDataTable()
    {
        if (CurrentDataTable is not { } table)
        {
            return;
        }

        var name = _dataTableNameBox!.Text.Trim();
        if (!DataSet.IsIdentifier(name) || _dataSet.Tables.Any(other => other != table && other.Name == name))
        {
            SetDataStatus("A table name must be a unique C identifier.");
            return;
        }

        foreach (var column in _dataSet.Tables.SelectMany(t => t.Columns).Where(c => c.Type == DataColumnType.Reference && c.TargetTable == table.Name))
        {
            column.TargetTable = name;
        }

        table.Name = name;
        BindDataSet(table);
    }

    private void MoveDataColumn(int delta)
    {
        var index = _dataColumnList!.SelectedIndex;
        if (CurrentDataTable is { } table && index >= 0 && index + delta >= 0 && index + delta < table.Columns.Count)
        {
            table.MoveColumn(index, index + delta);
            BindTable(index + delta);
        }
    }

    private void LoadColumnForm()
    {
        var index = _dataColumnList!.SelectedIndex;
        if (CurrentDataTable is not { } table || index < 0 || index >= table.Columns.Count)
        {
            _dataColName!.Text = _dataColMin!.Text = _dataColMax!.Text = _dataColExtra!.Text = "";
            return;
        }

        var column = table.Columns[index];
        _dataColName!.Text = column.Name;
        _dataColType!.SelectedItem = column.Type;
        _dataColMin!.Text = column.Min?.ToString() ?? "";
        _dataColMax!.Text = column.Max?.ToString() ?? "";
        _dataColKey!.IsChecked = table.KeyColumn == column.Name;
        _dataColExtra!.Text = column.Type switch
        {
            DataColumnType.String => column.StringLength.ToString(),
            DataColumnType.Enum => column.EnumName ?? "",
            DataColumnType.Reference => column.TargetTable ?? "",
            DataColumnType.Flags => string.Join(", ", column.FlagNames),
            _ => "",
        };
    }

    private void ApplyColumnForm()
    {
        var index = _dataColumnList!.SelectedIndex;
        if (CurrentDataTable is not { } table || index < 0)
        {
            return;
        }

        var column = table.Columns[index];
        var wasKey = table.KeyColumn == column.Name;
        var newType = (DataColumnType)_dataColType!.SelectedItem;
        column.Name = _dataColName!.Text.Trim();
        column.Min = DataSet.TryParseInteger(_dataColMin!.Text, out var min) ? min : null;
        column.Max = DataSet.TryParseInteger(_dataColMax!.Text, out var max) ? max : null;
        var extra = _dataColExtra!.Text.Trim();
        column.StringLength = newType == DataColumnType.String && int.TryParse(extra, out var length) ? Math.Max(0, length) : 0;
        column.EnumName = newType == DataColumnType.Enum ? extra : null;
        column.TargetTable = newType == DataColumnType.Reference ? extra : null;
        column.FlagNames = newType == DataColumnType.Flags ? extra.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList() : [];
        if (newType != column.Type)
        {
            column.Type = newType;
            foreach (var row in table.Rows)
            {
                row[index] = DataTable.DefaultCell(column, _dataSet);
            }
        }

        if (_dataColKey!.IsChecked == true)
        {
            table.KeyColumn = column.Name;
        }
        else if (wasKey)
        {
            table.KeyColumn = null;
        }

        BindTable(index);
    }

    private void SetDataEnum()
    {
        var name = _dataEnumName!.Text.Trim();
        var members = _dataEnumMembers!.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        if (!DataSet.IsIdentifier(name) || members.Count == 0)
        {
            SetDataStatus("An enum needs a C identifier name and at least one member.");
            return;
        }

        var item = _dataSet.FindEnum(name);
        if (item is null)
        {
            _dataSet.Enums.Add(new DataEnum { Name = name, Members = members });
        }
        else
        {
            item.Members = members;
        }

        BindTable(_dataColumnList!.SelectedIndex);
    }

    private bool IsDepotData =>
        string.Equals(Path.GetFileName(_loadedGameDataPath), "depot.cmdata", StringComparison.OrdinalIgnoreCase) &&
        string.Equals(_loadedGameDataPath, GameDataPath, StringComparison.OrdinalIgnoreCase);

    private async Task ValidateDataAsync(Button button)
    {
        if (!IsDepotData)
        {
            ShowDataIssues();
            return;
        }

        _dataGrid!.CommitEdit(DataGridEditingUnit.Row, true);
        var source = _loadedGameDataPath;
        var snapshot = _dataSet.ToJson();
        button.IsEnabled = false;
        SetDataStatus("Checking puzzle levels...");
        try
        {
            var results = await Task.Run(() => DepotLevelPack.Check(DataSet.FromJson(snapshot)).ToArray());
            if (!string.Equals(source, _loadedGameDataPath, StringComparison.OrdinalIgnoreCase)) return;

            if (!string.Equals(snapshot, _dataSet.ToJson(), StringComparison.Ordinal))
            {
                SetDataStatus("Levels changed during the check. Validate again.");
                return;
            }

            var issue = results.FirstOrDefault(level => level.ShortestMoves is null);
            SetDataStatus(issue is null ? $"{results.Length} levels solved." :
                issue.LimitReached ? $"{issue.Name}: search limit reached." : $"{issue.Name}: no solution.");
        }
        catch (InvalidDataException error)
        {
            if (string.Equals(source, _loadedGameDataPath, StringComparison.OrdinalIgnoreCase))
                SetDataStatus(error.Message);
        }
        finally
        {
            button.IsEnabled = true;
        }
    }

    private void ShowDataIssues()
    {
        _dataGrid!.CommitEdit(DataGridEditingUnit.Row, true);
        var issues = _dataSet.Validate();
        SetDataStatus(issues.Count == 0 ? "No problems found." : $"{issues.Count} problem(s). First: {issues[0]}  |  " + string.Join("  |  ", issues.Skip(1).Take(4)));
    }

    /// <summary>Runs a file action for the project's assets folder, reporting problems in the status line.</summary>
    private string? GameDataPath
    {
        get
        {
            if (_projectFilePath is null)
            {
                return null;
            }

            var directory = Path.GetDirectoryName(_projectFilePath)!;
            return new[] { "hcm.cmdata", "depot.cmdata", "touchline.cmdata", "harbor.cmdata", "game.cmdata" }
                .Select(name => GameWorkspace.FindData(directory, ProjectSourceFolder, name))
                .FirstOrDefault(path => path is not null);
        }
    }

    internal bool GameDataLoaded => GameDataPath is not { } path ||
        string.Equals(path, _loadedGameDataPath, StringComparison.OrdinalIgnoreCase);

    private void LoadProjectGameData()
    {
        _loadedGameDataPath = null;
        if (GameDataPath is not null)
        {
            LoadData();
        }
    }

    private void OpenDataAsset(string path)
    {
        _dataSet = DataSet.Load(path);
        _loadedGameDataPath = path;
        BindDataSet(null);
        WorkspaceTabs.SelectedItem = _dataTab;
        SetDataStatus("Loaded " + Path.GetFileName(path));
    }

    private void LoadData()
    {
        var source = GameDataPath;
        DataFile(".cmdata", path =>
        {
            _dataSet = DataSet.Load(path);
            _loadedGameDataPath = source;
            BindDataSet(null);
            return "Loaded " + Path.GetFileName(path);
        }, loadPath: source);
    }

    private void DataFile(string extension, Func<string, string> action, string? name = null, bool useGameSource = false, string? loadPath = null)
    {
        if (AssetsDirectory is not { } directory)
        {
            SetDataStatus("Open or save a project first; assets are stored beside it.");
            return;
        }

        try
        {
            _dataGrid!.CommitEdit(DataGridEditingUnit.Row, true);
            string path;
            if (loadPath is not null)
            {
                path = loadPath;
            }
            else if (useGameSource && GameDataPath is { } source &&
                     string.Equals(source, _loadedGameDataPath, StringComparison.OrdinalIgnoreCase))
            {
                path = extension == ".cmdata"
                    ? source
                    : Path.Combine(Path.GetFileName(source) == "hcm.cmdata"
                        ? Path.Combine(Path.GetDirectoryName(_projectFilePath!)!, ProjectSourceFolder)
                        : Path.GetDirectoryName(source)!, Path.GetFileNameWithoutExtension(source) + "_data.h");
            }
            else
            {
                Directory.CreateDirectory(directory);
                path = GameWorkspace.ResolveAssetPath(directory, (name ?? "data") + extension);
            }
            SetDataStatus(action(path));
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or ArgumentException or NullReferenceException or UnauthorizedAccessException)
        {
            SetDataStatus("Failed: " + exception.Message);
        }
    }
}
